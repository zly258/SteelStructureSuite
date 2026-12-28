// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using SteelStructureSuite.Domain.Dsl;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Services.Modeling;
namespace SteelStructureSuite.Services.Dsl.Cad
{
    internal static class DslClippedSteelStockCad
    {
        const string Record="SS_DSL_CLIPPED_STOCK_V1";
        private static Vector3d V(List<double> v)=>new Vector3d(v[0],v[1],v[2]);
        private static void Single(Solid3d solid)
        {
            using(var clone=(Solid3d)solid.Clone())
            {
                var extra=clone.SeparateBody();
                if(extra!=null&&extra.Any())
                {
                    foreach(DBObject c in extra)c.Dispose();
                    throw new InvalidOperationException("Clipped stock is not one connected source solid.");
                }
            }
        }
        internal static Solid3d Build(CreateClippedSteelStockOp op,double yaw=0,Vector3d translation=default(Vector3d))
        {
            var s=op.Source.ClippedSteelStock;var p=op.Source.Placement;
            // Reuse native LinearSteelMember creation, its real section and
            // exact stock machining implementation. No alternative profile,
            // mesh proxy, or persistent ordinary-member record that could
            // silently lose the additional retained planes.
            var native=new SteelStructureParams{StructureType=ParametricStructureType.LinearSteelMember,
                ColumnSection=s.Section,BeamSection=s.Section,BraceSection=s.Section,Material=op.Source.Material,
                Span=s.SpanMm,EndPointOffsetZ=s.DeltaZMm.Value,SectionRollDeg=s.SectionRollDeg.Value,
                MemberMachining=s.MemberMachining,BaseType=ColumnBaseType.None,GeometryOnlyUnreviewed=true,
                Origin=Point3d.Origin,RotationRad=0,SectionAlign=SectionAlignment.Center,SectionOrientation=SectionPlacementOrientation.Vertical,
                PlanAlign=PlanBaselineAlignment.Center};
            var solid=SteelStructureBuilder.BuildCombinedSolid(native);
            if(solid==null)throw new InvalidOperationException("Actual native linear stock was not constructed.");
            try
            {
                double actual=solid.MassProperties.Volume;
                if(SteelStructureBuilder.LastBuildWarnings.Count>0||double.IsNaN(actual)||double.IsInfinity(actual)||Math.Abs(actual-op.BeforeClipVolumeMm3)>Math.Max(.02,op.BeforeClipVolumeMm3*1e-7))
                    throw new InvalidOperationException("Actual drilled stock differs from independent analytic pre-clip volume.");
                Single(solid);
                foreach(var plane in s.ClipPlanes)
                {
                    var n=V(plane.Normal);var point=new Point3d(plane.Point[0],plane.Point[1],plane.Point[2]);var ext=solid.GeometricExtents;
                    var center=ext.MinPoint+(ext.MaxPoint-ext.MinPoint)*.5;
                    var q=center-n*((center-point).DotProduct(n));double radius=2*(ext.MaxPoint-ext.MinPoint).Length+2;
                    var right=n.GetPerpendicularVector().GetNormal();
                    using(var cutter=new Solid3d())
                    {
                        cutter.SetDatabaseDefaults();cutter.CreateBox(2*radius,2*radius,radius);
                        cutter.TransformBy(Matrix3d.AlignCoordinateSystem(Point3d.Origin,Vector3d.XAxis,Vector3d.YAxis,Vector3d.ZAxis,
                            q-n*(radius/2),right,n.CrossProduct(right),n));
                        double before=solid.MassProperties.Volume;
                        solid.BooleanOperation(BooleanOperationType.BoolSubtract,cutter);
                        double after=solid.MassProperties.Volume;
                        if(double.IsNaN(after)||double.IsInfinity(after)||after<=.001||before-after<=.001)
                            throw new InvalidOperationException("Retained plane did not actually clip positive material.");
                        Single(solid);
                    }
                }
                double angle=p.RotationDeg.GetValueOrDefault()*Math.PI/180;
                if(Math.Abs(angle)>1e-12)solid.TransformBy(Matrix3d.Rotation(angle,Vector3d.ZAxis,Point3d.Origin));
                solid.TransformBy(Matrix3d.Displacement(new Vector3d(p.Origin[0],p.Origin[1],p.Origin[2])));
                if(Math.Abs(yaw)>1e-12)solid.TransformBy(Matrix3d.Rotation(yaw,Vector3d.ZAxis,Point3d.Origin));
                if(translation.Length>1e-12)solid.TransformBy(Matrix3d.Displacement(translation));
                return solid;
            }
            catch {solid.Dispose();throw;}
        }
        internal static DslStructureSpec WorldSpec(CreateClippedSteelStockOp op,double yaw,Vector3d shift)
        {
            var source=DslJsonCodec.DeserializeWithDataContract<DslStructureSpec>(DslJsonCodec.SerializeWithDataContract(op.Source));
            if(yaw!=0||shift.Length!=0)
            {
                var p=source.Placement.Origin;double c=Math.Cos(yaw),s=Math.Sin(yaw);
                source.Placement.Origin=new List<double>{p[0]*c-p[1]*s+shift.X,p[0]*s+p[1]*c+shift.Y,p[2]+shift.Z};
                double deg=source.Placement.RotationDeg.GetValueOrDefault()+yaw*180/Math.PI;
                source.Placement.RotationDeg=deg%360;
            }
            return source;
        }
        internal static void Persist(Transaction tr,Solid3d solid,CreateClippedSteelStockOp op,double yaw,Vector3d shift)
        {
            var spec=WorldSpec(op,yaw,shift);
            var payload=Convert.ToBase64String(Encoding.UTF8.GetBytes(DslJsonCodec.SerializeWithDataContract(spec)));
            var values=new List<TypedValue>();for(int i=0;i<payload.Length;i+=200)values.Add(new TypedValue((int)DxfCode.Text,payload.Substring(i,Math.Min(200,payload.Length-i))));
            if(solid.ExtensionDictionary.IsNull)solid.CreateExtensionDictionary();
            var dict=(DBDictionary)tr.GetObject(solid.ExtensionDictionary,OpenMode.ForWrite);
            using(var buffer=new ResultBuffer(values.ToArray()))
            {
                Xrecord xr;
                if(dict.Contains(Record))xr=(Xrecord)tr.GetObject(dict.GetAt(Record),OpenMode.ForWrite);
                else{xr=new Xrecord();dict.SetAt(Record,xr);tr.AddNewlyCreatedDBObject(xr,true);}
                xr.Data=buffer;
            }
        }
        internal static bool TryRead(Transaction tr,Entity e,out DslStructureSpec source)
        {
            source=null;if(!(e is Solid3d)||e.ExtensionDictionary.IsNull)return false;
            var dict=(DBDictionary)tr.GetObject(e.ExtensionDictionary,OpenMode.ForRead);if(!dict.Contains(Record))return false;
            var xr=(Xrecord)tr.GetObject(dict.GetAt(Record),OpenMode.ForRead);
            using(var b=xr.Data)source=DslJsonCodec.DeserializeWithDataContract<DslStructureSpec>(Encoding.UTF8.GetString(Convert.FromBase64String(string.Concat(b.AsArray().Select(q=>q.Value as string)))));
            DslClippedSteelStock.Plan(source);return true;
        }
    }
}

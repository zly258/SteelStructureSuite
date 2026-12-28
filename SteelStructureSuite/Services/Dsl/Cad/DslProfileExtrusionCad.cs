// SPDX-License-Identifier: GPL-3.0-only
using System;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using SteelStructureSuite.Domain.Dsl;

namespace SteelStructureSuite.Services.Dsl.Cad
{
    /// <summary>Actual ACIS Region + directional Solid3d extrusion; no mesh import or fallback.</summary>
    internal static class DslProfileExtrusionCad
    {
        private const string Record="SS_DSL_PROFILE_EXTRUSION_V1";
        private static List<double> Rotate(List<double> a,double theta)
        {
            double c=Math.Cos(theta),s=Math.Sin(theta);
            return new List<double>{a[0]*c-a[1]*s,a[0]*s+a[1]*c,a[2]};
        }
        internal static void Persist(Transaction tr,Solid3d solid,CreateProfileExtrusionOp op,double rotation,Vector3d translation)
        {
            var source=DslJsonCodec.DeserializeWithDataContract<DslStructureSpec>(DslJsonCodec.SerializeWithDataContract(op.Source));
            if(rotation!=0||translation.Length!=0)
            {
                source.Placement.Origin=Rotate(source.Placement.Origin,rotation);
                source.Placement.Origin[0]+=translation.X;source.Placement.Origin[1]+=translation.Y;source.Placement.Origin[2]+=translation.Z;
                source.ProfileExtrusion.AxisX=Rotate(source.ProfileExtrusion.AxisX,rotation);
                source.ProfileExtrusion.AxisY=Rotate(source.ProfileExtrusion.AxisY,rotation);
                source.ProfileExtrusion.Direction=Rotate(source.ProfileExtrusion.Direction,rotation);
            }
            var payload=Convert.ToBase64String(Encoding.UTF8.GetBytes(DslJsonCodec.SerializeWithDataContract(source)));
            var values=new List<TypedValue>();
            for(int i=0;i<payload.Length;i+=200)values.Add(new TypedValue((int)DxfCode.Text,payload.Substring(i,Math.Min(200,payload.Length-i))));
            solid.CreateExtensionDictionary();
            var dict=(DBDictionary)tr.GetObject(solid.ExtensionDictionary,OpenMode.ForWrite);
            using(var buffer=new ResultBuffer(values.ToArray()))
            {
                var rec=new Xrecord{Data=buffer};
                dict.SetAt(Record,rec);tr.AddNewlyCreatedDBObject(rec,true);
            }
        }

        internal static bool TryRead(Transaction tr,Entity e,out DslStructureSpec spec)
        {
            spec=null;
            if(!(e is Solid3d)||e.ExtensionDictionary.IsNull)return false;
            var dict=(DBDictionary)tr.GetObject(e.ExtensionDictionary,OpenMode.ForRead);
            if(!dict.Contains(Record))return false;
            var rec=(Xrecord)tr.GetObject(dict.GetAt(Record),OpenMode.ForRead);
            using(var buffer=rec.Data)
                spec=DslJsonCodec.DeserializeWithDataContract<DslStructureSpec>(Encoding.UTF8.GetString(Convert.FromBase64String(string.Concat(buffer.AsArray().Select(v=>v.Value as string)))));
            DslProfileExtrusion.Plan(spec);
            return true;
        }

        private static Vector3d V(System.Collections.Generic.IList<double> v)=>new Vector3d(v[0],v[1],v[2]);
        internal static Solid3d Build(CreateProfileExtrusionOp op,double rotation=0,Vector3d translation=default(Vector3d))
        {
            var spec=op.Spec;var x=V(spec.AxisX);var y=V(spec.AxisY);var z=x.CrossProduct(y);var dir=V(spec.Direction);
            var origin=new Point3d(op.Origin[0],op.Origin[1],op.Origin[2]);
            using(var pl=new Polyline())
            {
                for(int i=0;i<spec.Profile.Count;i++)pl.AddVertexAt(i,new Point2d(spec.Profile[i][0],spec.Profile[i][1]),spec.ProfileBulges?[i]??0,0,0);
                pl.Closed=true;
                using var curves=new DBObjectCollection();curves.Add(pl);
                var regions=Region.CreateFromCurves(curves);
                try
                {
                    if(regions.Count!=1||!(regions[0] is Region region))
                        throw new InvalidOperationException("Explicit polygon did not form one planar region.");
                    if(spec.Holes!=null)foreach(var h in spec.Holes)
                    {
                        using(var circle=new Circle(new Point3d(h[0],h[1],0),Vector3d.ZAxis,h[2]/2))
                        using(var cutters=new DBObjectCollection())
                        {
                            cutters.Add(circle);var ring=Region.CreateFromCurves(cutters);
                            try
                            {
                                if(ring.Count!=1||!(ring[0] is Region cut))throw new InvalidOperationException("Explicit circular hole cannot form a region.");
                                region.BooleanOperation(BooleanOperationType.BoolSubtract,cut);
                            }
                            finally{foreach(DBObject q in ring)q.Dispose();}
                        }
                    }
                    var solid=new Solid3d();
                    try
                    {
                        solid.SetDatabaseDefaults();
                        var builder=new SweepOptionsBuilder{Align=SweepOptionsAlignOption.NoAlignment};
                        var localVector=new Vector3d(dir.DotProduct(x),dir.DotProduct(y),dir.DotProduct(z))*spec.LengthMm;
                        solid.CreateExtrudedSolid(region,localVector,builder.ToSweepOptions());
                        solid.TransformBy(Matrix3d.AlignCoordinateSystem(Point3d.Origin,Vector3d.XAxis,Vector3d.YAxis,Vector3d.ZAxis,origin,x,y,z));
                        double volume=solid.MassProperties.Volume;
                        var box=solid.GeometricExtents;
                        var actual=new[]{new[]{box.MinPoint.X,box.MinPoint.Y,box.MinPoint.Z},new[]{box.MaxPoint.X,box.MaxPoint.Y,box.MaxPoint.Z}};
                        if(double.IsNaN(volume)||double.IsInfinity(volume)||Math.Abs(volume-op.VolumeMm3)>Math.Max(0.01,op.VolumeMm3*1e-7)||
                            Enumerable.Range(0,2).Any(i=>Enumerable.Range(0,3).Any(j=>Math.Abs(actual[i][j]-op.Bounds[i][j])>0.01)))
                            throw new InvalidOperationException("Native explicit extrusion volume or bounds disagree with analytic source geometry.");
                        if(Math.Abs(rotation)>1e-12)solid.TransformBy(Matrix3d.Rotation(rotation,Vector3d.ZAxis,Point3d.Origin));
                        if(translation.Length>1e-12)solid.TransformBy(Matrix3d.Displacement(translation));
                        return solid;
                    }
                    catch {solid.Dispose();throw;}
                }
                finally {foreach(DBObject item in regions)item.Dispose();}
            }
        }
    }
}

// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using SteelStructureSuite.Domain.Dsl;
namespace SteelStructureSuite.Services.Dsl.Cad
{
    internal static class DslProfileRevolutionCad
    {
        private const string Record="SS_DSL_PROFILE_REVOLUTION_V1";
        private static Vector3d V(IList<double> v)=>new Vector3d(v[0],v[1],v[2]);
        private static Region RegionOf(Curve contour)
        {
            using(var c=new DBObjectCollection()){c.Add(contour);var rr=Region.CreateFromCurves(c);
                if(rr.Count==1&&rr[0] is Region reg)return reg;
                foreach(DBObject a in rr)a.Dispose();
                throw new InvalidOperationException("Revolution section must produce one region.");}
        }
        private static Region MakeRegion(DslProfileRevolutionSpec s)
        {
            if(s.CircularTube!=null)
            {
                var t=s.CircularTube;var center=new Point3d(s.RadiusMm,0,0);
                using(var outer=new Circle(center,Vector3d.ZAxis,t.OuterDiameterMm/2))
                using(var inner=new Circle(center,Vector3d.ZAxis,t.OuterDiameterMm/2-t.WallThicknessMm))
                {
                    var r=RegionOf(outer);
                    try { using(var hole=RegionOf(inner))r.BooleanOperation(BooleanOperationType.BoolSubtract,hole);return r; }
                    catch{r.Dispose();throw;}
                }
            }
            using(var p=new Polyline())
            {
                for(int i=0;i<s.Profile.Count;i++)p.AddVertexAt(i,new Point2d(s.RadiusMm+s.Profile[i][0],s.Profile[i][1]),0,0,0);
                p.Closed=true;return RegionOf(p);
            }
        }

        internal static Solid3d Build(CreateProfileRevolutionOp op,double yaw=0,Vector3d translation=default(Vector3d))
        {
            var node=op.Source;var s=node.ProfileRevolution;var origin=node.Placement.Origin;
            var center=new Point3d(origin[0],origin[1],origin[2]);var radial=V(s.RadialDirection);var axis=V(s.Axis);
            using(var region=MakeRegion(s))
            {
                var solid=new Solid3d();
                try
                {
                    solid.SetDatabaseDefaults();
                    // local profile plane is XY; revolve about Y; sign via axis.
                    solid.CreateRevolvedSolid(region,Point3d.Origin,s.SweepDeg>0?Vector3d.YAxis:-Vector3d.YAxis,
                        Math.Abs(s.SweepDeg)*Math.PI/180,0,new RevolveOptions());
                    solid.TransformBy(Matrix3d.AlignCoordinateSystem(Point3d.Origin,Vector3d.XAxis,Vector3d.YAxis,Vector3d.ZAxis,center,radial,axis,radial.CrossProduct(axis)));
                    double volume=solid.MassProperties.Volume;var box=solid.GeometricExtents;
                    var actual=new[]{new[]{box.MinPoint.X,box.MinPoint.Y,box.MinPoint.Z},new[]{box.MaxPoint.X,box.MaxPoint.Y,box.MaxPoint.Z}};
                    if(double.IsNaN(volume)||double.IsInfinity(volume)||Math.Abs(volume-op.VolumeMm3)>Math.Max(.02,op.VolumeMm3*1e-7)||
                        Enumerable.Range(0,2).Any(i=>Enumerable.Range(0,3).Any(j=>Math.Abs(actual[i][j]-op.Bounds[i][j])>.02)))
                        throw new InvalidOperationException("Native revolution bounds or analytic volume mismatch.");
                    if(Math.Abs(s.SweepDeg)==360)
                    {
                        // A complete annular turn is a single bored solid. A
                        // disposable actual coaxial cylinder checks the net hole.
                        double inner=s.RadiusMm+s.Profile.Min(p=>p[0])-.005;
                        double low=s.Profile.Min(p=>p[1]),high=s.Profile.Max(p=>p[1]);
                        using(var probe=new Solid3d())
                        {
                            probe.CreateFrustum(high-low+2,inner,inner,inner);
                            var bx=axis.GetPerpendicularVector().GetNormal();
                            var c=center+axis*((low+high)/2);
                            probe.TransformBy(Matrix3d.AlignCoordinateSystem(Point3d.Origin,Vector3d.XAxis,Vector3d.YAxis,Vector3d.ZAxis,c,bx,axis.CrossProduct(bx),axis));
                            if(solid.CheckInterference(probe))throw new InvalidOperationException("Native full-turn annulus has blocked actual through axis.");
                        }
                        using(var clone=(Solid3d)solid.Clone())
                        {
                            var parts=clone.SeparateBody();
                            try { if(parts!=null&&parts.Length>0)throw new InvalidOperationException("Native full-turn annulus contains disconnected solids."); }
                            finally { if(parts!=null)foreach(var part in parts)part?.Dispose(); }
                        }
                    }
                    if(Math.Abs(yaw)>1e-12)solid.TransformBy(Matrix3d.Rotation(yaw,Vector3d.ZAxis,Point3d.Origin));
                    if(translation.Length>1e-12)solid.TransformBy(Matrix3d.Displacement(translation));
                    return solid;
                }
                catch{solid.Dispose();throw;}
            }
        }
        private static List<double> Rotate(List<double> a,double theta)
        {
            double c=Math.Cos(theta),s=Math.Sin(theta);return new List<double>{a[0]*c-a[1]*s,a[0]*s+a[1]*c,a[2]};
        }
        internal static DslStructureSpec WorldSpec(CreateProfileRevolutionOp op,double yaw,Vector3d translation)
        {
            var source=DslJsonCodec.DeserializeWithDataContract<DslStructureSpec>(DslJsonCodec.SerializeWithDataContract(op.Source));
            if(yaw!=0||translation.Length!=0)
            {
                source.Placement.Origin=Rotate(source.Placement.Origin,yaw);
                source.Placement.Origin[0]+=translation.X;source.Placement.Origin[1]+=translation.Y;source.Placement.Origin[2]+=translation.Z;
                source.ProfileRevolution.Axis=Rotate(source.ProfileRevolution.Axis,yaw);
                source.ProfileRevolution.RadialDirection=Rotate(source.ProfileRevolution.RadialDirection,yaw);
            }
            return source;
        }
        internal static void Persist(Transaction tr,Solid3d solid,CreateProfileRevolutionOp op,double yaw,Vector3d translation)
        {
            var source=WorldSpec(op,yaw,translation);
            var payload=Convert.ToBase64String(Encoding.UTF8.GetBytes(DslJsonCodec.SerializeWithDataContract(source)));
            var values=new List<TypedValue>();
            for(int i=0;i<payload.Length;i+=200)values.Add(new TypedValue((int)DxfCode.Text,payload.Substring(i,Math.Min(200,payload.Length-i))));
            if(solid.ExtensionDictionary.IsNull)solid.CreateExtensionDictionary();var dict=(DBDictionary)tr.GetObject(solid.ExtensionDictionary,OpenMode.ForWrite);
            using(var buffer=new ResultBuffer(values.ToArray()))
            {Xrecord rec;if(dict.Contains(Record))rec=(Xrecord)tr.GetObject(dict.GetAt(Record),OpenMode.ForWrite);else{rec=new Xrecord();dict.SetAt(Record,rec);tr.AddNewlyCreatedDBObject(rec,true);}rec.Data=buffer;}
        }
        internal static bool TryRead(Transaction tr,Entity e,out DslStructureSpec source)
        {
            source=null;if(!(e is Solid3d)||e.ExtensionDictionary.IsNull)return false;
            var dict=(DBDictionary)tr.GetObject(e.ExtensionDictionary,OpenMode.ForRead);
            if(!dict.Contains(Record))return false;
            var rec=(Xrecord)tr.GetObject(dict.GetAt(Record),OpenMode.ForRead);
            using(var b=rec.Data)source=DslJsonCodec.DeserializeWithDataContract<DslStructureSpec>(Encoding.UTF8.GetString(Convert.FromBase64String(string.Concat(b.AsArray().Select(v=>v.Value as string)))));
            DslProfileRevolution.Plan(source);return true;
        }
    }
}

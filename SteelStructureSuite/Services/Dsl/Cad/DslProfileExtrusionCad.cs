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
        internal static DslStructureSpec WorldSpec(CreateProfileExtrusionOp op,double rotation,Vector3d translation)
        {
            var source=DslJsonCodec.DeserializeWithDataContract<DslStructureSpec>(DslJsonCodec.SerializeWithDataContract(op.Source));
            if(rotation!=0||translation.Length!=0)
            {
                source.Placement.Origin=Rotate(source.Placement.Origin,rotation);
                source.Placement.Origin[0]+=translation.X;source.Placement.Origin[1]+=translation.Y;source.Placement.Origin[2]+=translation.Z;
                source.ProfileExtrusion.AxisX=Rotate(source.ProfileExtrusion.AxisX,rotation);
                source.ProfileExtrusion.AxisY=Rotate(source.ProfileExtrusion.AxisY,rotation);
                source.ProfileExtrusion.Direction=Rotate(source.ProfileExtrusion.Direction,rotation);
                if(source.ProfileExtrusion.TransverseBores!=null)foreach(var bore in source.ProfileExtrusion.TransverseBores)
                {
                    bore.Axis=Rotate(bore.Axis,rotation);bore.Center=Rotate(bore.Center,rotation);
                    bore.Center[0]+=translation.X;bore.Center[1]+=translation.Y;bore.Center[2]+=translation.Z;
                }
                if(source.ProfileExtrusion.ClipPlanes!=null)foreach(var plane in source.ProfileExtrusion.ClipPlanes)
                {
                    plane.Normal=Rotate(plane.Normal,rotation);plane.Point=Rotate(plane.Point,rotation);
                    plane.Point[0]+=translation.X;plane.Point[1]+=translation.Y;plane.Point[2]+=translation.Z;
                }

            }
            return source;
        }
        internal static void Persist(Transaction tr,Solid3d solid,CreateProfileExtrusionOp op,double rotation,Vector3d translation)
        {
            var source=WorldSpec(op,rotation,translation);
            var payload=Convert.ToBase64String(Encoding.UTF8.GetBytes(DslJsonCodec.SerializeWithDataContract(source)));
            var values=new List<TypedValue>();
            for(int i=0;i<payload.Length;i+=200)values.Add(new TypedValue((int)DxfCode.Text,payload.Substring(i,Math.Min(200,payload.Length-i))));
            if(solid.ExtensionDictionary.IsNull)solid.CreateExtensionDictionary();
            var dict=(DBDictionary)tr.GetObject(solid.ExtensionDictionary,OpenMode.ForWrite);
            using(var buffer=new ResultBuffer(values.ToArray()))
            {
                Xrecord rec;
                if(dict.Contains(Record))rec=(Xrecord)tr.GetObject(dict.GetAt(Record),OpenMode.ForWrite);
                else{rec=new Xrecord();dict.SetAt(Record,rec);tr.AddNewlyCreatedDBObject(rec,true);}
                rec.Data=buffer;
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
        private static Solid3d Cylinder(Point3d center,Vector3d axis,double radius,double depth)
        {
            var s=new Solid3d();
            try
            {
                s.CreateFrustum(depth,radius,radius,radius);
                var x=axis.GetPerpendicularVector().GetNormal();
                s.TransformBy(Matrix3d.AlignCoordinateSystem(Point3d.Origin,Vector3d.XAxis,Vector3d.YAxis,Vector3d.ZAxis,center,x,axis.CrossProduct(x),axis));
                return s;
            }
            catch{s.Dispose();throw;}
        }
        private static double IntersectionVolume(Solid3d a,Solid3d b)
        {
            if(!a.CheckInterference(b))return 0;
            using(var copy=(Solid3d)a.Clone())using(var tool=(Solid3d)b.Clone())
            {copy.BooleanOperation(BooleanOperationType.BoolIntersect,tool);return copy.MassProperties.Volume;}
        }
        private static void Drill(Solid3d stock,DslTransverseBoreSpec bore)
        {
            var center=new Point3d(bore.Center[0],bore.Center[1],bore.Center[2]);var axis=V(bore.Axis);
            double r=bore.DiameterMm/2,h=bore.DepthMm,volume=bore.ExpectedRemovedVolumeMm3,tol=Math.Max(.002,volume*1e-7);
            const double guard=.2;
            using(var guardStock=Cylinder(center,axis,r+guard,h))
            {
                double expected=Math.PI*(r+guard)*(r+guard)*h;
                if(Math.Abs(IntersectionVolume(stock,guardStock)-expected)>Math.Max(.002,expected*1e-7))
                    throw new InvalidOperationException("Transverse bore crosses edge, fillet, previous hole or nonconstant-thickness leaf.");
            }
            foreach(double sign in new[]{-1d,1d})
            {
                using(var cap=Cylinder(center+axis*(sign*(h/2+.1)),axis,r,.19))
                if(IntersectionVolume(stock,cap)>.001)throw new InvalidOperationException("Transverse bore does not pass through both actual leaf faces.");
            }
            using(var tool=Cylinder(center,axis,r,h+.5))
            {
                double before=stock.MassProperties.Volume;
                stock.BooleanOperation(BooleanOperationType.BoolSubtract,tool);
                double after=stock.MassProperties.Volume;
                if(double.IsNaN(after)||double.IsInfinity(after)||after<=.001||Math.Abs((before-after)-volume)>tol)
                    throw new InvalidOperationException("Transverse bore net removed volume differs from actual declared constant-thickness leaf.");
            }
        }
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
                        if(spec.ClipPlanes!=null)foreach(var plane in spec.ClipPlanes)
                        {
                            var n=V(plane.Normal);var p=new Point3d(plane.Point[0],plane.Point[1],plane.Point[2]);var ext=solid.GeometricExtents;
                            var center=ext.MinPoint+(ext.MaxPoint-ext.MinPoint)*.5;
                            var q=center-n*((center-p).DotProduct(n));
                            double radius=2*(ext.MaxPoint-ext.MinPoint).Length+2;
                            var right=n.GetPerpendicularVector().GetNormal();
                            using(var cutter=new Solid3d())
                            {
                                cutter.CreateBox(2*radius,2*radius,radius);
                                cutter.TransformBy(Matrix3d.AlignCoordinateSystem(Point3d.Origin,Vector3d.XAxis,Vector3d.YAxis,Vector3d.ZAxis,q-n*(radius/2),right,n.CrossProduct(right),n));
                                double before=solid.MassProperties.Volume;
                                solid.BooleanOperation(BooleanOperationType.BoolSubtract,cutter);
                                double after=solid.MassProperties.Volume;
                                if(double.IsNaN(after)||double.IsInfinity(after)||after<=.001||before-after<=.001)
                                    throw new InvalidOperationException("Clip did not remove positive material and retain a real solid.");
                            }
                        }
                        if(spec.TransverseBores!=null)foreach(var bore in spec.TransverseBores)Drill(solid,bore);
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

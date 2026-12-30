// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using SteelStructureSuite.Domain.Dsl;
using SteelStructureSuite.Services.Modeling;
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
            if(s.CurveSegments!=null&&s.CurveSegments.Count>0)
            {
                var curves=new List<Curve>();
                try
                {
                    foreach(var seg in s.CurveSegments)
                    {
                        string kind=(seg.Type??string.Empty).Trim();
                        if(kind=="line")
                        {
                            curves.Add(new Line(new Point3d(s.RadiusMm+seg.Start[0],seg.Start[1],0),
                                new Point3d(s.RadiusMm+seg.End[0],seg.End[1],0)));
                        }
                        else if(kind=="arc")
                        {
                            var p0=new Point3d(s.RadiusMm+seg.Start[0],seg.Start[1],0);
                            var p2=new Point3d(s.RadiusMm+seg.End[0],seg.End[1],0);
                            if(seg.Mid!=null&&seg.Mid.Count==2)
                            {
                                var p1=new Point3d(s.RadiusMm+seg.Mid[0],seg.Mid[1],0);
                                var ca=new CircularArc3d(p0,p1,p2);
                                curves.Add(new Arc(ca.Center,ca.Normal,ca.Radius,ca.StartAngle,ca.EndAngle));
                            }
                            else
                            {
                                var c=new Point3d(s.RadiusMm+seg.Center[0],seg.Center[1],0);
                                double r=p0.DistanceTo(c);
                                double a1=Math.Atan2(p0.Y-c.Y,p0.X-c.X);
                                double a2=Math.Atan2(p2.Y-c.Y,p2.X-c.X);
                                double sweep=a2-a1;
                                while(sweep<=-Math.PI)sweep+=2*Math.PI;
                                while(sweep>Math.PI)sweep-=2*Math.PI;
                                curves.Add(sweep>=0?new Arc(c,Vector3d.ZAxis,r,a1,a1+sweep):new Arc(c,Vector3d.ZAxis,r,a1+sweep,a1));
                            }
                        }
                        else if(kind=="ellipseArc")
                        {
                            var c=new Point3d(s.RadiusMm+seg.Center[0],seg.Center[1],0);
                            double ar=seg.SemiAxisR.Value,az=seg.SemiAxisZ.Value;
                            double a0=seg.StartAngleDeg.Value*Math.PI/180.0;
                            double a1=seg.EndAngleDeg.Value*Math.PI/180.0;
                            if(ar>=az)
                            {
                                double sA=Math.Min(a0,a1),eA=Math.Max(a0,a1);
                                curves.Add(new Ellipse(c,Vector3d.ZAxis,new Vector3d(ar,0,0),az/ar,sA,eA));
                            }
                            else
                            {
                                // 长轴沿 +Y 时，参数 0 在 +Y 处，需平移 -π/2 对齐原极角
                                double t0=a0-Math.PI/2,t1=a1-Math.PI/2;
                                double sA=Math.Min(t0,t1),eA=Math.Max(t0,t1);
                                curves.Add(new Ellipse(c,Vector3d.ZAxis,new Vector3d(0,az,0),ar/az,sA,eA));
                            }
                        }
                        else if(kind=="spline")
                        {
                            var pts=new Point3dCollection();
                            foreach(var pt in seg.Points)
                                pts.Add(new Point3d(s.RadiusMm+pt[0],pt[1],0));
                            curves.Add(new Spline(pts,3,0.0));
                        }
                        else
                        {
                            throw new InvalidOperationException("不支持的回转曲线段类型: "+kind);
                        }
                    }
                    using(var col=new DBObjectCollection())
                    {
                        foreach(var c in curves)col.Add(c);
                        var rr=Region.CreateFromCurves(col);
                        if(rr.Count==1&&rr[0] is Region reg)return reg;
                        foreach(DBObject a in rr)a.Dispose();
                        throw new InvalidOperationException("curveSegments 必须构成单个闭合面域。");
                    }
                }
                finally{foreach(var c in curves)c?.Dispose();}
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
                    if(op.IsHelicalSweep)
                    {
                        double rise=s.HelixRiseMm.Value;
                        double absRise=Math.Abs(rise);
                        double turns=Math.Abs(s.SweepDeg)/360.0;
                        bool ccw=s.SweepDeg>0;
                        using(var helix=CurveSweepService.CreateVerticalHelix(s.RadiusMm,s.RadiusMm,absRise,turns,ccw))
                        {
                            if(helix==null)throw new InvalidOperationException("螺旋扫掠路径创建失败。");
                            // 将局部 XY 平面剖面旋至垂直于螺旋起点切向（局部 +X 沿径向，+Y 沿 +Z）
                            region.TransformBy(Matrix3d.Rotation(Math.PI*0.5,Vector3d.XAxis,Point3d.Origin));
                            var builder=new SweepOptionsBuilder
                            {
                                Align=SweepOptionsAlignOption.AlignSweepEntityToPath,
                                Bank=false
                            };
                            solid.CreateSweptSolid(region,helix,builder.ToSweepOptions());
                        }
                        var effAxis=rise>=0?axis:-axis;
                        solid.TransformBy(Matrix3d.AlignCoordinateSystem(
                            Point3d.Origin,Vector3d.XAxis,Vector3d.YAxis,Vector3d.ZAxis,
                            center,radial,effAxis.CrossProduct(radial),effAxis));
                    }
                    else
                    {
                        // local profile plane is XY; revolve about Y; sign via axis.
                        solid.CreateRevolvedSolid(region,Point3d.Origin,s.SweepDeg>0?Vector3d.YAxis:-Vector3d.YAxis,
                            Math.Abs(s.SweepDeg)*Math.PI/180,0,new RevolveOptions());
                        solid.TransformBy(Matrix3d.AlignCoordinateSystem(Point3d.Origin,Vector3d.XAxis,Vector3d.YAxis,Vector3d.ZAxis,center,radial,axis,radial.CrossProduct(axis)));
                    }
                    double volume=solid.MassProperties.Volume;var box=solid.GeometricExtents;
                    var actual=new[]{new[]{box.MinPoint.X,box.MinPoint.Y,box.MinPoint.Z},new[]{box.MaxPoint.X,box.MaxPoint.Y,box.MaxPoint.Z}};
                    double volTol=op.IsHelicalSweep?Math.Max(1.0,op.VolumeMm3*0.05):(op.IsCurvedProfile?Math.Max(0.5,op.VolumeMm3*1e-3):Math.Max(.02,op.VolumeMm3*1e-7));
                    double boxTol=op.IsHelicalSweep?Math.Max(2.0,s.RadiusMm*0.01):(op.IsCurvedProfile?0.5:.02);
                    if(double.IsNaN(volume)||double.IsInfinity(volume)||Math.Abs(volume-op.VolumeMm3)>volTol||
                        Enumerable.Range(0,2).Any(i=>Enumerable.Range(0,3).Any(j=>Math.Abs(actual[i][j]-op.Bounds[i][j])>boxTol)))
                        throw new InvalidOperationException("Native revolution bounds or analytic volume mismatch.");
                    if(!op.IsHelicalSweep&&Math.Abs(s.SweepDeg)==360)
                    {
                        if(!op.TouchesRevolutionAxis&&!op.IsCurvedProfile)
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

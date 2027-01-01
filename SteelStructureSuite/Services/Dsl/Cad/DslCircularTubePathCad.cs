// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using SteelStructureSuite.Domain.Dsl;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Services.Modeling;
namespace SteelStructureSuite.Services.Dsl.Cad
{
    internal static class DslCircularTubePathCad
    {
        const string Record="SS_DSL_CIRCULAR_TUBE_PATH_V1";
        private static Vector3d V(List<double> v)=>new Vector3d(v[0],v[1],v[2]);
        private static Region RegionOf(Circle c)
        {
            using(var cc=new DBObjectCollection())
            {
                cc.Add(c);var rr=Region.CreateFromCurves(cc);
                if(rr.Count==1&&rr[0] is Region r)return r;
                foreach(DBObject o in rr)o.Dispose();
                throw new InvalidOperationException("Circular tube path requires one exact circle region.");
            }
        }
        private static void VerifySingle(Solid3d s,double expected,bool helical=false)
        {
            double v=s.MassProperties.Volume;
            // 原生螺旋扫掠的 ACIS 体积相对解析值存在离散误差，与 ProfileRevolutionCad 的
            // 螺旋口径一致放宽到 max(1.0mm³, 5%)；直线/圆弧路径仍保持严格 1e-7。
            double volTol=helical?Math.Max(1.0,expected*0.05):Math.Max(.02,expected*1e-7);
            if(double.IsNaN(v)||double.IsInfinity(v)||v<=0||Math.Abs(v-expected)>volTol)
                throw new InvalidOperationException("Circular tube path analytic volume mismatch.");
            using(var probe=(Solid3d)s.Clone())
            {
                var disconnected=probe.SeparateBody();
                if(disconnected!=null&&disconnected.Any())
                {
                    foreach(DBObject child in disconnected)child.Dispose();
                    throw new InvalidOperationException("Circular tube path must remain one contiguous source solid.");
                }
            }
        }
        // Build the actual straight and circular portions in the declared world
        // plane. Unite only exact same-source tangent segments; never unite
        // neighboring independent posts, weldment members or substitute meshes.
        private static Solid3d SweepHelixSolid(CreateCircularTubePathOp op,double r,double cap0,double cap1)
        {
            var s=op.Source.CircularTubePath;var ori=op.Source.Placement.Origin;
            double R=s.HelixRadiusMm.Value,H=s.HelixRiseMm.Value,A=s.HelixSweepDeg.Value;
            double f0=cap0/op.CenterlineLengthMm,f1=1-cap1/op.CenterlineLengthMm;
            using(var path=CurveSweepService.CreateVerticalHelix(R,R,H*(f1-f0),Math.Abs(A)*(f1-f0)/360,A>0))
            {
                if(path==null)throw new InvalidOperationException("Native analytical helix could not be created.");
                path.TransformBy(Matrix3d.Rotation(A*f0*Math.PI/180,Vector3d.ZAxis,Point3d.Origin));
                path.TransformBy(Matrix3d.Displacement(new Vector3d(0,0,H*f0)));
                var u=V(s.AxisX);var v=V(s.AxisY);var n=u.CrossProduct(v);
                path.TransformBy(Matrix3d.AlignCoordinateSystem(Point3d.Origin,Vector3d.XAxis,Vector3d.YAxis,Vector3d.ZAxis,
                    new Point3d(ori[0],ori[1],ori[2]),u,v,n));
                // Exact circle section on the native CAD helix curve. If this
                // actual ACIS sweep fails, never substitute straight chords.
                var profile=new SectionProfile{Shape=SectionShapeType.RoundBar,H=2*r,B=2*r,Name="Explicit helical circular envelope"};
                var solid=CurveSweepService.SweepProfileAlongCurve(profile,path);
                if(solid==null)throw new InvalidOperationException("Native continuous helix sweep failed: "+CurveSweepService.LastSweepError);
                try{VerifySingle(solid,Math.PI*r*r*(op.CenterlineLengthMm-cap0-cap1),true);return solid;}
                catch{solid.Dispose();throw;}
            }
        }
        private static Solid3d SweepSolid(CreateCircularTubePathOp op,double r,double cap0,double cap1)
        {
            var s=op.Source.CircularTubePath;
            if(s.HelixRadiusMm.HasValue)return SweepHelixSolid(op,r,cap0,cap1);
            var ori=op.Source.Placement.Origin;
            var origin=new Point3d(ori[0],ori[1],ori[2]);var u=V(s.AxisX);var v=V(s.AxisY);var normal=u.CrossProduct(v);
            Point3d P(DslCircularTubePath.P p)=>origin+u*p.X+v*p.Y;
            Vector3d Dir(DslCircularTubePath.P p)=>u*p.X+v*p.Y;
            Solid3d whole=null;
            try
            {
                for(int i=0;i<op.Segments.Count;i++)
                {
                    var seg=op.Segments[i];var piece=new Solid3d();
                    try
                    {
                        piece.SetDatabaseDefaults();
                        if(!seg.Arc)
                        {
                            var d=(seg.B-seg.A).Unit;
                            var a=seg.A+d*(i==0?cap0:0);var b=seg.B-d*(i==op.Segments.Count-1?cap1:0);
                            double length=(b-a).Norm;
                            var z=Dir(d);var x=normal;var y=z.CrossProduct(x);
                            piece.CreateFrustum(length,r,r,r);
                            piece.TransformBy(Matrix3d.AlignCoordinateSystem(Point3d.Origin,Vector3d.XAxis,Vector3d.YAxis,Vector3d.ZAxis,
                                P((a+b)*.5),x,y,z));
                        }
                        else
                        {
                            using(var c=new Circle(new Point3d(seg.Radius,0,0),Vector3d.ZAxis,r))
                            using(var reg=RegionOf(c))
                            {
                                piece.CreateRevolvedSolid(reg,Point3d.Origin,Vector3d.YAxis,Math.Abs(seg.Sweep),0,new RevolveOptions());
                                var radial=Dir((seg.A-seg.Center).Unit);
                                var axis=normal*Math.Sign(seg.Sweep);
                                piece.TransformBy(Matrix3d.AlignCoordinateSystem(Point3d.Origin,Vector3d.XAxis,Vector3d.YAxis,Vector3d.ZAxis,
                                    P(seg.Center),radial,axis,radial.CrossProduct(axis)));
                            }
                        }
                        if(whole==null){whole=piece;piece=null;}
                        else whole.BooleanOperation(BooleanOperationType.BoolUnite,piece);
                    }
                    finally{if(piece!=null)piece.Dispose();}
                }
                VerifySingle(whole,Math.PI*r*r*(op.CenterlineLengthMm-cap0-cap1));return whole;
            }
            catch{whole?.Dispose();throw;}
        }
        internal static Solid3d BuildEnvelope(CreateCircularTubePathOp op) => SweepSolid(op,op.Source.CircularTubePath.OuterDiameterMm/2,0,0);
        internal static Solid3d Build(CreateCircularTubePathOp op,double yaw=0,Vector3d translation=default(Vector3d))
        {
            var s=op.Source.CircularTubePath;var outer=BuildEnvelope(op);
            try
            {
                using(var inner=SweepSolid(op,s.OuterDiameterMm/2-s.WallThicknessMm,s.StartCapMm.Value,s.EndCapMm.Value))
                    outer.BooleanOperation(BooleanOperationType.BoolSubtract,inner);
                VerifySingle(outer,op.VolumeMm3,s.HelixRadiusMm.HasValue && s.HelixRadiusMm.Value > 0.0);
                var b=outer.GeometricExtents;
                var actual=new[]{new[]{b.MinPoint.X,b.MinPoint.Y,b.MinPoint.Z},new[]{b.MaxPoint.X,b.MaxPoint.Y,b.MaxPoint.Z}};
                double radiusRef = Math.Max(s.HelixRadiusMm ?? 0.0, s.OuterDiameterMm * 0.5);
                double extTol = s.HelixRadiusMm.HasValue && s.HelixRadiusMm.Value > 0.0
                    ? Math.Max(2.0, radiusRef * 0.01)
                    : 0.05;
                if(Enumerable.Range(0,2).Any(i=>Enumerable.Range(0,3).Any(j=>Math.Abs(actual[i][j]-op.Bounds[i][j])>extTol)))
                    throw new InvalidOperationException($"Circular tube path actual extents disagree with declared swept section (tol={extTol:0.###}mm).");
                if(Math.Abs(yaw)>1e-12)outer.TransformBy(Matrix3d.Rotation(yaw,Vector3d.ZAxis,Point3d.Origin));
                if(translation.Length>1e-12)outer.TransformBy(Matrix3d.Displacement(translation));
                return outer;
            }
            catch{outer.Dispose();throw;}
        }
        // An explicitly referenced earlier tube supplies only its actual
        // solid outer sweep as machining tool: it is not a retained entity.
        internal static void CopeAgainstEnvelope(Solid3d part,CreateCircularTubePathOp prior)
        {
            using(var cutter=BuildEnvelope(prior))
            {
                double before=part.MassProperties.Volume;
                if(!part.CheckInterference(cutter))throw new InvalidOperationException("Outer-envelope cope must remove real material.");
                part.BooleanOperation(BooleanOperationType.BoolSubtract,cutter);
                double after=part.MassProperties.Volume;
                if(double.IsNaN(after)||double.IsInfinity(after)||after<=0||before-after<=.001)
                    throw new InvalidOperationException("Outer-envelope cope produced invalid or unchanged material.");
                VerifySingle(part,after);
            }
        }
        private static List<double> Rotate(List<double> a,double theta)
        {
            double c=Math.Cos(theta),s=Math.Sin(theta);return new List<double>{a[0]*c-a[1]*s,a[0]*s+a[1]*c,a[2]};
        }
        internal static DslStructureSpec WorldSpec(CreateCircularTubePathOp op,double yaw,Vector3d translation)
        {
            var source=DslJsonCodec.DeserializeWithDataContract<DslStructureSpec>(DslJsonCodec.SerializeWithDataContract(op.Source));
            if(yaw!=0||translation.Length!=0)
            {
                source.Placement.Origin=Rotate(source.Placement.Origin,yaw);
                source.Placement.Origin[0]+=translation.X;source.Placement.Origin[1]+=translation.Y;source.Placement.Origin[2]+=translation.Z;
                source.CircularTubePath.AxisX=Rotate(source.CircularTubePath.AxisX,yaw);
                source.CircularTubePath.AxisY=Rotate(source.CircularTubePath.AxisY,yaw);
            }
            return source;
        }
        internal static void Persist(Transaction tr,Solid3d solid,CreateCircularTubePathOp op,double yaw,Vector3d translation)
        {
            var source=WorldSpec(op,yaw,translation);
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
        internal static bool TryRead(Transaction tr,Entity e,out DslStructureSpec source)
        {
            source=null;if(!(e is Solid3d)||e.ExtensionDictionary.IsNull)return false;
            var dict=(DBDictionary)tr.GetObject(e.ExtensionDictionary,OpenMode.ForRead);if(!dict.Contains(Record))return false;
            var rec=(Xrecord)tr.GetObject(dict.GetAt(Record),OpenMode.ForRead);
            using(var b=rec.Data)source=DslJsonCodec.DeserializeWithDataContract<DslStructureSpec>(Encoding.UTF8.GetString(Convert.FromBase64String(string.Concat(b.AsArray().Select(q=>q.Value as string)))));
            DslCircularTubePath.Plan(source);return true;
        }
    }
}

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
    internal static class DslSphericalJointCad
    {
        private const string Record="SS_DSL_SPHERICAL_JOINT_V1";
        private static Vector3d V(IList<double> v)=>new Vector3d(v[0],v[1],v[2]);
        internal static Solid3d Build(CreateSphericalJointOp op,double yaw=0,Vector3d translation=default(Vector3d))
        {
            var node=op.Source;var s=node.SphericalJoint;var origin=node.Placement.Origin;
            var center=new Point3d(origin[0],origin[1],origin[2]);var axis=V(s.BoreAxis);
            double r=s.OuterDiameterMm/2, bore=s.BoreDiameterMm/2;
            var solid=new Solid3d();
            try
            {
                solid.SetDatabaseDefaults();solid.CreateSphere(r);
                if(s.WallThicknessMm>0)
                {
                    using(var inner=new Solid3d())
                    {inner.CreateSphere(r-s.WallThicknessMm);solid.BooleanOperation(BooleanOperationType.BoolSubtract,inner);}
                }
                using(var drill=new Solid3d())
                {
                    drill.CreateFrustum(2*r+2,bore,bore,bore);
                    var x=axis.GetPerpendicularVector().GetNormal();
                    drill.TransformBy(Matrix3d.AlignCoordinateSystem(Point3d.Origin,Vector3d.XAxis,Vector3d.YAxis,Vector3d.ZAxis,
                        Point3d.Origin,x,axis.CrossProduct(x),axis));
                    solid.BooleanOperation(BooleanOperationType.BoolSubtract,drill);
                }
                solid.TransformBy(Matrix3d.Displacement(center-Point3d.Origin));
                double volume=solid.MassProperties.Volume;var box=solid.GeometricExtents;
                var actual=new[]{new[]{box.MinPoint.X,box.MinPoint.Y,box.MinPoint.Z},new[]{box.MaxPoint.X,box.MaxPoint.Y,box.MaxPoint.Z}};
                if(double.IsNaN(volume)||double.IsInfinity(volume)||Math.Abs(volume-op.VolumeMm3)>Math.Max(.02,op.VolumeMm3*1e-7)||
                    Enumerable.Range(0,2).Any(i=>Enumerable.Range(0,3).Any(j=>Math.Abs(actual[i][j]-op.Bounds[i][j])>.02)))
                    throw new InvalidOperationException("Native bored sphere analytic volume or bounds mismatch.");
                if(Math.Abs(yaw)>1e-12)solid.TransformBy(Matrix3d.Rotation(yaw,Vector3d.ZAxis,Point3d.Origin));
                if(translation.Length>1e-12)solid.TransformBy(Matrix3d.Displacement(translation));
                return solid;
            }
            catch{solid.Dispose();throw;}
        }
        private static List<double> Rotate(List<double> a,double theta)
        {
            double c=Math.Cos(theta),s=Math.Sin(theta);return new List<double>{a[0]*c-a[1]*s,a[0]*s+a[1]*c,a[2]};
        }
        internal static DslStructureSpec WorldSpec(CreateSphericalJointOp op,double yaw,Vector3d translation)
        {
            var source=DslJsonCodec.DeserializeWithDataContract<DslStructureSpec>(DslJsonCodec.SerializeWithDataContract(op.Source));
            if(yaw!=0||translation.Length!=0)
            {
                source.Placement.Origin=Rotate(source.Placement.Origin,yaw);
                source.Placement.Origin[0]+=translation.X;source.Placement.Origin[1]+=translation.Y;source.Placement.Origin[2]+=translation.Z;
                source.SphericalJoint.BoreAxis=Rotate(source.SphericalJoint.BoreAxis,yaw);
            }
            return source;
        }
        internal static void CopeAgainstEnvelope(Solid3d solid,DslStructureSpec worldSource)
        {
            DslSphericalJoint.Plan(worldSource);
            double before=solid.MassProperties.Volume;
            using(var envelope=new Solid3d())
            {
                envelope.CreateSphere(worldSource.SphericalJoint.OuterDiameterMm/2);
                var center=worldSource.Placement.Origin;
                envelope.TransformBy(Matrix3d.Displacement(new Vector3d(center[0],center[1],center[2])));
                solid.BooleanOperation(BooleanOperationType.BoolSubtract,envelope);
            }
            if(before-solid.MassProperties.Volume<=.001||solid.MassProperties.Volume<=.001)
                throw new InvalidOperationException("Sphere fit must actually cut and retain valid terminal stock.");
            using(var probe=(Solid3d)solid.Clone())
            {
                var separate=probe.SeparateBody();
                try { if(separate!=null&&separate.Length>0)throw new InvalidOperationException("Sphere fit must retain a single source solid."); }
                finally { if(separate!=null)foreach(var item in separate)item?.Dispose(); }
            }
        }
        internal static void Persist(Transaction tr,Solid3d solid,CreateSphericalJointOp op,double yaw,Vector3d translation)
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
            DslSphericalJoint.Plan(source);return true;
        }
    }
}

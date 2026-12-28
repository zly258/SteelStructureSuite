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
    internal static class DslSphericalCapCad
    {
        private const string Record="SS_DSL_SPHERICAL_CAP_V1";
        private static Vector3d V(IList<double> v)=>new Vector3d(v[0],v[1],v[2]);
        internal static Solid3d Build(CreateSphericalCapOp op,double yaw=0,Vector3d translation=default(Vector3d))
        {
            var node=op.Source;var s=node.SphericalCap;var origin=node.Placement.Origin;
            var center=new Point3d(origin[0],origin[1],origin[2]);var axis=V(s.Axis);
            double R=op.SphereRadiusMm,zc=op.CenterOffsetMm;
            var solid=new Solid3d();
            try
            {
                solid.SetDatabaseDefaults();solid.CreateSphere(R);
                using(var inner=new Solid3d())
                {inner.CreateSphere(op.InnerSphereRadiusMm);solid.BooleanOperation(BooleanOperationType.BoolSubtract,inner);}
                solid.TransformBy(Matrix3d.Displacement(new Vector3d(0,0,zc)));
                using(var below=new Solid3d())
                {
                    double d=2*R+2;below.CreateBox(d,d,d);
                    below.TransformBy(Matrix3d.Displacement(new Vector3d(0,0,-d/2)));
                    solid.BooleanOperation(BooleanOperationType.BoolSubtract,below);
                }
                using(var clone=(Solid3d)solid.Clone())
                {
                    var extras=clone.SeparateBody();
                    if(extras!=null&&extras.Any()){foreach(DBObject obj in extras)obj.Dispose();throw new InvalidOperationException("Spherical cap must be a single real shell.");}
                }
                var x=axis.GetPerpendicularVector().GetNormal();
                solid.TransformBy(Matrix3d.AlignCoordinateSystem(Point3d.Origin,Vector3d.XAxis,Vector3d.YAxis,Vector3d.ZAxis,center,x,axis.CrossProduct(x),axis));
                double volume=solid.MassProperties.Volume;var box=solid.GeometricExtents;
                var actual=new[]{new[]{box.MinPoint.X,box.MinPoint.Y,box.MinPoint.Z},new[]{box.MaxPoint.X,box.MaxPoint.Y,box.MaxPoint.Z}};
                if(double.IsNaN(volume)||double.IsInfinity(volume)||Math.Abs(volume-op.VolumeMm3)>Math.Max(.02,op.VolumeMm3*1e-7)||
                    Enumerable.Range(0,2).Any(i=>Enumerable.Range(0,3).Any(j=>Math.Abs(actual[i][j]-op.Bounds[i][j])>.02)))
                    throw new InvalidOperationException("Native spherical shell cap analytic volume or bounds mismatch.");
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
        internal static DslStructureSpec WorldSpec(CreateSphericalCapOp op,double yaw,Vector3d translation)
        {
            var source=DslJsonCodec.DeserializeWithDataContract<DslStructureSpec>(DslJsonCodec.SerializeWithDataContract(op.Source));
            if(yaw!=0||translation.Length!=0)
            {
                source.Placement.Origin=Rotate(source.Placement.Origin,yaw);
                source.Placement.Origin[0]+=translation.X;source.Placement.Origin[1]+=translation.Y;source.Placement.Origin[2]+=translation.Z;
                source.SphericalCap.Axis=Rotate(source.SphericalCap.Axis,yaw);
            }
            return source;
        }
        internal static void Persist(Transaction tr,Solid3d solid,CreateSphericalCapOp op,double yaw,Vector3d translation)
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
            DslSphericalCap.Plan(source);return true;
        }
    }
}

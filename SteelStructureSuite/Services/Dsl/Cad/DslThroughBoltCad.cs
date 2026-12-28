using System;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using System.Text;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using SteelStructureSuite.Domain.Dsl;

namespace SteelStructureSuite.Services.Dsl.Cad
{
    internal sealed class ThroughBoltStored
    {
        public string Key, MainHandle, SecondaryHandle;
        public DslConnectionSpec Spec;
        public ObjectId EntityId;
    }

    internal static class DslThroughBoltCad
    {
        const string Record="SS_DSL_THROUGH_BOLT_V1";
        static Solid3d Cylinder(double r,double h,double z)
        {
            var s=new Solid3d();try{s.SetDatabaseDefaults();s.CreateFrustum(h,r,r,r);s.TransformBy(Matrix3d.Displacement(new Vector3d(0,0,z+h/2)));return s;}catch{s.Dispose();throw;}
        }
        static Solid3d Ring(double r,double inner,double h,double z,bool hex=false)
        {
            Solid3d s=hex?Hex(r,h,z):Cylinder(r,h,z);
            try {using(var bore=Cylinder(inner,h+2,z-1))s.BooleanOperation(BooleanOperationType.BoolSubtract,bore);return s;}
            catch{s.Dispose();throw;}
        }
        static Solid3d Hex(double circum,double height,double z)
        {
            using(var p=new Polyline(6))
            using(var curves=new DBObjectCollection())
            {
                for(int i=0;i<6;i++)p.AddVertexAt(i,new Point2d(circum*Math.Cos(i*Math.PI/3),circum*Math.Sin(i*Math.PI/3)),0,0,0);
                p.Closed=true;curves.Add(p);
                var rr=Region.CreateFromCurves(curves);
                try
                {
                    if(rr.Count!=1)throw new InvalidOperationException("六角轮廓不唯一。");
                    var s=new Solid3d();
                    try{s.SetDatabaseDefaults();s.Extrude((Region)rr[0],height,0);s.TransformBy(Matrix3d.Displacement(new Vector3d(0,0,z)));return s;}
                    catch{s.Dispose();throw;}
                }
                finally{foreach(DBObject x in rr)x.Dispose();rr.Dispose();}
            }
        }
        static string Stamp(Solid3d s)
        {
            var b=s.GeometricExtents;
            return string.Join(",",new[]{b.MinPoint.X,b.MinPoint.Y,b.MinPoint.Z,b.MaxPoint.X,b.MaxPoint.Y,b.MaxPoint.Z,s.MassProperties.Volume}.Select(v=>v.ToString("R",CultureInfo.InvariantCulture)));
        }
        static void CheckStamp(Solid3d s,string stamp)
        {
            if(s==null)throw new InvalidOperationException("ThroughBolt 记录实体缺失。");
            var a=stamp.Split(',').Select(v=>double.Parse(v,CultureInfo.InvariantCulture)).ToArray();
            var b=Stamp(s).Split(',').Select(v=>double.Parse(v,CultureInfo.InvariantCulture)).ToArray();
            if(a.Length!=7||a.Where((v,i)=>Math.Abs(v-b[i])>Math.Max(.00001,Math.Abs(v)*1e-10)).Any())
                throw new InvalidOperationException("ThroughBolt 或母材实体已被直接修改；须重建连接，不可按旧数据回读。");
        }
        static double Intersection(Solid3d a,Solid3d b)
        {
            if(!a.CheckInterference(b))return 0;
            using(var r=(Solid3d)a.Clone())using(var q=(Solid3d)b.Clone())
            {
                r.BooleanOperation(BooleanOperationType.BoolIntersect,q);
                double v=r.MassProperties.Volume;
                if(double.IsNaN(v)||double.IsInfinity(v))throw new InvalidOperationException("螺栓干涉结果无效。");
                return v;
            }
        }
        static void Seat(Solid3d host,double outer,double inner,double localZ,Matrix3d plane)
        {
            const double depth=.02;
            using(var probe=Ring(outer,inner,depth,localZ))
            {
                probe.TransformBy(plane);
                double expected=probe.MassProperties.Volume,actual=Intersection(host,probe);
                if(Math.Abs(expected-actual)>Math.Max(.001,expected*1e-4))
                    throw new InvalidOperationException("螺栓真实环形座面/夹持面不完整。");
            }
        }
        internal static List<ObjectId> Build(Database db,CreateThroughBoltOp p,IReadOnlyDictionary<string,List<ObjectId>> nodes,DslPlacementTransform transform)
        {
            if(!nodes.TryGetValue(p.DependsOn[0],out var memberIds)||memberIds.Count!=1||
                !nodes.TryGetValue(p.DependsOn[1],out var plateIds)||plateIds.Count!=1)
                throw new InvalidOperationException("ThroughBolt 必须引用两个独立真实母材实体。");
            var center=new Point3d(p.Center[0],p.Center[1],p.Center[2]);
            var axis=new Vector3d(p.Axis[0],p.Axis[1],p.Axis[2]);var x=new Vector3d(p.HeadX[0],p.HeadX[1],p.HeadX[2]);
            if(transform!=null)
            {
                var r=Matrix3d.Rotation(transform.BaseRotationRad,Vector3d.ZAxis,Point3d.Origin);
                center=center.TransformBy(r)+new Vector3d(transform.BaseOriginX,transform.BaseOriginY,transform.BaseOriginZ);
                axis=axis.TransformBy(r);x=x.TransformBy(r);
            }
            var plane=Matrix3d.AlignCoordinateSystem(Point3d.Origin,Vector3d.XAxis,Vector3d.YAxis,Vector3d.ZAxis,center,x,axis.CrossProduct(x),axis);
            double low=-p.MemberThickness/2,mid=p.MemberThickness/2,high=mid+p.PlateThickness;
            double w=p.WasherThickness,shank=p.Diameter/2,outer=p.WasherOuter/2,bore=p.WasherBore/2;
            double headStart=low-w-p.HeadHeight,shaftStart=low-w,nutStart=high+w;
            var solids=new List<Solid3d>();
            try
            {
                solids.Add(Hex(p.HeadAcrossFlats/Math.Sqrt(3),p.HeadHeight,headStart));
                solids.Add(Cylinder(shank,p.Length,shaftStart));
                solids.Add(Ring(outer,bore,w,low-w));
                solids.Add(Ring(outer,bore,w,high));
                solids.Add(Ring(p.NutAcrossFlats/Math.Sqrt(3),shank,p.NutHeight,nutStart,true));
                foreach(var s in solids)s.TransformBy(plane);
                using(var tr=db.TransactionManager.StartTransaction())
                {
                    var member=tr.GetObject(memberIds[0],OpenMode.ForRead) as Solid3d;
                    var plate=tr.GetObject(plateIds[0],OpenMode.ForRead) as Solid3d;
                    if(member==null||plate==null)throw new InvalidOperationException("母材非真实实体。");
                    if(Intersection(member,plate)>.001)throw new InvalidOperationException("两连接母材存在实际干涉。");
                    Seat(member,outer,Math.Max(bore,p.MemberHole/2),low,plane);
                    Seat(member,outer,Math.Max(p.MemberHole,p.PlateHole)/2,mid-.02,plane);
                    Seat(plate,outer,Math.Max(p.MemberHole,p.PlateHole)/2,mid,plane);
                    Seat(plate,outer,Math.Max(bore,p.PlateHole/2),high-.02,plane);
                    // Compare new hardware to all existing DSL parts, not only hosts.
                    foreach(var ids in nodes.Values)
                        foreach(var id in ids)
                        {
                            var other=tr.GetObject(id,OpenMode.ForRead) as Solid3d;
                            if(other==null)throw new InvalidOperationException("ThroughBolt 无法核验相邻非实体构件。");
                            foreach(var s in solids)if(Intersection(other,s)>.001)throw new InvalidOperationException("螺栓与已建钢构真实干涉。");
                        }
                    for(int i=0;i<solids.Count;i++)for(int j=i+1;j<solids.Count;j++)if(Intersection(solids[i],solids[j])>.001)throw new InvalidOperationException("螺栓组件实体重叠。");
                    var bt=(BlockTable)tr.GetObject(db.BlockTableId,OpenMode.ForRead);
                    var ms=(BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace],OpenMode.ForWrite);
                    var spec=DslJsonCodec.DeserializeWithDataContract<DslConnectionSpec>(DslJsonCodec.SerializeWithDataContract(p.Source));
                    spec.Placement.Origin=new List<double>{center.X,center.Y,center.Z};
                    string payload=Convert.ToBase64String(Encoding.UTF8.GetBytes(DslJsonCodec.SerializeWithDataContract(spec)));
                    string key=Guid.NewGuid().ToString("N");
                    var values=new List<TypedValue>{new TypedValue((int)DxfCode.Text,key),new TypedValue((int)DxfCode.Text,member.Handle.ToString()),new TypedValue((int)DxfCode.Text,plate.Handle.ToString()),new TypedValue((int)DxfCode.Text,Stamp(member)),new TypedValue((int)DxfCode.Text,Stamp(plate))};
                    for(int i=0;i<payload.Length;i+=200)values.Add(new TypedValue((int)DxfCode.Text,payload.Substring(i,Math.Min(200,payload.Length-i))));
                    var result=new List<ObjectId>();
                    foreach(var s in solids)
                    {
                        s.ColorIndex=9;
                        var id=ms.AppendEntity(s);tr.AddNewlyCreatedDBObject(s,true);result.Add(id);
                        s.CreateExtensionDictionary();var dict=(DBDictionary)tr.GetObject(s.ExtensionDictionary,OpenMode.ForWrite);
                        using(var b=new ResultBuffer(values.Concat(new[]{new TypedValue((int)DxfCode.Text,Stamp(s))}).ToArray()))
                        {
                            var rec=new Xrecord{Data=b};dict.SetAt(Record,rec);tr.AddNewlyCreatedDBObject(rec,true);
                        }
                    }
                    tr.Commit();
                    solids.Clear(); // DB owns all committed solids
                    return result;
                }
            }
            finally{foreach(var s in solids)if(s.ObjectId.IsNull)s.Dispose();}
        }

        internal static void VerifyReadBack(Database db,CreateThroughBoltOp p,List<ThroughBoltStored> records)
        {
            if(records.Count!=5||records.Select(v=>v.EntityId).Distinct().Count()!=5)throw new InvalidOperationException("ThroughBolt 五件原生实体不完整。");
            var b=records[0];
            using(var tr=db.TransactionManager.StartTransaction())
            {
                var member=(Solid3d)tr.GetObject(db.GetObjectId(false,new Handle(Convert.ToInt64(b.MainHandle,16)),0),OpenMode.ForRead);
                var plate=(Solid3d)tr.GetObject(db.GetObjectId(false,new Handle(Convert.ToInt64(b.SecondaryHandle,16)),0),OpenMode.ForRead);
                var center=new Point3d(p.Center[0],p.Center[1],p.Center[2]);
                var axis=new Vector3d(p.Axis[0],p.Axis[1],p.Axis[2]);var x=new Vector3d(p.HeadX[0],p.HeadX[1],p.HeadX[2]);
                var plane=Matrix3d.AlignCoordinateSystem(Point3d.Origin,Vector3d.XAxis,Vector3d.YAxis,Vector3d.ZAxis,center,x,axis.CrossProduct(x),axis);
                double low=-p.MemberThickness/2,mid=p.MemberThickness/2,high=mid+p.PlateThickness,outer=p.WasherOuter/2,bore=p.WasherBore/2;
                if(Intersection(member,plate)>.001)throw new InvalidOperationException("ThroughBolt 回读发现母材干涉。");
                Seat(member,outer,Math.Max(bore,p.MemberHole/2),low,plane);
                Seat(member,outer,Math.Max(p.MemberHole,p.PlateHole)/2,mid-.02,plane);
                Seat(plate,outer,Math.Max(p.MemberHole,p.PlateHole)/2,mid,plane);
                Seat(plate,outer,Math.Max(bore,p.PlateHole/2),high-.02,plane);
                var solids=records.Select(v=>(Solid3d)tr.GetObject(v.EntityId,OpenMode.ForRead)).ToList();
                foreach(var s in solids)
                    if(Intersection(s,member)>.001||Intersection(s,plate)>.001)throw new InvalidOperationException("ThroughBolt 回读发现硬件与母材干涉。");
                for(int i=0;i<solids.Count;i++)for(int j=i+1;j<solids.Count;j++)if(Intersection(solids[i],solids[j])>.001)throw new InvalidOperationException("ThroughBolt 回读发现硬件交叠。");
                tr.Commit();
            }
        }

        internal static bool TryRead(Transaction tr,Entity ent,out ThroughBoltStored stored)
        {
            stored=null;
            if(ent.ExtensionDictionary.IsNull)return false;
            var dict=(DBDictionary)tr.GetObject(ent.ExtensionDictionary,OpenMode.ForRead);
            if(!dict.Contains(Record))return false;
            var rec=(Xrecord)tr.GetObject(dict.GetAt(Record),OpenMode.ForRead);
            using(var data=rec.Data)
            {
                var a=data.AsArray().Select(v=>(string)v.Value).ToArray();
                if(a.Length<7)throw new InvalidOperationException("ThroughBolt 存储记录损坏。");
                CheckStamp(ent as Solid3d,a[a.Length-1]);
                for(int i=1;i<=2;i++)
                {
                    var id=ent.Database.GetObjectId(false,new Handle(Convert.ToInt64(a[i],16)),0);
                    CheckStamp(tr.GetObject(id,OpenMode.ForRead) as Solid3d,a[i+2]);
                }
                var spec=DslJsonCodec.DeserializeWithDataContract<DslConnectionSpec>(Encoding.UTF8.GetString(Convert.FromBase64String(string.Concat(a.Skip(5).Take(a.Length-6)))));
                stored=new ThroughBoltStored{Key=a[0],MainHandle=a[1],SecondaryHandle=a[2],Spec=spec,EntityId=ent.ObjectId};
                return true;
            }
        }
    }
}

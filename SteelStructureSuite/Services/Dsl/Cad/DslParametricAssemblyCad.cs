using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.Serialization;
using System.Text;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Colors;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Services.Modeling;
using SteelStructureSuite.Services.Settings;

namespace SteelStructureSuite.Services.Dsl.Cad
{
    /// <summary>One selectable CAD Group and one immutable definition in the DWG NOD.
    /// Fixed topology v1 only. Native members retain their handles, appearance, tags
    /// and group identity on transactional regeneration. Never independently scales solids.</summary>
    public static class DslParametricAssemblyCad
    {
        public const string DictionaryName="SS_DSL_PARAMETRIC_ASSEMBLY_V1";
        private sealed class Prepared : IDisposable
        {
            public string NodeId;
            public SteelStructureParams Params;
            public Solid3d Solid;
            public void Dispose()=>Solid?.Dispose();
        }

        public static ParametricAssemblyRecord Read(Database db,ObjectId selected)
        {
            using(var tr=db.TransactionManager.StartTransaction())
            {
                var solid=tr.GetObject(selected,OpenMode.ForRead) as Solid3d;
                if(solid==null||!SteelDataStorage.TryReadParams(solid,out var p)||string.IsNullOrWhiteSpace(p.AssemblyGroupId))
                    throw new InvalidOperationException("请选择可整体参数编辑的 DSL 实体。");
                var nod=(DBDictionary)tr.GetObject(db.NamedObjectsDictionaryId,OpenMode.ForRead);
                if(!nod.Contains(DictionaryName))throw new InvalidOperationException("该图元不是参数化 DSL 整体。");
                var dict=(DBDictionary)tr.GetObject(nod.GetAt(DictionaryName),OpenMode.ForRead);
                if(!dict.Contains(p.AssemblyGroupId))throw new InvalidOperationException("该组合未保存 DSL 参数定义。");
                var rec=(Xrecord)tr.GetObject(dict.GetAt(p.AssemblyGroupId),OpenMode.ForRead);
                ParametricAssemblyRecord value;
                using(var data=rec.Data)
                    value=DslJsonCodec.DeserializeWithDataContract<ParametricAssemblyRecord>(Encoding.UTF8.GetString(Convert.FromBase64String(string.Concat(data.AsArray().Select(x=>(string)x.Value)))));
                if(value==null||value.GroupId!=p.AssemblyGroupId||value.Handles==null||!value.Handles.Values.Contains(selected.Handle.ToString()))throw new InvalidOperationException("实体不属于原参数化整体（可能是复制件）。");
                tr.Commit();return value;
            }
        }

        public static ParametricAssemblyRecord Place(Database db,string source,string recipe,Dictionary<string,string> values,Point3d origin,double angle)
        {
            var rec=new ParametricAssemblyRecord{GroupId=Guid.NewGuid().ToString("N"),Source=source,Recipe=recipe,Values=values,
                X=origin.X,Y=origin.Y,Z=origin.Z,Rotation=angle,Handles=new Dictionary<string,string>(StringComparer.Ordinal)};
            return Rebuild(db,rec,values,false);
        }

        public static ParametricAssemblyRecord Edit(Database db,ParametricAssemblyRecord record,Dictionary<string,string> values)
            =>Rebuild(db,record,values,true);

        private static List<Prepared> Prepare(ParametricAssemblyRecord record,Dictionary<string,string> values)
        {
            string json=DslAssemblyParameters.Resolve(record.Source,record.Recipe,values);
            var report=DslGeometryGate.DryRun(json,out var plan);
            if(!report.CanExecuteGeometry||plan==null)throw new InvalidOperationException(string.Join("; ",report.Diagnostics.Select(x=>x.Message)));
            var prepared=new List<Prepared>();
            try
            {
                foreach(var op in plan.Operations)
                {
                    // Fixed explicit individual stock geometry; no auto-connections/loads.
                    if(!(op is CreateStructureOp st)||st.DecomposeToMembers||st.IsZoneAssembly||st.EngineeringInput!=null||
                        !new[]{ParametricStructureType.LinearSteelMember,ParametricStructureType.SteelColumn,ParametricStructureType.SteelPlate}.Contains(st.StructureType))
                        throw new NotSupportedException("参数整体首版仅支持明确固定拓扑的单杆/板件。");
                    var p=DslCadExecutor.MapBuildSpecToSteelStructureParams(st.BuildSpec);
                    p.GeometryOnlyUnreviewed=true;
                    double c=Math.Cos(record.Rotation),s=Math.Sin(record.Rotation),x=p.Origin.X,y=p.Origin.Y;
                    p.Origin=new Point3d(record.X+x*c-y*s,record.Y+x*s+y*c,record.Z+p.Origin.Z);
                    p.RotationRad+=record.Rotation;
                    p.AssemblyGroupId=record.GroupId;p.AssemblyGroupName="DSL-"+record.GroupId.Substring(0,8);
                    p.Tag=p.Tag+"-"+record.GroupId.Substring(0,8);
                    var built=SteelStructureBuilder.BuildCombinedSolid(p);
                    if(built==null)throw new InvalidOperationException("构件未生成："+st.SourceNodeId);
                    var item=new Prepared{NodeId=st.SourceNodeId,Params=p,Solid=built};
                    prepared.Add(item);
                    double v=built.MassProperties.Volume;
                    if(v<=0||double.IsNaN(v)||double.IsInfinity(v)||SteelStructureBuilder.LastBuildWarnings.Count>0)
                        throw new InvalidOperationException("无效实体或建模警告："+st.SourceNodeId);
                }
                if(prepared.Count==0||prepared.Count>500)throw new InvalidOperationException("参数整体首版要求 1~500 固定构件。");
                var ids=prepared.ToDictionary(x=>x.NodeId,StringComparer.Ordinal);
                // Native ACIS interference is evaluated before touching the drawing.
                // Touching faces alone must not be treated as positive volume clash.
                for(int i=0;i<prepared.Count;i++)
                for(int j=i+1;j<prepared.Count;j++)
                {
                    var a=prepared[i];var b=prepared[j];
                    var ba=a.Solid.GeometricExtents;var bb=b.Solid.GeometricExtents;
                    if(Math.Min(ba.MaxPoint.X,bb.MaxPoint.X)-Math.Max(ba.MinPoint.X,bb.MinPoint.X)<=1e-7||
                        Math.Min(ba.MaxPoint.Y,bb.MaxPoint.Y)-Math.Max(ba.MinPoint.Y,bb.MinPoint.Y)<=1e-7||
                        Math.Min(ba.MaxPoint.Z,bb.MaxPoint.Z)-Math.Max(ba.MinPoint.Z,bb.MinPoint.Z)<=1e-7)continue;
                    if(a.Solid.CheckInterference(b.Solid))throw new InvalidOperationException("构件实体干涉："+a.NodeId+" / "+b.NodeId);
                }
                foreach(var pair in DslAssemblyParameters.ReadRecipe(record.Recipe).Contacts??new List<List<string>>())
                {
                    var a=ids[pair[0]].Solid.GeometricExtents;var b=ids[pair[1]].Solid.GeometricExtents;
                    double dx=Math.Max(0,Math.Max(a.MinPoint.X-b.MaxPoint.X,b.MinPoint.X-a.MaxPoint.X));
                    double dy=Math.Max(0,Math.Max(a.MinPoint.Y-b.MaxPoint.Y,b.MinPoint.Y-a.MaxPoint.Y));
                    double dz=Math.Max(0,Math.Max(a.MinPoint.Z-b.MaxPoint.Z,b.MinPoint.Z-a.MaxPoint.Z));
                    if(Math.Sqrt(dx*dx+dy*dy+dz*dz)>0.05)throw new InvalidOperationException("声明接口已分离："+string.Join("/",pair));
                }
                return prepared;
            }
            catch{foreach(var item in prepared)item.Dispose();throw;}
        }

        private static bool Equivalent(SteelStructureParams a,SteelStructureParams b)
        {
            bool Near(double x,double y)=>Math.Abs(x-y)<0.01;
            return a!=null&&b!=null&&a.AssemblyGroupId==b.AssemblyGroupId&&a.Tag==b.Tag&&a.StructureType==b.StructureType&&
                a.ColumnSection==b.ColumnSection&&a.BeamSection==b.BeamSection&&a.BraceSection==b.BraceSection&&a.Material==b.Material&&
                a.Origin.DistanceTo(b.Origin)<0.01&&Near(a.RotationRad,b.RotationRad)&&Near(a.Span,b.Span)&&Near(a.Height,b.Height)&&Near(a.Length,b.Length)&&
                a.SectionOrientation==b.SectionOrientation&&a.SectionAlign==b.SectionAlign&&a.PlanAlign==b.PlanAlign&&Near(a.PlateThickness,b.PlateThickness)&&
                a.SectionRollDeg==b.SectionRollDeg&&a.MemberTaperEndDiameterMm==b.MemberTaperEndDiameterMm&&a.BaseType==b.BaseType&&a.PlateShapeMode==b.PlateShapeMode&&a.PlateOrientation==b.PlateOrientation&&
                string.Equals(a.PlateContourSerialized??"",b.PlateContourSerialized??"",StringComparison.Ordinal)&&
                Near(a.StartCutYawDeg,b.StartCutYawDeg)&&Near(a.StartCutPitchDeg,b.StartCutPitchDeg)&&Near(a.EndCutYawDeg,b.EndCutYawDeg)&&Near(a.EndCutPitchDeg,b.EndCutPitchDeg)&&
                (a.TrimRecords?.Count??0)==(b.TrimRecords?.Count??0)&&string.Equals(a.MemberMachining??"",b.MemberMachining??"",StringComparison.Ordinal);
        }
        private static bool SameShape(Solid3d actual,Solid3d expected)
        {
            var a=actual.GeometricExtents;var b=expected.GeometricExtents;
            double v=expected.MassProperties.Volume;
            return a.MinPoint.DistanceTo(b.MinPoint)<0.05&&a.MaxPoint.DistanceTo(b.MaxPoint)<0.05&&Math.Abs(actual.MassProperties.Volume-v)<=Math.Max(0.01,v*1e-8);
        }
        private static ParametricAssemblyRecord Rebuild(Database db,ParametricAssemblyRecord rec,Dictionary<string,string> values,bool edit)
        {
            var recipe=DslAssemblyParameters.ReadRecipe(rec.Recipe);
            var all=recipe.Parameters.ToDictionary(p=>p.Name,p=>values!=null&&values.ContainsKey(p.Name)?values[p.Name]:p.DefaultValue,StringComparer.Ordinal);
            if(values!=null&&values.Keys.Any(x=>!all.ContainsKey(x)))throw new ArgumentException("未知整体参数");
            var items=Prepare(rec,all);
            List<Prepared> previous=null;
            var assigned=new Dictionary<string,string>(StringComparer.Ordinal);
            try
            {
                if(edit)previous=Prepare(rec,rec.Values);
                using(var tr=db.TransactionManager.StartTransaction())
                {
                    var groupDict=(DBDictionary)tr.GetObject(db.GroupDictionaryId,OpenMode.ForWrite);
                    string key="SS_DSL_"+rec.GroupId;
                    Group group;
                    if(edit)
                    {
                        if(!groupDict.Contains(key)||rec.Handles.Count!=items.Count||previous.Count!=items.Count)throw new InvalidOperationException("整体拓扑已变更；禁止覆盖。");
                        group=(Group)tr.GetObject(groupDict.GetAt(key),OpenMode.ForRead);
                        if(!new HashSet<string>(group.GetAllEntityIds().Select(id=>id.Handle.ToString())).SetEquals(rec.Handles.Values))
                            throw new InvalidOperationException("整体组成员已增删；禁止覆盖。");
                        // A user COPY may preserve extension records but not the native Group.
                        // Refuse ambiguous logical group membership rather than silently leaving stale duplicates.
                        var table=(BlockTable)tr.GetObject(db.BlockTableId,OpenMode.ForRead);
                        var model=(BlockTableRecord)tr.GetObject(table[BlockTableRecord.ModelSpace],OpenMode.ForRead);
                        var logical=new HashSet<string>(StringComparer.Ordinal);
                        foreach(ObjectId id in model)
                            if(!id.IsErased&&tr.GetObject(id,OpenMode.ForRead) is Solid3d solid&&
                                SteelDataStorage.TryReadParams(solid,out var pp)&&pp.AssemblyGroupId==rec.GroupId)
                                logical.Add(id.Handle.ToString());
                        if(!logical.SetEquals(rec.Handles.Values))throw new InvalidOperationException("逻辑组成员与记录不一致（可能存在复制件）；禁止覆盖。");
                        var oldById=previous.ToDictionary(x=>x.NodeId,StringComparer.Ordinal);
                        // Validate all members before any geometry is replaced.
                        foreach(var item in items)
                        {
                            if(!rec.Handles.TryGetValue(item.NodeId,out string h)||!oldById.TryGetValue(item.NodeId,out var old))throw new InvalidOperationException("整体构件身份已变更。");
                            var id=db.GetObjectId(false,new Handle(long.Parse(h,NumberStyles.HexNumber,CultureInfo.InvariantCulture)),0);
                            var obj=tr.GetObject(id,OpenMode.ForRead) as Solid3d;
                            if(obj==null||!SteelDataStorage.TryReadParams(obj,out var current)||!Equivalent(current,old.Params)||!SameShape(obj,old.Solid))
                                throw new InvalidOperationException("构件 "+item.NodeId+" 已被独立修改、移动或删除；整体更新已取消。");
                        }
                        foreach(var item in items)
                        {
                            string h=rec.Handles[item.NodeId];
                            var id=db.GetObjectId(false,new Handle(long.Parse(h,NumberStyles.HexNumber,CultureInfo.InvariantCulture)),0);
                            var obj=(Solid3d)tr.GetObject(id,OpenMode.ForWrite);
                            SteelStructureBuilder.CopySolidKeepingLook(obj,item.Solid);
                            if(!SameShape(obj,item.Solid))throw new InvalidOperationException("实体复制校验失败："+item.NodeId);
                            SteelDataStorage.WriteParams(tr,obj,item.Params,cacheByHandle:false);
                            assigned.Add(item.NodeId,h);
                        }
                    }
                    else
                    {
                        group=new Group("参数化 DSL "+rec.GroupId.Substring(0,8),true);
                        groupDict.SetAt(key,group);tr.AddNewlyCreatedDBObject(group,true);
                        var bt=(BlockTable)tr.GetObject(db.BlockTableId,OpenMode.ForRead);
                        var ms=(BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace],OpenMode.ForWrite);
                        var settings=UserSettings.GetCadDisplaySettings();
                        var layers=(LayerTable)tr.GetObject(db.LayerTableId,OpenMode.ForRead);
                        if(!layers.Has(settings.LayerModel3D))
                        {
                            layers.UpgradeOpen();
                            var layer=new LayerTableRecord{Name=settings.LayerModel3D,Color=Color.FromColorIndex(ColorMethod.ByAci,settings.ColorModel3D)};
                            layers.Add(layer);tr.AddNewlyCreatedDBObject(layer,true);
                        }
                        foreach(var item in items)
                        {
                            var obj=(Solid3d)item.Solid.Clone();
                            obj.Layer=settings.LayerModel3D;
                            var id=ms.AppendEntity(obj);tr.AddNewlyCreatedDBObject(obj,true);
                            SteelDataStorage.WriteParams(tr,obj,item.Params,cacheByHandle:false);
                            group.Append(id);assigned.Add(item.NodeId,id.Handle.ToString());
                        }
                    }
                    var next=new ParametricAssemblyRecord{GroupId=rec.GroupId,Source=rec.Source,Recipe=rec.Recipe,Values=all,Handles=assigned,X=rec.X,Y=rec.Y,Z=rec.Z,Rotation=rec.Rotation};
                    var nod=(DBDictionary)tr.GetObject(db.NamedObjectsDictionaryId,OpenMode.ForWrite);
                    DBDictionary dict;
                    if(!nod.Contains(DictionaryName)){dict=new DBDictionary();nod.SetAt(DictionaryName,dict);tr.AddNewlyCreatedDBObject(dict,true);}
                    else dict=(DBDictionary)tr.GetObject(nod.GetAt(DictionaryName),OpenMode.ForWrite);
                    Xrecord xr;
                    if(dict.Contains(rec.GroupId))xr=(Xrecord)tr.GetObject(dict.GetAt(rec.GroupId),OpenMode.ForWrite);
                    else{xr=new Xrecord();dict.SetAt(rec.GroupId,xr);tr.AddNewlyCreatedDBObject(xr,true);}
                    string encoded=Convert.ToBase64String(Encoding.UTF8.GetBytes(DslJsonCodec.SerializeWithDataContract(next)));
                    using(var rb=new ResultBuffer(Enumerable.Range(0,(encoded.Length+199)/200).Select(i=>new TypedValue((int)DxfCode.Text,encoded.Substring(i*200,Math.Min(200,encoded.Length-i*200)))).ToArray()))xr.Data=rb;
                    tr.Commit();SteelDataStorage.ClearShortLivedCache(db);return next;
                }
            }
            finally{foreach(var item in items)item.Dispose();if(previous!=null)foreach(var item in previous)item.Dispose();}
        }
    }
    [DataContract]
    public sealed class ParametricAssemblyRecord
    {
        [DataMember] public string GroupId{get;set;}
        [DataMember] public string Source{get;set;}
        [DataMember] public string Recipe{get;set;}
        [DataMember] public Dictionary<string,string> Values{get;set;}
        [DataMember] public Dictionary<string,string> Handles{get;set;}
        [DataMember] public double X{get;set;}
        [DataMember] public double Y{get;set;}
        [DataMember] public double Z{get;set;}
        [DataMember] public double Rotation{get;set;}
    }
}

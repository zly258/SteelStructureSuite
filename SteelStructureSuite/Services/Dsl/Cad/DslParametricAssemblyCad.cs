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
using SteelStructureSuite.Domain.Dsl;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Services.Modeling;
using SteelStructureSuite.Services.Settings;
using SteelStructureSuite.Services.Diagnostics;

namespace SteelStructureSuite.Services.Dsl.Cad
{
    /// <summary>One selectable CAD Group and one immutable definition in the DWG NOD.
    /// Explicit stock members including bounded repeats. Retained native members retain their handles, appearance, tags
    /// and group identity on transactional regeneration. Never independently scales solids.</summary>
    public static class DslParametricAssemblyCad
    {
        public const string DictionaryName="SS_DSL_PARAMETRIC_ASSEMBLY_V1";
        private const string ExplicitGroupRecord="SS_DSL_EXPLICIT_ASSEMBLY_MEMBER_V1";
        private sealed class Prepared : IDisposable
        {
            public string NodeId;
            public SteelStructureParams Params;
            public IModelingIrOp Explicit;
            public Solid3d Solid;
            public void Dispose()=>Solid?.Dispose();
        }

        private static string ReadExplicitGroup(Transaction tr, Solid3d solid)
        {
            if(solid.ExtensionDictionary.IsNull)return null;
            var dict=(DBDictionary)tr.GetObject(solid.ExtensionDictionary,OpenMode.ForRead);
            if(!dict.Contains(ExplicitGroupRecord))return null;
            var rec=(Xrecord)tr.GetObject(dict.GetAt(ExplicitGroupRecord),OpenMode.ForRead);
            using(var b=rec.Data)return b.AsArray().Single().Value as string;
        }
        private static string ReadGroup(Transaction tr,Solid3d solid)
            =>ReadExplicitGroup(tr,solid)??(SteelDataStorage.TryReadParams(solid,out var p)?p.AssemblyGroupId:null);
        private static void PersistMember(Transaction tr,Solid3d solid,Prepared item,ParametricAssemblyRecord record)
        {
            if(item.Explicit==null){SteelDataStorage.WriteParams(tr,solid,item.Params,cacheByHandle:false);return;}
            var shift=new Vector3d(record.X,record.Y,record.Z);
            if(item.Explicit is CreateProfileExtrusionOp ext)DslProfileExtrusionCad.Persist(tr,solid,ext,record.Rotation,shift);
            else if(item.Explicit is CreateProfileRevolutionOp rev)DslProfileRevolutionCad.Persist(tr,solid,rev,record.Rotation,shift);
            else if(item.Explicit is CreateClippedSteelStockOp clipped)DslClippedSteelStockCad.Persist(tr,solid,clipped,record.Rotation,shift);
            else if(item.Explicit is CreateCircularTubePathOp tube)DslCircularTubePathCad.Persist(tr,solid,tube,record.Rotation,shift);
            else if(item.Explicit is CreateWeldedGratingOp g)DslWeldedGratingCad.Persist(tr,solid,g,record.Rotation,shift);
            else if(item.Explicit is CreateEllipsoidalHeadOp head)DslEllipsoidalHeadCad.Persist(tr,solid,head,record.Rotation,shift);
            else if(item.Explicit is CreateTankShellOp ts)DslTankShellCad.Persist(tr,solid,ts,record.Rotation,shift);
            else if(item.Explicit is CreateTankSpiralStairOp ss)DslTankSpiralStairCad.Persist(tr,solid,ss,record.Rotation,shift);
            else if(item.Explicit is CreateTankRoofPlatformOp rp)DslTankRoofPlatformCad.Persist(tr,solid,rp,record.Rotation,shift);
            else if(item.Explicit is CreateSaddleSupportOp sd)DslSaddleSupportCad.Persist(tr,solid,sd,record.Rotation,shift);
            else if(item.Explicit is CreateSphericalCapOp cap)DslSphericalCapCad.Persist(tr,solid,cap,record.Rotation,shift);
            else if(item.Explicit is CreateSphericalJointOp j)DslSphericalJointCad.Persist(tr,solid,j,record.Rotation,shift);
            else throw new InvalidOperationException("Unknown explicit assembly geometry");
            var dict=(DBDictionary)tr.GetObject(solid.ExtensionDictionary,OpenMode.ForWrite);
            Xrecord xr;
            if(dict.Contains(ExplicitGroupRecord))xr=(Xrecord)tr.GetObject(dict.GetAt(ExplicitGroupRecord),OpenMode.ForWrite);
            else{xr=new Xrecord();dict.SetAt(ExplicitGroupRecord,xr);tr.AddNewlyCreatedDBObject(xr,true);}
            using(var rb=new ResultBuffer(new TypedValue((int)DxfCode.Text,record.GroupId)))xr.Data=rb;
        }
        private static bool MetadataMatches(Transaction tr,Solid3d solid,Prepared item,ParametricAssemblyRecord record)
        {
            if(item.Explicit==null)return SteelDataStorage.TryReadParams(solid,out var p)&&Equivalent(p,item.Params)&&ReadExplicitGroup(tr,solid)==null;
            if(ReadExplicitGroup(tr,solid)!=record.GroupId)return false;
            var shift=new Vector3d(record.X,record.Y,record.Z);
            DslStructureSpec actual,expected;
            if(item.Explicit is CreateProfileExtrusionOp ext)
            {if(!DslProfileExtrusionCad.TryRead(tr,solid,out actual))return false;expected=DslProfileExtrusionCad.WorldSpec(ext,record.Rotation,shift);}
            else if(item.Explicit is CreateProfileRevolutionOp rev)
            {if(!DslProfileRevolutionCad.TryRead(tr,solid,out actual))return false;expected=DslProfileRevolutionCad.WorldSpec(rev,record.Rotation,shift);}
            else if(item.Explicit is CreateClippedSteelStockOp cs)
            {if(!DslClippedSteelStockCad.TryRead(tr,solid,out actual))return false;expected=DslClippedSteelStockCad.WorldSpec(cs,record.Rotation,shift);}
            else if(item.Explicit is CreateCircularTubePathOp tp)
            {if(!DslCircularTubePathCad.TryRead(tr,solid,out actual))return false;expected=DslCircularTubePathCad.WorldSpec(tp,record.Rotation,shift);}
            else if(item.Explicit is CreateWeldedGratingOp g)
            {if(!DslWeldedGratingCad.TryRead(tr,solid,out actual))return false;expected=DslWeldedGratingCad.WorldSpec(g,record.Rotation,shift);}
            else if(item.Explicit is CreateEllipsoidalHeadOp head)
            {if(!DslEllipsoidalHeadCad.TryRead(tr,solid,out actual))return false;expected=DslEllipsoidalHeadCad.WorldSpec(head,record.Rotation,shift);}
            else if(item.Explicit is CreateTankShellOp ts)
            {if(!DslTankShellCad.TryRead(tr,solid,out actual))return false;expected=DslTankShellCad.WorldSpec(ts,record.Rotation,shift);}
            else if(item.Explicit is CreateTankSpiralStairOp ss)
            {if(!DslTankSpiralStairCad.TryRead(tr,solid,out actual))return false;expected=DslTankSpiralStairCad.WorldSpec(ss,record.Rotation,shift);}
            else if(item.Explicit is CreateTankRoofPlatformOp rp)
            {if(!DslTankRoofPlatformCad.TryRead(tr,solid,out actual))return false;expected=DslTankRoofPlatformCad.WorldSpec(rp,record.Rotation,shift);}
            else if(item.Explicit is CreateSaddleSupportOp sd)
            {if(!DslSaddleSupportCad.TryRead(tr,solid,out actual))return false;expected=DslSaddleSupportCad.WorldSpec(sd,record.Rotation,shift);}
            else if(item.Explicit is CreateSphericalCapOp cap)
            {if(!DslSphericalCapCad.TryRead(tr,solid,out actual))return false;expected=DslSphericalCapCad.WorldSpec(cap,record.Rotation,shift);}
            else if(item.Explicit is CreateSphericalJointOp j)
            {if(!DslSphericalJointCad.TryRead(tr,solid,out actual))return false;expected=DslSphericalJointCad.WorldSpec(j,record.Rotation,shift);}
            else return false;
            return DslJsonCodec.SerializeWithDataContract(actual)==DslJsonCodec.SerializeWithDataContract(expected);
        }

        public static bool TryRead(Database db, ObjectId selected, out ParametricAssemblyRecord record)
        {
            record = null;
            if (db == null || selected.IsNull) return false;
            try
            {
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var solid = tr.GetObject(selected, OpenMode.ForRead) as Solid3d;
                    string groupId = solid == null ? null : ReadGroup(tr, solid);
                    if (string.IsNullOrWhiteSpace(groupId)) return false;
                    var nod = (DBDictionary)tr.GetObject(db.NamedObjectsDictionaryId, OpenMode.ForRead);
                    if (!nod.Contains(DictionaryName)) return false;
                    var dict = (DBDictionary)tr.GetObject(nod.GetAt(DictionaryName), OpenMode.ForRead);
                    if (!dict.Contains(groupId)) return false;
                    var rec = (Xrecord)tr.GetObject(dict.GetAt(groupId), OpenMode.ForRead);
                    ParametricAssemblyRecord value;
                    using (var data = rec.Data)
                        value = DslJsonCodec.DeserializeWithDataContract<ParametricAssemblyRecord>(
                            Encoding.UTF8.GetString(Convert.FromBase64String(string.Concat(data.AsArray().Select(x => (string)x.Value)))));
                    if (value == null || value.GroupId != groupId || value.Handles == null || !value.Handles.Values.Contains(selected.Handle.ToString()))
                        return false;
                    record = value;
                    tr.Commit();
                    return true;
                }
            }
            catch
            {
                record = null;
                return false;
            }
        }

        public static ParametricAssemblyRecord Read(Database db,ObjectId selected)
        {
            using(var tr=db.TransactionManager.StartTransaction())
            {
                var solid=tr.GetObject(selected,OpenMode.ForRead) as Solid3d;
                string groupId=solid==null?null:ReadGroup(tr,solid);
                if(string.IsNullOrWhiteSpace(groupId))
                    throw new InvalidOperationException("请选择可整体参数编辑的 DSL 实体。");
                var nod=(DBDictionary)tr.GetObject(db.NamedObjectsDictionaryId,OpenMode.ForRead);
                if(!nod.Contains(DictionaryName))throw new InvalidOperationException("该图元不是参数化 DSL 整体。");
                var dict=(DBDictionary)tr.GetObject(nod.GetAt(DictionaryName),OpenMode.ForRead);
                if(!dict.Contains(groupId))throw new InvalidOperationException("该组合未保存 DSL 参数定义。");
                var rec=(Xrecord)tr.GetObject(dict.GetAt(groupId),OpenMode.ForRead);
                ParametricAssemblyRecord value;
                using(var data=rec.Data)
                    value=DslJsonCodec.DeserializeWithDataContract<ParametricAssemblyRecord>(Encoding.UTF8.GetString(Convert.FromBase64String(string.Concat(data.AsArray().Select(x=>(string)x.Value)))));
                if(value==null||value.GroupId!=groupId||value.Handles==null||!value.Handles.Values.Contains(selected.Handle.ToString()))throw new InvalidOperationException("实体不属于原参数化整体（可能是复制件）。");
                tr.Commit();return value;
            }
        }

        public static ParametricAssemblyRecord Place(Database db,string source,string recipe,Dictionary<string,string> values,Point3d origin,double angle)
        {
            var rec=new ParametricAssemblyRecord{GroupId=Guid.NewGuid().ToString("N"),Source=source,Recipe=recipe,Values=values,
                X=origin.X,Y=origin.Y,Z=origin.Z,Rotation=angle,Handles=new Dictionary<string,string>(StringComparer.Ordinal)};
            return Rebuild(db,rec,values,false,null);
        }

        public static ParametricAssemblyRecord Edit(Database db,ParametricAssemblyRecord record,Dictionary<string,string> values,IReadOnlyCollection<string> approvedRemoved=null)
            =>Rebuild(db,record,values,true,approvedRemoved);

        private static Dictionary<string,string> MergeValues(ParametricAssemblyRecord rec,Dictionary<string,string> values,bool edit)
        {
            var recipe=DslAssemblyParameters.ReadRecipe(rec.Recipe);
            var all=recipe.Parameters.ToDictionary(p=>p.Name,p=>values!=null&&values.ContainsKey(p.Name)?values[p.Name]:
                edit&&rec.Values!=null&&rec.Values.ContainsKey(p.Name)?rec.Values[p.Name]:p.DefaultValue,StringComparer.Ordinal);
            if(values!=null&&values.Keys.Any(x=>!all.ContainsKey(x)))throw new ArgumentException("未知整体参数");
            return all;
        }

        // Preflight the exact set to remove before the interactive confirmation.
        public static AssemblyMembershipChange DescribeChanges(ParametricAssemblyRecord rec,Dictionary<string,string> values)
        {
            var json=DslAssemblyParameters.Resolve(rec.Source,rec.Recipe,MergeValues(rec,values,true));
            var parse=DslDocumentParser.Parse(json);
            if(!parse.IsSuccess)throw new InvalidOperationException("整体参数解析失败。");
            return AssemblyMembershipChange.Compare(rec.Handles.Keys,parse.Document.Structures.Select(s=>s.Id));
        }

        private static void CheckCancel()
        {
            if(HostApplicationServices.Current.UserBreak())throw new OperationCanceledException("已取消整个参数化建模；原图保持不变。");
        }
        private static List<Prepared> Prepare(ParametricAssemblyRecord record,Dictionary<string,string> values)
        {
            CheckCancel();
            string json=DslAssemblyParameters.Resolve(record.Source,record.Recipe,values,out var contacts);
            CheckCancel();
            var report=DslGeometryGate.DryRun(json,out var plan);
            CheckCancel();
            if(!report.CanExecuteGeometry||plan==null)
            {
                PluginDiagnosticsLog.LogWarning("DslParametricAssembly.Validation",DslDisplayText.ValidationDetails("整体参数化 DSL",report,plan));
                throw new InvalidOperationException(DslDisplayText.FailureSummary(report,true));
            }
            var prepared=new List<Prepared>();
            int limit=DslAssemblyParameters.MemberLimit(DslAssemblyParameters.ReadRecipe(record.Recipe).Version);
            if(plan.Operations.Count<1||plan.Operations.Count>limit)throw new InvalidOperationException("参数整体超过固定拓扑/重复构件预算。");
            using(var meter=new Autodesk.AutoCAD.Runtime.ProgressMeter())
            try
            {
                meter.Start("整体参数化：构造及检查几何（Esc 取消）");
                meter.SetLimit(plan.Operations.Count*2+contacts.Count);
                foreach(var op in plan.Operations)
                {
                    CheckCancel();meter.MeterProgress();
                    // Explicit geometry stays a separate native solid with its exact source
                    // Xrecord, never a fake ParametricStructureType or default stock member.
                    if(op is CreateProfileExtrusionOp || op is CreateProfileRevolutionOp || op is CreateWeldedGratingOp || op is CreateSphericalJointOp || op is CreateSphericalCapOp || op is CreateEllipsoidalHeadOp || op is CreateCircularTubePathOp || op is CreateClippedSteelStockOp || op is CreateTankShellOp || op is CreateTankSpiralStairOp || op is CreateTankRoofPlatformOp || op is CreateSaddleSupportOp)
                    {
                        var shift=new Vector3d(record.X,record.Y,record.Z);
                        var solid=op is CreateProfileExtrusionOp e?DslProfileExtrusionCad.Build(e,record.Rotation,shift):
                            op is CreateProfileRevolutionOp rev?DslProfileRevolutionCad.Build(rev,record.Rotation,shift):
                            op is CreateWeldedGratingOp grate?DslWeldedGratingCad.Build(grate,record.Rotation,shift):
                            op is CreateCircularTubePathOp tube?DslCircularTubePathCad.Build(tube,record.Rotation,shift):
                            op is CreateClippedSteelStockOp clipped?DslClippedSteelStockCad.Build(clipped,record.Rotation,shift):
                            op is CreateEllipsoidalHeadOp head?DslEllipsoidalHeadCad.Build(head,record.Rotation,shift):
                            op is CreateTankShellOp ts?DslTankShellCad.Build(ts,record.Rotation,shift):
                            op is CreateTankSpiralStairOp ss?DslTankSpiralStairCad.Build(ss,record.Rotation,shift):
                            op is CreateTankRoofPlatformOp rp?DslTankRoofPlatformCad.Build(rp,record.Rotation,shift):
                            op is CreateSaddleSupportOp sd?DslSaddleSupportCad.Build(sd,record.Rotation,shift):
                            op is CreateSphericalCapOp cap?DslSphericalCapCad.Build(cap,record.Rotation,shift):DslSphericalJointCad.Build((CreateSphericalJointOp)op,record.Rotation,shift);
                        var explicitItem=new Prepared{NodeId=op.SourceNodeId,Explicit=op,Solid=solid};prepared.Add(explicitItem);
                        string role=op is CreateProfileExtrusionOp ee?ee.Spec.Role:op is CreateProfileRevolutionOp rr?rr.Source.ProfileRevolution.Role:
                            op is CreateWeldedGratingOp gg?gg.Source.WeldedGratingPanel.Role:op is CreateCircularTubePathOp tt?tt.Source.CircularTubePath.Role:op is CreateClippedSteelStockOp cc?cc.Source.ClippedSteelStock.Role:op is CreateEllipsoidalHeadOp hh?hh.Source.EllipsoidalHead.Role:op is CreateTankShellOp tsr?tsr.Source.TankShell.Role:op is CreateTankSpiralStairOp ssr?ssr.Source.TankSpiralStair.Role:op is CreateTankRoofPlatformOp rpr?rpr.Source.TankRoofPlatform.Role:op is CreateSaddleSupportOp sdr?sdr.Source.SaddleSupport.Role:op is CreateSphericalCapOp cp?cp.Source.SphericalCap.Role:((CreateSphericalJointOp)op).Source.SphericalJoint.Role;
                        switch(role)
                        {
                            case "column":solid.Color=Color.FromRgb(110,143,178);break;
                            case "beam":solid.Color=Color.FromRgb(107,138,168);break;
                            case "plate":solid.Color=Color.FromRgb(184,196,212);break;
                            case "fastener":solid.Color=Color.FromRgb(148,140,125);break;
                            case "rail":solid.Color=Color.FromRgb(209,173,90);break;
                            default:solid.Color=Color.FromRgb(145,170,191);break;
                        }
                        foreach(string target in op.DependsOn)
                        {
                            var prior=prepared.Take(prepared.Count-1).SingleOrDefault(x=>string.Equals(x.NodeId,target,StringComparison.OrdinalIgnoreCase));
                            if(prior==null)throw new InvalidOperationException("Missing explicit trim target: "+target);
                            if(op is CreateProfileExtrusionOp sphereFit && sphereFit.Spec.SphereFitAgainst?.Contains(target,StringComparer.OrdinalIgnoreCase)==true)
                            {
                                if(!(prior.Explicit is CreateSphericalJointOp ball))throw new InvalidOperationException("Expected earlier actual spherical source.");
                                DslSphericalJointCad.CopeAgainstEnvelope(solid,DslSphericalJointCad.WorldSpec(ball,record.Rotation,shift));
                            }
                            else if(op is CreateProfileExtrusionOp trim && trim.Spec.TrimTubeOuterEnvelopeAgainst?.Contains(target,StringComparer.OrdinalIgnoreCase)==true)
                            {
                                if(!(prior.Explicit is CreateCircularTubePathOp targetTube))throw new InvalidOperationException("Expected earlier source tube path.");
                                var worldTube=DslCircularTubePath.Plan(DslCircularTubePathCad.WorldSpec(targetTube,record.Rotation,shift));
                                DslCircularTubePathCad.CopeAgainstEnvelope(solid,worldTube);
                            }
                            else if(solid.CheckInterference(prior.Solid))using(var clone=(Solid3d)prior.Solid.Clone())solid.BooleanOperation(BooleanOperationType.BoolSubtract,clone);
                        }
                        if(!AssemblyGeometryComparison.ValidVolume(solid.MassProperties.Volume))throw new InvalidOperationException("Invalid explicit solid: "+op.SourceNodeId);
                        continue;
                    }
                    // Fixed explicit individual stock geometry; no auto-connections/loads.
                    if(!(op is CreateStructureOp st)||st.DecomposeToMembers||st.IsZoneAssembly||st.EngineeringInput!=null||
                        !new[]{ParametricStructureType.LinearSteelMember,ParametricStructureType.SteelColumn,ParametricStructureType.SteelPlate}.Contains(st.StructureType))
                        throw new NotSupportedException("参数整体仅支持明确的单杆/板件及受限线性重复。");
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
                if(prepared.Count==0||prepared.Count>limit)throw new InvalidOperationException("参数整体超过明确构件预算。");
                // Native ACIS interference is evaluated before touching the drawing.
                // Touching faces alone must not be treated as positive volume clash.
                // Cache each expensive ACIS extent once. Sweep the widest global axis;
                // still test every pair with positive 3D overlap (no unverified budget).
                var boxMap=prepared.ToDictionary(x=>x.NodeId,x=>x.Solid.GeometricExtents,StringComparer.Ordinal);
                double Min(Extents3d b,int k)=>k==0?b.MinPoint.X:k==1?b.MinPoint.Y:b.MinPoint.Z;
                double Max(Extents3d b,int k)=>k==0?b.MaxPoint.X:k==1?b.MaxPoint.Y:b.MaxPoint.Z;
                foreach(var box in boxMap.Values)
                    for(int k=0;k<3;k++)if(double.IsNaN(Min(box,k))||double.IsInfinity(Min(box,k))||double.IsNaN(Max(box,k))||double.IsInfinity(Max(box,k))||Max(box,k)<=Min(box,k))
                        throw new InvalidOperationException("整体几何边界无效，禁止跳过干涉检查。");
                int axis=Enumerable.Range(0,3).OrderByDescending(k=>boxMap.Values.Max(b=>Max(b,k))-boxMap.Values.Min(b=>Min(b,k))).First();
                var sorted=prepared.OrderBy(x=>Min(boxMap[x.NodeId],axis)).ToList();
                for(int i=0;i<sorted.Count;i++)
                {
                    CheckCancel();meter.MeterProgress();var a=sorted[i];var ba=boxMap[a.NodeId];
                    for(int j=i+1;j<sorted.Count;j++)
                    {
                        if((j&63)==0)CheckCancel();var b=sorted[j];var bb=boxMap[b.NodeId];
                        if(Min(bb,axis)>=Max(ba,axis))break;
                        double dx=Math.Min(Max(ba,0),Max(bb,0))-Math.Max(Min(ba,0),Min(bb,0));
                        double dy=Math.Min(Max(ba,1),Max(bb,1))-Math.Max(Min(ba,1),Min(bb,1));
                        double dz=Math.Min(Max(ba,2),Max(bb,2))-Math.Max(Min(ba,2),Min(bb,2));
                        // 与 DslCadExecutor.cs / DslBatchTestCommands.cs / Python workbench 保持同一正体积容差 0.001 mm³，
                        // 避免亚微米浮点相触（如斜梯弦杆与底板 0.00003 mm³ 舍入误差）误报干涉导致无法放置；
                        // 若无法确认交集为空（如 NaN/非预期 ACIS 异常），仍保守拒绝放置。
                        if(!AssemblyGeometryComparison.PotentialOverlap(dx,dy,dz,0))continue;
                        if(HasPositiveInterference(a.Solid,b.Solid,out double overlapMm3))
                            throw new InvalidOperationException("构件实体干涉："+a.NodeId+" / "+b.NodeId+$"（重叠体积 {overlapMm3:0.###} mm³）");
                    }
                }
                // AABB clearance is only a necessary broad-phase rejection test.
                // Near/overlapping extents are NOT evidence of actual trimmed-face
                // contact, correct mating direction or contact area. Native acceptance
                // requires separate true-machine surface/contact verification.
                foreach(var pair in contacts)
                {
                    CheckCancel();meter.MeterProgress();
                    var a=boxMap[pair[0]];var b=boxMap[pair[1]];
                    double dx=Math.Max(0,Math.Max(a.MinPoint.X-b.MaxPoint.X,b.MinPoint.X-a.MaxPoint.X));
                    double dy=Math.Max(0,Math.Max(a.MinPoint.Y-b.MaxPoint.Y,b.MinPoint.Y-a.MaxPoint.Y));
                    double dz=Math.Max(0,Math.Max(a.MinPoint.Z-b.MaxPoint.Z,b.MinPoint.Z-a.MaxPoint.Z));
                    double gap=Math.Sqrt(dx*dx+dy*dy+dz*dz);
                    if(double.IsNaN(gap)||double.IsInfinity(gap))throw new InvalidOperationException("声明接口包围盒距离未知："+string.Join("/",pair));
                    if(gap>0.05)throw new InvalidOperationException("声明接口包围盒已明确分离："+string.Join("/",pair));
                }
                return prepared;
            }
            catch{foreach(var item in prepared)item.Dispose();throw;}
            finally{meter.Stop();}
        }

        private const double InterferenceVolumeToleranceMm3 = 0.001;

        private static bool HasPositiveInterference(Solid3d a, Solid3d b, out double volumeMm3)
        {
            volumeMm3 = 0.0;
            if (a == null || b == null || !a.CheckInterference(b)) return false;
            using (var copy = (Solid3d)a.Clone())
            using (var tool = (Solid3d)b.Clone())
            {
                try
                {
                    copy.BooleanOperation(BooleanOperationType.BoolIntersect, tool);
                    volumeMm3 = copy.MassProperties.Volume;
                }
                catch (Autodesk.AutoCAD.Runtime.Exception ex)
                {
                    if (ex.ErrorStatus.ToString().IndexOf("NoIntersect", StringComparison.OrdinalIgnoreCase) >= 0)
                        return false;
                    return true;
                }
                catch
                {
                    return true;
                }
                if (double.IsNaN(volumeMm3) || double.IsInfinity(volumeMm3)) return true;
                return volumeMm3 > InterferenceVolumeToleranceMm3;
            }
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
            // Extents and gross volume are only fast rejection criteria. Shape
            // identity must be tested on disposable ACIS clones: A and B can have
            // equal volume and bounds while their holes/slots are in different locations.
            if(actual==null||expected==null)return false;
            try
            {
                var a=actual.GeometricExtents;var b=expected.GeometricExtents;
                double va=actual.MassProperties.Volume,vb=expected.MassProperties.Volume;
                if(!(a.MinPoint.DistanceTo(b.MinPoint)<0.05)||!(a.MaxPoint.DistanceTo(b.MaxPoint)<0.05)||
                    !AssemblyGeometryComparison.SameVolume(va,vb))return false;
                using(var common=(Solid3d)actual.Clone())
                using(var cutter=(Solid3d)expected.Clone())
                {
                    common.BooleanOperation(BooleanOperationType.BoolIntersect,cutter);
                    return AssemblyGeometryComparison.SameOccupiedVolume(va,vb,common.MassProperties.Volume);
                }
            }
            catch(Exception ex)
            {
                // No fallback to bounds/volume if ACIS cannot determine the intersection.
                // During the preflight this is before mutation; during post-copy checking
                // the enclosing transaction aborts. Originals are never Boolean operands.
                throw new InvalidOperationException("ACIS 形体交集验证未知，禁止覆盖或删除整体构件，事务已取消。",ex);
            }
        }
        private static ObjectId AppendMember(Database db,Transaction tr,Group group,Prepared item,ParametricAssemblyRecord record)
        {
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
            var obj=(Solid3d)item.Solid.Clone();
            obj.Layer=settings.LayerModel3D;
            var id=ms.AppendEntity(obj);tr.AddNewlyCreatedDBObject(obj,true);
            PersistMember(tr,obj,item,record);
            group.Append(id);
            return id;
        }

        private static ObjectId FindId(Database db,string handle)
            =>db.GetObjectId(false,new Handle(long.Parse(handle,NumberStyles.HexNumber,CultureInfo.InvariantCulture)),0);

        private static ParametricAssemblyRecord Rebuild(Database db,ParametricAssemblyRecord rec,Dictionary<string,string> values,bool edit,IReadOnlyCollection<string> approvedRemoved)
        {
            var recipe=DslAssemblyParameters.ReadRecipe(rec.Recipe);
            var all=MergeValues(rec,values,edit);
            var items=Prepare(rec,all);
            List<Prepared> previous=null;
            var assigned=new Dictionary<string,string>(StringComparer.Ordinal);
            try
            {
                if(edit)previous=Prepare(rec,rec.Values);
                CheckCancel();
                using(var tr=db.TransactionManager.StartTransaction())
                {
                    var groupDict=(DBDictionary)tr.GetObject(db.GroupDictionaryId,OpenMode.ForWrite);
                    string key="SS_DSL_"+rec.GroupId;
                    Group group;
                    if(edit)
                    {
                        if(!groupDict.Contains(key)||previous.Count!=rec.Handles.Count||
                            !new HashSet<string>(previous.Select(x=>x.NodeId),StringComparer.Ordinal).SetEquals(rec.Handles.Keys))
                            throw new InvalidOperationException("记录的原始整体构件身份不一致；禁止覆盖。");
                        var delta=AssemblyMembershipChange.Compare(previous.Select(x=>x.NodeId),items.Select(x=>x.NodeId));
                        if(recipe.Version==1&&(delta.Added.Count!=0||delta.Removed.Count!=0))throw new InvalidOperationException("固定拓扑 recipe 不允许增删成员。");
                        if(!new HashSet<string>(delta.Removed,StringComparer.Ordinal).SetEquals(approvedRemoved??Array.Empty<string>()))
                            throw new InvalidOperationException("增删整体构件需要确认本次具体移除清单。");
                        group=(Group)tr.GetObject(groupDict.GetAt(key),OpenMode.ForWrite);
                        if(!new HashSet<string>(group.GetAllEntityIds().Select(id=>id.Handle.ToString())).SetEquals(rec.Handles.Values))
                            throw new InvalidOperationException("整体组成员已增删；禁止覆盖。");
                        // A user COPY may preserve extension records but not the native Group.
                        // Refuse ambiguous logical group membership rather than silently leaving stale duplicates.
                        var table=(BlockTable)tr.GetObject(db.BlockTableId,OpenMode.ForRead);
                        var model=(BlockTableRecord)tr.GetObject(table[BlockTableRecord.ModelSpace],OpenMode.ForRead);
                        var logical=new HashSet<string>(StringComparer.Ordinal);
                        foreach(ObjectId id in model)
                            if(!id.IsErased&&tr.GetObject(id,OpenMode.ForRead) is Solid3d solid&&
                                ReadGroup(tr,solid)==rec.GroupId)
                                logical.Add(id.Handle.ToString());
                        if(!logical.SetEquals(rec.Handles.Values))throw new InvalidOperationException("逻辑组成员与记录不一致（可能存在复制件）；禁止覆盖。");
                        // Validate ALL previous members, including planned removals, before any mutation.
                        foreach(var old in previous)
                        {
                            CheckCancel();
                            var id=FindId(db,rec.Handles[old.NodeId]);
                            var obj=tr.GetObject(id,OpenMode.ForRead) as Solid3d;
                            if(obj==null||!MetadataMatches(tr,obj,old,rec)||!SameShape(obj,old.Solid))
                                throw new InvalidOperationException("构件 "+old.NodeId+" 已被独立修改、移动或删除；整体更新已取消。");
                        }
                        foreach(var item in items)
                        {
                            CheckCancel();
                            if(!rec.Handles.TryGetValue(item.NodeId,out string h))
                            {
                                var added=AppendMember(db,tr,group,item,rec);
                                assigned.Add(item.NodeId,added.Handle.ToString());
                                continue;
                            }
                            var id=FindId(db,h);
                            var obj=(Solid3d)tr.GetObject(id,OpenMode.ForWrite);
                            SteelStructureBuilder.CopySolidKeepingLook(obj,item.Solid);
                            if(!SameShape(obj,item.Solid))throw new InvalidOperationException("实体复制校验失败："+item.NodeId);
                            PersistMember(tr,obj,item,rec);
                            assigned.Add(item.NodeId,h);
                        }
                        foreach(string removed in delta.Removed)
                        {
                            CheckCancel();
                            var id=FindId(db,rec.Handles[removed]);
                            group.Remove(id);
                            ((Solid3d)tr.GetObject(id,OpenMode.ForWrite)).Erase();
                        }
                    }
                    else
                    {
                        group=new Group("参数化 DSL "+rec.GroupId.Substring(0,8),true);
                        groupDict.SetAt(key,group);tr.AddNewlyCreatedDBObject(group,true);
                        foreach(var item in items)
                        {
                            CheckCancel();
                            var id=AppendMember(db,tr,group,item,rec);
                            assigned.Add(item.NodeId,id.Handle.ToString());
                        }
                    }
                    if(assigned.Count!=items.Count||!new HashSet<string>(group.GetAllEntityIds().Select(id=>id.Handle.ToString()),StringComparer.Ordinal).SetEquals(assigned.Values))
                        throw new InvalidOperationException("整体事务后的 CAD Group 成员不一致。");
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
                    CheckCancel();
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

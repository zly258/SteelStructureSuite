using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using SteelStructureSuite.Domain.Connection;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Services.Connection;
using SteelStructureSuite.Services.Engineering;
using SteelStructureSuite.Services.Modeling;

namespace SteelStructureSuite.Services.Dsl.Cad
{
    /// <summary>DSL 族库放置整体变换与编组控制（零 XData 改动，支持同一份 DSL 任意点/转角重复放置）。</summary>
    public sealed class DslPlacementTransform
    {
        public double BaseOriginX { get; set; }
        public double BaseOriginY { get; set; }
        public double BaseOriginZ { get; set; }
        public double BaseRotationRad { get; set; }
        /// <summary>是否按 DSL 中的 assemblyGroups 写组名；false 时强制作为独立散件放置。</summary>
        public bool AssignGroups { get; set; } = true;
        /// <summary>重复放置时为位号与组名追加唯一短后缀，避免同名冲突。</summary>
        public bool AutoUniqueTag { get; set; }
        /// <summary>用于去重后缀的短标识（空则基于时间戳生成 4 位十六进制后缀）。</summary>
        public string UniqueSuffix { get; set; }
    }

    /// <summary>
    /// SteelStructureDSL Phase 2 CAD 事务执行器：
    /// 1. 在 DocumentLock 下按 ModelingExecutionPlan 拓扑顺序编排调用既有建模服务，不自行编写任何几何算法；
    /// 2. 维护运行期符号表 Dictionary&lt;string, ObjectId&gt; 与 DslExecutionSymbolTable，将上游构件 Handle 注入下游深化节点；
    /// 3. 全部建模产物 100% 走既有存储（SteelDataStorage / ConnectionDataStorage / AxisGridStorage），与人工建模完全等价；
    /// 4. 仅在 NOD 新增只读 SS_DSL_TRACE_V1 溯源记录，绝不动既有实体 XData 格式；
    /// 5. 任意步骤异常时原子中止事务并按 LIFO 逆序完整清理本次已创建实体与轴网。
    /// </summary>
    public static class DslCadExecutor
    {
        public static DslExecutionResult Execute(
            Document doc,
            ModelingExecutionPlan plan,
            string sourceDslJson = null,
            DslPlacementTransform transform = null,
            bool collisionWarnOnly = false,
            Action<string, int, int> progress = null)
        {
            if (doc == null) throw new ArgumentNullException(nameof(doc));
            if (plan == null) throw new ArgumentNullException(nameof(plan));

            string uniqueSuffix = null;
            if (transform != null && transform.AutoUniqueTag)
            {
                uniqueSuffix = !string.IsNullOrWhiteSpace(transform.UniqueSuffix)
                    ? transform.UniqueSuffix.Trim()
                    : Guid.NewGuid().ToString("N").Substring(0, 4).ToUpperInvariant();
            }

            var result = new DslExecutionResult
            {
                PlanId = plan.PlanId,
                DslSha256 = DslTraceSerializer.ComputeSha256Hex(sourceDslJson ?? string.Empty)
            };

            Database db = doc.Database;
            var primaryObjectIds = new Dictionary<string, ObjectId>(StringComparer.OrdinalIgnoreCase);
            var nodeObjectIds = new Dictionary<string, List<ObjectId>>(StringComparer.OrdinalIgnoreCase);
            var gridParamsMap = new Dictionary<string, AxisGridParams>(StringComparer.OrdinalIgnoreCase);
            var createdGridIds = new List<string>();
            var createdObjectIds = new List<ObjectId>();

            using (DocumentLock dl = doc.LockDocument())
            {
                try
                {
                    for (int i = 0; i < plan.Operations.Count; i++)
                    {
                        IModelingIrOp op = plan.Operations[i];
                        if (op == null) continue;
                        progress?.Invoke($"正在创建三维模型 {i + 1}/{plan.Operations.Count}：{DescribeOperation(op)}", i, plan.Operations.Count);

                        if (op is CreateAxisGridOp gridOp)
                        {
                            ExecuteCreateAxisGrid(doc, gridOp, gridParamsMap, createdGridIds, result, transform, uniqueSuffix);
                        }
                        else if (op is GenerateGridMembersOp gmOp)
                        {
                            ExecuteGenerateGridMembers(doc, gmOp, gridParamsMap, result, uniqueSuffix);
                        }
                        else if (op is CreateStructureOp stOp)
                        {
                            ExecuteCreateStructure(db, stOp, primaryObjectIds, nodeObjectIds, createdObjectIds, result, transform, uniqueSuffix, geometryOnly: plan.GeometryOnlyUnreviewed);
                        }
                        else if(op is CreateEllipsoidalHeadOp head)
                            ExecuteEllipsoidalHead(db,head,primaryObjectIds,nodeObjectIds,createdObjectIds,result,transform);
                        else if(op is CreateTankShellOp tankShell)
                            ExecuteTankShell(db,tankShell,primaryObjectIds,nodeObjectIds,createdObjectIds,result,transform);
                        else if(op is CreateTankSpiralStairOp tankStair)
                            ExecuteTankSpiralStair(db,tankStair,primaryObjectIds,nodeObjectIds,createdObjectIds,result,transform);
                        else if(op is CreateTankRoofPlatformOp tankPlat)
                            ExecuteTankRoofPlatform(db,tankPlat,primaryObjectIds,nodeObjectIds,createdObjectIds,result,transform);
                        else if(op is CreateSaddleSupportOp saddle)
                            ExecuteSaddleSupport(db,saddle,primaryObjectIds,nodeObjectIds,createdObjectIds,result,transform);
                        else if(op is CreateSphericalCapOp cap)
                            ExecuteSphericalCap(db,cap,primaryObjectIds,nodeObjectIds,createdObjectIds,result,transform);
                        else if(op is CreateSphericalJointOp joint)
                        {
                            ExecuteSphericalJoint(db,joint,primaryObjectIds,nodeObjectIds,createdObjectIds,result,transform);
                        }
                        else if(op is CreateClippedSteelStockOp clipped)
                        {
                            ExecuteClippedSteelStock(db,clipped,primaryObjectIds,nodeObjectIds,createdObjectIds,result,transform);
                        }
                        else if(op is CreateCircularTubePathOp tube)
                        {
                            ExecuteCircularTubePath(db,tube,primaryObjectIds,nodeObjectIds,createdObjectIds,result,transform);
                        }
                        else if(op is CreateWeldedGratingOp grating)
                        {
                            ExecuteWeldedGrating(db,grating,primaryObjectIds,nodeObjectIds,createdObjectIds,result,transform);
                        }
                        else if(op is CreateProfileRevolutionOp arc)
                        {
                            ExecuteProfileRevolution(db,arc,primaryObjectIds,nodeObjectIds,createdObjectIds,result,transform);
                        }
                        else if (op is CreateProfileExtrusionOp profile)
                        {
                            ExecuteProfileExtrusion(db,profile,primaryObjectIds,nodeObjectIds,createdObjectIds,result,transform);
                        }
                        else if (op is CreateThroughBoltOp bolt)
                        {
                            ExecuteThroughBolt(db,bolt,primaryObjectIds,nodeObjectIds,createdObjectIds,result,transform);
                        }
                        else if (op is CreateConnectionOp cnOp)
                        {
                            ExecuteCreateConnection(db, cnOp, primaryObjectIds, nodeObjectIds, createdObjectIds, result, transform);
                        }
                        else if (op is AssignAssemblyGroupOp grpOp)
                        {
                            if (transform == null || transform.AssignGroups)
                                ExecuteAssignAssemblyGroup(db, grpOp, nodeObjectIds, result, uniqueSuffix);
                        }

                        result.ExecutedOpCount++;
                        progress?.Invoke($"已完成 {result.ExecutedOpCount}/{plan.Operations.Count}：{DescribeOperation(op)}", result.ExecutedOpCount, plan.Operations.Count);
                    }

                    // 几何入口碰撞分层：仅在显式开启“碰撞仅告警不回滚”时执行，任何结果都不回滚已建实体。
                    if (collisionWarnOnly && plan.GeometryOnlyUnreviewed && createdObjectIds.Count > 1)
                    {
                        progress?.Invoke("正在执行碰撞分层检查（仅告警不回滚）…", plan.Operations.Count, plan.Operations.Count);
                        CheckGeometryOnlyCollisions(db, createdObjectIds, result);
                    }

                    progress?.Invoke("正在写入 DSL 溯源记录…", plan.Operations.Count, plan.Operations.Count);
                    // 写入只读 NOD 溯源（SS_DSL_TRACE_V1）
                    DslTraceRecord trace = DslTraceSerializer.BuildTraceRecord(plan, result.SymbolTable, sourceDslJson);
                    WriteReadOnlyNodTrace(db, trace);
                    result.TraceRecord = trace;
                    result.Success = true;
                }
                catch (Exception ex)
                {
                    result.Success = false;
                    result.ErrorMessage = ex.Message;
                    if (result.ExecutedOpCount < plan.Operations.Count && plan.Operations[result.ExecutedOpCount] != null)
                        result.FailedOpId = plan.Operations[result.ExecutedOpCount].OpId;

                    RollbackCommittedResources(db, createdObjectIds, createdGridIds, result);
                }
            }

            return result;
        }

        /// <summary>
        /// Native component DSL regression pathway. Each caller owns a fresh detached Database
        /// and disposes it on failure. Uses the same operation implementations as SS_DSL_APPLY,
        /// without accessing the active drawing or contaminating global handle caches.
        /// Axis grids and assembly grouping require document/scoped services and are deliberately
        /// rejected by this component tester rather than silently ignored.
        /// </summary>
        internal static DslExecutionResult ExecuteDetachedComponentTest(
            Database db, ModelingExecutionPlan plan, string sourceDslJson, List<string> warnings)
        {
            if (db == null) throw new ArgumentNullException(nameof(db));
            if (plan == null) throw new ArgumentNullException(nameof(plan));
            if (ReferenceEquals(db, Application.DocumentManager.MdiActiveDocument?.Database))
                throw new InvalidOperationException("批量 DSL 测试不得使用当前图纸数据库。");
            var result = new DslExecutionResult
            {
                PlanId = plan.PlanId,
                DslSha256 = DslTraceSerializer.ComputeSha256Hex(sourceDslJson ?? string.Empty)
            };
            var primary = new Dictionary<string, ObjectId>(StringComparer.OrdinalIgnoreCase);
            var nodes = new Dictionary<string, List<ObjectId>>(StringComparer.OrdinalIgnoreCase);
            var created = new List<ObjectId>();
            IModelingIrOp current = null;
            try
            {
                if (plan.Operations.Count == 0)
                    throw new InvalidOperationException("DSL 没有建模指令。");
                foreach (var op in plan.Operations)
                {
                    current = op;
                    if (op is CreateStructureOp st && !st.DecomposeToMembers) continue;
                    if (op is CreateConnectionOp || op is CreateThroughBoltOp || op is CreateProfileExtrusionOp || op is CreateProfileRevolutionOp || op is CreateSphericalJointOp || op is CreateSphericalCapOp || op is CreateEllipsoidalHeadOp || op is CreateWeldedGratingOp || op is CreateCircularTubePathOp || op is CreateClippedSteelStockOp || op is CreateTankShellOp || op is CreateTankSpiralStairOp || op is CreateTankRoofPlatformOp || op is CreateSaddleSupportOp) continue;
                    throw new NotSupportedException("构件批量测试仅支持原生构件/节点，不执行轴网、编组或独立杆件分解：" + op?.OpId);
                }
                foreach (var op in plan.Operations)
                {
                    current = op;
                    SteelStructureBuilder.LastBuildWarnings.Clear();
                    ZoneAssemblyBuilder.LastBuildWarnings.Clear();
                    if (op is CreateStructureOp st)
                        ExecuteCreateStructure(db, st, primary, nodes, created, result, transform: null, uniqueSuffix: null, detachedTest: true, geometryOnly: plan.GeometryOnlyUnreviewed);
                    else if(op is CreateEllipsoidalHeadOp head)
                        ExecuteEllipsoidalHead(db,head,primary,nodes,created,result,null);
                    else if(op is CreateTankShellOp tankShell)
                        ExecuteTankShell(db,tankShell,primary,nodes,created,result,null);
                    else if(op is CreateTankSpiralStairOp tankStair)
                        ExecuteTankSpiralStair(db,tankStair,primary,nodes,created,result,null);
                    else if(op is CreateTankRoofPlatformOp tankPlat)
                        ExecuteTankRoofPlatform(db,tankPlat,primary,nodes,created,result,null);
                    else if(op is CreateSaddleSupportOp saddle)
                        ExecuteSaddleSupport(db,saddle,primary,nodes,created,result,null);
                    else if(op is CreateSphericalCapOp cap)
                        ExecuteSphericalCap(db,cap,primary,nodes,created,result,null);
                    else if (op is CreateSphericalJointOp joint)
                        ExecuteSphericalJoint(db,joint,primary,nodes,created,result,null);
                    else if (op is CreateClippedSteelStockOp clipped)
                        ExecuteClippedSteelStock(db,clipped,primary,nodes,created,result,null);
                    else if (op is CreateCircularTubePathOp tube)
                        ExecuteCircularTubePath(db,tube,primary,nodes,created,result,null);
                    else if (op is CreateWeldedGratingOp grating)
                        ExecuteWeldedGrating(db,grating,primary,nodes,created,result,null);
                    else if (op is CreateProfileRevolutionOp arc)
                        ExecuteProfileRevolution(db,arc,primary,nodes,created,result,null);
                    else if (op is CreateProfileExtrusionOp profile)
                        ExecuteProfileExtrusion(db,profile,primary,nodes,created,result,null);
                    else if (op is CreateThroughBoltOp bolt)
                        ExecuteThroughBolt(db,bolt,primary,nodes,created,result,null);
                    else if (op is CreateConnectionOp cn)
                        ExecuteCreateConnection(db, cn, primary, nodes, created, result, transform: null);
                    foreach (string warning in SteelStructureBuilder.LastBuildWarnings.Concat(ZoneAssemblyBuilder.LastBuildWarnings).Distinct())
                        warnings?.Add(op.OpId + ": " + warning);
                    if (SteelStructureBuilder.LastBuildWarnings.Any(w => w.Contains("未能并入整体实体")))
                        throw new InvalidOperationException("原生布尔并存在明确构件丢失。");
                    result.ExecutedOpCount++;
                }
                var trace = DslTraceSerializer.BuildTraceRecord(plan, result.SymbolTable, sourceDslJson);
                WriteReadOnlyNodTrace(db, trace);
                result.TraceRecord = trace;
                result.Success = true;
            }
            catch (Exception ex)
            {
                result.Success = false;
                result.FailedOpId = current?.OpId ?? string.Empty;
                result.ErrorMessage = ex.GetType().Name + ": " + ex.Message;
                // Caller discards the entire isolated database. Do not run normal document
                // rollback (which deliberately handles application-wide drawing resources).
            }
            return result;
        }

        private static void ExecuteCreateAxisGrid(
            Document doc,
            CreateAxisGridOp op,
            Dictionary<string, AxisGridParams> gridParamsMap,
            List<string> createdGridIds,
            DslExecutionResult result,
            DslPlacementTransform transform,
            string uniqueSuffix)
        {
            string baseId = string.IsNullOrWhiteSpace(op.GridId) ? op.SourceNodeId : op.GridId.Trim();
            string gridId = string.IsNullOrEmpty(uniqueSuffix) ? baseId : $"{baseId}_{uniqueSuffix}";
            AxisGridParams gp = op.GridParams;
            if (transform != null && gp != null)
            {
                TransformPoint(gp.OriginX, gp.OriginY, gp.OriginZ, transform, out double gx, out double gy, out double gz);
                gp.OriginX = gx;
                gp.OriginY = gy;
                gp.OriginZ = gz;
            }
            int created = AxisGridBuilder.Draw(doc, gp, gridId);
            if (created <= 0)
                throw new InvalidOperationException($"轴网 {gridId} 绘制未生成任何图元。");

            gridParamsMap[baseId] = gp;
            gridParamsMap[gridId] = gp;
            createdGridIds.Add(gridId);
            result.CreatedGridCount++;
            result.CreatedEntityCount += created;
            result.SymbolTable.RegisterGrid(op.SourceNodeId, gridId);
            result.RollbackLedger.RecordAxisGrid(op.OpId, op.SourceNodeId, gridId);
        }

        private static void ExecuteGenerateGridMembers(
            Document doc,
            GenerateGridMembersOp op,
            Dictionary<string, AxisGridParams> gridParamsMap,
            DslExecutionResult result,
            string uniqueSuffix)
        {
            string targetGridId = string.IsNullOrEmpty(uniqueSuffix) ? op.GridId : $"{op.GridId}_{uniqueSuffix}";
            if (!gridParamsMap.TryGetValue(targetGridId, out AxisGridParams gridParams) &&
                !gridParamsMap.TryGetValue(op.GridId, out gridParams))
                throw new InvalidOperationException($"轴网联动建模 {op.SourceNodeId} 未找到已创建的轴网 {op.GridId}。");

            AxisGridModelingResult gmRes;
            if (string.Equals(op.MemberKind, "Columns", StringComparison.OrdinalIgnoreCase))
            {
                gmRes = AxisGridModelingService.GenerateColumns(
                    doc, gridParams, targetGridId, op.ColumnOptions ?? new AxisGridColumnOptions());
            }
            else if (string.Equals(op.MemberKind, "Beams", StringComparison.OrdinalIgnoreCase))
            {
                gmRes = AxisGridModelingService.GenerateBeams(
                    doc, gridParams, targetGridId, op.BeamOptions ?? new AxisGridBeamOptions());
            }
            else if (string.Equals(op.MemberKind, "Platform", StringComparison.OrdinalIgnoreCase))
            {
                gmRes = AxisGridModelingService.GeneratePlatformFromGrid(
                    doc, gridParams, targetGridId, op.PlatformOptions ?? new AxisGridPlatformOptions());
            }
            else if (string.Equals(op.MemberKind, "Braces", StringComparison.OrdinalIgnoreCase))
            {
                gmRes = AxisGridModelingService.GenerateBraces(
                    doc, gridParams, targetGridId, op.BraceOptions ?? new AxisGridBraceOptions());
            }
            else
            {
                throw new InvalidOperationException($"不支持的轴网联动类型：{op.MemberKind}");
            }

            result.CreatedGridMemberCount += gmRes.Created;
            result.CreatedEntityCount += gmRes.Created;
            result.RollbackLedger.RecordGridMembers(op.OpId, op.SourceNodeId, targetGridId);
        }

        private static void ExecuteCreateStructure(
            Database db,
            CreateStructureOp op,
            Dictionary<string, ObjectId> primaryObjectIds,
            Dictionary<string, List<ObjectId>> nodeObjectIds,
            List<ObjectId> createdObjectIds,
            DslExecutionResult result,
            DslPlacementTransform transform,
            string uniqueSuffix,
            bool detachedTest = false, bool geometryOnly = false)
        {
            SteelStructureParams p = MapBuildSpecToSteelStructureParams(op.BuildSpec);
            p.GeometryOnlyUnreviewed = geometryOnly;
            if (transform != null)
            {
                TransformPoint(p.Origin.X, p.Origin.Y, p.Origin.Z, transform, out double tx, out double ty, out double tz);
                p.Origin = new Point3d(tx, ty, tz);
                p.RotationRad += transform.BaseRotationRad;
            }
            if (!string.IsNullOrEmpty(uniqueSuffix))
                p.Tag = $"{p.Tag}-{uniqueSuffix}";
            var ids = new List<ObjectId>();

            if (op.EngineeringInput != null && SteelStructureBuilder.IsExtendedComponent(op.StructureType))
            {
                var engRes = ParametricComponentEngineeringService.Supports(op.StructureType)
                    ? ParametricComponentEngineeringService.Execute(op.EngineeringInput)
                    : null;

                using (Transaction tr = db.TransactionManager.StartTransaction())
                {
                    BlockTable bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                    BlockTableRecord ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForWrite);
                    var built = SteelStructureBuilder.BuildExtendedComponent3D(db, tr, ms, p.Origin, op.EngineeringInput, engRes);
                    if (built != null)
                    {
                        for (int i = 0; i < built.Count; i++)
                        {
                            ObjectId id = built[i];
                            if (id.IsNull || id.IsErased)
                            {
                                if (detachedTest) throw new InvalidOperationException("扩展构件返回失效的实体 ID。");
                                continue;
                            }
                            ids.Add(id);
                            DBObject obj = tr.GetObject(id, OpenMode.ForWrite);
                            SteelDataStorage.WriteParams(tr, obj, p, cacheByHandle: !detachedTest);
                        }
                    }
                    tr.Commit();
                }
            }
            else if (op.IsZoneAssembly && op.DecomposeToMembers)
            {
                var built = SteelStructureBuilder.AppendZoneAssemblyAsIndependentMembers(db, p);
                if (built != null)
                {
                    for (int i = 0; i < built.Count; i++)
                    {
                        if (!built[i].IsNull && !built[i].IsErased)
                            ids.Add(built[i]);
                    }
                }
            }
            else
            {
                ObjectId id = SteelStructureBuilder.AppendToCurrentDatabase(db, p, cacheByHandle: !detachedTest);
                if (!id.IsNull && !id.IsErased)
                    ids.Add(id);
            }

            if (ids.Count == 0)
                throw new InvalidOperationException($"构件 {op.SourceNodeId}（{op.StructureType}）未生成任何三维实体。");

            primaryObjectIds[op.SourceNodeId] = ids[0];
            nodeObjectIds[op.SourceNodeId] = ids;
            createdObjectIds.AddRange(ids);
            if (geometryOnly)
            {
                if (SteelStructureBuilder.LastBuildWarnings.Count > 0)
                    throw new InvalidOperationException("几何建模警告，禁止宣称成功：" + string.Join("; ", SteelStructureBuilder.LastBuildWarnings));
                using (var verify = db.TransactionManager.StartOpenCloseTransaction())
                {
                    foreach (var id in ids)
                    {
                        var solid = verify.GetObject(id, OpenMode.ForRead) as Solid3d;
                        if (solid == null || solid.MassProperties.Volume <= 0 ||
                            double.IsNaN(solid.MassProperties.Volume) || double.IsInfinity(solid.MassProperties.Volume))
                            throw new InvalidOperationException("几何建模未生成有效正体积实体。");
                    }
                    verify.Commit();
                }
            }

            List<string> handles = ids.Select(id => id.Handle.ToString().ToUpperInvariant()).ToList();
            result.SymbolTable.RegisterEntities(
                op.SourceNodeId,
                op.IsZoneAssembly ? "ZoneAssembly" : "Structure",
                handles);
            result.RollbackLedger.RecordEntities(op.OpId, op.SourceNodeId, handles);
            result.CreatedStructureCount++;
            result.CreatedEntityCount += ids.Count;
        }

        private static string DescribeOperation(IModelingIrOp op)
        {
            if (op == null) return string.Empty;
            string label;
            if (op is CreateAxisGridOp) label = "轴网";
            else if (op is GenerateGridMembersOp) label = "轴网联动构件";
            else if (op is CreateStructureOp st) label = st.StructureType.ToString();
            else if (op is CreateProfileExtrusionOp) label = "显式轮廓挤出";
            else if (op is CreateProfileRevolutionOp) label = "旋转体";
            else if (op is CreateSphericalCapOp) label = "球冠";
            else if (op is CreateEllipsoidalHeadOp) label = "椭球封头";
            else if (op is CreateTankShellOp) label = "立式储罐罐壁";
            else if (op is CreateTankSpiralStairOp) label = "螺旋盘梯";
            else if (op is CreateTankRoofPlatformOp) label = "罐顶扇形平台";
            else if (op is CreateSaddleSupportOp) label = "弧顶鞍座";
            else if (op is CreateSphericalJointOp) label = "球形节点";
            else if (op is CreateWeldedGratingOp) label = "焊接格栅";
            else if (op is CreateCircularTubePathOp) label = "圆管路径";
            else if (op is CreateClippedSteelStockOp) label = "裁切型钢";
            else if (op is CreateThroughBoltOp) label = "贯穿螺栓";
            else if (op is CreateConnectionOp cn) label = "节点 " + cn.ConnectionType;
            else if (op is AssignAssemblyGroupOp) label = "编组";
            else label = op.Kind.ToString();
            string node = op.SourceNodeId ?? op.OpId;
            return string.IsNullOrWhiteSpace(node) ? label : label + " · " + node;
        }

        /// <summary>
        /// 几何入口碰撞检查（仅告警）：以包围盒扫描筛选候选对，再用 ACIS 求交体积分层：
        /// 重叠体积小于阈值判为“微小贴合/焊缝重合”，超过阈值判为“真贯穿冲突”，均只记警告不回滚。
        /// </summary>
        private static void CheckGeometryOnlyCollisions(Database db, List<ObjectId> createdObjectIds, DslExecutionResult result)
        {
            try
            {
                var entries = new List<CollisionEntry>();
                using (Transaction tr = db.TransactionManager.StartOpenCloseTransaction())
                {
                    foreach (var id in createdObjectIds)
                    {
                        if (id.IsNull || id.IsErased || !id.IsValid) continue;
                        if (!(tr.GetObject(id, OpenMode.ForRead) is Solid3d solid)) continue;
                        try
                        {
                            double volume = solid.MassProperties.Volume;
                            if (double.IsNaN(volume) || double.IsInfinity(volume) || volume <= 0) continue;
                            entries.Add(new CollisionEntry { Id = id, Solid = solid, Box = solid.GeometricExtents, Volume = volume });
                        }
                        catch { /* 无法读取质量特性/包围盒的图元不参与碰撞扫描 */ }
                    }
                    if (entries.Count < 2) { tr.Commit(); return; }

                    int axis = 0;
                    double bestSpan = double.MinValue;
                    for (int k = 0; k < 3; k++)
                    {
                        double span = Max(entries, k) - Min(entries, k);
                        if (span > bestSpan) { bestSpan = span; axis = k; }
                    }
                    var sorted = entries.OrderBy(e => Min(e.Box, axis)).ToList();
                    const double aabbTol = 1e-6;
                    for (int i = 0; i < sorted.Count; i++)
                    {
                        var a = sorted[i];
                        for (int j = i + 1; j < sorted.Count; j++)
                        {
                            var b = sorted[j];
                            if (Min(b.Box, axis) >= Max(a.Box, axis)) break;
                            double dx = Math.Min(a.Box.MaxPoint.X, b.Box.MaxPoint.X) - Math.Max(a.Box.MinPoint.X, b.Box.MinPoint.X);
                            double dy = Math.Min(a.Box.MaxPoint.Y, b.Box.MaxPoint.Y) - Math.Max(a.Box.MinPoint.Y, b.Box.MinPoint.Y);
                            double dz = Math.Min(a.Box.MaxPoint.Z, b.Box.MaxPoint.Z) - Math.Max(a.Box.MinPoint.Z, b.Box.MinPoint.Z);
                            if (dx <= aabbTol || dy <= aabbTol || dz <= aabbTol) continue;
                            double overlap = IntersectionVolume(a.Solid, b.Solid);
                            if (double.IsNaN(overlap) || double.IsInfinity(overlap) || overlap <= 0.001) continue;
                            double smaller = Math.Min(a.Volume, b.Volume);
                            double minorLimit = Math.Max(1.0, Math.Min(smaller * 0.01, 1000.0));
                            bool minor = overlap <= minorLimit;
                            string tag = minor ? "碰撞-贴合" : "碰撞-贯穿";
                            result.Warnings.Add($"DSL-GEOM-COLLISION {tag}: {a.Id.Handle} / {b.Id.Handle} 重叠体积 {overlap:0.###} mm³（阈值 {minorLimit:0.###} mm³），仅告警不回滚。");
                        }
                    }
                    tr.Commit();
                }
            }
            catch (Exception ex)
            {
                result.Warnings.Add("DSL-GEOM-COLLISION 扫描异常（仅告警）：" + ex.Message);
            }
        }

        private sealed class CollisionEntry
        {
            public ObjectId Id;
            public Solid3d Solid;
            public Extents3d Box;
            public double Volume;
        }

        private static double Min(Extents3d b, int k) => k == 0 ? b.MinPoint.X : k == 1 ? b.MinPoint.Y : b.MinPoint.Z;
        private static double Max(Extents3d b, int k) => k == 0 ? b.MaxPoint.X : k == 1 ? b.MaxPoint.Y : b.MaxPoint.Z;
        private static double Min(List<CollisionEntry> items, int k) => items.Min(e => Min(e.Box, k));
        private static double Max(List<CollisionEntry> items, int k) => items.Max(e => Max(e.Box, k));

        private static double IntersectionVolume(Solid3d a, Solid3d b)
        {
            if (a == null || b == null || !a.CheckInterference(b)) return 0.0;
            using (var copy = (Solid3d)a.Clone())
            using (var tool = (Solid3d)b.Clone())
            {
                try
                {
                    copy.BooleanOperation(BooleanOperationType.BoolIntersect, tool);
                    return copy.MassProperties.Volume;
                }
                catch { return 0.0; }
            }
        }

        private static void ApplyTrimToHost(Transaction tr, Solid3d solid, IList<string> trimToHost, Dictionary<string, ObjectId> primary)
        {
            if (trimToHost == null || trimToHost.Count == 0) return;
            foreach (string target in trimToHost)
            {
                if (!primary.TryGetValue(target, out var targetId) || !(tr.GetObject(targetId, OpenMode.ForRead) is Solid3d tool))
                    throw new InvalidOperationException("trimToHost 引用的宿主实体不存在或不是 Solid3d: " + target);
                if (solid.CheckInterference(tool))
                {
                    using (var clone = (Solid3d)tool.Clone())
                        solid.BooleanOperation(BooleanOperationType.BoolSubtract, clone);
                }
            }
            double remVol = solid.MassProperties.Volume;
            if (double.IsNaN(remVol) || double.IsInfinity(remVol) || remVol <= 0.0)
                throw new InvalidOperationException("trimToHost 裁剪后剩余体积无效。");
        }

        private static void ExecuteEllipsoidalHead(Database db,CreateEllipsoidalHeadOp op,Dictionary<string,ObjectId> primary,
            Dictionary<string,List<ObjectId>> nodes,List<ObjectId> created,DslExecutionResult result,DslPlacementTransform transform)
        {
            ObjectId id;
            using(var tr=db.TransactionManager.StartTransaction())
            {
                var bt=(BlockTable)tr.GetObject(db.BlockTableId,OpenMode.ForRead);
                var ms=(BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace],OpenMode.ForWrite);
                var shift=new Vector3d(transform?.BaseOriginX??0,transform?.BaseOriginY??0,transform?.BaseOriginZ??0);
                using(var solid=DslEllipsoidalHeadCad.Build(op,transform?.BaseRotationRad??0,shift))
                {
                    ApplyTrimToHost(tr,solid,op.Source.TrimToHost,primary);
                    solid.Color=Autodesk.AutoCAD.Colors.Color.FromRgb(184,196,212);
                    id=ms.AppendEntity(solid);tr.AddNewlyCreatedDBObject(solid,true);
                    DslEllipsoidalHeadCad.Persist(tr,solid,op,transform?.BaseRotationRad??0,shift);
                    tr.Commit();
                }
            }
            primary[op.SourceNodeId]=id;nodes[op.SourceNodeId]=new List<ObjectId>{id};created.Add(id);
            var handles=new List<string>{id.Handle.ToString().ToUpperInvariant()};
            result.SymbolTable.RegisterEntities(op.SourceNodeId,"EllipsoidalHead",handles);
            result.RollbackLedger.RecordEntities(op.OpId,op.SourceNodeId,handles);
            result.CreatedStructureCount++;result.CreatedEntityCount++;
        }

        private static void ExecuteTankShell(Database db,CreateTankShellOp op,Dictionary<string,ObjectId> primary,
            Dictionary<string,List<ObjectId>> nodes,List<ObjectId> created,DslExecutionResult result,DslPlacementTransform transform)
        {
            ObjectId id;
            using(var tr=db.TransactionManager.StartTransaction())
            {
                var bt=(BlockTable)tr.GetObject(db.BlockTableId,OpenMode.ForRead);
                var ms=(BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace],OpenMode.ForWrite);
                var shift=new Vector3d(transform?.BaseOriginX??0,transform?.BaseOriginY??0,transform?.BaseOriginZ??0);
                using(var solid=DslTankShellCad.Build(op,transform?.BaseRotationRad??0,shift))
                {
                    ApplyTrimToHost(tr,solid,op.Source.TrimToHost,primary);
                    solid.Color=Autodesk.AutoCAD.Colors.Color.FromRgb(180,194,210);
                    id=ms.AppendEntity(solid);tr.AddNewlyCreatedDBObject(solid,true);
                    DslTankShellCad.Persist(tr,solid,op,transform?.BaseRotationRad??0,shift);
                    tr.Commit();
                }
            }
            primary[op.SourceNodeId]=id;nodes[op.SourceNodeId]=new List<ObjectId>{id};created.Add(id);
            var handles=new List<string>{id.Handle.ToString().ToUpperInvariant()};
            result.SymbolTable.RegisterEntities(op.SourceNodeId,"TankShell",handles);
            result.RollbackLedger.RecordEntities(op.OpId,op.SourceNodeId,handles);
            result.CreatedStructureCount++;result.CreatedEntityCount++;
        }

        private static void ExecuteTankSpiralStair(Database db,CreateTankSpiralStairOp op,Dictionary<string,ObjectId> primary,
            Dictionary<string,List<ObjectId>> nodes,List<ObjectId> created,DslExecutionResult result,DslPlacementTransform transform)
        {
            ObjectId id;
            using(var tr=db.TransactionManager.StartTransaction())
            {
                var bt=(BlockTable)tr.GetObject(db.BlockTableId,OpenMode.ForRead);
                var ms=(BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace],OpenMode.ForWrite);
                var shift=new Vector3d(transform?.BaseOriginX??0,transform?.BaseOriginY??0,transform?.BaseOriginZ??0);
                using(var solid=DslTankSpiralStairCad.Build(op,transform?.BaseRotationRad??0,shift))
                {
                    ApplyTrimToHost(tr,solid,op.Source.TrimToHost,primary);
                    solid.Color=Autodesk.AutoCAD.Colors.Color.FromRgb(110,143,178);
                    id=ms.AppendEntity(solid);tr.AddNewlyCreatedDBObject(solid,true);
                    DslTankSpiralStairCad.Persist(tr,solid,op,transform?.BaseRotationRad??0,shift);
                    tr.Commit();
                }
            }
            primary[op.SourceNodeId]=id;nodes[op.SourceNodeId]=new List<ObjectId>{id};created.Add(id);
            var handles=new List<string>{id.Handle.ToString().ToUpperInvariant()};
            result.SymbolTable.RegisterEntities(op.SourceNodeId,"TankSpiralStair",handles);
            result.RollbackLedger.RecordEntities(op.OpId,op.SourceNodeId,handles);
            result.CreatedStructureCount++;result.CreatedEntityCount++;
        }

        private static void ExecuteTankRoofPlatform(Database db,CreateTankRoofPlatformOp op,Dictionary<string,ObjectId> primary,
            Dictionary<string,List<ObjectId>> nodes,List<ObjectId> created,DslExecutionResult result,DslPlacementTransform transform)
        {
            ObjectId id;
            using(var tr=db.TransactionManager.StartTransaction())
            {
                var bt=(BlockTable)tr.GetObject(db.BlockTableId,OpenMode.ForRead);
                var ms=(BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace],OpenMode.ForWrite);
                var shift=new Vector3d(transform?.BaseOriginX??0,transform?.BaseOriginY??0,transform?.BaseOriginZ??0);
                using(var solid=DslTankRoofPlatformCad.Build(op,transform?.BaseRotationRad??0,shift))
                {
                    ApplyTrimToHost(tr,solid,op.Source.TrimToHost,primary);
                    solid.Color=Autodesk.AutoCAD.Colors.Color.FromRgb(107,138,168);
                    id=ms.AppendEntity(solid);tr.AddNewlyCreatedDBObject(solid,true);
                    DslTankRoofPlatformCad.Persist(tr,solid,op,transform?.BaseRotationRad??0,shift);
                    tr.Commit();
                }
            }
            primary[op.SourceNodeId]=id;nodes[op.SourceNodeId]=new List<ObjectId>{id};created.Add(id);
            var handles=new List<string>{id.Handle.ToString().ToUpperInvariant()};
            result.SymbolTable.RegisterEntities(op.SourceNodeId,"TankRoofPlatform",handles);
            result.RollbackLedger.RecordEntities(op.OpId,op.SourceNodeId,handles);
            result.CreatedStructureCount++;result.CreatedEntityCount++;
        }

        private static void ExecuteSaddleSupport(Database db,CreateSaddleSupportOp op,Dictionary<string,ObjectId> primary,
            Dictionary<string,List<ObjectId>> nodes,List<ObjectId> created,DslExecutionResult result,DslPlacementTransform transform)
        {
            ObjectId id;
            using(var tr=db.TransactionManager.StartTransaction())
            {
                var bt=(BlockTable)tr.GetObject(db.BlockTableId,OpenMode.ForRead);
                var ms=(BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace],OpenMode.ForWrite);
                var shift=new Vector3d(transform?.BaseOriginX??0,transform?.BaseOriginY??0,transform?.BaseOriginZ??0);
                using(var solid=DslSaddleSupportCad.Build(op,transform?.BaseRotationRad??0,shift))
                {
                    ApplyTrimToHost(tr,solid,op.Source.TrimToHost,primary);
                    solid.Color=Autodesk.AutoCAD.Colors.Color.FromRgb(148,140,125);
                    id=ms.AppendEntity(solid);tr.AddNewlyCreatedDBObject(solid,true);
                    DslSaddleSupportCad.Persist(tr,solid,op,transform?.BaseRotationRad??0,shift);
                    tr.Commit();
                }
            }
            primary[op.SourceNodeId]=id;nodes[op.SourceNodeId]=new List<ObjectId>{id};created.Add(id);
            var handles=new List<string>{id.Handle.ToString().ToUpperInvariant()};
            result.SymbolTable.RegisterEntities(op.SourceNodeId,"SaddleSupport",handles);
            result.RollbackLedger.RecordEntities(op.OpId,op.SourceNodeId,handles);
            result.CreatedStructureCount++;result.CreatedEntityCount++;
        }

        private static void ExecuteSphericalCap(Database db,CreateSphericalCapOp op,Dictionary<string,ObjectId> primary,
            Dictionary<string,List<ObjectId>> nodes,List<ObjectId> created,DslExecutionResult result,DslPlacementTransform transform)
        {
            ObjectId id;
            using(var tr=db.TransactionManager.StartTransaction())
            {
                var bt=(BlockTable)tr.GetObject(db.BlockTableId,OpenMode.ForRead);
                var ms=(BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace],OpenMode.ForWrite);
                var shift=new Vector3d(transform?.BaseOriginX??0,transform?.BaseOriginY??0,transform?.BaseOriginZ??0);
                using(var solid=DslSphericalCapCad.Build(op,transform?.BaseRotationRad??0,shift))
                {
                    ApplyTrimToHost(tr,solid,op.Source.TrimToHost,primary);
                    solid.Color=Autodesk.AutoCAD.Colors.Color.FromRgb(184,196,212);
                    id=ms.AppendEntity(solid);tr.AddNewlyCreatedDBObject(solid,true);
                    DslSphericalCapCad.Persist(tr,solid,op,transform?.BaseRotationRad??0,shift);
                    tr.Commit();
                }
            }
            primary[op.SourceNodeId]=id;nodes[op.SourceNodeId]=new List<ObjectId>{id};created.Add(id);
            var handles=new List<string>{id.Handle.ToString().ToUpperInvariant()};
            result.SymbolTable.RegisterEntities(op.SourceNodeId,"SphericalCap",handles);
            result.RollbackLedger.RecordEntities(op.OpId,op.SourceNodeId,handles);
            result.CreatedStructureCount++;result.CreatedEntityCount++;
        }

        private static void ExecuteSphericalJoint(Database db,CreateSphericalJointOp op,Dictionary<string,ObjectId> primary,
            Dictionary<string,List<ObjectId>> nodes,List<ObjectId> created,DslExecutionResult result,DslPlacementTransform transform)
        {
            ObjectId id;
            using(var tr=db.TransactionManager.StartTransaction())
            {
                var bt=(BlockTable)tr.GetObject(db.BlockTableId,OpenMode.ForRead);
                var ms=(BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace],OpenMode.ForWrite);
                var shift=new Vector3d(transform?.BaseOriginX??0,transform?.BaseOriginY??0,transform?.BaseOriginZ??0);
                using(var solid=DslSphericalJointCad.Build(op,transform?.BaseRotationRad??0,shift))
                {
                    ApplyTrimToHost(tr,solid,op.Source.TrimToHost,primary);
                    solid.Color=Autodesk.AutoCAD.Colors.Color.FromRgb(212,171,57);
                    id=ms.AppendEntity(solid);tr.AddNewlyCreatedDBObject(solid,true);
                    DslSphericalJointCad.Persist(tr,solid,op,transform?.BaseRotationRad??0,shift);
                    tr.Commit();
                }
            }
            primary[op.SourceNodeId]=id;nodes[op.SourceNodeId]=new List<ObjectId>{id};created.Add(id);
            var handles=new List<string>{id.Handle.ToString().ToUpperInvariant()};
            result.SymbolTable.RegisterEntities(op.SourceNodeId,"SphericalJoint",handles);
            result.RollbackLedger.RecordEntities(op.OpId,op.SourceNodeId,handles);
            result.CreatedStructureCount++;result.CreatedEntityCount++;
        }

        private static void ExecuteWeldedGrating(Database db,CreateWeldedGratingOp op,Dictionary<string,ObjectId> primary,
            Dictionary<string,List<ObjectId>> nodes,List<ObjectId> created,DslExecutionResult result,DslPlacementTransform transform)
        {
            ObjectId id;
            using(var tr=db.TransactionManager.StartTransaction())
            {
                var bt=(BlockTable)tr.GetObject(db.BlockTableId,OpenMode.ForRead);
                var ms=(BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace],OpenMode.ForWrite);
                var shift=new Vector3d(transform?.BaseOriginX??0,transform?.BaseOriginY??0,transform?.BaseOriginZ??0);
                using(var solid=DslWeldedGratingCad.Build(op,transform?.BaseRotationRad??0,shift))
                {
                    ApplyTrimToHost(tr,solid,op.Source.TrimToHost,primary);
                    solid.Color=Autodesk.AutoCAD.Colors.Color.FromRgb(180,194,201);
                    id=ms.AppendEntity(solid);tr.AddNewlyCreatedDBObject(solid,true);
                    DslWeldedGratingCad.Persist(tr,solid,op,transform?.BaseRotationRad??0,shift);
                    tr.Commit();
                }
            }
            primary[op.SourceNodeId]=id;nodes[op.SourceNodeId]=new List<ObjectId>{id};created.Add(id);
            var handles=new List<string>{id.Handle.ToString().ToUpperInvariant()};
            result.SymbolTable.RegisterEntities(op.SourceNodeId,"WeldedGratingPanel",handles);
            result.RollbackLedger.RecordEntities(op.OpId,op.SourceNodeId,handles);
            result.CreatedStructureCount++;result.CreatedEntityCount++;
        }

        private static void ExecuteProfileRevolution(Database db,CreateProfileRevolutionOp op,Dictionary<string,ObjectId> primary,
            Dictionary<string,List<ObjectId>> nodes,List<ObjectId> created,DslExecutionResult result,DslPlacementTransform transform)
        {
            ObjectId id;
            using(var tr=db.TransactionManager.StartTransaction())
            {
                var bt=(BlockTable)tr.GetObject(db.BlockTableId,OpenMode.ForRead);
                var ms=(BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace],OpenMode.ForWrite);
                var shift=new Vector3d(transform?.BaseOriginX??0,transform?.BaseOriginY??0,transform?.BaseOriginZ??0);
                using(var solid=DslProfileRevolutionCad.Build(op,transform?.BaseRotationRad??0,shift))
                {
                    ApplyTrimToHost(tr,solid,op.Source.TrimToHost,primary);
                    solid.Color=Autodesk.AutoCAD.Colors.Color.FromRgb(110,143,178);
                    id=ms.AppendEntity(solid);tr.AddNewlyCreatedDBObject(solid,true);
                    DslProfileRevolutionCad.Persist(tr,solid,op,transform?.BaseRotationRad??0,shift);
                    tr.Commit();
                }
            }
            primary[op.SourceNodeId]=id;nodes[op.SourceNodeId]=new List<ObjectId>{id};created.Add(id);
            var handles=new List<string>{id.Handle.ToString().ToUpperInvariant()};
            result.SymbolTable.RegisterEntities(op.SourceNodeId,"ProfileRevolution",handles);
            result.RollbackLedger.RecordEntities(op.OpId,op.SourceNodeId,handles);
            result.CreatedStructureCount++;result.CreatedEntityCount++;
        }

        private static void ExecuteClippedSteelStock(Database db,CreateClippedSteelStockOp op,Dictionary<string,ObjectId> primary,
            Dictionary<string,List<ObjectId>> nodes,List<ObjectId> created,DslExecutionResult result,DslPlacementTransform transform)
        {
            ObjectId id;
            using(var tr=db.TransactionManager.StartTransaction())
            {
                var bt=(BlockTable)tr.GetObject(db.BlockTableId,OpenMode.ForRead);
                var ms=(BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace],OpenMode.ForWrite);
                var shift=new Vector3d(transform?.BaseOriginX??0,transform?.BaseOriginY??0,transform?.BaseOriginZ??0);
                var yaw=transform?.BaseRotationRad??0;
                using(var solid=DslClippedSteelStockCad.Build(op,yaw,shift))
                {
                    ApplyTrimToHost(tr,solid,op.Source.TrimToHost,primary);
                    solid.Color=Autodesk.AutoCAD.Colors.Color.FromRgb(115,148,171);
                    id=ms.AppendEntity(solid);tr.AddNewlyCreatedDBObject(solid,true);
                    DslClippedSteelStockCad.Persist(tr,solid,op,yaw,shift);tr.Commit();
                }
            }
            primary[op.SourceNodeId]=id;nodes[op.SourceNodeId]=new List<ObjectId>{id};created.Add(id);
            var handles=new List<string>{id.Handle.ToString().ToUpperInvariant()};
            result.SymbolTable.RegisterEntities(op.SourceNodeId,"ClippedSteelStock",handles);
            result.RollbackLedger.RecordEntities(op.OpId,op.SourceNodeId,handles);
            result.CreatedStructureCount++;result.CreatedEntityCount++;
        }

        private static void ExecuteCircularTubePath(Database db,CreateCircularTubePathOp op,Dictionary<string,ObjectId> primary,
            Dictionary<string,List<ObjectId>> nodes,List<ObjectId> created,DslExecutionResult result,DslPlacementTransform transform)
        {
            ObjectId id;
            using(var tr=db.TransactionManager.StartTransaction())
            {
                var bt=(BlockTable)tr.GetObject(db.BlockTableId,OpenMode.ForRead);
                var ms=(BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace],OpenMode.ForWrite);
                var shift=new Vector3d(transform?.BaseOriginX??0,transform?.BaseOriginY??0,transform?.BaseOriginZ??0);
                var yaw=transform?.BaseRotationRad??0;
                using(var solid=DslCircularTubePathCad.Build(op,yaw,shift))
                {
                    ApplyTrimToHost(tr,solid,op.Source.TrimToHost,primary);
                    solid.Color=Autodesk.AutoCAD.Colors.Color.FromRgb(209,173,90);
                    id=ms.AppendEntity(solid);tr.AddNewlyCreatedDBObject(solid,true);
                    DslCircularTubePathCad.Persist(tr,solid,op,yaw,shift);tr.Commit();
                }
            }
            primary[op.SourceNodeId]=id;nodes[op.SourceNodeId]=new List<ObjectId>{id};created.Add(id);
            var handles=new List<string>{id.Handle.ToString().ToUpperInvariant()};
            result.SymbolTable.RegisterEntities(op.SourceNodeId,"CircularTubePath",handles);
            result.RollbackLedger.RecordEntities(op.OpId,op.SourceNodeId,handles);
            result.CreatedStructureCount++;result.CreatedEntityCount++;
        }

        private static void ExecuteProfileExtrusion(Database db,CreateProfileExtrusionOp op,Dictionary<string,ObjectId> primary,
            Dictionary<string,List<ObjectId>> nodes,List<ObjectId> created,DslExecutionResult result,DslPlacementTransform transform)
        {
            ObjectId id;
            using(var tr=db.TransactionManager.StartTransaction())
            {
                var bt=(BlockTable)tr.GetObject(db.BlockTableId,OpenMode.ForRead);
                var ms=(BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace],OpenMode.ForWrite);
                var solid=DslProfileExtrusionCad.Build(op,transform?.BaseRotationRad??0,
                    new Vector3d(transform?.BaseOriginX??0,transform?.BaseOriginY??0,transform?.BaseOriginZ??0));
                using(solid)
                {
                    foreach(string target in op.Spec.SphereFitAgainst??new List<string>())
                    {
                        if(!primary.TryGetValue(target,out var targetId)||!(tr.GetObject(targetId,OpenMode.ForRead) is Solid3d sphere)||
                            !DslSphericalJointCad.TryRead(tr,sphere,out var fit))
                            throw new InvalidOperationException("Sphere fit target is not an actual persisted spherical joint.");
                        DslSphericalJointCad.CopeAgainstEnvelope(solid,fit);
                    }
                    foreach(string target in (op.Spec.TrimAgainst??new List<string>()).Concat(op.Spec.TrimTubeOuterEnvelopeAgainst??new List<string>()).Concat(op.Source.TrimToHost??new List<string>()).Distinct(StringComparer.OrdinalIgnoreCase))
                    {
                        if(!primary.TryGetValue(target,out var targetId)||!(tr.GetObject(targetId,OpenMode.ForRead) is Solid3d tool))
                            throw new InvalidOperationException("Explicit trim target is not one actual solid: "+target);
                        if(op.Spec.TrimTubeOuterEnvelopeAgainst?.Contains(target,StringComparer.OrdinalIgnoreCase)==true)
                        {
                            if(!DslCircularTubePathCad.TryRead(tr,tool,out var sourceTube))throw new InvalidOperationException("Source tube envelope requires a prior exact path.");
                            DslCircularTubePathCad.CopeAgainstEnvelope(solid,DslCircularTubePath.Plan(sourceTube));
                        }
                        else if(solid.CheckInterference(tool))
                        {using(var clone=(Solid3d)tool.Clone())solid.BooleanOperation(BooleanOperationType.BoolSubtract,clone);}
                    }
                    double volume=solid.MassProperties.Volume;
                    if(double.IsNaN(volume)||double.IsInfinity(volume)||volume<=0||volume-op.VolumeMm3>Math.Max(.02,op.VolumeMm3*1e-7))
                        throw new InvalidOperationException("Explicit trim did not preserve valid positive remaining stock.");
                    if((op.Spec.ClipPlanes?.Count??0)>0||(op.Spec.TransverseBores?.Count??0)>0||
                        (op.Spec.TrimAgainst?.Count??0)>0||(op.Spec.TrimTubeOuterEnvelopeAgainst?.Count??0)>0||(op.Spec.SphereFitAgainst?.Count??0)>0)
                    {
                        // Separate only a disposable clone to test root topology;
                        // never select one returned fragment, never modify source.
                        using(var clone=(Solid3d)solid.Clone())
                        {
                            var separate=clone.SeparateBody();
                            try
                            {
                                if(separate!=null&&separate.Length>0)
                                    throw new InvalidOperationException("Explicit independent stock has disconnected remaining volumes.");
                            }
                            finally{if(separate!=null)foreach(var extra in separate)extra?.Dispose();}
                        }
                    }
                    byte[] rgb;
                    switch(op.Spec.Role)
                    {
                        case "column":rgb=new byte[]{110,143,178};break;
                        case "beam":rgb=new byte[]{107,138,168};break;
                        case "plate":rgb=new byte[]{184,196,212};break;
                        case "fastener":rgb=new byte[]{148,140,125};break;
                        default:rgb=new byte[]{145,170,191};break;
                    }
                    solid.Color=Autodesk.AutoCAD.Colors.Color.FromRgb(rgb[0],rgb[1],rgb[2]);
                    id=ms.AppendEntity(solid);tr.AddNewlyCreatedDBObject(solid,true);
                    DslProfileExtrusionCad.Persist(tr,solid,op,transform?.BaseRotationRad??0,
                        new Vector3d(transform?.BaseOriginX??0,transform?.BaseOriginY??0,transform?.BaseOriginZ??0));
                    tr.Commit();
                }
            }
            primary[op.SourceNodeId]=id;nodes[op.SourceNodeId]=new List<ObjectId>{id};created.Add(id);
            var handles=new List<string>{id.Handle.ToString().ToUpperInvariant()};
            result.SymbolTable.RegisterEntities(op.SourceNodeId,"ProfileExtrusion",handles);
            result.RollbackLedger.RecordEntities(op.OpId,op.SourceNodeId,handles);
            result.CreatedStructureCount++;result.CreatedEntityCount++;
        }

        private static void ExecuteThroughBolt(Database db,CreateThroughBoltOp op,Dictionary<string,ObjectId> primary,
            Dictionary<string,List<ObjectId>> nodes,List<ObjectId> created,DslExecutionResult result,DslPlacementTransform transform)
        {
            var ids=DslThroughBoltCad.Build(db,op,nodes,transform);
            primary[op.SourceNodeId]=ids[0];nodes[op.SourceNodeId]=ids;created.AddRange(ids);
            var handles=ids.Select(id=>id.Handle.ToString().ToUpperInvariant()).ToList();
            result.SymbolTable.RegisterEntities(op.SourceNodeId,"ThroughBolt",handles);
            result.RollbackLedger.RecordEntities(op.OpId,op.SourceNodeId,handles);
            result.CreatedConnectionCount++;result.CreatedEntityCount+=ids.Count;
        }

        private static void ExecuteCreateConnection(
            Database db,
            CreateConnectionOp op,
            Dictionary<string, ObjectId> primaryObjectIds,
            Dictionary<string, List<ObjectId>> nodeObjectIds,
            List<ObjectId> createdObjectIds,
            DslExecutionResult result,
            DslPlacementTransform transform)
        {
            // 运行期符号表句柄注入：优先从 ObjectId 符号表取上游构件 Handle，兜底走无头符号表
            string mainHandle = ResolveHandle(op.MainRefNodeId, primaryObjectIds, result.SymbolTable);
            string secondaryHandle = ResolveHandle(op.SecondaryRefNodeId, primaryObjectIds, result.SymbolTable);

            ConnectionCalculationResult calc = ConnectionCalculationService.Calculate(op.DesignInput);
            double ox = op.Origin.X, oy = op.Origin.Y, oz = op.Origin.Z;
            Vector3d mainAxis = ToUnitVector(op.MainAxis, Vector3d.ZAxis);
            Vector3d secAxis = ToUnitVector(op.SecondaryAxis, Vector3d.XAxis);
            if (transform != null)
            {
                TransformPoint(ox, oy, oz, transform, out ox, out oy, out oz);
                mainAxis = RotateVectorZ(mainAxis, transform.BaseRotationRad);
                secAxis = RotateVectorZ(secAxis, transform.BaseRotationRad);
            }
            Point3d origin = new Point3d(ox, oy, oz);

            StoredConnectionRecord stored;
            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                BlockTable bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                BlockTableRecord ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForWrite);

                stored = Connection3DSolidBuilder.BuildAndPersistConnectionGroup(
                    db,
                    tr,
                    ms,
                    origin,
                    mainAxis,
                    secAxis,
                    op.DesignInput,
                    calc,
                    mainHandle,
                    secondaryHandle,
                    string.Empty);

                tr.Commit();
            }

            var ids = stored?.MemberEntityIds != null
                ? stored.MemberEntityIds.Where(id => !id.IsNull && !id.IsErased).ToList()
                : new List<ObjectId>();

            if (ids.Count == 0)
                throw new InvalidOperationException($"深化节点 {op.SourceNodeId}（{op.ConnectionType}）未生成任何三维实体。");

            primaryObjectIds[op.SourceNodeId] = ids[0];
            nodeObjectIds[op.SourceNodeId] = ids;
            createdObjectIds.AddRange(ids);

            List<string> handles = ids.Select(id => id.Handle.ToString().ToUpperInvariant()).ToList();
            result.SymbolTable.RegisterEntities(op.SourceNodeId, "Connection", handles, stored.GroupName);
            result.RollbackLedger.RecordConnectionGroup(op.OpId, op.SourceNodeId, stored.GroupName, handles);
            result.CreatedConnectionCount++;
            result.CreatedEntityCount += ids.Count;
        }

        private static void ExecuteAssignAssemblyGroup(
            Database db,
            AssignAssemblyGroupOp op,
            Dictionary<string, List<ObjectId>> nodeObjectIds,
            DslExecutionResult result,
            string uniqueSuffix)
        {
            var memberIds = new List<ObjectId>();
            if (op.MemberNodeIds != null)
            {
                for (int i = 0; i < op.MemberNodeIds.Count; i++)
                {
                    string nodeId = op.MemberNodeIds[i];
                    if (string.IsNullOrWhiteSpace(nodeId)) continue;
                    if (nodeObjectIds.TryGetValue(nodeId.Trim(), out List<ObjectId> ids))
                        memberIds.AddRange(ids);
                }
            }

            if (memberIds.Count == 0)
                throw new InvalidOperationException($"组合编组 {op.GroupName} 未解析到任何有效成员实体。");

            string groupName = string.IsNullOrEmpty(uniqueSuffix) ? op.GroupName : $"{op.GroupName}_{uniqueSuffix}";
            string groupId = Guid.NewGuid().ToString("N");
            int assigned = AssemblyGroupService.AssignGroup(db, memberIds, groupId, groupName);
            if (assigned <= 0)
                throw new InvalidOperationException($"组合编组 {groupName} 写入失败。");

            result.AssignedGroupCount++;
            result.RollbackLedger.RecordAssemblyGroup(op.OpId, op.SourceNodeId, groupName);
        }

        private static void TransformPoint(double x, double y, double z, DslPlacementTransform t, out double ox, out double oy, out double oz)
        {
            double cos = Math.Cos(t.BaseRotationRad);
            double sin = Math.Sin(t.BaseRotationRad);
            ox = t.BaseOriginX + x * cos - y * sin;
            oy = t.BaseOriginY + x * sin + y * cos;
            oz = t.BaseOriginZ + z;
        }

        private static Vector3d RotateVectorZ(Vector3d v, double angleRad)
        {
            if (Math.Abs(angleRad) < 1e-9) return v;
            double cos = Math.Cos(angleRad);
            double sin = Math.Sin(angleRad);
            return new Vector3d(v.X * cos - v.Y * sin, v.X * sin + v.Y * cos, v.Z).GetNormal();
        }

        /// <summary>在 NOD 中写入只读 SS_DSL_TRACE_V1 溯源字典，绝不修改既有实体 XData 格式。</summary>
        private static void WriteReadOnlyNodTrace(Database db, DslTraceRecord trace)
        {
            if (db == null || trace == null) return;
            List<string> rows = DslTraceSerializer.FormatNodRows(trace);
            if (rows.Count == 0) return;

            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                DBDictionary nod = (DBDictionary)tr.GetObject(db.NamedObjectsDictionaryId, OpenMode.ForRead);
                DBDictionary traceDict;
                if (nod.Contains(DslCommandNames.NodTraceDictionaryName))
                {
                    traceDict = (DBDictionary)tr.GetObject(nod.GetAt(DslCommandNames.NodTraceDictionaryName), OpenMode.ForWrite);
                }
                else
                {
                    nod.UpgradeOpen();
                    traceDict = new DBDictionary();
                    nod.SetAt(DslCommandNames.NodTraceDictionaryName, traceDict);
                    tr.AddNewlyCreatedDBObject(traceDict, true);
                }

                string entryKey = string.IsNullOrWhiteSpace(trace.PlanId)
                    ? Guid.NewGuid().ToString("N")
                    : trace.PlanId.Trim();

                if (traceDict.Contains(entryKey))
                    traceDict.Remove(entryKey);

                var xrec = new Xrecord();
                var rb = new ResultBuffer();
                for (int i = 0; i < rows.Count; i++)
                    rb.Add(new TypedValue((int)DxfCode.Text, rows[i]));
                xrec.Data = rb;

                traceDict.SetAt(entryKey, xrec);
                tr.AddNewlyCreatedDBObject(xrec, true);
                tr.Commit();
            }
        }

        /// <summary>事务失败时按 LIFO 逆序完整回滚本次会话创建的实体与轴网。</summary>
        private static void RollbackCommittedResources(
            Database db,
            List<ObjectId> createdObjectIds,
            List<string> createdGridIds,
            DslExecutionResult result)
        {
            try
            {
                using (Transaction tr = db.TransactionManager.StartTransaction())
                {
                    // 1. 按 LIFO 逆序擦除所有直接创建的构件与节点实体
                    for (int i = createdObjectIds.Count - 1; i >= 0; i--)
                    {
                        ObjectId id = createdObjectIds[i];
                        if (id.IsNull || id.IsErased || !id.IsValid) continue;
                        try
                        {
                            DBObject obj = tr.GetObject(id, OpenMode.ForWrite, false);
                            if (obj != null && !obj.IsErased)
                                obj.Erase(true);
                        }
                        catch (Exception ex)
                        {
                            result.RollbackLedger.RollbackErrors.Add($"擦除实体 {id.Handle} 失败：{ex.Message}");
                        }
                    }

                    // 2. 清理本次新建的轴网及其关联托管图元与 NOD 账本
                    if (createdGridIds.Count > 0)
                    {
                        var gridIdSet = new HashSet<string>(createdGridIds, StringComparer.OrdinalIgnoreCase);
                        BlockTable bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                        BlockTableRecord ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForWrite);

                        foreach (ObjectId entId in ms)
                        {
                            if (entId.IsNull || entId.IsErased) continue;
                            DBObject obj = tr.GetObject(entId, OpenMode.ForRead);
                            if (obj == null) continue;

                            bool belongsToCreatedGrid = false;
                            if (AxisGridStorage.TryReadGridId(obj, out string gId) && gridIdSet.Contains(gId))
                                belongsToCreatedGrid = true;
                            else if (AxisGridStorage.TryReadSource(obj, out string srcGridId, out _) && gridIdSet.Contains(srcGridId))
                                belongsToCreatedGrid = true;
                            else if (AxisGridStorage.TryReadSourceV2(obj, out AxisGridSourceMetadata meta) &&
                                     meta != null && !string.IsNullOrWhiteSpace(meta.GridId) && gridIdSet.Contains(meta.GridId))
                                belongsToCreatedGrid = true;

                            if (belongsToCreatedGrid)
                            {
                                obj.UpgradeOpen();
                                obj.Erase(true);
                            }
                        }

                        for (int i = createdGridIds.Count - 1; i >= 0; i--)
                        {
                            string gid = createdGridIds[i];
                            var ledgerEntries = AxisGridStorage.ReadLedgerForGrid(tr, db, gid);
                            if (ledgerEntries.Count > 0)
                            {
                                AxisGridStorage.RemoveLedgerEntries(
                                    tr, db, gid, ledgerEntries.Select(e => e.SlotKey));
                            }
                        }
                    }

                    tr.Commit();
                }

                result.RolledBack = true;
                result.RollbackLedger.RolledBack = true;
                result.RollbackLedger.RollbackNotes.Add(
                    $"已按 LIFO 逆序回滚 {createdObjectIds.Count} 个实体及 {createdGridIds.Count} 套轴网。");
            }
            catch (Exception rbEx)
            {
                result.RollbackLedger.RollbackErrors.Add("回滚事务异常：" + rbEx.Message);
            }
        }

        private static string ResolveHandle(
            string nodeId,
            Dictionary<string, ObjectId> primaryObjectIds,
            DslExecutionSymbolTable symbolTable)
        {
            if (string.IsNullOrWhiteSpace(nodeId)) return string.Empty;
            string key = nodeId.Trim();
            if (primaryObjectIds.TryGetValue(key, out ObjectId id) && !id.IsNull)
                return id.Handle.ToString().ToUpperInvariant();
            return symbolTable.TryGetPrimaryHandle(key);
        }

        private static Vector3d ToUnitVector(double[] vec, Vector3d fallback)
        {
            if (vec == null || vec.Length != 3) return fallback;
            var v = new Vector3d(vec[0], vec[1], vec[2]);
            return v.Length > 1e-9 ? v.GetNormal() : fallback;
        }

        internal static SteelStructureParams MapBuildSpecToSteelStructureParams(DslStructureBuildSpec spec)
        {
            if (spec == null) return new SteelStructureParams();

            var p = new SteelStructureParams
            {
                Tag = spec.Tag ?? "ST-01",
                StructureType = spec.StructureType,
                Origin = new Point3d(spec.Origin.X, spec.Origin.Y, spec.Origin.Z),
                RotationRad = spec.Origin.RotationRad,
                Span = spec.Span,
                Length = spec.Length,
                Height = spec.Height,
                SubHeight = spec.SubHeight,
                BayCount = spec.BayCount,
                ColumnSection = spec.ColumnSection,
                BeamSection = spec.BeamSection,
                BraceSection = spec.BraceSection,
                Material = spec.Material,
                PlateThickness = spec.PlateThicknessMm > 0 ? spec.PlateThicknessMm : 12.0
            };

            if (Enum.TryParse(spec.SectionAlign ?? string.Empty, true, out SectionAlignment secAlign))
                p.SectionAlign = secAlign;
            if (Enum.TryParse(spec.SectionOrientation ?? string.Empty, true, out SectionPlacementOrientation secOrient))
                p.SectionOrientation = secOrient;
            p.SectionRollDeg = spec.SectionRollDeg;
            p.MemberMachining = spec.MemberMachining ?? string.Empty;
            p.MemberTaperEndDiameterMm=spec.MemberTaperEndDiameterMm;
            if (Enum.TryParse(spec.PlanAlign ?? string.Empty, true, out PlanBaselineAlignment planAlign))
                p.PlanAlign = planAlign;

            if (DslSemanticValidator.TryParseEnumStrict(spec.BaseType, out ColumnBaseType baseType))
                p.BaseType = baseType;
            if (DslSemanticValidator.TryParseEnumStrict(spec.StairLayout, out StairLayoutMode stairLayout))
                p.StairLayout = stairLayout;
            if (DslSemanticValidator.TryParseEnumStrict(spec.SupportRoot, out SupportRootType supportRoot))
                p.SupportRoot = supportRoot;
            if (DslSemanticValidator.TryParseEnumStrict(spec.PipeClamp, out PipeClampType pipeClamp))
                p.PipeClamp = pipeClamp;
            if (spec.PipeNominalDia.HasValue)
                p.PipeNominalDia = spec.PipeNominalDia.Value;
            if (spec.PipeCount.HasValue)
                p.PipeCount = spec.PipeCount.Value;

            p.ZoneBaysXText = spec.ZoneBaysXText ?? string.Empty;
            p.ZoneBaysYText = spec.ZoneBaysYText ?? string.Empty;
            p.RackTierCount = spec.RackTierCount;
            p.RackBaySpacingsText = spec.RackBaySpacingsText ?? string.Empty;
            if (Enum.TryParse(spec.RackBraceMode ?? string.Empty, true, out RackBraceMode rackBraceMode) &&
                Enum.IsDefined(typeof(RackBraceMode), rackBraceMode))
                p.RackBraceMode = rackBraceMode;
            p.PipeSpecsText = spec.PipeSpecsText ?? string.Empty;
            p.PipeSpacingsText = spec.PipeSpacingsText ?? string.Empty;

            if (spec.EndPointOffsetZ.HasValue) p.EndPointOffsetZ = spec.EndPointOffsetZ.Value;
            p.StartCutYawDeg = spec.StartCutYawDeg ?? 0.0;
            p.StartCutPitchDeg = spec.StartCutPitchDeg ?? 0.0;
            p.EndCutYawDeg = spec.EndCutYawDeg ?? 0.0;
            p.EndCutPitchDeg = spec.EndCutPitchDeg ?? 0.0;
            if (spec.SupportInverted.HasValue) p.SupportInverted = spec.SupportInverted.Value;
            if (spec.SkipStartPost.HasValue) p.SkipStartPost = spec.SkipStartPost.Value;
            if (spec.StairTurnLeft.HasValue) p.StairTurnLeft = spec.StairTurnLeft.Value;
            if (spec.StairWellGap.HasValue) p.StairWellGap = spec.StairWellGap.Value;
            if (spec.SpiralStepCount.HasValue) p.SpiralStepCount = spec.SpiralStepCount.Value;
            if (spec.SpiralTreadMode != null) p.SpiralTreadMode = spec.SpiralTreadMode;
            if (spec.SpiralTreadDepth.HasValue) p.SpiralTreadDepth = spec.SpiralTreadDepth.Value;
            if (spec.SpiralTreadThickness.HasValue) p.SpiralTreadThickness = spec.SpiralTreadThickness.Value;
            if (spec.SpiralTreadLipHeight.HasValue) p.SpiralTreadLipHeight = spec.SpiralTreadLipHeight.Value;
            if (spec.SpiralAngleLeg.HasValue) p.SpiralAngleLeg = spec.SpiralAngleLeg.Value;
            if (spec.SpiralAngleThickness.HasValue) p.SpiralAngleThickness = spec.SpiralAngleThickness.Value;

            if (DslSemanticValidator.TryParseEnumStrict(spec.PlateShapeMode, out SteelPlateShapeMode pShape))
                p.PlateShapeMode = pShape;
            if (DslSemanticValidator.TryParseEnumStrict(spec.PlateOrientation, out SteelPlateOrientation pOrient))
                p.PlateOrientation = pOrient;
            if (DslSemanticValidator.TryParseEnumStrict(spec.PlateSurfaceType, out SteelPlateSurfaceType pSurf))
                p.PlateSurfaceType = pSurf;
            if (!string.IsNullOrWhiteSpace(spec.PlateContourSerialized))
                p.PlateContourSerialized = spec.PlateContourSerialized.Trim();
            if (spec.PlateBoltEnabled.HasValue) p.PlateBoltEnabled = spec.PlateBoltEnabled.Value;
            if (spec.PlateBoltRows.HasValue) p.PlateBoltRows = spec.PlateBoltRows.Value;
            if (spec.PlateBoltColumns.HasValue) p.PlateBoltColumns = spec.PlateBoltColumns.Value;
            if (spec.PlateBoltDiameter.HasValue) p.PlateBoltDiameter = spec.PlateBoltDiameter.Value;
            if (spec.PlateBoltLength.HasValue) p.PlateBoltLength = spec.PlateBoltLength.Value;
            if (!string.IsNullOrWhiteSpace(spec.PlateBoltDesignation)) p.PlateBoltDesignation = spec.PlateBoltDesignation.Trim();
            if (!string.IsNullOrWhiteSpace(spec.PlateBoltGrade)) p.PlateBoltGrade = spec.PlateBoltGrade.Trim();
            if (spec.PlateBoltEdgeMargin.HasValue) p.PlateBoltEdgeMargin = spec.PlateBoltEdgeMargin.Value;
            if (spec.BasePlateThickness.HasValue) p.BasePlateThickness = spec.BasePlateThickness.Value;
            if (spec.BasePlateMargin.HasValue) p.BasePlateMargin = spec.BasePlateMargin.Value;
            if (spec.BaseStiffenerHeight.HasValue) p.BaseStiffenerHeight = spec.BaseStiffenerHeight.Value;
            if (spec.AnchorBoltDia.HasValue) p.AnchorBoltDia = spec.AnchorBoltDia.Value;
            if (spec.AnchorBoltCount.HasValue) p.AnchorBoltCount = spec.AnchorBoltCount.Value;
            if (spec.PedestalWidth.HasValue) p.PedestalWidth = spec.PedestalWidth.Value;
            if (spec.PedestalLength.HasValue) p.PedestalLength = spec.PedestalLength.Value;
            if (spec.PedestalDepth.HasValue) p.PedestalDepth = spec.PedestalDepth.Value;
            if (spec.PlateBottomWidth.HasValue) p.PlateBottomWidth = spec.PlateBottomWidth.Value;
            if (spec.PlateBottomLength.HasValue) p.PlateBottomLength = spec.PlateBottomLength.Value;
            if (spec.PlateWeirNotchWidth.HasValue) p.PlateWeirNotchWidth = spec.PlateWeirNotchWidth.Value;
            if (spec.PlateWeirNotchDepth.HasValue) p.PlateWeirNotchDepth = spec.PlateWeirNotchDepth.Value;
            if (spec.PlateWeirNotchCount.HasValue) p.PlateWeirNotchCount = spec.PlateWeirNotchCount.Value;

            return p;
        }
    }
}

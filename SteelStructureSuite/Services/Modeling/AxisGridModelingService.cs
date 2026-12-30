using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Services.Catalog;

namespace SteelStructureSuite.Services.Modeling
{
    /// <summary>轴网一键建模/同步结果统计。</summary>
    public sealed class AxisGridModelingResult
    {
        public int Created { get; set; }
        public int UpdatedInPlace { get; set; }
        public int ErasedManaged { get; set; }
        public int SkippedDetached { get; set; }
        public int ReconciledBraces { get; set; }
        public int ReconciledConnections { get; set; }
        public List<string> Notes { get; } = new List<string>();

        public void MergeFrom(AxisGridModelingResult other)
        {
            if (other == null) return;
            Created += other.Created;
            UpdatedInPlace += other.UpdatedInPlace;
            ErasedManaged += other.ErasedManaged;
            SkippedDetached += other.SkippedDetached;
            ReconciledBraces += other.ReconciledBraces;
            ReconciledConnections += other.ReconciledConnections;
            Notes.AddRange(other.Notes);
        }
    }

    /// <summary>
    /// 轴网托管联动与快速结构建模服务：
    /// 支持按轴网一键生成并原位同步钢柱、主次钢梁、钢平台（含护栏）与柱间斜撑，
    /// 通过 NOD 账本与 V2 扩展字典实现句柄保留的原位更新、安全收缩擦除及 Detached 保护。
    /// </summary>
    public static class AxisGridModelingService
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        // ==================== 1. 轴网生柱 ====================

        public static AxisGridModelingResult GenerateColumns(
            Document doc,
            AxisGridParams gridParams,
            string gridId,
            AxisGridColumnOptions options,
            bool preserveExistingMemberSections = false)
        {
            var result = new AxisGridModelingResult();
            if (doc == null || gridParams == null || string.IsNullOrWhiteSpace(gridId)) return result;
            options = options ?? new AxisGridColumnOptions();

            Database db = doc.Database;
            List<PlannedGridColumn> planned = AxisGridModelingPlanner.PlanColumns(gridParams, options);
            string optionsSnapshot = EncodeColumnOptions(options);

            List<AxisGridExistingSlot> existingSlots = CollectExistingSlots(
                db, gridId, new[] { AxisGridMemberKind.Column });

            AxisGridReconcilePlan<PlannedGridColumn> diff = AxisGridReconcilePlanner.PlanDiff(
                existingSlots, planned, c => c.SlotKey);

            result.SkippedDetached = diff.SkippedDetached.Count;

            var updatedColumnIds = new List<ObjectId>();

            using (DocumentLock dl = doc.LockDocument())
            {
                // 1) 原位更新（保留实体 Handle，供关联斜撑与节点持续引用）
                foreach (AxisGridSlotMatch<PlannedGridColumn> match in diff.ToUpdateInPlace)
                {
                    if (!BraceDataStorage.TryResolveHandleObjectId(db, match.Existing.HandleHex, out ObjectId oid))
                    {
                        // 句柄已失效，转为新建
                        CreateColumnEntity(db, gridId, match.Desired, options, optionsSnapshot, result);
                        continue;
                    }

                    SteelStructureParams newParams = BuildColumnParams(match.Desired, options);
                    using (Transaction tr = db.TransactionManager.StartTransaction())
                    {
                        if (tr.GetObject(oid, OpenMode.ForRead, false) is Entity existingEnt &&
                            SteelDataStorage.TryReadParams(existingEnt, out SteelStructureParams oldParams) &&
                            oldParams != null)
                        {
                            // 保留既有柱脚配置；同步模式下同时保留用户单独修改过的单柱截面
                            newParams.BaseType = oldParams.BaseType;
                            newParams.BasePlateThickness = oldParams.BasePlateThickness;
                            newParams.BasePlateMargin = oldParams.BasePlateMargin;
                            newParams.BaseStiffenerHeight = oldParams.BaseStiffenerHeight;
                            newParams.AnchorBoltDia = oldParams.AnchorBoltDia;
                            newParams.AnchorBoltCount = oldParams.AnchorBoltCount;
                            newParams.PedestalWidth = oldParams.PedestalWidth;
                            newParams.PedestalLength = oldParams.PedestalLength;
                            newParams.PedestalDepth = oldParams.PedestalDepth;
                            if (preserveExistingMemberSections && !string.IsNullOrWhiteSpace(oldParams.ColumnSection))
                            {
                                newParams.ColumnSection = oldParams.ColumnSection;
                                newParams.BeamSection = oldParams.ColumnSection;
                            }
                        }
                        tr.Commit();
                    }

                    if (UpdateSolidInPlace(db, oid, newParams, gridId, AxisGridMemberKind.Column, match.Desired.SlotKey, optionsSnapshot))
                    {
                        result.UpdatedInPlace++;
                        updatedColumnIds.Add(oid);
                    }
                }

                // 2) 新建缺失槽位
                foreach (PlannedGridColumn col in diff.ToCreate)
                {
                    CreateColumnEntity(db, gridId, col, options, optionsSnapshot, result);
                }

                // 3) 仅擦除确认为 Managed 的多余槽位
                EraseManagedSlots(db, gridId, diff.ToEraseManaged, result);
            }

            // 4) 触发关联斜撑与深化节点联动刷新
            foreach (ObjectId colId in updatedColumnIds)
            {
                var (braces, conns) = LinkageReconcileService.ReconcileAfterMemberUpdated(db, colId);
                result.ReconciledBraces += braces;
                result.ReconciledConnections += conns;
            }

            return result;
        }

        private static void CreateColumnEntity(
            Database db,
            string gridId,
            PlannedGridColumn col,
            AxisGridColumnOptions options,
            string optionsSnapshot,
            AxisGridModelingResult result)
        {
            SteelStructureParams p = BuildColumnParams(col, options);
            ObjectId newId = SteelStructureBuilder.AppendToCurrentDatabase(db, p);
            if (newId.IsNull) return;

            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                if (tr.GetObject(newId, OpenMode.ForWrite, false) is Entity ent)
                {
                    AxisGridStorage.WriteSourceV2(tr, ent, new AxisGridSourceMetadata
                    {
                        GridId = gridId,
                        Kind = AxisGridMemberKind.Column,
                        SlotKey = col.SlotKey,
                        Ownership = AxisGridMemberOwnership.Managed,
                        OptionsSnapshot = optionsSnapshot
                    });
                    AxisGridStorage.UpsertLedgerEntry(tr, db, gridId, col.SlotKey, ent.Handle.ToString(), AxisGridMemberKind.Column);
                }
                tr.Commit();
            }

            result.Created++;
        }

        private static SteelStructureParams BuildColumnParams(PlannedGridColumn col, AxisGridColumnOptions options)
        {
            return new SteelStructureParams
            {
                StructureType = ParametricStructureType.SteelColumn,
                Tag = col.RoleTag,
                ColumnSection = col.SectionName,
                BeamSection = col.SectionName,
                Material = string.IsNullOrWhiteSpace(options.Material) ? "Q355B" : options.Material.Trim(),
                Origin = ToPoint3d(col.BasePoint),
                Height = Math.Max(200.0, col.Height),
                LockBaseElevation = false
            };
        }

        // ==================== 2. 轴网生梁（含坡度、次梁与贴面平切） ====================

        public static AxisGridModelingResult GenerateBeams(
            Document doc,
            AxisGridParams gridParams,
            string gridId,
            AxisGridBeamOptions options,
            bool preserveExistingMemberSections = false)
        {
            var result = new AxisGridModelingResult();
            if (doc == null || gridParams == null || string.IsNullOrWhiteSpace(gridId)) return result;
            options = options ?? new AxisGridBeamOptions();

            Database db = doc.Database;
            List<PlannedGridBeam> planned = AxisGridModelingPlanner.PlanBeams(gridParams, options);
            string optionsSnapshot = EncodeBeamOptions(options);

            var targetKinds = new List<AxisGridMemberKind>();
            if (options.Direction == AxisGridBeamDirection.XOnly || options.Direction == AxisGridBeamDirection.Both)
                targetKinds.Add(AxisGridMemberKind.BeamX);
            if (options.Direction == AxisGridBeamDirection.YOnly || options.Direction == AxisGridBeamDirection.Both)
                targetKinds.Add(AxisGridMemberKind.BeamY);
            if (options.IncludeSecondaryBeams)
                targetKinds.Add(AxisGridMemberKind.SecondaryBeam);

            List<AxisGridExistingSlot> existingSlots = CollectExistingSlots(db, gridId, targetKinds);
            AxisGridReconcilePlan<PlannedGridBeam> diff = AxisGridReconcilePlanner.PlanDiff(
                existingSlots, planned, b => b.SlotKey);

            result.SkippedDetached = diff.SkippedDetached.Count;

            // 预加载轴网立柱快照用于梁端贴面平切
            Dictionary<string, ColumnTrimSnapshot> colSnapshots = options.AutoFlushTrimToColumns
                ? LoadColumnTrimSnapshots(db, gridId)
                : new Dictionary<string, ColumnTrimSnapshot>(StringComparer.OrdinalIgnoreCase);

            var updatedBeamIds = new List<ObjectId>();

            using (DocumentLock dl = doc.LockDocument())
            {
                foreach (AxisGridSlotMatch<PlannedGridBeam> match in diff.ToUpdateInPlace)
                {
                    if (!BraceDataStorage.TryResolveHandleObjectId(db, match.Existing.HandleHex, out ObjectId oid))
                    {
                        CreateBeamEntity(db, gridId, match.Desired, options, optionsSnapshot, colSnapshots, result);
                        continue;
                    }

                    SteelStructureParams newParams = BuildBeamParams(match.Desired, options);
                    if (preserveExistingMemberSections)
                    {
                        using (Transaction tr = db.TransactionManager.StartTransaction())
                        {
                            if (tr.GetObject(oid, OpenMode.ForRead, false) is Entity ent &&
                                SteelDataStorage.TryReadParams(ent, out SteelStructureParams oldParams) &&
                                oldParams != null &&
                                !string.IsNullOrWhiteSpace(oldParams.BeamSection))
                            {
                                newParams.ColumnSection = oldParams.BeamSection;
                                newParams.BeamSection = oldParams.BeamSection;
                            }
                            tr.Commit();
                        }
                    }

                    AxisGridMemberKind kind = ResolveBeamKind(match.Desired);
                    if (UpdateSolidInPlace(db, oid, newParams, gridId, kind, match.Desired.SlotKey, optionsSnapshot))
                    {
                        if (options.AutoFlushTrimToColumns && !match.Desired.IsSecondary)
                        {
                            TryApplyBeamFlushTrims(db, oid, newParams, match.Desired, colSnapshots);
                        }
                        result.UpdatedInPlace++;
                        updatedBeamIds.Add(oid);
                    }
                }

                foreach (PlannedGridBeam beam in diff.ToCreate)
                {
                    CreateBeamEntity(db, gridId, beam, options, optionsSnapshot, colSnapshots, result);
                }

                EraseManagedSlots(db, gridId, diff.ToEraseManaged, result);
            }

            foreach (ObjectId beamId in updatedBeamIds)
            {
                var (braces, conns) = LinkageReconcileService.ReconcileAfterMemberUpdated(db, beamId);
                result.ReconciledBraces += braces;
                result.ReconciledConnections += conns;
            }

            return result;
        }

        private static void CreateBeamEntity(
            Database db,
            string gridId,
            PlannedGridBeam beam,
            AxisGridBeamOptions options,
            string optionsSnapshot,
            Dictionary<string, ColumnTrimSnapshot> colSnapshots,
            AxisGridModelingResult result)
        {
            SteelStructureParams p = BuildBeamParams(beam, options);
            if (p.Span < 50.0) return;

            ObjectId newId = SteelStructureBuilder.AppendToCurrentDatabase(db, p);
            if (newId.IsNull) return;

            AxisGridMemberKind kind = ResolveBeamKind(beam);
            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                if (tr.GetObject(newId, OpenMode.ForWrite, false) is Entity ent)
                {
                    AxisGridStorage.WriteSourceV2(tr, ent, new AxisGridSourceMetadata
                    {
                        GridId = gridId,
                        Kind = kind,
                        SlotKey = beam.SlotKey,
                        Ownership = AxisGridMemberOwnership.Managed,
                        OptionsSnapshot = optionsSnapshot
                    });
                    AxisGridStorage.UpsertLedgerEntry(tr, db, gridId, beam.SlotKey, ent.Handle.ToString(), kind);
                }
                tr.Commit();
            }

            if (options.AutoFlushTrimToColumns && !beam.IsSecondary)
            {
                TryApplyBeamFlushTrims(db, newId, p, beam, colSnapshots);
            }

            result.Created++;
        }

        private static AxisGridMemberKind ResolveBeamKind(PlannedGridBeam beam)
        {
            if (beam.IsSecondary) return AxisGridMemberKind.SecondaryBeam;
            return string.Equals(beam.Direction, "Y", StringComparison.OrdinalIgnoreCase)
                ? AxisGridMemberKind.BeamY
                : AxisGridMemberKind.BeamX;
        }

        private static SteelStructureParams BuildBeamParams(PlannedGridBeam beam, AxisGridBeamOptions options)
        {
            double dx = beam.EndPoint.X - beam.StartPoint.X;
            double dy = beam.EndPoint.Y - beam.StartPoint.Y;
            double dz = beam.EndPoint.Z - beam.StartPoint.Z;
            double horizLen = Math.Sqrt(dx * dx + dy * dy);

            return new SteelStructureParams
            {
                StructureType = ParametricStructureType.LinearSteelMember,
                Tag = beam.Tag,
                ColumnSection = beam.SectionName,
                BeamSection = beam.SectionName,
                BraceSection = beam.SectionName,
                Material = string.IsNullOrWhiteSpace(options.Material) ? "Q355B" : options.Material.Trim(),
                Origin = ToPoint3d(beam.StartPoint),
                Span = Math.Round(Math.Max(50.0, horizLen), 2),
                RotationRad = Math.Atan2(dy, dx),
                EndPointOffsetZ = Math.Round(dz, 2),
                SectionAlign = SectionAlignment.Top,
                LockBaseElevation = false
            };
        }

        private sealed class ColumnTrimSnapshot
        {
            public string HandleHex { get; set; }
            public SteelStructureBuilder.SolidMemberPart Part { get; set; }
        }

        private static Dictionary<string, ColumnTrimSnapshot> LoadColumnTrimSnapshots(Database db, string gridId)
        {
            var map = new Dictionary<string, ColumnTrimSnapshot>(StringComparer.OrdinalIgnoreCase);
            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                List<AxisGridLedgerEntry> ledger = AxisGridStorage.ReadLedgerForGrid(tr, db, gridId);
                foreach (AxisGridLedgerEntry entry in ledger)
                {
                    if (entry.Kind != AxisGridMemberKind.Column) continue;
                    if (!BraceDataStorage.TryResolveHandleObjectId(db, entry.HandleHex, out ObjectId cid)) continue;
                    if (!(tr.GetObject(cid, OpenMode.ForRead, false) is Entity ent)) continue;
                    if (!SteelDataStorage.TryReadParams(ent, out SteelStructureParams cp) || cp == null) continue;

                    SectionProfile prof = SectionCatalogService.GetByName(cp.ColumnSection);
                    if (prof == null) continue;

                    map[entry.SlotKey] = new ColumnTrimSnapshot
                    {
                        HandleHex = entry.HandleHex,
                        Part = new SteelStructureBuilder.SolidMemberPart
                        {
                            RoleName = "立柱",
                            Section = prof,
                            StartPt = cp.Origin,
                            EndPt = cp.Origin + new Vector3d(0, 0, Math.Max(200.0, cp.Height))
                        }
                    };
                }
                tr.Commit();
            }
            return map;
        }

        private static ColumnTrimSnapshot FindColumnSnapshot(
            Dictionary<string, ColumnTrimSnapshot> map, string preferredSlotKey)
        {
            if (map == null || string.IsNullOrWhiteSpace(preferredSlotKey)) return null;
            if (map.TryGetValue(preferredSlotKey, out ColumnTrimSnapshot snap)) return snap;

            // 回退匹配贯通整柱 L=0
            int idx = preferredSlotKey.LastIndexOf("|L=", StringComparison.OrdinalIgnoreCase);
            if (idx > 0)
            {
                string wholeKey = preferredSlotKey.Substring(0, idx) + "|L=0";
                if (map.TryGetValue(wholeKey, out snap)) return snap;
            }
            return null;
        }

        private static void TryApplyBeamFlushTrims(
            Database db,
            ObjectId beamId,
            SteelStructureParams bp,
            PlannedGridBeam beam,
            Dictionary<string, ColumnTrimSnapshot> colSnapshots)
        {
            ColumnTrimSnapshot colStart = FindColumnSnapshot(colSnapshots, beam.StartColumnSlotKey);
            ColumnTrimSnapshot colEnd = FindColumnSnapshot(colSnapshots, beam.EndColumnSlotKey);
            if (colStart == null && colEnd == null) return;

            SectionProfile beamSec = SectionCatalogService.GetByName(beam.SectionName);
            if (beamSec == null) return;

            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                if (tr.GetObject(beamId, OpenMode.ForWrite, false) is Solid3d beamSolid)
                {
                    var proxy = new SteelStructureBuilder.SolidMemberPart
                    {
                        Solid = beamSolid.Clone() as Solid3d,
                        RoleName = "横梁",
                        Section = beamSec,
                        StartPt = ToPoint3d(beam.StartPoint),
                        EndPt = ToPoint3d(beam.EndPoint)
                    };

                    if (proxy.Solid != null)
                    {
                        bool hasTrim = false;
                        if (colStart != null && SteelJointService.TryPlanFlushTrim(
                            proxy, colStart.Part, 0.0,
                            out bool tStartA, out Point3d ptA, out Vector3d nA, out double extA))
                        {
                            bp.SetTrimRecordForEnd(new MemberTrimRecord
                            {
                                ModeInt = (int)JointTrimMode.FlushToPrimary,
                                TrimStartEnd = tStartA,
                                TargetHandle = colStart.HandleHex ?? string.Empty,
                                PlanePointX = ptA.X, PlanePointY = ptA.Y, PlanePointZ = ptA.Z,
                                KeepNormalX = nA.X, KeepNormalY = nA.Y, KeepNormalZ = nA.Z,
                                ExtendMm = extA
                            });
                            hasTrim = true;
                        }

                        if (colEnd != null && SteelJointService.TryPlanFlushTrim(
                            proxy, colEnd.Part, 0.0,
                            out bool tStartB, out Point3d ptB, out Vector3d nB, out double extB))
                        {
                            bp.SetTrimRecordForEnd(new MemberTrimRecord
                            {
                                ModeInt = (int)JointTrimMode.FlushToPrimary,
                                TrimStartEnd = tStartB,
                                TargetHandle = colEnd.HandleHex ?? string.Empty,
                                PlanePointX = ptB.X, PlanePointY = ptB.Y, PlanePointZ = ptB.Z,
                                KeepNormalX = nB.X, KeepNormalY = nB.Y, KeepNormalZ = nB.Z,
                                ExtendMm = extB
                            });
                            hasTrim = true;
                        }

                        if (hasTrim && SteelJointService.ApplyPersistedTrims(db, beamSolid, bp, tr))
                        {
                            SteelDataStorage.WriteParams(tr, beamSolid, bp);
                        }
                        proxy.Solid.Dispose();
                    }
                }
                tr.Commit();
            }
        }

        // ==================== 3. 轴网/立柱生平台（含四周护栏） ====================

        public static AxisGridModelingResult GeneratePlatformFromGrid(
            Document doc,
            AxisGridParams gridParams,
            string gridId,
            AxisGridPlatformOptions options)
        {
            var result = new AxisGridModelingResult();
            if (doc == null || gridParams == null || string.IsNullOrWhiteSpace(gridId)) return result;
            options = options ?? new AxisGridPlatformOptions();

            Database db = doc.Database;
            // 若参考基准为柱顶或梁顶且二维轴网无楼层高度，自动从已有托管柱/梁顶面读取标高
            double? detectedRefZ = TryDetectReferenceElevation(db, gridId, options.ElevationRef);
            AxisGridPlatformOptions effectiveOptions = options;
            if (detectedRefZ.HasValue && gridParams.Mode == AxisGridMode.TwoDimensional && Math.Abs(options.ElevationOffsetMm) < 1e-6)
            {
                effectiveOptions = ClonePlatformOptions(options);
                effectiveOptions.ElevationOffsetMm = detectedRefZ.Value - gridParams.OriginZ;
            }

            PlannedGridPlatform plan = AxisGridModelingPlanner.PlanPlatform(gridParams, effectiveOptions);
            ApplyPlatformPlan(doc, gridId, plan, effectiveOptions, result);
            return result;
        }

        public static AxisGridModelingResult GeneratePlatformFromColumns(
            Document doc,
            IList<ObjectId> columnIds,
            AxisGridPlatformOptions options)
        {
            var result = new AxisGridModelingResult();
            if (doc == null || columnIds == null || columnIds.Count < 2) return result;
            options = options ?? new AxisGridPlatformOptions();

            Database db = doc.Database;
            double minX = double.MaxValue, maxX = double.MinValue;
            double minY = double.MaxValue, maxY = double.MinValue;
            double maxTopZ = double.MinValue;
            var handles = new List<string>();
            string commonGridId = null;
            bool mixedGrid = false;

            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                foreach (ObjectId id in columnIds)
                {
                    if (!id.IsValid || id.IsErased) continue;
                    if (!(tr.GetObject(id, OpenMode.ForRead, false) is Entity ent)) continue;

                    double cx, cy, topZ;
                    if (SteelDataStorage.TryReadParams(ent, out SteelStructureParams p) && p != null)
                    {
                        cx = p.Origin.X;
                        cy = p.Origin.Y;
                        topZ = p.Origin.Z + Math.Max(0.0, p.Height);
                    }
                    else
                    {
                        Extents3d ext = ent.GeometricExtents;
                        cx = (ext.MinPoint.X + ext.MaxPoint.X) * 0.5;
                        cy = (ext.MinPoint.Y + ext.MaxPoint.Y) * 0.5;
                        topZ = ext.MaxPoint.Z;
                    }

                    minX = Math.Min(minX, cx);
                    maxX = Math.Max(maxX, cx);
                    minY = Math.Min(minY, cy);
                    maxY = Math.Max(maxY, cy);
                    maxTopZ = Math.Max(maxTopZ, topZ);
                    handles.Add(ent.Handle.ToString());

                    if (AxisGridStorage.TryReadSourceV2(tr, ent, out AxisGridSourceMetadata meta) &&
                        !string.IsNullOrWhiteSpace(meta?.GridId))
                    {
                        if (commonGridId == null) commonGridId = meta.GridId;
                        else if (!string.Equals(commonGridId, meta.GridId, StringComparison.OrdinalIgnoreCase))
                            mixedGrid = true;
                    }
                }
                tr.Commit();
            }

            if (handles.Count < 2 || maxX - minX < 10.0 || maxY - minY < 10.0)
            {
                result.Notes.Add("所选立柱不足或共线，无法形成矩形平台范围。");
                return result;
            }

            string targetGridId = (!mixedGrid && !string.IsNullOrWhiteSpace(commonGridId))
                ? commonGridId
                : "COLS_" + AxisGridSlotKey.PlatformFromColumns(handles);

            PlannedGridPlatform plan = AxisGridModelingPlanner.PlanPlatformFromBounds(
                minX, maxX, minY, maxY, maxTopZ, handles, options);
            ApplyPlatformPlan(doc, targetGridId, plan, options, result);
            return result;
        }

        private static void ApplyPlatformPlan(
            Document doc,
            string gridId,
            PlannedGridPlatform plan,
            AxisGridPlatformOptions options,
            AxisGridModelingResult result)
        {
            Database db = doc.Database;
            string optionsSnapshot = EncodePlatformOptions(options);

            // 将平台铺板与四周护栏作为同一组 Platform 槽位进行确定性差异协调
            var desiredItems = new List<Tuple<string, SteelStructureParams>>
            {
                Tuple.Create(plan.SlotKey, BuildPlatformPlateParams(plan, options))
            };

            foreach (PlannedHandrailSegment hr in plan.OptionalHandrailSegments)
            {
                desiredItems.Add(Tuple.Create(hr.SlotKey, BuildHandrailParams(hr, options)));
            }

            // 仅匹配当前平台槽位及其附属护栏槽位，避免误删同轴网其它楼层的平台
            List<AxisGridExistingSlot> allPlatformSlots = CollectExistingSlots(
                db, gridId, new[] { AxisGridMemberKind.Platform });
            List<AxisGridExistingSlot> scopedExisting = allPlatformSlots
                .Where(s => string.Equals(s.SlotKey, plan.SlotKey, StringComparison.OrdinalIgnoreCase) ||
                            s.SlotKey.StartsWith(plan.SlotKey + "|HR=", StringComparison.OrdinalIgnoreCase))
                .ToList();

            AxisGridReconcilePlan<Tuple<string, SteelStructureParams>> diff =
                AxisGridReconcilePlanner.PlanDiff(scopedExisting, desiredItems, item => item.Item1);

            result.SkippedDetached += diff.SkippedDetached.Count;

            using (DocumentLock dl = doc.LockDocument())
            {
                foreach (AxisGridSlotMatch<Tuple<string, SteelStructureParams>> match in diff.ToUpdateInPlace)
                {
                    if (!BraceDataStorage.TryResolveHandleObjectId(db, match.Existing.HandleHex, out ObjectId oid))
                    {
                        CreateGenericMember(db, gridId, AxisGridMemberKind.Platform, match.Desired.Item1, match.Desired.Item2, optionsSnapshot, result);
                        continue;
                    }

                    if (UpdateSolidInPlace(db, oid, match.Desired.Item2, gridId, AxisGridMemberKind.Platform, match.Desired.Item1, optionsSnapshot))
                        result.UpdatedInPlace++;
                }

                foreach (Tuple<string, SteelStructureParams> item in diff.ToCreate)
                {
                    CreateGenericMember(db, gridId, AxisGridMemberKind.Platform, item.Item1, item.Item2, optionsSnapshot, result);
                }

                EraseManagedSlots(db, gridId, diff.ToEraseManaged, result);
            }
        }

        private static SteelStructureParams BuildPlatformPlateParams(
            PlannedGridPlatform plan, AxisGridPlatformOptions options)
        {
            return new SteelStructureParams
            {
                StructureType = ParametricStructureType.SteelPlate,
                Tag = plan.Tag,
                Material = string.IsNullOrWhiteSpace(options.Material) ? "Q235B" : options.Material.Trim(),
                Origin = ToPoint3d(plan.Origin),
                Span = Math.Round(plan.Span, 2),
                Length = Math.Round(plan.Length, 2),
                PlateShapeMode = SteelPlateShapeMode.Rectangle,
                PlateOrientation = SteelPlateOrientation.Horizontal,
                PlateSurfaceType = plan.SurfaceType == AxisGridPlatformSurface.Checkered
                    ? SteelPlateSurfaceType.Checkered
                    : SteelPlateSurfaceType.Plain,
                PlateThickness = Math.Max(2.0, plan.Thickness)
            };
        }

        private static SteelStructureParams BuildHandrailParams(
            PlannedHandrailSegment seg, AxisGridPlatformOptions options)
        {
            string sec = string.IsNullOrWhiteSpace(options.HandrailSectionName)
                ? "P48x3.5" : options.HandrailSectionName.Trim();
            return new SteelStructureParams
            {
                StructureType = ParametricStructureType.HandrailGuardrail,
                Tag = seg.Tag,
                ColumnSection = sec,
                BeamSection = sec,
                BraceSection = sec,
                Material = string.IsNullOrWhiteSpace(options.Material) ? "Q235B" : options.Material.Trim(),
                Origin = ToPoint3d(seg.StartPoint),
                Span = Math.Round(seg.Length, 2),
                RotationRad = seg.RotationRad,
                Height = Math.Round(seg.Height, 1),
                SubHeight = Math.Round(seg.PostSpacing, 1)
            };
        }

        private static double? TryDetectReferenceElevation(
            Database db, string gridId, AxisGridPlatformElevationRef elevRef)
        {
            if (elevRef == AxisGridPlatformElevationRef.GridLevel) return null;

            double maxZ = double.MinValue;
            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                List<AxisGridLedgerEntry> ledger = AxisGridStorage.ReadLedgerForGrid(tr, db, gridId);
                foreach (AxisGridLedgerEntry entry in ledger)
                {
                    bool match = elevRef == AxisGridPlatformElevationRef.ColumnTop
                        ? entry.Kind == AxisGridMemberKind.Column
                        : (entry.Kind == AxisGridMemberKind.BeamX || entry.Kind == AxisGridMemberKind.BeamY);
                    if (!match) continue;
                    if (!BraceDataStorage.TryResolveHandleObjectId(db, entry.HandleHex, out ObjectId oid)) continue;
                    if (!(tr.GetObject(oid, OpenMode.ForRead, false) is Entity ent)) continue;

                    if (elevRef == AxisGridPlatformElevationRef.ColumnTop &&
                        SteelDataStorage.TryReadParams(ent, out SteelStructureParams cp) && cp != null)
                    {
                        maxZ = Math.Max(maxZ, cp.Origin.Z + cp.Height);
                    }
                    else
                    {
                        try { maxZ = Math.Max(maxZ, ent.GeometricExtents.MaxPoint.Z); } catch (System.Exception exSilent1) { System.Diagnostics.Trace.TraceWarning("[AxisGridModelingService] " + exSilent1.Message); }
                    }
                }
                tr.Commit();
            }

            return maxZ > double.MinValue * 0.5 ? (double?)maxZ : null;
        }

        // ==================== 4. 轴网生柱间斜撑 ====================

        public static AxisGridModelingResult GenerateBraces(
            Document doc,
            AxisGridParams gridParams,
            string gridId,
            AxisGridBraceOptions options)
        {
            var result = new AxisGridModelingResult();
            if (doc == null || gridParams == null || string.IsNullOrWhiteSpace(gridId)) return result;
            options = options ?? new AxisGridBraceOptions();

            Database db = doc.Database;
            List<PlannedGridBrace> planned = AxisGridModelingPlanner.PlanBraces(gridParams, options);
            string optionsSnapshot = EncodeBraceOptions(options);

            // 从账本加载立柱槽位 -> 句柄与参数
            var colInfoBySlot = new Dictionary<string, Tuple<string, Point3d, double, string>>(StringComparer.OrdinalIgnoreCase);
            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                foreach (AxisGridLedgerEntry entry in AxisGridStorage.ReadLedgerForGrid(tr, db, gridId))
                {
                    if (entry.Kind != AxisGridMemberKind.Column) continue;
                    if (!BraceDataStorage.TryResolveHandleObjectId(db, entry.HandleHex, out ObjectId cid)) continue;
                    if (!(tr.GetObject(cid, OpenMode.ForRead, false) is Entity ent)) continue;
                    if (!SteelDataStorage.TryReadParams(ent, out SteelStructureParams cp) || cp == null) continue;
                    colInfoBySlot[entry.SlotKey] = Tuple.Create(
                        entry.HandleHex, cp.Origin, Math.Max(200.0, cp.Height), cp.ColumnSection ?? "HW250x250x9x14");
                }
                tr.Commit();
            }

            if (colInfoBySlot.Count < 2)
            {
                result.Notes.Add("当前轴网尚未生成托管立柱，请先执行 SS_GRID_COLUMNS 生柱后再布置柱间斜撑。");
                return result;
            }

            List<AxisGridExistingSlot> existingSlots = CollectExistingSlots(
                db, gridId, new[] { AxisGridMemberKind.Brace });
            AxisGridReconcilePlan<PlannedGridBrace> diff = AxisGridReconcilePlanner.PlanDiff(
                existingSlots, planned, b => b.SlotKey);

            result.SkippedDetached = diff.SkippedDetached.Count;

            using (DocumentLock dl = doc.LockDocument())
            {
                // 1) 更新已有斜撑组
                foreach (AxisGridSlotMatch<PlannedGridBrace> match in diff.ToUpdateInPlace)
                {
                    if (!TryResolveBraceColumns(colInfoBySlot, match.Desired, out var colA, out var colB))
                        continue;

                    StoredBraceRecord rec = ReadExistingBraceRecord(db, match.Existing.HandleHex)
                        ?? new StoredBraceRecord();
                    PopulateBraceRecord(rec, match.Desired, options, colA, colB);

                    StoredBraceRecord rebuilt = LinkageReconcileService.RebuildBraceGroup(db, rec, out _);
                    TagAndRegisterBraceGroup(db, gridId, match.Desired.SlotKey, optionsSnapshot, rebuilt);
                    result.UpdatedInPlace++;
                }

                // 2) 新建斜撑组
                foreach (PlannedGridBrace b in diff.ToCreate)
                {
                    if (!TryResolveBraceColumns(colInfoBySlot, b, out var colA, out var colB))
                        continue;

                    var rec = new StoredBraceRecord();
                    PopulateBraceRecord(rec, b, options, colA, colB);

                    StoredBraceRecord rebuilt = LinkageReconcileService.RebuildBraceGroup(db, rec, out _);
                    if (rebuilt?.MemberEntityIds != null && rebuilt.MemberEntityIds.Count > 0)
                    {
                        TagAndRegisterBraceGroup(db, gridId, b.SlotKey, optionsSnapshot, rebuilt);
                        result.Created++;
                    }
                }

                // 3) 擦除多余的托管斜撑组
                var removedSlotKeys = new List<string>();
                foreach (AxisGridExistingSlot obsolete in diff.ToEraseManaged)
                {
                    StoredBraceRecord oldRec = ReadExistingBraceRecord(db, obsolete.HandleHex);
                    if (oldRec != null)
                    {
                        using (Transaction tr = db.TransactionManager.StartTransaction())
                        {
                            BraceDataStorage.DeleteBraceGroup(db, tr, oldRec);
                            tr.Commit();
                        }
                        result.ErasedManaged++;
                    }
                    removedSlotKeys.Add(obsolete.SlotKey);
                }

                if (removedSlotKeys.Count > 0)
                {
                    using (Transaction tr = db.TransactionManager.StartTransaction())
                    {
                        AxisGridStorage.RemoveLedgerEntries(tr, db, gridId, removedSlotKeys);
                        tr.Commit();
                    }
                }
            }

            return result;
        }

        private static bool TryResolveBraceColumns(
            Dictionary<string, Tuple<string, Point3d, double, string>> map,
            PlannedGridBrace brace,
            out Tuple<string, Point3d, double, string> colA,
            out Tuple<string, Point3d, double, string> colB)
        {
            colA = FindColTuple(map, brace.ColASlotKey);
            colB = FindColTuple(map, brace.ColBSlotKey);
            return colA != null && colB != null;
        }

        private static Tuple<string, Point3d, double, string> FindColTuple(
            Dictionary<string, Tuple<string, Point3d, double, string>> map, string key)
        {
            if (map.TryGetValue(key, out var val)) return val;
            int idx = key.LastIndexOf("|L=", StringComparison.OrdinalIgnoreCase);
            if (idx > 0 && map.TryGetValue(key.Substring(0, idx) + "|L=0", out val))
                return val;
            return null;
        }

        private static StoredBraceRecord ReadExistingBraceRecord(Database db, string handleHex)
        {
            if (!BraceDataStorage.TryResolveHandleObjectId(db, handleHex, out ObjectId oid))
                return null;
            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                Entity ent = tr.GetObject(oid, OpenMode.ForRead, false) as Entity;
                StoredBraceRecord rec = null;
                if (ent != null)
                    BraceDataStorage.TryReadBraceData(tr, ent, out rec);
                tr.Commit();
                return rec;
            }
        }

        private static void PopulateBraceRecord(
            StoredBraceRecord rec,
            PlannedGridBrace plan,
            AxisGridBraceOptions options,
            Tuple<string, Point3d, double, string> colA,
            Tuple<string, Point3d, double, string> colB)
        {
            rec.Pattern = plan.Pattern;
            rec.SectionName = string.IsNullOrWhiteSpace(options.SectionName) ? "L75x75x6" : options.SectionName.Trim();
            rec.MaterialName = string.IsNullOrWhiteSpace(options.Material) ? "Q235B" : options.Material.Trim();
            rec.BottomOffsetMm = options.BottomOffsetMm;
            rec.TopOffsetMm = options.TopOffsetMm;
            rec.AutoTrimToColumns = options.AutoTrimToColumns;
            rec.ColumnAHandle = colA.Item1;
            rec.CachedColAOrigin = colA.Item2;
            rec.CachedColAHeight = colA.Item3;
            rec.CachedColASection = colA.Item4;
            rec.ColumnBHandle = colB.Item1;
            rec.CachedColBOrigin = colB.Item2;
            rec.CachedColBHeight = colB.Item3;
            rec.CachedColBSection = colB.Item4;
        }

        private static void TagAndRegisterBraceGroup(
            Database db,
            string gridId,
            string slotKey,
            string optionsSnapshot,
            StoredBraceRecord rebuilt)
        {
            if (rebuilt?.MemberEntityIds == null || rebuilt.MemberEntityIds.Count == 0) return;

            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                string primaryHandle = string.Empty;
                foreach (ObjectId mid in rebuilt.MemberEntityIds)
                {
                    if (!mid.IsValid || mid.IsErased) continue;
                    if (!(tr.GetObject(mid, OpenMode.ForWrite, false) is Entity ent)) continue;
                    if (string.IsNullOrEmpty(primaryHandle)) primaryHandle = ent.Handle.ToString();

                    AxisGridStorage.WriteSourceV2(tr, ent, new AxisGridSourceMetadata
                    {
                        GridId = gridId,
                        Kind = AxisGridMemberKind.Brace,
                        SlotKey = slotKey,
                        Ownership = AxisGridMemberOwnership.Managed,
                        OptionsSnapshot = optionsSnapshot
                    });
                }

                if (!string.IsNullOrEmpty(primaryHandle))
                {
                    AxisGridStorage.UpsertLedgerEntry(tr, db, gridId, slotKey, primaryHandle, AxisGridMemberKind.Brace);
                }
                tr.Commit();
            }
        }

        // ==================== 5. 轴网改参后的全量联动同步 ====================

        public static AxisGridModelingResult SyncGridMembers(
            Document doc,
            string gridId,
            AxisGridParams updatedParams)
        {
            var total = new AxisGridModelingResult();
            if (doc == null || updatedParams == null || string.IsNullOrWhiteSpace(gridId)) return total;

            Database db = doc.Database;
            List<AxisGridLedgerEntry> ledger;
            var snapshotByKind = new Dictionary<AxisGridMemberKind, string>();

            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                ledger = AxisGridStorage.ReadLedgerForGrid(tr, db, gridId);
                foreach (AxisGridLedgerEntry entry in ledger)
                {
                    if (snapshotByKind.ContainsKey(entry.Kind)) continue;
                    if (!BraceDataStorage.TryResolveHandleObjectId(db, entry.HandleHex, out ObjectId oid)) continue;
                    if (tr.GetObject(oid, OpenMode.ForRead, false) is Entity ent &&
                        AxisGridStorage.TryReadSourceV2(tr, ent, out AxisGridSourceMetadata meta) &&
                        meta != null &&
                        meta.Ownership == AxisGridMemberOwnership.Managed &&
                        !string.IsNullOrWhiteSpace(meta.OptionsSnapshot))
                    {
                        snapshotByKind[entry.Kind] = meta.OptionsSnapshot;
                    }
                }
                tr.Commit();
            }

            if (ledger.Count == 0)
            {
                total.Notes.Add("当前轴网下没有已登记的托管构件。");
                return total;
            }

            // 1) 同步立柱（保留各单柱既有截面，并联动更新斜撑与深化节点）
            if (ledger.Any(e => e.Kind == AxisGridMemberKind.Column))
            {
                snapshotByKind.TryGetValue(AxisGridMemberKind.Column, out string colSnap);
                AxisGridColumnOptions colOpts = DecodeColumnOptions(colSnap);
                total.MergeFrom(GenerateColumns(doc, updatedParams, gridId, colOpts, preserveExistingMemberSections: true));
            }

            // 2) 同步钢梁
            bool hasBeamX = ledger.Any(e => e.Kind == AxisGridMemberKind.BeamX);
            bool hasBeamY = ledger.Any(e => e.Kind == AxisGridMemberKind.BeamY);
            bool hasSecBeam = ledger.Any(e => e.Kind == AxisGridMemberKind.SecondaryBeam);
            if (hasBeamX || hasBeamY || hasSecBeam)
            {
                string beamSnap = null;
                if (!snapshotByKind.TryGetValue(AxisGridMemberKind.BeamX, out beamSnap) &&
                    !snapshotByKind.TryGetValue(AxisGridMemberKind.BeamY, out beamSnap))
                {
                    snapshotByKind.TryGetValue(AxisGridMemberKind.SecondaryBeam, out beamSnap);
                }

                AxisGridBeamOptions beamOpts = DecodeBeamOptions(beamSnap);
                if (hasBeamX && hasBeamY) beamOpts.Direction = AxisGridBeamDirection.Both;
                else if (hasBeamX) beamOpts.Direction = AxisGridBeamDirection.XOnly;
                else if (hasBeamY) beamOpts.Direction = AxisGridBeamDirection.YOnly;
                if (hasSecBeam) beamOpts.IncludeSecondaryBeams = true;

                total.MergeFrom(GenerateBeams(doc, updatedParams, gridId, beamOpts, preserveExistingMemberSections: true));
            }

            // 3) 同步钢平台
            if (ledger.Any(e => e.Kind == AxisGridMemberKind.Platform))
            {
                snapshotByKind.TryGetValue(AxisGridMemberKind.Platform, out string platSnap);
                AxisGridPlatformOptions platOpts = DecodePlatformOptions(platSnap);
                total.MergeFrom(GeneratePlatformFromGrid(doc, updatedParams, gridId, platOpts));
            }

            // 4) 同步轴网斜撑（若存在）
            if (ledger.Any(e => e.Kind == AxisGridMemberKind.Brace))
            {
                snapshotByKind.TryGetValue(AxisGridMemberKind.Brace, out string braceSnap);
                AxisGridBraceOptions braceOpts = DecodeBraceOptions(braceSnap);
                total.MergeFrom(GenerateBraces(doc, updatedParams, gridId, braceOpts));
            }

            return total;
        }

        // ==================== 6. 脱离托管 & 托管计数 ====================

        /// <summary>将指定构件标记为 Detached（脱离轴网托管）并从 NOD 账本移除。</summary>
        public static int DetachMembers(Document doc, IEnumerable<ObjectId> entityIds)
        {
            if (doc == null || entityIds == null) return 0;
            Database db = doc.Database;
            int detachedCount = 0;

            using (DocumentLock dl = doc.LockDocument())
            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                var slotsByGrid = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);

                foreach (ObjectId id in entityIds)
                {
                    if (!id.IsValid || id.IsErased) continue;
                    if (!(tr.GetObject(id, OpenMode.ForWrite, false) is Entity ent)) continue;
                    if (!AxisGridStorage.TryReadSourceV2(tr, ent, out AxisGridSourceMetadata meta) || meta == null)
                        continue;

                    AxisGridStorage.SetOwnership(tr, ent, AxisGridMemberOwnership.Detached);
                    detachedCount++;

                    if (!string.IsNullOrWhiteSpace(meta.GridId) && !string.IsNullOrWhiteSpace(meta.SlotKey))
                    {
                        if (!slotsByGrid.TryGetValue(meta.GridId, out List<string> keys))
                        {
                            keys = new List<string>();
                            slotsByGrid[meta.GridId] = keys;
                        }
                        keys.Add(meta.SlotKey);
                    }
                }

                foreach (KeyValuePair<string, List<string>> kvp in slotsByGrid)
                {
                    AxisGridStorage.RemoveLedgerEntries(tr, db, kvp.Key, kvp.Value);
                }

                tr.Commit();
            }

            return detachedCount;
        }

        /// <summary>快速统计指定轴网当前仍处于 Managed 状态的存活托管构件数（供 SS_GRID_EDIT 完成后提示）。</summary>
        public static int CountManagedMembers(Database db, string gridId)
        {
            if (db == null || string.IsNullOrWhiteSpace(gridId)) return 0;

            int count = 0;
            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                List<AxisGridLedgerEntry> ledger = AxisGridStorage.ReadLedgerForGrid(tr, db, gridId);
                foreach (AxisGridLedgerEntry entry in ledger)
                {
                    if (!BraceDataStorage.TryResolveHandleObjectId(db, entry.HandleHex, out ObjectId oid))
                        continue;
                    if (!(tr.GetObject(oid, OpenMode.ForRead, false) is Entity ent) || ent.IsErased)
                        continue;

                    if (AxisGridStorage.TryReadSourceV2(tr, ent, out AxisGridSourceMetadata meta) &&
                        meta != null &&
                        meta.Ownership == AxisGridMemberOwnership.Detached)
                    {
                        continue;
                    }
                    count++;
                }
                tr.Commit();
            }

            return count;
        }

        // ==================== 内部共用辅助方法 ====================

        private static List<AxisGridExistingSlot> CollectExistingSlots(
            Database db,
            string gridId,
            IEnumerable<AxisGridMemberKind> kinds)
        {
            var kindSet = new HashSet<AxisGridMemberKind>(kinds);
            var bySlotKey = new Dictionary<string, AxisGridExistingSlot>(StringComparer.OrdinalIgnoreCase);

            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                // 1) 从 NOD 账本读取托管槽位
                List<AxisGridLedgerEntry> ledger = AxisGridStorage.ReadLedgerForGrid(tr, db, gridId);
                foreach (AxisGridLedgerEntry entry in ledger)
                {
                    if (!kindSet.Contains(entry.Kind)) continue;
                    if (!BraceDataStorage.TryResolveHandleObjectId(db, entry.HandleHex, out ObjectId oid))
                        continue;
                    if (!(tr.GetObject(oid, OpenMode.ForRead, false) is Entity ent) || ent.IsErased)
                        continue;

                    AxisGridMemberOwnership ownership = AxisGridMemberOwnership.Managed;
                    if (AxisGridStorage.TryReadSourceV2(tr, ent, out AxisGridSourceMetadata meta) && meta != null)
                        ownership = meta.Ownership;

                    bySlotKey[entry.SlotKey] = new AxisGridExistingSlot
                    {
                        SlotKey = entry.SlotKey,
                        HandleHex = entry.HandleHex,
                        Kind = entry.Kind,
                        Ownership = ownership
                    };
                }

                // 2) 扫描模型空间补充已标记 Detached 的同轴网同类型构件，防止二次运行重复覆盖已脱离槽位
                BlockTable bt = tr.GetObject(db.BlockTableId, OpenMode.ForRead) as BlockTable;
                if (bt != null && bt.Has(BlockTableRecord.ModelSpace))
                {
                    BlockTableRecord ms = tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForRead) as BlockTableRecord;
                    if (ms != null)
                    {
                        foreach (ObjectId oid in ms)
                        {
                            if (!oid.IsValid || oid.IsErased) continue;
                            if (!(tr.GetObject(oid, OpenMode.ForRead, false) is Entity ent)) continue;
                            if (!AxisGridStorage.TryReadSourceV2(tr, ent, out AxisGridSourceMetadata meta) || meta == null)
                                continue;
                            if (!string.Equals(meta.GridId, gridId, StringComparison.OrdinalIgnoreCase))
                                continue;
                            if (!kindSet.Contains(meta.Kind) || string.IsNullOrWhiteSpace(meta.SlotKey))
                                continue;

                            if (meta.Ownership == AxisGridMemberOwnership.Detached || !bySlotKey.ContainsKey(meta.SlotKey))
                            {
                                bySlotKey[meta.SlotKey] = new AxisGridExistingSlot
                                {
                                    SlotKey = meta.SlotKey,
                                    HandleHex = ent.Handle.ToString(),
                                    Kind = meta.Kind,
                                    Ownership = meta.Ownership
                                };
                            }
                        }
                    }
                }

                tr.Commit();
            }

            return bySlotKey.Values.ToList();
        }

        private static bool UpdateSolidInPlace(
            Database db,
            ObjectId entityId,
            SteelStructureParams newParams,
            string gridId,
            AxisGridMemberKind kind,
            string slotKey,
            string optionsSnapshot)
        {
            using (Solid3d newSolid = SteelStructureBuilder.BuildCombinedSolid(newParams))
            {
                if (newSolid == null) return false;
                using (Transaction tr = db.TransactionManager.StartTransaction())
                {
                    if (tr.GetObject(entityId, OpenMode.ForWrite, false) is Solid3d existing && !existing.IsErased)
                    {
                        SteelStructureBuilder.CopySolidKeepingLook(existing, newSolid);
                        SteelDataStorage.WriteParams(tr, existing, newParams);
                        AxisGridStorage.WriteSourceV2(tr, existing, new AxisGridSourceMetadata
                        {
                            GridId = gridId,
                            Kind = kind,
                            SlotKey = slotKey,
                            Ownership = AxisGridMemberOwnership.Managed,
                            OptionsSnapshot = optionsSnapshot
                        });
                        AxisGridStorage.UpsertLedgerEntry(tr, db, gridId, slotKey, existing.Handle.ToString(), kind);
                        tr.Commit();
                        return true;
                    }
                    tr.Commit();
                }
            }
            return false;
        }

        private static void CreateGenericMember(
            Database db,
            string gridId,
            AxisGridMemberKind kind,
            string slotKey,
            SteelStructureParams p,
            string optionsSnapshot,
            AxisGridModelingResult result)
        {
            ObjectId newId = SteelStructureBuilder.AppendToCurrentDatabase(db, p);
            if (newId.IsNull) return;

            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                if (tr.GetObject(newId, OpenMode.ForWrite, false) is Entity ent)
                {
                    AxisGridStorage.WriteSourceV2(tr, ent, new AxisGridSourceMetadata
                    {
                        GridId = gridId,
                        Kind = kind,
                        SlotKey = slotKey,
                        Ownership = AxisGridMemberOwnership.Managed,
                        OptionsSnapshot = optionsSnapshot
                    });
                    AxisGridStorage.UpsertLedgerEntry(tr, db, gridId, slotKey, ent.Handle.ToString(), kind);
                }
                tr.Commit();
            }
            result.Created++;
        }

        private static void EraseManagedSlots(
            Database db,
            string gridId,
            List<AxisGridExistingSlot> toErase,
            AxisGridModelingResult result)
        {
            if (toErase == null || toErase.Count == 0) return;

            var removedKeys = new List<string>();
            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                foreach (AxisGridExistingSlot slot in toErase)
                {
                    if (slot == null || slot.Ownership == AxisGridMemberOwnership.Detached) continue;

                    if (BraceDataStorage.TryResolveHandleObjectId(db, slot.HandleHex, out ObjectId oid) &&
                        tr.GetObject(oid, OpenMode.ForWrite, false) is Entity ent &&
                        !ent.IsErased)
                    {
                        // 二次核验所有权，绝不误删 Detached 构件
                        if (AxisGridStorage.TryReadSourceV2(tr, ent, out AxisGridSourceMetadata meta) &&
                            meta != null &&
                            meta.Ownership == AxisGridMemberOwnership.Detached)
                        {
                            result.SkippedDetached++;
                            continue;
                        }

                        ent.Erase(true);
                        result.ErasedManaged++;
                    }
                    removedKeys.Add(slot.SlotKey);
                }

                AxisGridStorage.RemoveLedgerEntries(tr, db, gridId, removedKeys);
                tr.Commit();
            }
        }

        private static Point3d ToPoint3d(AxisGridPoint p) => new Point3d(p.X, p.Y, p.Z);

        private static AxisGridPlatformOptions ClonePlatformOptions(AxisGridPlatformOptions src)
        {
            return new AxisGridPlatformOptions
            {
                XStartIndex = src.XStartIndex,
                XEndIndex = src.XEndIndex,
                YStartIndex = src.YStartIndex,
                YEndIndex = src.YEndIndex,
                LevelIndex = src.LevelIndex,
                ElevationRef = src.ElevationRef,
                ElevationOffsetMm = src.ElevationOffsetMm,
                OverhangMarginMm = src.OverhangMarginMm,
                ThicknessMm = src.ThicknessMm,
                SurfaceType = src.SurfaceType,
                Material = src.Material,
                IncludeHandrails = src.IncludeHandrails,
                HandrailHeightMm = src.HandrailHeightMm,
                HandrailPostSpacingMm = src.HandrailPostSpacingMm,
                HandrailSectionName = src.HandrailSectionName,
                TagPrefix = src.TagPrefix
            };
        }

        // ==================== 轻量选项快照编解码（用于 SS_GRID_SYNC 还原参数） ====================

        private static string EncodeColumnOptions(AxisGridColumnOptions o)
            => string.Format(Inv, "H={0:R}|SEG={1}|SEC={2}|CSEC={3}|ESEC={4}|MAT={5}|BOFF={6:R}|PRE={7}",
                o.DefaultHeightMm, o.SegmentedByStory ? 1 : 0, o.SectionName, o.CornerSectionName,
                o.EdgeSectionName, o.Material, o.BaseElevationOffsetMm, o.TagPrefix);

        private static AxisGridColumnOptions DecodeColumnOptions(string snap)
        {
            var o = new AxisGridColumnOptions();
            var map = ParseSnapshot(snap);
            if (map.TryGetValue("H", out string h) && double.TryParse(h, NumberStyles.Float, Inv, out double hv)) o.DefaultHeightMm = hv;
            if (map.TryGetValue("SEG", out string seg)) o.SegmentedByStory = seg == "1";
            if (map.TryGetValue("SEC", out string sec) && !string.IsNullOrWhiteSpace(sec)) o.SectionName = sec;
            if (map.TryGetValue("CSEC", out string csec)) o.CornerSectionName = csec;
            if (map.TryGetValue("ESEC", out string esec)) o.EdgeSectionName = esec;
            if (map.TryGetValue("MAT", out string mat) && !string.IsNullOrWhiteSpace(mat)) o.Material = mat;
            if (map.TryGetValue("BOFF", out string boff) && double.TryParse(boff, NumberStyles.Float, Inv, out double bv)) o.BaseElevationOffsetMm = bv;
            if (map.TryGetValue("PRE", out string pre) && !string.IsNullOrWhiteSpace(pre)) o.TagPrefix = pre;
            return o;
        }

        private static string EncodeBeamOptions(AxisGridBeamOptions o)
            => string.Format(Inv, "DIR={0}|PSEC={1}|SSEC={2}|MAT={3}|EOFF={4:R}|INC={5}|SUB={6}|SDIR={7}|TRIM={8}",
                (int)o.Direction, o.PrimarySectionName, o.SecondarySectionName, o.Material,
                o.ElevationOffsetMm, o.IncludeSecondaryBeams ? 1 : 0, o.SecondarySubdivisions,
                (int)o.SecondaryBeamDirection, o.AutoFlushTrimToColumns ? 1 : 0);

        private static AxisGridBeamOptions DecodeBeamOptions(string snap)
        {
            var o = new AxisGridBeamOptions();
            var map = ParseSnapshot(snap);
            if (map.TryGetValue("DIR", out string dir) && int.TryParse(dir, NumberStyles.Integer, Inv, out int dv)) o.Direction = (AxisGridBeamDirection)dv;
            if (map.TryGetValue("PSEC", out string psec) && !string.IsNullOrWhiteSpace(psec)) o.PrimarySectionName = psec;
            if (map.TryGetValue("SSEC", out string ssec) && !string.IsNullOrWhiteSpace(ssec)) o.SecondarySectionName = ssec;
            if (map.TryGetValue("MAT", out string mat) && !string.IsNullOrWhiteSpace(mat)) o.Material = mat;
            if (map.TryGetValue("EOFF", out string eoff) && double.TryParse(eoff, NumberStyles.Float, Inv, out double ev)) o.ElevationOffsetMm = ev;
            if (map.TryGetValue("INC", out string inc)) o.IncludeSecondaryBeams = inc == "1";
            if (map.TryGetValue("SUB", out string sub) && int.TryParse(sub, NumberStyles.Integer, Inv, out int sv)) o.SecondarySubdivisions = sv;
            if (map.TryGetValue("SDIR", out string sdir) && int.TryParse(sdir, NumberStyles.Integer, Inv, out int sdv)) o.SecondaryBeamDirection = (AxisGridBeamDirection)sdv;
            if (map.TryGetValue("TRIM", out string trim)) o.AutoFlushTrimToColumns = trim == "1";
            return o;
        }

        private static string EncodePlatformOptions(AxisGridPlatformOptions o)
            => string.Format(Inv, "X0={0}|X1={1}|Y0={2}|Y1={3}|L={4}|REF={5}|EOFF={6:R}|OVH={7:R}|THK={8:R}|SURF={9}|MAT={10}|HR={11}|HRH={12:R}|HRSEC={13}",
                o.XStartIndex, o.XEndIndex, o.YStartIndex, o.YEndIndex, o.LevelIndex, (int)o.ElevationRef,
                o.ElevationOffsetMm, o.OverhangMarginMm, o.ThicknessMm, (int)o.SurfaceType, o.Material,
                o.IncludeHandrails ? 1 : 0, o.HandrailHeightMm, o.HandrailSectionName);

        private static AxisGridPlatformOptions DecodePlatformOptions(string snap)
        {
            var o = new AxisGridPlatformOptions();
            var map = ParseSnapshot(snap);
            if (map.TryGetValue("X0", out string x0) && int.TryParse(x0, NumberStyles.Integer, Inv, out int vx0)) o.XStartIndex = vx0;
            if (map.TryGetValue("X1", out string x1) && int.TryParse(x1, NumberStyles.Integer, Inv, out int vx1)) o.XEndIndex = vx1;
            if (map.TryGetValue("Y0", out string y0) && int.TryParse(y0, NumberStyles.Integer, Inv, out int vy0)) o.YStartIndex = vy0;
            if (map.TryGetValue("Y1", out string y1) && int.TryParse(y1, NumberStyles.Integer, Inv, out int vy1)) o.YEndIndex = vy1;
            if (map.TryGetValue("L", out string l) && int.TryParse(l, NumberStyles.Integer, Inv, out int vl)) o.LevelIndex = vl;
            if (map.TryGetValue("REF", out string rf) && int.TryParse(rf, NumberStyles.Integer, Inv, out int vrf)) o.ElevationRef = (AxisGridPlatformElevationRef)vrf;
            if (map.TryGetValue("EOFF", out string eo) && double.TryParse(eo, NumberStyles.Float, Inv, out double veo)) o.ElevationOffsetMm = veo;
            if (map.TryGetValue("OVH", out string ov) && double.TryParse(ov, NumberStyles.Float, Inv, out double vov)) o.OverhangMarginMm = vov;
            if (map.TryGetValue("THK", out string th) && double.TryParse(th, NumberStyles.Float, Inv, out double vth)) o.ThicknessMm = vth;
            if (map.TryGetValue("SURF", out string sf) && int.TryParse(sf, NumberStyles.Integer, Inv, out int vsf)) o.SurfaceType = (AxisGridPlatformSurface)vsf;
            if (map.TryGetValue("MAT", out string mat) && !string.IsNullOrWhiteSpace(mat)) o.Material = mat;
            if (map.TryGetValue("HR", out string hr)) o.IncludeHandrails = hr == "1";
            if (map.TryGetValue("HRH", out string hrh) && double.TryParse(hrh, NumberStyles.Float, Inv, out double vhrh)) o.HandrailHeightMm = vhrh;
            if (map.TryGetValue("HRSEC", out string hrs) && !string.IsNullOrWhiteSpace(hrs)) o.HandrailSectionName = hrs;
            return o;
        }

        private static string EncodeBraceOptions(AxisGridBraceOptions o)
            => string.Format(Inv, "DIR={0}|PAT={1}|SEC={2}|MAT={3}|BOFF={4:R}|TOFF={5:R}|TRIM={6}|SEG={7}",
                (int)o.Direction, o.Pattern, o.SectionName, o.Material,
                o.BottomOffsetMm, o.TopOffsetMm, o.AutoTrimToColumns ? 1 : 0, o.SegmentedByStory ? 1 : 0);

        private static AxisGridBraceOptions DecodeBraceOptions(string snap)
        {
            var o = new AxisGridBraceOptions();
            var map = ParseSnapshot(snap);
            if (map.TryGetValue("DIR", out string dir) && int.TryParse(dir, NumberStyles.Integer, Inv, out int dv)) o.Direction = (AxisGridBraceDirection)dv;
            if (map.TryGetValue("PAT", out string pat) && int.TryParse(pat, NumberStyles.Integer, Inv, out int pv)) o.Pattern = pv;
            if (map.TryGetValue("SEC", out string sec) && !string.IsNullOrWhiteSpace(sec)) o.SectionName = sec;
            if (map.TryGetValue("MAT", out string mat) && !string.IsNullOrWhiteSpace(mat)) o.Material = mat;
            if (map.TryGetValue("BOFF", out string bo) && double.TryParse(bo, NumberStyles.Float, Inv, out double bov)) o.BottomOffsetMm = bov;
            if (map.TryGetValue("TOFF", out string to) && double.TryParse(to, NumberStyles.Float, Inv, out double tov)) o.TopOffsetMm = tov;
            if (map.TryGetValue("TRIM", out string trm)) o.AutoTrimToColumns = trm == "1";
            if (map.TryGetValue("SEG", out string seg)) o.SegmentedByStory = seg == "1";
            return o;
        }

        private static Dictionary<string, string> ParseSnapshot(string snap)
        {
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrWhiteSpace(snap)) return map;
            string[] tokens = snap.Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string token in tokens)
            {
                int eq = token.IndexOf('=');
                if (eq > 0)
                    map[token.Substring(0, eq)] = token.Substring(eq + 1);
            }
            return map;
        }
    }
}

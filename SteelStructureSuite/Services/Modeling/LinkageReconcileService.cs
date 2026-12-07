using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using SteelStructureSuite.Domain.Connection;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Services.Catalog;
using SteelStructureSuite.Services.Connection;

namespace SteelStructureSuite.Services.Modeling
{
    /// <summary>
    /// 立柱—斜撑—节点关联更新与删除容错服务：
    /// 1. 统一生成柱间斜撑分段几何并重建整体 Group；
    /// 2. 当立柱或横梁被修改后，自动联动更新关联斜撑与关联节点；
    /// 3. 当关联构件已被删除时，安全回退至 XRecord 缓存几何与截面，不丢失、不报错。
    /// </summary>
    public static class LinkageReconcileService
    {
        public sealed class BraceSegment
        {
            public Point3d Start { get; set; }
            public Point3d End { get; set; }
        }

        /// <summary>统一计算柱间斜撑的各杆件起终点（单斜撑/人字撑/V撑/X撑/隅撑）。</summary>
        public static List<BraceSegment> BuildBraceSegments(
            Point3d originA,
            double heightA,
            Point3d originB,
            double heightB,
            int pattern,
            double bottomOffsetMm,
            double topOffsetMm)
        {
            double zBotA = originA.Z + bottomOffsetMm;
            double zBotB = originB.Z + bottomOffsetMm;
            double zTopA = originA.Z + Math.Max(heightA - topOffsetMm, bottomOffsetMm + 300.0);
            double zTopB = originB.Z + Math.Max(heightB - topOffsetMm, bottomOffsetMm + 300.0);

            Point3d aBot = new Point3d(originA.X, originA.Y, zBotA);
            Point3d aTop = new Point3d(originA.X, originA.Y, zTopA);
            Point3d bBot = new Point3d(originB.X, originB.Y, zBotB);
            Point3d bTop = new Point3d(originB.X, originB.Y, zTopB);
            Point3d midTop = new Point3d((aTop.X + bTop.X) * 0.5, (aTop.Y + bTop.Y) * 0.5, (zTopA + zTopB) * 0.5);
            Point3d midBot = new Point3d((aBot.X + bBot.X) * 0.5, (aBot.Y + bBot.Y) * 0.5, (zBotA + zBotB) * 0.5);

            var segments = new List<BraceSegment>();
            switch (pattern)
            {
                case 0: // SingleForward
                    segments.Add(new BraceSegment { Start = aBot, End = bTop });
                    break;
                case 1: // SingleBackward
                    segments.Add(new BraceSegment { Start = bBot, End = aTop });
                    break;
                case 2: // ChevronUp
                    segments.Add(new BraceSegment { Start = aBot, End = midTop });
                    segments.Add(new BraceSegment { Start = bBot, End = midTop });
                    break;
                case 3: // ChevronDown
                    segments.Add(new BraceSegment { Start = aTop, End = midBot });
                    segments.Add(new BraceSegment { Start = bTop, End = midBot });
                    break;
                case 4: // CrossX
                    segments.Add(new BraceSegment { Start = aBot, End = bTop });
                    segments.Add(new BraceSegment { Start = bBot, End = aTop });
                    break;
                case 5: // KneeBraces
                    double span = Math.Sqrt(Math.Pow(originB.X - originA.X, 2) + Math.Pow(originB.Y - originA.Y, 2));
                    double kneeL = Math.Min(Math.Max(span * 0.25, 450.0), 1200.0);
                    double ratio = span > 1.0 ? kneeL / span : 0.25;
                    Point3d aKneeOnBeam = new Point3d(aTop.X + (bTop.X - aTop.X) * ratio, aTop.Y + (bTop.Y - aTop.Y) * ratio, zTopA);
                    Point3d bKneeOnBeam = new Point3d(bTop.X - (bTop.X - aTop.X) * ratio, bTop.Y - (bTop.Y - aTop.Y) * ratio, zTopB);
                    Point3d aKneeOnCol = new Point3d(aTop.X, aTop.Y, Math.Max(zBotA, zTopA - kneeL));
                    Point3d bKneeOnCol = new Point3d(bTop.X, bTop.Y, Math.Max(zBotB, zTopB - kneeL));
                    segments.Add(new BraceSegment { Start = aKneeOnCol, End = aKneeOnBeam });
                    segments.Add(new BraceSegment { Start = bKneeOnCol, End = bKneeOnBeam });
                    break;
            }

            return segments;
        }

        /// <summary>按关联立柱（若被删则用缓存坐标）原位重建整个斜撑 Group。</summary>
        public static StoredBraceRecord RebuildBraceGroup(Database db, StoredBraceRecord record, out bool detached)
        {
            detached = false;
            if (db == null || record == null) return record;

            Point3d originA = record.CachedColAOrigin;
            double heightA = record.CachedColAHeight;
            string secA = record.CachedColASection;
            Point3d originB = record.CachedColBOrigin;
            double heightB = record.CachedColBHeight;
            string secB = record.CachedColBSection;

            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                bool aliveA = TryReadColumnSnapshot(db, tr, record.ColumnAHandle, ref originA, ref heightA, ref secA);
                bool aliveB = TryReadColumnSnapshot(db, tr, record.ColumnBHandle, ref originB, ref heightB, ref secB);
                detached = !aliveA || !aliveB;

                record.CachedColAOrigin = originA;
                record.CachedColAHeight = heightA;
                record.CachedColASection = secA;
                record.CachedColBOrigin = originB;
                record.CachedColBHeight = heightB;
                record.CachedColBSection = secB;

                BraceDataStorage.DeleteBraceGroup(db, tr, record);
                tr.Commit();
            }

            var segments = BuildBraceSegments(
                originA, heightA, originB, heightB,
                record.Pattern, record.BottomOffsetMm, record.TopOffsetMm);

            var secObj = SectionCatalogService.GetByName(record.SectionName);
            var colPartA = new SteelStructureBuilder.SolidMemberPart
            {
                RoleName = "立柱",
                Section = SectionCatalogService.GetByName(secA),
                StartPt = originA,
                EndPt = originA + new Vector3d(0, 0, Math.Max(heightA, 200.0))
            };
            var colPartB = new SteelStructureBuilder.SolidMemberPart
            {
                RoleName = "立柱",
                Section = SectionCatalogService.GetByName(secB),
                StartPt = originB,
                EndPt = originB + new Vector3d(0, 0, Math.Max(heightB, 200.0))
            };

            var createdIds = new List<ObjectId>();
            int idx = 1;
            foreach (BraceSegment seg in segments)
            {
                double dx = seg.End.X - seg.Start.X;
                double dy = seg.End.Y - seg.Start.Y;
                double dz = seg.End.Z - seg.Start.Z;
                double horiz = Math.Sqrt(dx * dx + dy * dy);
                if (horiz < 20.0) continue;

                var bp = new SteelStructureParams
                {
                    StructureType = ParametricStructureType.LinearSteelMember,
                    Tag = $"XC-{idx++:D2}",
                    ColumnSection = record.SectionName,
                    BeamSection = record.SectionName,
                    BraceSection = record.SectionName,
                    Material = record.MaterialName,
                    Origin = seg.Start,
                    Span = Math.Round(horiz, 1),
                    RotationRad = Math.Atan2(dy, dx),
                    EndPointOffsetZ = Math.Round(dz, 1),
                    LockBaseElevation = false
                };

                ObjectId newId = SteelStructureBuilder.AppendToCurrentDatabase(db, bp);
                if (!newId.IsNull)
                {
                    if (record.AutoTrimToColumns)
                    {
                        using (Transaction tr = db.TransactionManager.StartTransaction())
                        {
                            if (tr.GetObject(newId, OpenMode.ForWrite, false) is Solid3d braceSolid)
                            {
                                var proxy = new SteelStructureBuilder.SolidMemberPart
                                {
                                    Solid = braceSolid.Clone() as Solid3d,
                                    RoleName = "斜撑",
                                    Section = secObj,
                                    StartPt = seg.Start,
                                    EndPt = seg.End
                                };
                                if (proxy.Solid != null)
                                {
                                    bool hasTrim = false;
                                    if (SteelJointService.TryPlanFlushTrim(proxy, colPartA, 0.0,
                                        out bool tStartA, out Point3d ptA, out Vector3d nA, out double extA))
                                    {
                                        bp.SetTrimRecordForEnd(new MemberTrimRecord
                                        {
                                            ModeInt = (int)JointTrimMode.FlushToPrimary,
                                            TrimStartEnd = tStartA,
                                            TargetHandle = record.ColumnAHandle ?? string.Empty,
                                            PlanePointX = ptA.X, PlanePointY = ptA.Y, PlanePointZ = ptA.Z,
                                            KeepNormalX = nA.X, KeepNormalY = nA.Y, KeepNormalZ = nA.Z,
                                            ExtendMm = extA
                                        });
                                        hasTrim = true;
                                    }
                                    if (SteelJointService.TryPlanFlushTrim(proxy, colPartB, 0.0,
                                        out bool tStartB, out Point3d ptB, out Vector3d nB, out double extB))
                                    {
                                        bp.SetTrimRecordForEnd(new MemberTrimRecord
                                        {
                                            ModeInt = (int)JointTrimMode.FlushToPrimary,
                                            TrimStartEnd = tStartB,
                                            TargetHandle = record.ColumnBHandle ?? string.Empty,
                                            PlanePointX = ptB.X, PlanePointY = ptB.Y, PlanePointZ = ptB.Z,
                                            KeepNormalX = nB.X, KeepNormalY = nB.Y, KeepNormalZ = nB.Z,
                                            ExtendMm = extB
                                        });
                                        hasTrim = true;
                                    }
                                    if (hasTrim && SteelJointService.ApplyPersistedTrims(db, braceSolid, bp, tr))
                                    {
                                        SteelDataStorage.WriteParams(tr, braceSolid, bp);
                                    }
                                    proxy.Solid?.Dispose();
                                }
                            }
                            tr.Commit();
                        }
                    }
                    createdIds.Add(newId);
                }
            }

            if (createdIds.Count > 0)
            {
                using (Transaction tr = db.TransactionManager.StartTransaction())
                {
                    record.MemberEntityIds = createdIds;
                    BraceDataStorage.SaveBraceGroupAndData(db, tr, createdIds, record);
                    tr.Commit();
                }
            }

            return record;
        }

        /// <summary>当立柱或横梁参数更新后，自动联动刷新所有关联的斜撑与深化节点。</summary>
        public static (int UpdatedBraces, int UpdatedConnections) ReconcileAfterMemberUpdated(Database db, ObjectId updatedMemberId)
        {
            if (db == null || updatedMemberId.IsNull) return (0, 0);

            string targetHandle = string.Empty;
            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                if (tr.GetObject(updatedMemberId, OpenMode.ForRead) is Entity ent)
                    targetHandle = ent.Handle.ToString();
                tr.Commit();
            }

            if (string.IsNullOrWhiteSpace(targetHandle)) return (0, 0);

            int updatedBraces = 0;
            foreach (StoredBraceRecord brace in BraceDataStorage.CollectAllBraces(db))
            {
                if (string.Equals(brace.ColumnAHandle, targetHandle, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(brace.ColumnBHandle, targetHandle, StringComparison.OrdinalIgnoreCase))
                {
                    RebuildBraceGroup(db, brace, out _);
                    updatedBraces++;
                }
            }

            int updatedConnections = 0;
            foreach (StoredConnectionRecord conn in ConnectionDataStorage.CollectConnections(db))
            {
                bool matchMain = string.Equals(conn.MainHandle, targetHandle, StringComparison.OrdinalIgnoreCase);
                bool matchSec = string.Equals(conn.SecondaryHandle, targetHandle, StringComparison.OrdinalIgnoreCase);
                if (!matchMain && !matchSec) continue;

                RebuildConnectionFromMemberHandles(db, conn);
                updatedConnections++;
            }

            // 同步联动重切：若其它独立横杆/斜撑的 TrimRecords 引用了当前更新构件，自动按新截面重切
            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                BlockTable bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                BlockTableRecord ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForRead);
                foreach (ObjectId oid in ms)
                {
                    if (oid == updatedMemberId) continue;
                    if (!(tr.GetObject(oid, OpenMode.ForRead) is Solid3d solid)) continue;
                    if (!SteelDataStorage.TryReadParams(solid, out SteelStructureParams tp) ||
                        tp?.TrimRecords == null || tp.TrimRecords.Count == 0)
                        continue;

                    bool refsTarget = tp.TrimRecords.Any(r =>
                        r != null && string.Equals(r.TargetHandle, targetHandle, StringComparison.OrdinalIgnoreCase));
                    if (!refsTarget) continue;

                    solid.UpgradeOpen();
                    if (SteelJointService.ApplyPersistedTrims(db, solid, tp, tr))
                    {
                        SteelDataStorage.WriteParams(tr, solid, tp);
                    }
                }
                tr.Commit();
            }

            return (updatedBraces, updatedConnections);
        }

        private static void RebuildConnectionFromMemberHandles(Database db, StoredConnectionRecord conn)
        {
            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                if (BraceDataStorage.TryResolveHandleObjectId(db, conn.MainHandle, out ObjectId mainId) &&
                    tr.GetObject(mainId, OpenMode.ForRead) is Entity mainEnt &&
                    SteelDataStorage.TryReadParams(mainEnt, out SteelStructureParams mp) && mp != null)
                {
                    string secName = mp.StructureType == ParametricStructureType.SteelColumn
                        ? mp.ColumnSection
                        : (!string.IsNullOrWhiteSpace(mp.BeamSection) ? mp.BeamSection : mp.BraceSection);
                    SectionProfile prof = SectionCatalogService.TryFindByName(secName);
                    if (prof != null) conn.Input.MainSection = prof;

                    if (conn.Input.ConnectionType == ConnectionType.ColumnBasePlate ||
                        conn.Input.ConnectionType == ConnectionType.ColumnBaseEmbedded)
                    {
                        conn.Origin = mp.Origin;
                    }
                }

                if (BraceDataStorage.TryResolveHandleObjectId(db, conn.SecondaryHandle, out ObjectId secId) &&
                    tr.GetObject(secId, OpenMode.ForRead) is Entity secEnt &&
                    SteelDataStorage.TryReadParams(secEnt, out SteelStructureParams sp) && sp != null)
                {
                    string secName = !string.IsNullOrWhiteSpace(sp.BeamSection) ? sp.BeamSection : sp.BraceSection;
                    SectionProfile prof = SectionCatalogService.TryFindByName(secName);
                    if (prof != null) conn.Input.SecondarySection = prof;
                }

                ConnectionDataStorage.DeleteConnectionGroup(db, tr, conn);
                ConnectionCalculationResult calc = ConnectionCalculationService.Calculate(conn.Input);

                BlockTable bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                BlockTableRecord ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForWrite);
                Connection3DSolidBuilder.BuildAndPersistConnectionGroup(
                    db, tr, ms, conn.Origin, conn.MainAxis, conn.SecondaryAxis,
                    conn.Input, calc, conn.MainHandle, conn.SecondaryHandle, conn.GroupName);

                tr.Commit();
            }
        }

        private static bool TryReadColumnSnapshot(
            Database db,
            Transaction tr,
            string handleHex,
            ref Point3d origin,
            ref double height,
            ref string sectionName)
        {
            if (!BraceDataStorage.TryResolveHandleObjectId(db, handleHex, out ObjectId id))
                return false;

            if (tr.GetObject(id, OpenMode.ForRead) is Entity ent &&
                SteelDataStorage.TryReadParams(ent, out SteelStructureParams p) && p != null)
            {
                origin = p.Origin;
                height = Math.Max(200.0, p.Height);
                if (!string.IsNullOrWhiteSpace(p.ColumnSection))
                    sectionName = p.ColumnSection;
                return true;
            }

            return false;
        }
    }
}

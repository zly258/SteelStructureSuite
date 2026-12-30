using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using SteelStructureSuite.Domain.Connection;
using SteelStructureSuite.Domain.Models;

namespace SteelStructureSuite.Services.Modeling
{
    /// <summary>节点实体在 DWG 中的持久化记录（含完整参数、空间坐标架与编组信息）</summary>
    public sealed class StoredConnectionRecord
    {
        public ConnectionDesignInput Input { get; set; } = new ConnectionDesignInput();
        public Point3d Origin { get; set; } = Point3d.Origin;
        public Vector3d MainAxis { get; set; } = Vector3d.ZAxis;
        public Vector3d SecondaryAxis { get; set; } = Vector3d.XAxis;
        public string MainHandle { get; set; } = string.Empty;
        public string SecondaryHandle { get; set; } = string.Empty;
        public string GroupName { get; set; } = string.Empty;
        public List<ObjectId> MemberEntityIds { get; set; } = new List<ObjectId>();
    }

    /// <summary>
    /// 节点三维整体编组与 XRecord 参数持久化服务：
    /// 1. 将同一节点的全部钢板与高强螺栓实体编入 AutoCAD Group，实现整体选中、移动与删除；
    /// 2. 将完整 ConnectionDesignInput 与空间坐标架写入扩展字典 XRecord，支持原位修改与放置后一键出报告。
    /// </summary>
    public static class ConnectionDataStorage
    {
        public const string DictEntryName = "STEEL_CONN_DATA_V1";
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        /// <summary>将完整节点参数 XRecord 直接写入节点块参照（BlockReference）。</summary>
        public static void SaveConnectionBlockData(Transaction tr, ObjectId blockRefId, StoredConnectionRecord record)
        {
            if (tr == null || blockRefId.IsNull || record == null) return;
            Entity ent = tr.GetObject(blockRefId, OpenMode.ForWrite) as Entity;
            if (ent == null) return;

            if (ent.ExtensionDictionary.IsNull)
                ent.CreateExtensionDictionary();

            DBDictionary extDict = (DBDictionary)tr.GetObject(ent.ExtensionDictionary, OpenMode.ForWrite);
            using (ResultBuffer rb = BuildRecordBuffer(record))
            {
                Xrecord xrec = new Xrecord { Data = rb };
                extDict.SetAt(DictEntryName, xrec);
                tr.AddNewlyCreatedDBObject(xrec, true);
            }
        }

        /// <summary>将生成的节点实体列表编组并写入 XRecord 元数据。</summary>
        public static string SaveConnectionGroupAndData(
            Database db,
            Transaction tr,
            IList<ObjectId> entityIds,
            StoredConnectionRecord record)
        {
            if (db == null || tr == null || entityIds == null || entityIds.Count == 0 || record == null)
                return string.Empty;

            string safeId = SanitizeGroupToken(record.Input?.ConnectionId ?? "JD");
            string groupName = string.IsNullOrWhiteSpace(record.GroupName)
                ? $"SS_CONN_{safeId}_{Guid.NewGuid():N}".Substring(0, Math.Min(32, $"SS_CONN_{safeId}_{Guid.NewGuid():N}".Length))
                : record.GroupName;

            DBDictionary groupDict = (DBDictionary)tr.GetObject(db.GroupDictionaryId, OpenMode.ForWrite);
            if (groupDict.Contains(groupName))
            {
                groupName = $"SS_CONN_{safeId}_{Guid.NewGuid().ToString("N").Substring(0, 8)}";
            }

            Group grp = new Group($"参数化节点 {record.Input?.ConnectionId}", true);
            foreach (ObjectId id in entityIds)
            {
                if (!id.IsNull && !id.IsErased)
                    grp.Append(id);
            }
            groupDict.SetAt(groupName, grp);
            tr.AddNewlyCreatedDBObject(grp, true);
            record.GroupName = groupName;

            ResultBuffer rb = BuildRecordBuffer(record);
            try
            {
                foreach (ObjectId id in entityIds)
                {
                    if (id.IsNull || id.IsErased) continue;
                    Entity ent = tr.GetObject(id, OpenMode.ForWrite) as Entity;
                    if (ent == null) continue;

                    if (ent.ExtensionDictionary.IsNull)
                        ent.CreateExtensionDictionary();

                    DBDictionary extDict = (DBDictionary)tr.GetObject(ent.ExtensionDictionary, OpenMode.ForWrite);
                    Xrecord xrec = new Xrecord { Data = rb };
                    extDict.SetAt(DictEntryName, xrec);
                    tr.AddNewlyCreatedDBObject(xrec, true);
                }
            }
            finally
            {
                rb.Dispose();
            }

            return groupName;
        }

        /// <summary>从任意节点实体读取完整节点参数及所属编组的全部实体。</summary>
        public static bool TryReadConnectionData(Transaction tr, Entity entity, out StoredConnectionRecord record)
        {
            record = null;
            if (tr == null || entity == null || entity.ExtensionDictionary.IsNull)
                return false;

            DBDictionary extDict = tr.GetObject(entity.ExtensionDictionary, OpenMode.ForRead) as DBDictionary;
            if (extDict == null || !extDict.Contains(DictEntryName))
                return false;

            ObjectId xrecId = extDict.GetAt(DictEntryName);
            Xrecord xrec = tr.GetObject(xrecId, OpenMode.ForRead) as Xrecord;
            if (xrec?.Data == null)
                return false;

            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            using (ResultBuffer rb = xrec.Data)
            {
                foreach (TypedValue tv in rb)
                {
                    if (tv.Value is string s)
                    {
                        int eq = s.IndexOf('=');
                        if (eq > 0)
                        {
                            map[s.Substring(0, eq)] = s.Substring(eq + 1);
                        }
                    }
                }
            }

            if (map.Count == 0) return false;

            record = ParseRecordMap(map);
            ResolveGroupMembers(entity.Database, tr, record, entity.ObjectId);
            return true;
        }

        /// <summary>擦除节点块参照/编组实体并清理对应块定义/Group，用于原位重建。</summary>
        public static void DeleteConnectionGroup(Database db, Transaction tr, StoredConnectionRecord record)
        {
            if (db == null || tr == null || record == null) return;

            ObjectId oldBlockDefId = ObjectId.Null;
            foreach (ObjectId id in record.MemberEntityIds)
            {
                if (id.IsNull || id.IsErased) continue;
                try
                {
                    DBObject obj = tr.GetObject(id, OpenMode.ForWrite);
                    if (obj is BlockReference br)
                        oldBlockDefId = br.BlockTableRecord;
                    if (!obj.IsErased) obj.Erase();
                }
                catch (System.Exception exSilent1) { System.Diagnostics.Trace.TraceWarning("[ConnectionDataStorage] " + exSilent1.Message); }
            }

            if (!oldBlockDefId.IsNull && !oldBlockDefId.IsErased)
            {
                try
                {
                    BlockTableRecord btr = tr.GetObject(oldBlockDefId, OpenMode.ForWrite) as BlockTableRecord;
                    if (btr != null && btr.Name.StartsWith("SS_CONN_", StringComparison.OrdinalIgnoreCase))
                    {
                        btr.Erase();
                    }
                }
                catch (System.Exception exSilent2) { System.Diagnostics.Trace.TraceWarning("[ConnectionDataStorage] " + exSilent2.Message); }
            }

            if (!string.IsNullOrWhiteSpace(record.GroupName))
            {
                DBDictionary groupDict = (DBDictionary)tr.GetObject(db.GroupDictionaryId, OpenMode.ForRead);
                if (groupDict.Contains(record.GroupName))
                {
                    groupDict.UpgradeOpen();
                    ObjectId grpId = groupDict.GetAt(record.GroupName);
                    groupDict.Remove(record.GroupName);
                    DBObject grpObj = tr.GetObject(grpId, OpenMode.ForWrite);
                    if (!grpObj.IsErased) grpObj.Erase();
                }
            }
        }

        /// <summary>从选定实体或全图模型空间收集去重后的节点记录。</summary>
        public static List<StoredConnectionRecord> CollectConnections(Database db, IEnumerable<ObjectId> candidateIds = null)
        {
            var results = new List<StoredConnectionRecord>();
            if (db == null) return results;

            var seenKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                IEnumerable<ObjectId> ids = candidateIds;
                if (ids == null)
                {
                    BlockTable bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                    BlockTableRecord ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForRead);
                    var msList = new List<ObjectId>();
                    foreach (ObjectId id in ms) msList.Add(id);
                    ids = msList;
                }

                foreach (ObjectId id in ids)
                {
                    if (id.IsNull || id.IsErased) continue;
                    Entity ent = tr.GetObject(id, OpenMode.ForRead) as Entity;
                    if (ent == null) continue;

                    if (TryReadConnectionData(tr, ent, out StoredConnectionRecord rec))
                    {
                        string key = !string.IsNullOrWhiteSpace(rec.GroupName)
                            ? rec.GroupName
                            : $"{rec.Input.ConnectionId}_{rec.Origin.X:F1}_{rec.Origin.Y:F1}_{rec.Origin.Z:F1}";
                        if (seenKeys.Add(key))
                            results.Add(rec);
                    }
                }

                tr.Commit();
            }

            return results;
        }

        private static void ResolveGroupMembers(Database db, Transaction tr, StoredConnectionRecord record, ObjectId fallbackId)
        {
            record.MemberEntityIds.Clear();
            if (db != null && !string.IsNullOrWhiteSpace(record.GroupName))
            {
                DBDictionary groupDict = (DBDictionary)tr.GetObject(db.GroupDictionaryId, OpenMode.ForRead);
                if (groupDict.Contains(record.GroupName))
                {
                    Group grp = tr.GetObject(groupDict.GetAt(record.GroupName), OpenMode.ForRead) as Group;
                    if (grp != null)
                    {
                        foreach (ObjectId id in grp.GetAllEntityIds())
                        {
                            if (!id.IsNull && !id.IsErased)
                                record.MemberEntityIds.Add(id);
                        }
                    }
                }
            }

            if (record.MemberEntityIds.Count == 0 && !fallbackId.IsNull)
                record.MemberEntityIds.Add(fallbackId);
        }

        private static ResultBuffer BuildRecordBuffer(StoredConnectionRecord r)
        {
            ConnectionDesignInput i = r.Input ?? new ConnectionDesignInput();
            var pairs = new List<string>
            {
                $"Origin={FormatPoint(r.Origin)}",
                $"MainAxis={FormatVector(r.MainAxis)}",
                $"SecondaryAxis={FormatVector(r.SecondaryAxis)}",
                $"MainHandle={r.MainHandle ?? string.Empty}",
                $"SecondaryHandle={r.SecondaryHandle ?? string.Empty}",
                $"GroupName={r.GroupName ?? string.Empty}",
                $"ConnectionId={i.ConnectionId ?? "JD-01"}",
                $"NodeLabel={i.NodeLabel ?? string.Empty}",
                $"ProjectName={i.ProjectName ?? string.Empty}",
                $"ConnectionType={i.ConnectionType}",
                $"MainSec={FormatSection(i.MainSection)}",
                $"SecSec={FormatSection(i.SecondarySection)}",
                $"MainGrade={i.MainSteelGrade}",
                $"SecGrade={i.SecondarySteelGrade}",
                $"PlateGrade={i.PlateSteelGrade}",
                $"Angle={i.IntersectionAngleDeg.ToString("R", Inv)}",
                $"Seismic={i.SeismicIntensity.ToString(Inv)}",
                $"Shear={i.ShearKn.ToString("R", Inv)}",
                $"Moment={i.MomentKnM.ToString("R", Inv)}",
                $"Axial={i.AxialKn.ToString("R", Inv)}",
                $"PlateT={i.PlateThicknessMm.ToString("R", Inv)}",
                $"PlateW={i.PlateWidthMm.ToString("R", Inv)}",
                $"PlateH={i.PlateHeightMm.ToString("R", Inv)}",
                $"ExtEndPlate={(i.IsExtendedEndPlate ? "1" : "0")}",
                $"EndExtTop={i.EndPlateTopExtensionMm.ToString("R", Inv)}",
                $"EndExtBot={i.EndPlateBottomExtensionMm.ToString("R", Inv)}",
                $"EndClear={i.EndClearanceMm.ToString("R", Inv)}",
                $"HasColStiff={(i.HasColumnWebStiffener ? "1" : "0")}",
                $"ColStiffT={i.ColumnStiffenerThicknessMm.ToString("R", Inv)}",
                $"HasEpStiff={(i.HasEndPlateStiffener ? "1" : "0")}",
                $"EpStiffT={i.EndPlateStiffenerThicknessMm.ToString("R", Inv)}",
                $"HasShearKey={(i.HasShearKey ? "1" : "0")}",
                $"ShearKeyH={i.ShearKeyHeightMm.ToString("R", Inv)}",
                $"ShearKeyT={i.ShearKeyThicknessMm.ToString("R", Inv)}",
                $"BoltKind={i.BoltKind}",
                $"BoltGrade={i.BoltGrade}",
                $"BoltDia={i.BoltDiameterMm.ToString(Inv)}",
                $"BoltRows={i.BoltRows.ToString(Inv)}",
                $"BoltCols={i.BoltColumns.ToString(Inv)}",
                $"BoltPitch={i.BoltPitchMm.ToString("R", Inv)}",
                $"BoltGauge={i.BoltGaugeMm.ToString("R", Inv)}",
                $"EdgeDist={i.EdgeDistanceMm.ToString("R", Inv)}",
                $"EndDist={i.EndDistanceMm.ToString("R", Inv)}",
                $"WeldLeg={i.WebFilletLegMm.ToString("R", Inv)}",
                $"AnchorDia={i.AnchorBoltDiameterMm.ToString(Inv)}",
                $"AnchorQty={i.AnchorBoltCount.ToString(Inv)}",
                $"AnchorEmbed={i.AnchorEmbedDepthMm.ToString("R", Inv)}",
                $"EmbedDepth={i.EmbeddedDepthMm.ToString("R", Inv)}",
                $"RoofSlope={i.RoofSlopeRatio.ToString("R", Inv)}",
                $"CorbelLen={i.CorbelCantileverLengthMm.ToString("R", Inv)}",
                $"CorbelRoot={i.CorbelRootDepthMm.ToString("R", Inv)}",
                $"CorbelTip={i.CorbelTipDepthMm.ToString("R", Inv)}",
                $"TubeGap={i.TubularGapMm.ToString("R", Inv)}",
                $"TubeRect={(i.IsRectangularTubularJoint ? "1" : "0")}",
                $"DblAngleLeg={i.DoubleAngleLegMm.ToString("R", Inv)}",
                $"DblAngleThk={i.DoubleAngleThicknessMm.ToString("R", Inv)}"
            };

            var tvs = pairs.Select(p => new TypedValue((int)DxfCode.Text, p)).ToArray();
            return new ResultBuffer(tvs);
        }

        private static StoredConnectionRecord ParseRecordMap(Dictionary<string, string> m)
        {
            var r = new StoredConnectionRecord
            {
                Origin = ParsePoint(Get(m, "Origin"), Point3d.Origin),
                MainAxis = ParseVector(Get(m, "MainAxis"), Vector3d.ZAxis),
                SecondaryAxis = ParseVector(Get(m, "SecondaryAxis"), Vector3d.XAxis),
                MainHandle = Get(m, "MainHandle"),
                SecondaryHandle = Get(m, "SecondaryHandle"),
                GroupName = Get(m, "GroupName")
            };

            var i = r.Input;
            i.ConnectionId = Get(m, "ConnectionId", i.ConnectionId);
            i.NodeLabel = Get(m, "NodeLabel", i.NodeLabel);
            i.ProjectName = Get(m, "ProjectName", i.ProjectName);
            if (Enum.TryParse(Get(m, "ConnectionType"), true, out ConnectionType ct)) i.ConnectionType = ct;
            i.MainSection = ParseSection(Get(m, "MainSec"), i.MainSection);
            i.SecondarySection = ParseSection(Get(m, "SecSec"), i.SecondarySection);
            if (Enum.TryParse(Get(m, "MainGrade"), true, out SteelGrade mg)) i.MainSteelGrade = mg;
            if (Enum.TryParse(Get(m, "SecGrade"), true, out SteelGrade sg)) i.SecondarySteelGrade = sg;
            if (Enum.TryParse(Get(m, "PlateGrade"), true, out SteelGrade pg)) i.PlateSteelGrade = pg;
            i.IntersectionAngleDeg = ParseD(Get(m, "Angle"), i.IntersectionAngleDeg);
            i.SeismicIntensity = ParseI(Get(m, "Seismic"), i.SeismicIntensity);
            i.ShearKn = ParseD(Get(m, "Shear"), i.ShearKn);
            i.MomentKnM = ParseD(Get(m, "Moment"), i.MomentKnM);
            i.AxialKn = ParseD(Get(m, "Axial"), i.AxialKn);
            i.PlateThicknessMm = ParseD(Get(m, "PlateT"), i.PlateThicknessMm);
            i.PlateWidthMm = ParseD(Get(m, "PlateW"), i.PlateWidthMm);
            i.PlateHeightMm = ParseD(Get(m, "PlateH"), i.PlateHeightMm);
            i.IsExtendedEndPlate = Get(m, "ExtEndPlate", "1") == "1";
            i.EndPlateTopExtensionMm = ParseD(Get(m, "EndExtTop"), i.EndPlateTopExtensionMm);
            i.EndPlateBottomExtensionMm = ParseD(Get(m, "EndExtBot"), i.EndPlateBottomExtensionMm);
            i.EndClearanceMm = ParseD(Get(m, "EndClear"), i.EndClearanceMm);
            i.HasColumnWebStiffener = Get(m, "HasColStiff", "1") == "1";
            i.ColumnStiffenerThicknessMm = ParseD(Get(m, "ColStiffT"), i.ColumnStiffenerThicknessMm);
            i.HasEndPlateStiffener = Get(m, "HasEpStiff", "1") == "1";
            i.EndPlateStiffenerThicknessMm = ParseD(Get(m, "EpStiffT"), i.EndPlateStiffenerThicknessMm);
            i.HasShearKey = Get(m, "HasShearKey", "0") == "1";
            i.ShearKeyHeightMm = ParseD(Get(m, "ShearKeyH"), i.ShearKeyHeightMm);
            i.ShearKeyThicknessMm = ParseD(Get(m, "ShearKeyT"), i.ShearKeyThicknessMm);
            if (Enum.TryParse(Get(m, "BoltKind"), true, out BoltConnectionKind bk)) i.BoltKind = bk;
            if (Enum.TryParse(Get(m, "BoltGrade"), true, out BoltGrade bg)) i.BoltGrade = bg;
            i.BoltDiameterMm = ParseI(Get(m, "BoltDia"), i.BoltDiameterMm);
            i.BoltRows = ParseI(Get(m, "BoltRows"), i.BoltRows);
            i.BoltColumns = ParseI(Get(m, "BoltCols"), i.BoltColumns);
            i.BoltPitchMm = ParseD(Get(m, "BoltPitch"), i.BoltPitchMm);
            i.BoltGaugeMm = ParseD(Get(m, "BoltGauge"), i.BoltGaugeMm);
            i.EdgeDistanceMm = ParseD(Get(m, "EdgeDist"), i.EdgeDistanceMm);
            i.EndDistanceMm = ParseD(Get(m, "EndDist"), i.EndDistanceMm);
            i.WebFilletLegMm = ParseD(Get(m, "WeldLeg"), i.WebFilletLegMm);
            i.AnchorBoltDiameterMm = ParseI(Get(m, "AnchorDia"), i.AnchorBoltDiameterMm);
            i.AnchorBoltCount = ParseI(Get(m, "AnchorQty"), i.AnchorBoltCount);
            i.AnchorEmbedDepthMm = ParseD(Get(m, "AnchorEmbed"), i.AnchorEmbedDepthMm);
            i.EmbeddedDepthMm = ParseD(Get(m, "EmbedDepth"), i.EmbeddedDepthMm);
            i.RoofSlopeRatio = ParseD(Get(m, "RoofSlope"), i.RoofSlopeRatio);
            i.CorbelCantileverLengthMm = ParseD(Get(m, "CorbelLen"), i.CorbelCantileverLengthMm);
            i.CorbelRootDepthMm = ParseD(Get(m, "CorbelRoot"), i.CorbelRootDepthMm);
            i.CorbelTipDepthMm = ParseD(Get(m, "CorbelTip"), i.CorbelTipDepthMm);
            i.TubularGapMm = ParseD(Get(m, "TubeGap"), i.TubularGapMm);
            i.IsRectangularTubularJoint = Get(m, "TubeRect", "0") == "1";
            i.DoubleAngleLegMm = ParseD(Get(m, "DblAngleLeg"), i.DoubleAngleLegMm);
            i.DoubleAngleThicknessMm = ParseD(Get(m, "DblAngleThk"), i.DoubleAngleThicknessMm);

            return r;
        }

        private static string Get(Dictionary<string, string> m, string key, string fallback = "")
            => m.TryGetValue(key, out string v) ? v : fallback;

        private static double ParseD(string s, double fallback)
            => double.TryParse(s, NumberStyles.Float, Inv, out double v) ? v : fallback;

        private static int ParseI(string s, int fallback)
            => int.TryParse(s, NumberStyles.Integer, Inv, out int v) ? v : fallback;

        private static string FormatPoint(Point3d p)
            => $"{p.X.ToString("R", Inv)},{p.Y.ToString("R", Inv)},{p.Z.ToString("R", Inv)}";

        private static Point3d ParsePoint(string s, Point3d fallback)
        {
            if (string.IsNullOrWhiteSpace(s)) return fallback;
            string[] parts = s.Split(',');
            if (parts.Length != 3) return fallback;
            return new Point3d(ParseD(parts[0], fallback.X), ParseD(parts[1], fallback.Y), ParseD(parts[2], fallback.Z));
        }

        private static string FormatVector(Vector3d v)
            => $"{v.X.ToString("R", Inv)},{v.Y.ToString("R", Inv)},{v.Z.ToString("R", Inv)}";

        private static Vector3d ParseVector(string s, Vector3d fallback)
        {
            if (string.IsNullOrWhiteSpace(s)) return fallback;
            string[] parts = s.Split(',');
            if (parts.Length != 3) return fallback;
            var vec = new Vector3d(ParseD(parts[0], fallback.X), ParseD(parts[1], fallback.Y), ParseD(parts[2], fallback.Z));
            return vec.Length > 1e-6 ? vec.GetNormal() : fallback;
        }

        private static string FormatSection(SectionProfile s)
        {
            if (s == null) return string.Empty;
            return $"{s.Name ?? "HW300x300x10x15"}|{s.H.ToString("R", Inv)}|{s.B.ToString("R", Inv)}|{s.Tw.ToString("R", Inv)}|{s.Tf.ToString("R", Inv)}";
        }

        private static SectionProfile ParseSection(string raw, SectionProfile fallback)
        {
            if (string.IsNullOrWhiteSpace(raw)) return fallback;
            string[] parts = raw.Split('|');
            if (parts.Length < 5) return fallback;
            return new SectionProfile
            {
                Name = parts[0],
                H = ParseD(parts[1], fallback?.H ?? 300),
                B = ParseD(parts[2], fallback?.B ?? 300),
                Tw = ParseD(parts[3], fallback?.Tw ?? 10),
                Tf = ParseD(parts[4], fallback?.Tf ?? 15)
            };
        }

        private static string SanitizeGroupToken(string raw)
        {
            var chars = (raw ?? "JD").Where(c => char.IsLetterOrDigit(c) || c == '_' || c == '-').ToArray();
            return chars.Length > 0 ? new string(chars) : "JD";
        }
    }
}

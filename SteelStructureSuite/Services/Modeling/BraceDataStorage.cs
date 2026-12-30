using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;

namespace SteelStructureSuite.Services.Modeling
{
    /// <summary>柱间斜撑整体在 DWG 中的持久化记录（含形式、关联立柱句柄与缓存几何）</summary>
    public sealed class StoredBraceRecord
    {
        public int Pattern { get; set; } = 4; // 默认 CrossX
        public string SectionName { get; set; } = "L75x6";
        public string MaterialName { get; set; } = "Q235B";
        public double BottomOffsetMm { get; set; } = 150.0;
        public double TopOffsetMm { get; set; } = 150.0;
        public bool AutoTrimToColumns { get; set; } = true;
        public string ColumnAHandle { get; set; } = string.Empty;
        public string ColumnBHandle { get; set; } = string.Empty;
        public Point3d CachedColAOrigin { get; set; } = Point3d.Origin;
        public double CachedColAHeight { get; set; } = 4000.0;
        public string CachedColASection { get; set; } = "HW250x250x9x14";
        public Point3d CachedColBOrigin { get; set; } = new Point3d(4000, 0, 0);
        public double CachedColBHeight { get; set; } = 4000.0;
        public string CachedColBSection { get; set; } = "HW250x250x9x14";
        public string GroupName { get; set; } = string.Empty;
        public List<ObjectId> MemberEntityIds { get; set; } = new List<ObjectId>();
    }

    /// <summary>
    /// 柱间斜撑整体编组与 XRecord 持久化服务：
    /// 1. 将同一斜撑系统的全部斜杆（如 X 撑的两根交叉斜杆）编入 AutoCAD Group，实现整体选中与双击修改形式；
    /// 2. 持久化关联的两根立柱句柄及缓存坐标，支持立柱变更联动刷新与立柱删除后的安全容错。
    /// </summary>
    public static class BraceDataStorage
    {
        public const string DictEntryName = "STEEL_BRACE_DATA_V1";
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public static string SaveBraceGroupAndData(
            Database db,
            Transaction tr,
            IList<ObjectId> entityIds,
            StoredBraceRecord record)
        {
            if (db == null || tr == null || entityIds == null || entityIds.Count == 0 || record == null)
                return string.Empty;

            string groupName = string.IsNullOrWhiteSpace(record.GroupName)
                ? $"SS_BRACE_{Guid.NewGuid().ToString("N").Substring(0, 10)}"
                : record.GroupName;

            DBDictionary groupDict = (DBDictionary)tr.GetObject(db.GroupDictionaryId, OpenMode.ForWrite);
            if (groupDict.Contains(groupName))
            {
                groupName = $"SS_BRACE_{Guid.NewGuid().ToString("N").Substring(0, 10)}";
            }

            Group grp = new Group("参数化立面斜撑", true);
            foreach (ObjectId id in entityIds)
            {
                if (!id.IsNull && !id.IsErased)
                    grp.Append(id);
            }
            groupDict.SetAt(groupName, grp);
            tr.AddNewlyCreatedDBObject(grp, true);
            record.GroupName = groupName;

            ResultBuffer rb = BuildBuffer(record);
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

        public static bool TryReadBraceData(Transaction tr, Entity entity, out StoredBraceRecord record)
        {
            record = null;
            if (tr == null || entity == null || entity.ExtensionDictionary.IsNull)
                return false;

            DBDictionary extDict = tr.GetObject(entity.ExtensionDictionary, OpenMode.ForRead) as DBDictionary;
            if (extDict == null || !extDict.Contains(DictEntryName))
                return false;

            Xrecord xrec = tr.GetObject(extDict.GetAt(DictEntryName), OpenMode.ForRead) as Xrecord;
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
                            map[s.Substring(0, eq)] = s.Substring(eq + 1);
                    }
                }
            }

            if (map.Count == 0) return false;

            record = ParseMap(map);
            ResolveGroupMembers(entity.Database, tr, record, entity.ObjectId);
            return true;
        }

        public static void DeleteBraceGroup(Database db, Transaction tr, StoredBraceRecord record)
        {
            if (db == null || tr == null || record == null) return;

            foreach (ObjectId id in record.MemberEntityIds)
            {
                if (id.IsNull || id.IsErased) continue;
                try
                {
                    DBObject obj = tr.GetObject(id, OpenMode.ForWrite);
                    if (!obj.IsErased) obj.Erase();
                }
                catch (System.Exception exSilent1) { System.Diagnostics.Trace.TraceWarning("[BraceDataStorage] " + exSilent1.Message); }
            }

            if (!string.IsNullOrWhiteSpace(record.GroupName))
            {
                DBDictionary groupDict = (DBDictionary)tr.GetObject(db.GroupDictionaryId, OpenMode.ForWrite);
                if (groupDict.Contains(record.GroupName))
                {
                    ObjectId grpId = groupDict.GetAt(record.GroupName);
                    groupDict.Remove(record.GroupName);
                    DBObject grpObj = tr.GetObject(grpId, OpenMode.ForWrite);
                    if (!grpObj.IsErased) grpObj.Erase();
                }
            }
        }

        public static List<StoredBraceRecord> CollectAllBraces(Database db)
        {
            var results = new List<StoredBraceRecord>();
            if (db == null) return results;

            var seenGroups = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                BlockTable bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                BlockTableRecord ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForRead);
                foreach (ObjectId id in ms)
                {
                    if (id.IsNull || id.IsErased) continue;
                    Entity ent = tr.GetObject(id, OpenMode.ForRead) as Entity;
                    if (ent == null) continue;

                    if (TryReadBraceData(tr, ent, out StoredBraceRecord rec))
                    {
                        string key = string.IsNullOrWhiteSpace(rec.GroupName) ? ent.Handle.ToString() : rec.GroupName;
                        if (seenGroups.Add(key))
                            results.Add(rec);
                    }
                }
                tr.Commit();
            }

            return results;
        }

        public static bool TryResolveHandleObjectId(Database db, string handleHex, out ObjectId id)
        {
            id = ObjectId.Null;
            if (db == null || string.IsNullOrWhiteSpace(handleHex)) return false;
            if (!long.TryParse(handleHex.Trim(), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out long hVal) || hVal <= 0)
                return false;
            return db.TryGetObjectId(new Handle(hVal), out id) && !id.IsNull && !id.IsErased;
        }

        private static void ResolveGroupMembers(Database db, Transaction tr, StoredBraceRecord record, ObjectId fallbackId)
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

        private static ResultBuffer BuildBuffer(StoredBraceRecord r)
        {
            var pairs = new List<string>
            {
                $"Pattern={r.Pattern.ToString(Inv)}",
                $"Section={r.SectionName ?? "L75x6"}",
                $"Material={r.MaterialName ?? "Q235B"}",
                $"BotOff={r.BottomOffsetMm.ToString("R", Inv)}",
                $"TopOff={r.TopOffsetMm.ToString("R", Inv)}",
                $"Trim={(r.AutoTrimToColumns ? "1" : "0")}",
                $"ColA={r.ColumnAHandle ?? string.Empty}",
                $"ColB={r.ColumnBHandle ?? string.Empty}",
                $"ColAPt={FormatPoint(r.CachedColAOrigin)}",
                $"ColAH={r.CachedColAHeight.ToString("R", Inv)}",
                $"ColASec={r.CachedColASection ?? "HW250x250x9x14"}",
                $"ColBPt={FormatPoint(r.CachedColBOrigin)}",
                $"ColBH={r.CachedColBHeight.ToString("R", Inv)}",
                $"ColBSec={r.CachedColBSection ?? "HW250x250x9x14"}",
                $"GroupName={r.GroupName ?? string.Empty}"
            };

            return new ResultBuffer(pairs.Select(p => new TypedValue((int)DxfCode.Text, p)).ToArray());
        }

        private static StoredBraceRecord ParseMap(Dictionary<string, string> m)
        {
            return new StoredBraceRecord
            {
                Pattern = int.TryParse(Get(m, "Pattern"), NumberStyles.Integer, Inv, out int pat) ? pat : 4,
                SectionName = Get(m, "Section", "L75x6"),
                MaterialName = Get(m, "Material", "Q235B"),
                BottomOffsetMm = double.TryParse(Get(m, "BotOff"), NumberStyles.Float, Inv, out double bo) ? bo : 150.0,
                TopOffsetMm = double.TryParse(Get(m, "TopOff"), NumberStyles.Float, Inv, out double to) ? to : 150.0,
                AutoTrimToColumns = Get(m, "Trim", "1") == "1",
                ColumnAHandle = Get(m, "ColA"),
                ColumnBHandle = Get(m, "ColB"),
                CachedColAOrigin = ParsePoint(Get(m, "ColAPt"), Point3d.Origin),
                CachedColAHeight = double.TryParse(Get(m, "ColAH"), NumberStyles.Float, Inv, out double ah) ? ah : 4000.0,
                CachedColASection = Get(m, "ColASec", "HW250x250x9x14"),
                CachedColBOrigin = ParsePoint(Get(m, "ColBPt"), new Point3d(4000, 0, 0)),
                CachedColBHeight = double.TryParse(Get(m, "ColBH"), NumberStyles.Float, Inv, out double bh) ? bh : 4000.0,
                CachedColBSection = Get(m, "ColBSec", "HW250x250x9x14"),
                GroupName = Get(m, "GroupName")
            };
        }

        private static string Get(Dictionary<string, string> m, string key, string fallback = "")
            => m.TryGetValue(key, out string v) ? v : fallback;

        private static string FormatPoint(Point3d p)
            => $"{p.X.ToString("R", Inv)},{p.Y.ToString("R", Inv)},{p.Z.ToString("R", Inv)}";

        private static Point3d ParsePoint(string s, Point3d fallback)
        {
            if (string.IsNullOrWhiteSpace(s)) return fallback;
            string[] parts = s.Split(',');
            if (parts.Length != 3) return fallback;
            double x = double.TryParse(parts[0], NumberStyles.Float, Inv, out double vx) ? vx : fallback.X;
            double y = double.TryParse(parts[1], NumberStyles.Float, Inv, out double vy) ? vy : fallback.Y;
            double z = double.TryParse(parts[2], NumberStyles.Float, Inv, out double vz) ? vz : fallback.Z;
            return new Point3d(x, y, z);
        }
    }
}

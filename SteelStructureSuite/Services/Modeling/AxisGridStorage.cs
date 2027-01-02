using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml.Serialization;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using SteelStructureSuite.Domain.Models;

namespace SteelStructureSuite.Services.Modeling
{
    /// <summary>
    /// 结构轴网参数持久化：把轴网参数与轴网整体标识写入实体扩展字典，
    /// 供双击编辑、整体擦除、详图联动及托管构件账本读取。纯数据存取，不依赖界面。
    /// </summary>
    public static class AxisGridStorage
    {
        public const string DictEntryName = "SS_AXIS_GRID_PARAM_V1";
        public const string AnchorEntryName = "SS_AXIS_GRID_ANCHOR_V1";
        public const string SourceEntryName = "SS_AXIS_GRID_SOURCE_V1";
        public const string SourceEntryNameV2 = "SS_AXIS_GRID_SOURCE_V2";
        public const string LedgerDictName = "SS_GRID_LINK_LEDGER";

        private const int ChunkSize = 200;

        /// <summary>最近一次参数读取失败的诊断原因（成功时为空）。</summary>
        public static string LastReadError { get; private set; } = string.Empty;

        public static void WriteParams(Transaction tr, DBObject obj, AxisGridParams p, string gridId)
        {
            if (tr == null || obj == null || p == null) return;

            if (obj.ExtensionDictionary.IsNull)
            {
                if (!obj.IsWriteEnabled) obj.UpgradeOpen();
                obj.CreateExtensionDictionary();
            }

            DBDictionary extDict = (DBDictionary)tr.GetObject(obj.ExtensionDictionary, OpenMode.ForWrite);
            Xrecord xrec;
            if (extDict.Contains(DictEntryName))
            {
                xrec = (Xrecord)tr.GetObject(extDict.GetAt(DictEntryName), OpenMode.ForWrite);
            }
            else
            {
                xrec = new Xrecord();
                extDict.SetAt(DictEntryName, xrec);
                tr.AddNewlyCreatedDBObject(xrec, true);
            }

            xrec.Data = BuildBuffer(gridId, p);
        }

        public static bool TryReadParams(DBObject obj, out AxisGridParams parameters, out string gridId)
        {
            parameters = null;
            gridId = string.Empty;
            if (obj == null || obj.ExtensionDictionary.IsNull) return false;

            Database db = obj.Database;
            if (db == null) return false;

            Transaction topTr = db.TransactionManager.TopTransaction;
            if (topTr != null) return ReadFrom(topTr, obj, out parameters, out gridId);

            using (Transaction tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                bool ok = ReadFrom(tr, obj, out parameters, out gridId);
                tr.Commit();
                return ok;
            }
        }

        public static bool TryReadGridId(DBObject obj, out string gridId)
        {
            return TryReadParams(obj, out _, out gridId) && !string.IsNullOrWhiteSpace(gridId);
        }

        /// <summary>
        /// 读取轴网参数，并按图元当前实际位置修正原点。
        /// 轴网被 MOVE 移动后，实体几何已变化但 XRecord 中的参数仍是创建时的值；
        /// 这里通过创建时锚点（旧图纸则按几何匹配）计算位移，返回移动后的原点。
        /// </summary>
        public static bool TryReadPlacedParams(
            Transaction tr,
            Entity entity,
            out AxisGridParams parameters,
            out string gridId)
        {
            parameters = null;
            gridId = string.Empty;
            if (entity == null) return false;

            if (!ReadFrom(tr, entity, out parameters, out gridId) || parameters == null) return false;
            if (!TryGetEntityAnchor(entity, out Point3d actualAnchor)) return true;

            Vector3d shift;
            if (TryReadAnchor(tr, entity, out Point3d storedAnchor))
            {
                shift = actualAnchor - storedAnchor;
            }
            else if (!TryInferGridTranslation(tr, entity, gridId, parameters, out shift))
            {
                return true;
            }

            if (shift.Length > 1e-6)
            {
                parameters.OriginX += shift.X;
                parameters.OriginY += shift.Y;
                parameters.OriginZ += shift.Z;
            }
            return true;
        }

        /// <summary>写入实体创建时的世界坐标锚点，用于识别后续 MOVE 位移。</summary>
        public static void WriteAnchor(Transaction tr, DBObject obj, Point3d anchor)
        {
            if (tr == null || obj == null) return;
            WriteTextValues(tr, obj, AnchorEntryName,
                new[]
                {
                    anchor.X.ToString("R", CultureInfo.InvariantCulture),
                    anchor.Y.ToString("R", CultureInfo.InvariantCulture),
                    anchor.Z.ToString("R", CultureInfo.InvariantCulture)
                });
        }

        public static bool TryReadAnchor(DBObject obj, out Point3d anchor)
        {
            anchor = Point3d.Origin;
            string[] values = ReadTextValues(obj, AnchorEntryName);
            return TryParseAnchor(values, out anchor);
        }

        private static bool TryReadAnchor(Transaction tr, DBObject obj, out Point3d anchor)
        {
            anchor = Point3d.Origin;
            string[] values = ReadTextValuesFrom(tr, obj, AnchorEntryName);
            return TryParseAnchor(values, out anchor);
        }

        private static bool TryParseAnchor(string[] values, out Point3d anchor)
        {
            anchor = Point3d.Origin;
            if (values == null || values.Length < 3) return false;
            if (!double.TryParse(values[0], NumberStyles.Float, CultureInfo.InvariantCulture, out double x) ||
                !double.TryParse(values[1], NumberStyles.Float, CultureInfo.InvariantCulture, out double y) ||
                !double.TryParse(values[2], NumberStyles.Float, CultureInfo.InvariantCulture, out double z))
            {
                return false;
            }
            anchor = new Point3d(x, y, z);
            return true;
        }

        /// <summary>标记实体由指定轴网自动生成（V1 兼容接口）。</summary>
        public static void WriteSource(Transaction tr, DBObject obj, string gridId, string kind)
        {
            if (tr == null || obj == null || string.IsNullOrWhiteSpace(gridId)) return;
            WriteTextValues(tr, obj, SourceEntryName, new[] { gridId, kind ?? string.Empty });
        }

        public static bool TryReadSource(DBObject obj, out string gridId, out string kind)
        {
            gridId = string.Empty;
            kind = string.Empty;
            string[] values = ReadTextValues(obj, SourceEntryName);
            if (values == null || values.Length < 1) return false;
            gridId = values[0] ?? string.Empty;
            kind = values.Length > 1 ? values[1] ?? string.Empty : string.Empty;
            return !string.IsNullOrWhiteSpace(gridId);
        }

        // ==================== V2 托管溯源元数据 ====================

        /// <summary>写入 V2 轴网托管溯源元数据（含 GridId、Kind、SlotKey、Ownership 及可选参数快照）。</summary>
        public static void WriteSourceV2(Transaction tr, DBObject obj, AxisGridSourceMetadata meta)
        {
            if (tr == null || obj == null || meta == null || string.IsNullOrWhiteSpace(meta.GridId)) return;

            var lines = new List<string>
            {
                "SchemaVersion=" + (meta.SchemaVersion <= 0 ? 2 : meta.SchemaVersion).ToString(CultureInfo.InvariantCulture),
                "GridId=" + meta.GridId.Trim(),
                "Kind=" + ((int)meta.Kind).ToString(CultureInfo.InvariantCulture),
                "SlotKey=" + (meta.SlotKey ?? string.Empty).Trim(),
                "Ownership=" + ((int)meta.Ownership).ToString(CultureInfo.InvariantCulture)
            };

            string snap = meta.OptionsSnapshot ?? string.Empty;
            if (snap.Length > 0)
            {
                for (int i = 0; i < snap.Length; i += ChunkSize)
                {
                    lines.Add("Opt=" + snap.Substring(i, Math.Min(ChunkSize, snap.Length - i)));
                }
            }

            WriteTextValues(tr, obj, SourceEntryNameV2, lines.ToArray());
            // 同步写入 V1 以便旧版查询工具也能识别所属轴网
            WriteSource(tr, obj, meta.GridId.Trim(), meta.Kind.ToString());
        }

        /// <summary>读取 V2 轴网托管溯源元数据（若无 V2 则自动回退读取 V1）。</summary>
        public static bool TryReadSourceV2(Transaction tr, DBObject obj, out AxisGridSourceMetadata meta)
        {
            meta = null;
            if (tr == null || obj == null) return false;

            string[] v2Values = ReadTextValuesFrom(tr, obj, SourceEntryNameV2);
            if (v2Values != null && v2Values.Length > 0)
            {
                meta = ParseSourceV2(v2Values);
                if (meta != null && !string.IsNullOrWhiteSpace(meta.GridId))
                    return true;
            }

            // 回退兼容 V1
            string[] v1Values = ReadTextValuesFrom(tr, obj, SourceEntryName);
            if (v1Values != null && v1Values.Length >= 1 && !string.IsNullOrWhiteSpace(v1Values[0]))
            {
                AxisGridMemberKind parsedKind = AxisGridMemberKind.Column;
                if (v1Values.Length > 1 && !string.IsNullOrWhiteSpace(v1Values[1]))
                {
                    Enum.TryParse(v1Values[1], true, out parsedKind);
                }
                meta = new AxisGridSourceMetadata
                {
                    GridId = v1Values[0].Trim(),
                    Kind = parsedKind,
                    SlotKey = string.Empty,
                    Ownership = AxisGridMemberOwnership.Managed,
                    SchemaVersion = 1
                };
                return true;
            }

            return false;
        }

        /// <summary>无显式事务重载：自动复用当前顶层事务或开启只读短事务读取 V2 溯源元数据。</summary>
        public static bool TryReadSourceV2(DBObject obj, out AxisGridSourceMetadata meta)
        {
            meta = null;
            if (obj == null || obj.ExtensionDictionary.IsNull) return false;
            Database db = obj.Database;
            if (db == null) return false;

            Transaction topTr = db.TransactionManager.TopTransaction;
            if (topTr != null) return TryReadSourceV2(topTr, obj, out meta);

            using (Transaction tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                bool ok = TryReadSourceV2(tr, obj, out meta);
                tr.Commit();
                return ok;
            }
        }

        /// <summary>更新构件的轴网托管所有权（如标记为 Detached 脱离托管）。</summary>
        public static bool SetOwnership(Transaction tr, DBObject obj, AxisGridMemberOwnership ownership)
        {
            if (tr == null || obj == null) return false;
            if (!TryReadSourceV2(tr, obj, out AxisGridSourceMetadata meta) || meta == null)
                return false;

            meta.Ownership = ownership;
            meta.SchemaVersion = 2;
            WriteSourceV2(tr, obj, meta);
            return true;
        }

        private static AxisGridSourceMetadata ParseSourceV2(string[] lines)
        {
            var meta = new AxisGridSourceMetadata();
            var optBuilder = new StringBuilder();
            bool hasGridId = false;

            foreach (string raw in lines)
            {
                if (string.IsNullOrEmpty(raw)) continue;
                int eq = raw.IndexOf('=');
                if (eq <= 0) continue;
                string key = raw.Substring(0, eq);
                string val = raw.Substring(eq + 1);

                switch (key)
                {
                    case "SchemaVersion":
                        if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out int ver))
                            meta.SchemaVersion = ver;
                        break;
                    case "GridId":
                        meta.GridId = val.Trim();
                        hasGridId = !string.IsNullOrWhiteSpace(meta.GridId);
                        break;
                    case "Kind":
                        if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out int kindInt))
                            meta.Kind = (AxisGridMemberKind)kindInt;
                        break;
                    case "SlotKey":
                        meta.SlotKey = val.Trim();
                        break;
                    case "Ownership":
                        if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out int ownInt))
                            meta.Ownership = (AxisGridMemberOwnership)ownInt;
                        break;
                    case "Opt":
                        optBuilder.Append(val);
                        break;
                }
            }

            meta.OptionsSnapshot = optBuilder.ToString();
            return hasGridId ? meta : null;
        }

        // ==================== NOD 托管槽位账本 ====================

        /// <summary>在命名对象字典 SS_GRID_LINK_LEDGER 中插入或更新单条轴网槽位映射。</summary>
        public static void UpsertLedgerEntry(
            Transaction tr,
            Database db,
            string gridId,
            string slotKey,
            string handleHex,
            AxisGridMemberKind kind)
        {
            if (tr == null || db == null || string.IsNullOrWhiteSpace(gridId) || string.IsNullOrWhiteSpace(slotKey))
                return;

            List<AxisGridLedgerEntry> entries = ReadLedgerForGrid(tr, db, gridId);
            string normalizedSlot = slotKey.Trim();
            string normalizedHandle = (handleHex ?? string.Empty).Trim().ToUpperInvariant();

            AxisGridLedgerEntry existing = entries.FirstOrDefault(e =>
                string.Equals(e.SlotKey, normalizedSlot, StringComparison.OrdinalIgnoreCase));
            if (existing != null)
            {
                existing.HandleHex = normalizedHandle;
                existing.Kind = kind;
            }
            else
            {
                entries.Add(new AxisGridLedgerEntry
                {
                    SlotKey = normalizedSlot,
                    HandleHex = normalizedHandle,
                    Kind = kind
                });
            }

            WriteLedgerForGrid(tr, db, gridId, entries);
        }

        /// <summary>读取指定轴网在 NOD 账本中的全部槽位记录。</summary>
        public static List<AxisGridLedgerEntry> ReadLedgerForGrid(Transaction tr, Database db, string gridId)
        {
            var result = new List<AxisGridLedgerEntry>();
            if (tr == null || db == null || string.IsNullOrWhiteSpace(gridId)) return result;

            DBDictionary nod = tr.GetObject(db.NamedObjectsDictionaryId, OpenMode.ForRead) as DBDictionary;
            if (nod == null || !nod.Contains(LedgerDictName)) return result;

            DBDictionary ledgerDict = tr.GetObject(nod.GetAt(LedgerDictName), OpenMode.ForRead) as DBDictionary;
            string dictKey = NormalizeLedgerKey(gridId);
            if (ledgerDict == null || !ledgerDict.Contains(dictKey)) return result;

            Xrecord xrec = tr.GetObject(ledgerDict.GetAt(dictKey), OpenMode.ForRead) as Xrecord;
            if (xrec?.Data == null) return result;

            TypedValue[] values = xrec.Data.AsArray();
            if (values == null) return result;

            foreach (TypedValue tv in values)
            {
                string row = tv.Value as string;
                if (string.IsNullOrWhiteSpace(row)) continue;
                string[] parts = row.Split(new[] { '\t' }, StringSplitOptions.None);
                if (parts.Length < 3) continue;
                if (!int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out int kindInt))
                    continue;

                result.Add(new AxisGridLedgerEntry
                {
                    SlotKey = parts[0].Trim(),
                    HandleHex = parts[1].Trim().ToUpperInvariant(),
                    Kind = (AxisGridMemberKind)kindInt
                });
            }

            return result;
        }

        /// <summary>从指定轴网的 NOD 账本中移除若干槽位键。</summary>
        public static void RemoveLedgerEntries(
            Transaction tr,
            Database db,
            string gridId,
            IEnumerable<string> slotKeys)
        {
            if (tr == null || db == null || string.IsNullOrWhiteSpace(gridId) || slotKeys == null)
                return;

            var removeSet = new HashSet<string>(
                slotKeys.Where(k => !string.IsNullOrWhiteSpace(k)).Select(k => k.Trim()),
                StringComparer.OrdinalIgnoreCase);
            if (removeSet.Count == 0) return;

            List<AxisGridLedgerEntry> entries = ReadLedgerForGrid(tr, db, gridId);
            int before = entries.Count;
            entries.RemoveAll(e => removeSet.Contains(e.SlotKey));
            if (entries.Count != before)
            {
                WriteLedgerForGrid(tr, db, gridId, entries);
            }
        }

        private static void WriteLedgerForGrid(
            Transaction tr,
            Database db,
            string gridId,
            List<AxisGridLedgerEntry> entries)
        {
            DBDictionary nod = (DBDictionary)tr.GetObject(db.NamedObjectsDictionaryId, OpenMode.ForRead);
            DBDictionary ledgerDict;
            if (nod.Contains(LedgerDictName))
            {
                ledgerDict = (DBDictionary)tr.GetObject(nod.GetAt(LedgerDictName), OpenMode.ForWrite);
            }
            else
            {
                nod.UpgradeOpen();
                ledgerDict = new DBDictionary();
                nod.SetAt(LedgerDictName, ledgerDict);
                tr.AddNewlyCreatedDBObject(ledgerDict, true);
            }

            string dictKey = NormalizeLedgerKey(gridId);
            Xrecord xrec;
            if (ledgerDict.Contains(dictKey))
            {
                xrec = (Xrecord)tr.GetObject(ledgerDict.GetAt(dictKey), OpenMode.ForWrite);
            }
            else
            {
                xrec = new Xrecord();
                ledgerDict.SetAt(dictKey, xrec);
                tr.AddNewlyCreatedDBObject(xrec, true);
            }

            var rb = new ResultBuffer();
            foreach (AxisGridLedgerEntry e in entries)
            {
                if (e == null || string.IsNullOrWhiteSpace(e.SlotKey)) continue;
                string line = string.Format(
                    CultureInfo.InvariantCulture,
                    "{0}\t{1}\t{2}",
                    e.SlotKey.Trim(),
                    (e.HandleHex ?? string.Empty).Trim().ToUpperInvariant(),
                    (int)e.Kind);
                rb.Add(new TypedValue((int)DxfCode.Text, line));
            }
            xrec.Data = rb;
        }

        private static string NormalizeLedgerKey(string gridId)
            => (gridId ?? string.Empty).Trim().ToUpperInvariant();

        // ==================== COPY 复制防碰撞保护 ====================

        /// <summary>
        /// 检测同一 gridId 是否存在多个不连通的几何簇（典型场景：用户使用 AutoCAD COPY 复制了整个轴网）。
        /// 若存在多个簇且拾取图元不在原始（最小句柄）簇中，则为拾取簇分叉生成全新 gridId 并回写参数与锚点，
        /// 防止复制轴网与原轴网共享同一份 NOD 托管账本导致互相覆盖。
        /// </summary>
        /// <returns>若发生了 gridId 分叉返回 true，否则返回 false。</returns>
        public static bool EnsureUniqueGridIdIfCopied(
            Transaction tr,
            Database db,
            Entity pickedGridEntity,
            ref string gridId,
            AxisGridParams placedParams)
        {
            if (tr == null || db == null || pickedGridEntity == null || string.IsNullOrWhiteSpace(gridId))
                return false;

            BlockTable bt = tr.GetObject(db.BlockTableId, OpenMode.ForRead) as BlockTable;
            if (bt == null || !bt.Has(BlockTableRecord.ModelSpace)) return false;
            BlockTableRecord ms = tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForRead) as BlockTableRecord;
            if (ms == null) return false;

            // 按量化平移向量将共享同一 gridId 的轴网图元分簇
            var clusters = new Dictionary<string, List<ObjectId>>(StringComparer.Ordinal);
            var clusterMinHandle = new Dictionary<string, long>(StringComparer.Ordinal);
            string pickedClusterKey = null;

            foreach (ObjectId id in ms)
            {
                if (!id.IsValid || id.IsErased) continue;
                if (!(tr.GetObject(id, OpenMode.ForRead) is Entity ent)) continue;
                if (!string.Equals(ent.Layer, AxisGridBuilder.LayerName, StringComparison.OrdinalIgnoreCase))
                    continue;
                if (!ReadFrom(tr, ent, out AxisGridParams _, out string entGridId)) continue;
                if (!string.Equals(entGridId, gridId, StringComparison.OrdinalIgnoreCase)) continue;

                Vector3d shift = Vector3d.ZAxis * 0.0;
                if (TryGetEntityAnchor(ent, out Point3d actualAnchor) &&
                    TryReadAnchor(tr, ent, out Point3d storedAnchor))
                {
                    shift = actualAnchor - storedAnchor;
                }

                string key = string.Format(
                    CultureInfo.InvariantCulture,
                    "{0}|{1}|{2}",
                    Math.Round(shift.X / 10.0, 0),
                    Math.Round(shift.Y / 10.0, 0),
                    Math.Round(shift.Z / 10.0, 0));

                if (!clusters.TryGetValue(key, out List<ObjectId> list))
                {
                    list = new List<ObjectId>();
                    clusters[key] = list;
                    clusterMinHandle[key] = ent.Handle.Value;
                }
                list.Add(id);

                if (ent.Handle.Value < clusterMinHandle[key])
                    clusterMinHandle[key] = ent.Handle.Value;

                if (id == pickedGridEntity.ObjectId)
                    pickedClusterKey = key;
            }

            if (clusters.Count <= 1 || string.IsNullOrEmpty(pickedClusterKey))
                return false;

            // 最小句柄所在的簇视为原始轴网，保留原 gridId；其余复制簇在被操作时自动分叉新 gridId
            string originalKey = clusterMinHandle
                .OrderBy(kv => kv.Value)
                .First().Key;

            if (string.Equals(pickedClusterKey, originalKey, StringComparison.Ordinal))
                return false;

            string forkedId = Guid.NewGuid().ToString("N");
            AxisGridParams paramsToWrite = placedParams;
            if (paramsToWrite == null)
            {
                TryReadPlacedParams(tr, pickedGridEntity, out paramsToWrite, out _);
            }

            foreach (ObjectId id in clusters[pickedClusterKey])
            {
                if (!(tr.GetObject(id, OpenMode.ForWrite, false) is Entity ent) || ent.IsErased)
                    continue;
                if (paramsToWrite != null)
                    WriteParams(tr, ent, paramsToWrite, forkedId);
                if (TryGetEntityAnchor(ent, out Point3d anchor))
                    WriteAnchor(tr, ent, anchor);
            }

            gridId = forkedId;
            return true;
        }

        /// <summary>取实体可用于识别平移的基准点。</summary>
        public static bool TryGetEntityAnchor(Entity entity, out Point3d anchor)
        {
            anchor = Point3d.Origin;
            if (entity is Line line)
            {
                anchor = line.StartPoint;
                return true;
            }
            if (entity is Circle circle)
            {
                anchor = circle.Center;
                return true;
            }
            if (entity is DBText text)
            {
                anchor = text.Position;
                return true;
            }
            if (entity is MText mtext)
            {
                anchor = mtext.Location;
                return true;
            }
            return false;
        }

        private static bool ReadFrom(Transaction tr, DBObject obj, out AxisGridParams parameters, out string gridId)
        {
            parameters = null;
            gridId = string.Empty;
            LastReadError = string.Empty;
            if (tr == null || obj == null || obj.ExtensionDictionary.IsNull)
            {
                LastReadError = "图元缺少扩展字典（ExtensionDictionary）";
                return false;
            }

            DBDictionary extDict = tr.GetObject(obj.ExtensionDictionary, OpenMode.ForRead) as DBDictionary;
            if (extDict == null || !extDict.Contains(DictEntryName))
            {
                LastReadError = $"图元扩展字典中缺少 {DictEntryName}";
                return false;
            }

            Xrecord xrec = tr.GetObject(extDict.GetAt(DictEntryName), OpenMode.ForRead) as Xrecord;
            if (xrec == null || xrec.Data == null)
            {
                LastReadError = $"{DictEntryName} XRecord 数据为空";
                return false;
            }

            TypedValue[] values = xrec.Data.AsArray();
            if (values == null || values.Length == 0)
            {
                LastReadError = $"{DictEntryName} XRecord 内容为空数组";
                return false;
            }

            gridId = values[0].Value as string ?? string.Empty;
            var sb = new StringBuilder();
            for (int i = 1; i < values.Length; i++)
            {
                sb.Append(values[i].Value as string ?? string.Empty);
            }

            parameters = Deserialize(sb.ToString());
            if (parameters == null)
            {
                if (string.IsNullOrWhiteSpace(LastReadError))
                    LastReadError = "轴网参数 XML 反序列化失败";
                System.Diagnostics.Trace.TraceWarning($"[AxisGridStorage] 读取轴网参数失败 (gridId={gridId}): {LastReadError}");
                return false;
            }
            return true;
        }

        private static void WriteTextValues(Transaction tr, DBObject obj, string entryName, string[] values)
        {
            if (obj.ExtensionDictionary.IsNull)
            {
                if (!obj.IsWriteEnabled) obj.UpgradeOpen();
                obj.CreateExtensionDictionary();
            }

            DBDictionary extDict = (DBDictionary)tr.GetObject(obj.ExtensionDictionary, OpenMode.ForWrite);
            Xrecord xrec;
            if (extDict.Contains(entryName))
            {
                xrec = (Xrecord)tr.GetObject(extDict.GetAt(entryName), OpenMode.ForWrite);
            }
            else
            {
                xrec = new Xrecord();
                extDict.SetAt(entryName, xrec);
                tr.AddNewlyCreatedDBObject(xrec, true);
            }

            var rb = new ResultBuffer();
            if (values != null)
            {
                foreach (string value in values)
                    rb.Add(new TypedValue((int)DxfCode.Text, value ?? string.Empty));
            }
            xrec.Data = rb;
        }

        private static string[] ReadTextValues(DBObject obj, string entryName)
        {
            if (obj == null || obj.ExtensionDictionary.IsNull) return null;
            Database db = obj.Database;
            if (db == null) return null;

            Transaction tr = db.TransactionManager.TopTransaction;
            if (tr != null) return ReadTextValuesFrom(tr, obj, entryName);

            using (Transaction own = db.TransactionManager.StartOpenCloseTransaction())
            {
                string[] values = ReadTextValuesFrom(own, obj, entryName);
                own.Commit();
                return values;
            }
        }

        private static string[] ReadTextValuesFrom(Transaction tr, DBObject obj, string entryName)
        {
            if (obj.ExtensionDictionary.IsNull) return null;
            DBDictionary extDict = tr.GetObject(obj.ExtensionDictionary, OpenMode.ForRead) as DBDictionary;
            if (extDict == null || !extDict.Contains(entryName)) return null;

            Xrecord xrec = tr.GetObject(extDict.GetAt(entryName), OpenMode.ForRead) as Xrecord;
            if (xrec?.Data == null) return null;

            TypedValue[] values = xrec.Data.AsArray();
            if (values == null) return null;
            var result = new string[values.Length];
            for (int i = 0; i < values.Length; i++)
                result[i] = values[i].Value as string ?? string.Empty;
            return result;
        }

        /// <summary>
        /// 旧图纸没有锚点记录时，汇总同一轴网所有图元的候选位移并投票，
        /// 避免单根轴线在“刚好移动一个轴距”时匹配到相邻轴线。
        /// </summary>
        private static bool TryInferGridTranslation(
            Transaction tr, Entity selected, string gridId, AxisGridParams parameters, out Vector3d shift)
        {
            shift = Vector3d.ZAxis * 0.0;
            AxisGridGeometry geometry;
            try
            {
                geometry = AxisGridPlanner.Build(parameters);
            }
            catch
            {
                return false;
            }

            var candidates = new List<Vector3d>();
            CollectTranslationCandidates(selected, geometry, candidates);

            Database db = selected.Database;
            if (db != null && tr != null && !string.IsNullOrWhiteSpace(gridId))
            {
                BlockTable bt = tr.GetObject(db.BlockTableId, OpenMode.ForRead) as BlockTable;
                if (bt != null && bt.Has(BlockTableRecord.ModelSpace))
                {
                    BlockTableRecord ms = tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForRead) as BlockTableRecord;
                    if (ms != null)
                    {
                        foreach (ObjectId id in ms)
                        {
                            if (!id.IsValid || id.IsErased || id == selected.ObjectId) continue;
                            if (!(tr.GetObject(id, OpenMode.ForRead) is Entity other)) continue;
                            if (!string.Equals(other.Layer, AxisGridBuilder.LayerName, StringComparison.OrdinalIgnoreCase))
                                continue;
                            if (!ReadFrom(tr, other, out AxisGridParams otherParams, out string otherId)) continue;
                            if (otherParams == null || !string.Equals(otherId, gridId, StringComparison.OrdinalIgnoreCase))
                                continue;
                            CollectTranslationCandidates(other, geometry, candidates);
                        }
                    }
                }
            }

            if (candidates.Count == 0) return false;

            var groups = new Dictionary<string, List<Vector3d>>(StringComparer.Ordinal);
            foreach (Vector3d candidate in candidates)
            {
                string key = Math.Round(candidate.X, 0).ToString(CultureInfo.InvariantCulture) + "|" +
                             Math.Round(candidate.Y, 0).ToString(CultureInfo.InvariantCulture) + "|" +
                             Math.Round(candidate.Z, 0).ToString(CultureInfo.InvariantCulture);
                if (!groups.TryGetValue(key, out List<Vector3d> group))
                {
                    group = new List<Vector3d>();
                    groups[key] = group;
                }
                group.Add(candidate);
            }

            List<Vector3d> bestGroup = null;
            foreach (List<Vector3d> group in groups.Values)
            {
                if (bestGroup == null || group.Count > bestGroup.Count)
                    bestGroup = group;
            }
            if (bestGroup == null) return false;

            Vector3d sum = Vector3d.ZAxis * 0.0;
            foreach (Vector3d candidate in bestGroup) sum += candidate;
            shift = sum / bestGroup.Count;
            return true;
        }

        /// <summary>收集单个图元可能的位移候选（平行等长轴线、同文字、同半径气泡）。</summary>
        private static void CollectTranslationCandidates(
            Entity entity, AxisGridGeometry geometry, List<Vector3d> candidates)
        {
            if (entity == null || geometry == null || candidates == null) return;

            if (entity is Line line)
            {
                Vector3d direction = line.EndPoint - line.StartPoint;
                double length = direction.Length;
                if (length < 1e-6) return;
                Vector3d unit = direction.GetNormal();

                foreach (AxisGridSegment segment in geometry.Segments)
                {
                    if (!TryMatchLine(line.StartPoint, line.EndPoint, unit, length, segment.Start, segment.End, out Vector3d delta))
                        continue;
                    candidates.Add(delta);
                }
                foreach (AxisGridLevelLabel label in geometry.LevelLabels)
                {
                    if (!label.HasLeader) continue;
                    if (!TryMatchLine(line.StartPoint, line.EndPoint, unit, length, label.LeaderStart, label.Position, out Vector3d delta))
                        continue;
                    candidates.Add(delta);
                }
                return;
            }

            if (entity is Circle circle)
            {
                foreach (AxisGridBubble bubble in geometry.Bubbles)
                {
                    if (Math.Abs(circle.Radius - bubble.Radius) > 1.0) continue;
                    candidates.Add(circle.Center - ToPoint(bubble.Center));
                }
                return;
            }

            if (entity is DBText text)
            {
                string content = (text.TextString ?? string.Empty).Trim();
                if (content.Length == 0) return;

                foreach (AxisGridBubble bubble in geometry.Bubbles)
                {
                    if (!string.Equals(content, (bubble.Text ?? string.Empty).Trim(), StringComparison.OrdinalIgnoreCase))
                        continue;
                    candidates.Add(text.Position - ToPoint(bubble.Center));
                }
                foreach (AxisGridLevelLabel label in geometry.LevelLabels)
                {
                    if (!string.Equals(content, (label.Text ?? string.Empty).Trim(), StringComparison.OrdinalIgnoreCase))
                        continue;
                    candidates.Add(text.Position - ToPoint(label.Position));
                }
            }
        }

        private static bool TryMatchLine(
            Point3d actualStart, Point3d actualEnd, Vector3d actualUnit, double actualLength,
            AxisGridPoint storedStart, AxisGridPoint storedEnd,
            out Vector3d shift)
        {
            shift = Vector3d.ZAxis * 0.0;
            Point3d s0 = ToPoint(storedStart);
            Point3d s1 = ToPoint(storedEnd);
            Vector3d vector = s1 - s0;
            double length = vector.Length;
            if (length < 1e-6) return false;
            if (Math.Abs(actualLength - length) > 1.0) return false;
            if (Math.Abs(actualUnit.DotProduct(vector.GetNormal())) < 0.999) return false;

            Vector3d sameStart = actualStart - s0;
            if ((actualEnd - (s1 + sameStart)).Length < 1.0)
            {
                shift = sameStart;
                return true;
            }

            Vector3d reversed = actualStart - s1;
            if ((actualEnd - (s0 + reversed)).Length < 1.0)
            {
                shift = reversed;
                return true;
            }
            return false;
        }

        private static Point3d ToPoint(AxisGridPoint p) => new Point3d(p.X, p.Y, p.Z);

        private static ResultBuffer BuildBuffer(string gridId, AxisGridParams p)
        {
            var rb = new ResultBuffer();
            rb.Add(new TypedValue((int)DxfCode.Text, gridId ?? string.Empty));

            string payload = Serialize(p);
            for (int i = 0; i < payload.Length; i += ChunkSize)
            {
                rb.Add(new TypedValue((int)DxfCode.Text,
                    payload.Substring(i, Math.Min(ChunkSize, payload.Length - i))));
            }
            return rb;
        }

        public static string Serialize(AxisGridParams p)
        {
            if (p == null) return string.Empty;
            var serializer = new XmlSerializer(typeof(AxisGridParams));
            using (var sw = new StringWriter(CultureInfo.InvariantCulture))
            {
                serializer.Serialize(sw, p);
                return sw.ToString();
            }
        }

        public static AxisGridParams Deserialize(string payload)
        {
            if (string.IsNullOrWhiteSpace(payload)) return null;
            try
            {
                var serializer = new XmlSerializer(typeof(AxisGridParams));
                AxisGridParams parsed;
                using (var sr = new StringReader(payload))
                {
                    parsed = serializer.Deserialize(sr) as AxisGridParams;
                }
                if (parsed == null) return null;

                // XmlSerializer 反序列化时会将 XML 集合项追加到字段默认初始化列表中，
                // 按原始 XML 节点显式替换 XSpacings/YSpacings/Levels/LevelLabels，避免轴距与标高被重复叠加。
                var doc = new System.Xml.XmlDocument();
                doc.LoadXml(payload);
                System.Xml.XmlElement root = doc.DocumentElement;
                if (root != null)
                {
                    if (TryReadXmlDoubleList(root, nameof(AxisGridParams.XSpacings), out List<double> xSpacings))
                        parsed.XSpacings = xSpacings;
                    if (TryReadXmlDoubleList(root, nameof(AxisGridParams.YSpacings), out List<double> ySpacings))
                        parsed.YSpacings = ySpacings;
                    if (TryReadXmlDoubleList(root, nameof(AxisGridParams.Levels), out List<double> levels))
                        parsed.Levels = levels;
                    if (TryReadXmlStringList(root, nameof(AxisGridParams.LevelLabels), out List<string> levelLabels))
                        parsed.LevelLabels = levelLabels;
                }
                return parsed;
            }
            catch (Exception ex)
            {
                LastReadError = $"轴网参数 XML 反序列化异常：{ex.Message}";
                System.Diagnostics.Trace.TraceWarning($"[AxisGridStorage] Deserialize 失败: {ex.Message}");
                return null;
            }
        }

        private static bool TryReadXmlDoubleList(System.Xml.XmlElement root, string nodeName, out List<double> values)
        {
            values = null;
            System.Xml.XmlNode listNode = root.SelectSingleNode(nodeName);
            if (listNode == null) return false;
            values = new List<double>();
            foreach (System.Xml.XmlNode child in listNode.ChildNodes)
            {
                if (child.NodeType != System.Xml.XmlNodeType.Element) continue;
                if (double.TryParse(child.InnerText?.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double v))
                    values.Add(v);
            }
            return true;
        }

        private static bool TryReadXmlStringList(System.Xml.XmlElement root, string nodeName, out List<string> values)
        {
            values = null;
            System.Xml.XmlNode listNode = root.SelectSingleNode(nodeName);
            if (listNode == null) return false;
            values = new List<string>();
            foreach (System.Xml.XmlNode child in listNode.ChildNodes)
            {
                if (child.NodeType != System.Xml.XmlNodeType.Element) continue;
                values.Add(child.InnerText ?? string.Empty);
            }
            return true;
        }
    }
}

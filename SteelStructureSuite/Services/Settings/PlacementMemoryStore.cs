using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Xml;
using System.Xml.Serialization;
using SteelStructureSuite.Domain.Enums;

namespace SteelStructureSuite.Services.Settings
{
    /// <summary>
    /// 按构件类型隔离的放置参数记忆存储（零 AutoCAD 依赖，兼容 net48 与 net8.0-windows）。
    ///
    /// 默认存储路径：%APPDATA%\SteelStructureSuite\last_params_by_type.xml
    /// </summary>
    public static class PlacementMemoryStore
    {
        public const int CurrentSchemaVersion = 1;
        public const int MaxRecentTypes = 8;

        private static readonly object _sync = new object();
        private static readonly XmlSerializer _serializer = new XmlSerializer(typeof(PlacementMemoryDocument));

        private static PlacementMemoryDocument _cachedDocument;
        private static string _loadedPath;
        private static string _storageFilePathOverride;

        /// <summary>
        /// 仅允许持久化的构件几何与工程参数白名单。
        /// </summary>
        private static readonly HashSet<string> AllowedKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Span",
            "Length",
            "Height",
            "SubHeight",
            "BayCount",
            "Material",
            "ColumnSection",
            "BeamSection",
            "BraceSection",
            "PipeNominalDia",
            "PlateThickness",
            "SectionOrientation",
            "SectionAlign",
            "PlanAlign",
            "RotationDeg",
            "PlaceZoneAsIndependentMembers",
            "UseTwoPointLinearDraw",
            "SupportRoot",
            "SupportInverted",
            "PipeClamp",
            "PipeCount",
            "PipeSpacing",
            "PipeSpecsText",
            "PipeSpacingsText",
            "RackTierCount",
            "RackBaySpacingsText",
            "RackBraceMode",
            "ZoneBaysXText",
            "ZoneBaysYText",
            "StairLayout",
            "StairTurnLeft",
            "StairWellGap",
            "SpiralStepCount",
            "SpiralTreadMode",
            "SpiralTreadDepth",
            "SpiralTreadThickness",
            "SpiralTreadLipHeight",
            "SpiralAngleLeg",
            "SpiralAngleThickness",

            "SkipStartPost",
            "EndPointOffsetZ",
            "LockBaseElevation",
            "BaseType",
            "BasePlateThickness",
            "BasePlateMargin",
            "BaseStiffenerHeight",
            "AnchorBoltDia",
            "AnchorBoltCount",
            "PedestalWidth",
            "PedestalLength",
            "PedestalDepth",
            "PlateShapeMode",
            "PlateOrientation",
            "PlateSurfaceType",
            "PlateWaveHeight",
            "PlateWaveLength",
            "PlateWeirNotchWidth",
            "PlateWeirNotchDepth",
            "PlateWeirNotchCount",
            "PlateBottomWidth",
            "PlateBottomLength",
            "PlateBoltEnabled",
            "PlateBoltDiameter",
            "PlateBoltDesignation",
            "PlateBoltGrade",
            "PlateBoltRows",
            "PlateBoltColumns",
            "PlateBoltEdgeMargin",
            "PlateBoltLength",
            "HelixCounterClockwise",
            "TopRadius"
        };

        /// <summary>
        /// 强制过滤的黑名单字段（实例编号、空间坐标、曲线句柄及临时计算结果绝不入库）。
        /// </summary>
        private static readonly HashSet<string> BlockedKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Tag",
            "Origin",
            "OriginX",
            "OriginY",
            "OriginZ",
            "CurveObjectId",
            "CurveHandle",
            "CalcResult",
            "TempResult"
        };

        /// <summary>
        /// 仅供单元测试重定向存储路径，避免污染真实 %APPDATA%。
        /// 设置或清空路径时会自动重置内存缓存。
        /// </summary>
        internal static string StorageFilePathOverride
        {
            get
            {
                lock (_sync)
                {
                    return _storageFilePathOverride;
                }
            }
            set
            {
                lock (_sync)
                {
                    _storageFilePathOverride = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
                    _cachedDocument = null;
                    _loadedPath = null;
                }
            }
        }

        /// <summary>
        /// 供外部或单元测试重定向存储路径，传 null 或空字符串恢复默认路径。
        /// </summary>
        public static void SetStoragePathForTesting(string path)
        {
            StorageFilePathOverride = path;
        }

        /// <summary>
        /// 获取当前生效的存储文件路径。
        /// </summary>
        public static string StorageFilePath
        {
            get
            {
                lock (_sync)
                {
                    return ResolveStoragePathUnlocked();
                }
            }
        }

        private static string ResolveStoragePathUnlocked()
        {
            if (!string.IsNullOrWhiteSpace(_storageFilePathOverride))
                return _storageFilePathOverride;

            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            return Path.Combine(appData, "SteelStructureSuite", "last_params_by_type.xml");
        }

        /// <summary>
        /// 最近一次放置的构件类型名称（ParametricStructureType 枚举名）；未记录时返回空字符串。
        /// </summary>
        public static string LastTypeName
        {
            get
            {
                lock (_sync)
                {
                    PlacementMemoryDocument doc = EnsureLoadedUnlocked();
                    return doc.LastTypeName ?? string.Empty;
                }
            }
        }

        /// <summary>
        /// 最近使用的构件类型名称列表（最多 8 个，去重且最新在前）。
        /// </summary>
        public static IReadOnlyList<string> RecentTypes
        {
            get
            {
                lock (_sync)
                {
                    PlacementMemoryDocument doc = EnsureLoadedUnlocked();
                    var copy = new List<string>(doc.RecentTypes.Count);
                    for (int i = 0; i < doc.RecentTypes.Count; i++)
                    {
                        copy.Add(doc.RecentTypes[i]);
                    }
                    return copy.AsReadOnly();
                }
            }
        }

        /// <summary>
        /// 尝试加载指定构件类型上次记忆的参数字典（仅返回白名单且非黑名单字段）。
        /// </summary>
        public static bool TryLoad(ParametricStructureType type, out Dictionary<string, string> values)
        {
            values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            string typeKey = type.ToString();

            lock (_sync)
            {
                PlacementMemoryDocument doc = EnsureLoadedUnlocked();
                PlacementTypeRecord record = FindRecordUnlocked(doc, typeKey);
                if (record == null || record.Parameters == null || record.Parameters.Count == 0)
                    return false;

                for (int i = 0; i < record.Parameters.Count; i++)
                {
                    PlacementParamEntry entry = record.Parameters[i];
                    if (entry == null || string.IsNullOrWhiteSpace(entry.Key))
                        continue;

                    string k = entry.Key.Trim();
                    if (!IsKeyAllowed(k))
                        continue;

                    values[k] = entry.Value ?? string.Empty;
                }

                return values.Count > 0;
            }
        }

        /// <summary>
        /// 保存指定构件类型的参数字典（自动按白名单/黑名单过滤并原子写盘）。
        /// </summary>
        public static void Save(ParametricStructureType type, IDictionary<string, string> values)
        {
            if (values == null) return;

            string typeKey = type.ToString();
            var filtered = new List<PlacementParamEntry>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (KeyValuePair<string, string> kv in values)
            {
                if (string.IsNullOrWhiteSpace(kv.Key) || kv.Value == null)
                    continue;

                string k = kv.Key.Trim();
                if (!IsKeyAllowed(k))
                    continue;

                if (!seen.Add(k))
                    continue;

                filtered.Add(new PlacementParamEntry
                {
                    Key = k,
                    Value = kv.Value
                });
            }

            lock (_sync)
            {
                PlacementMemoryDocument doc = EnsureLoadedUnlocked();
                PlacementTypeRecord record = FindRecordUnlocked(doc, typeKey);
                if (record == null)
                {
                    record = new PlacementTypeRecord
                    {
                        TypeName = typeKey,
                        Parameters = filtered
                    };
                    doc.Entries.Add(record);
                }
                else
                {
                    record.TypeName = typeKey;
                    record.Parameters = filtered;
                }

                doc.SchemaVersion = CurrentSchemaVersion;
                PersistUnlocked(doc);
            }
        }

        /// <summary>
        /// 重置指定构件类型的记忆参数（不影响其他类型的参数）。
        /// </summary>
        public static void Reset(ParametricStructureType type)
        {
            string typeKey = type.ToString();

            lock (_sync)
            {
                PlacementMemoryDocument doc = EnsureLoadedUnlocked();
                bool removed = false;
                for (int i = doc.Entries.Count - 1; i >= 0; i--)
                {
                    if (doc.Entries[i] != null &&
                        string.Equals(doc.Entries[i].TypeName, typeKey, StringComparison.OrdinalIgnoreCase))
                    {
                        doc.Entries.RemoveAt(i);
                        removed = true;
                    }
                }

                if (removed)
                {
                    doc.SchemaVersion = CurrentSchemaVersion;
                    PersistUnlocked(doc);
                }
            }
        }

        /// <summary>
        /// 更新最近放置的构件类型，并同步维护去重且最多 8 项的 RecentTypes 列表。
        /// </summary>
        public static void SetLastType(ParametricStructureType type)
        {
            string typeKey = type.ToString();

            lock (_sync)
            {
                PlacementMemoryDocument doc = EnsureLoadedUnlocked();
                doc.LastTypeName = typeKey;

                for (int i = doc.RecentTypes.Count - 1; i >= 0; i--)
                {
                    if (string.Equals(doc.RecentTypes[i], typeKey, StringComparison.OrdinalIgnoreCase))
                        doc.RecentTypes.RemoveAt(i);
                }

                doc.RecentTypes.Insert(0, typeKey);
                while (doc.RecentTypes.Count > MaxRecentTypes)
                {
                    doc.RecentTypes.RemoveAt(doc.RecentTypes.Count - 1);
                }

                doc.SchemaVersion = CurrentSchemaVersion;
                PersistUnlocked(doc);
            }
        }

        /// <summary>判断字段键是否通过黑名单与白名单校验。</summary>
        public static bool IsKeyAllowed(string key)
        {
            if (string.IsNullOrWhiteSpace(key))
                return false;

            string trimmed = key.Trim();
            if (BlockedKeys.Contains(trimmed))
                return false;

            return AllowedKeys.Contains(trimmed);
        }

        /// <summary>
        /// 尝试从参数字典读取并做上下界范围校验的浮点数，非法或越界返回 false（调用方保持默认值）。
        /// </summary>
        public static bool TryParseBoundedDouble(
            IDictionary<string, string> values,
            string key,
            double min,
            double max,
            out double result)
        {
            result = 0.0;
            if (values == null || string.IsNullOrWhiteSpace(key))
                return false;

            if (!values.TryGetValue(key, out string raw) || string.IsNullOrWhiteSpace(raw))
                return false;

            if (!double.TryParse(raw.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed))
                return false;

            if (double.IsNaN(parsed) || double.IsInfinity(parsed))
                return false;

            if (parsed < min || parsed > max)
                return false;

            result = parsed;
            return true;
        }

        /// <summary>
        /// 尝试从参数字典读取并做上下界范围校验的整数，非法或越界返回 false（调用方保持默认值）。
        /// </summary>
        public static bool TryParseBoundedInt(
            IDictionary<string, string> values,
            string key,
            int min,
            int max,
            out int result)
        {
            result = 0;
            if (values == null || string.IsNullOrWhiteSpace(key))
                return false;

            if (!values.TryGetValue(key, out string raw) || string.IsNullOrWhiteSpace(raw))
                return false;

            if (!int.TryParse(raw.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed))
                return false;

            if (parsed < min || parsed > max)
                return false;

            result = parsed;
            return true;
        }

        /// <summary>
        /// 尝试从参数字典读取布尔值（支持 true/false/1/0）。
        /// </summary>
        public static bool TryParseBool(
            IDictionary<string, string> values,
            string key,
            out bool result)
        {
            result = false;
            if (values == null || string.IsNullOrWhiteSpace(key))
                return false;

            if (!values.TryGetValue(key, out string raw) || string.IsNullOrWhiteSpace(raw))
                return false;

            string trimmed = raw.Trim();
            if (trimmed == "1" || string.Equals(trimmed, "true", StringComparison.OrdinalIgnoreCase))
            {
                result = true;
                return true;
            }
            if (trimmed == "0" || string.Equals(trimmed, "false", StringComparison.OrdinalIgnoreCase))
            {
                result = false;
                return true;
            }

            return false;
        }

        /// <summary>
        /// 尝试从参数字典读取有效枚举值。
        /// </summary>
        public static bool TryParseEnum<TEnum>(
            IDictionary<string, string> values,
            string key,
            out TEnum result) where TEnum : struct
        {
            result = default(TEnum);
            if (values == null || string.IsNullOrWhiteSpace(key))
                return false;

            if (!values.TryGetValue(key, out string raw) || string.IsNullOrWhiteSpace(raw))
                return false;

            if (!Enum.TryParse(raw.Trim(), true, out TEnum parsed))
                return false;

            if (!Enum.IsDefined(typeof(TEnum), parsed))
                return false;

            result = parsed;
            return true;
        }

        /// <summary>
        /// 尝试从参数字典读取非空字符串值。
        /// </summary>
        public static bool TryGetNonEmptyString(
            IDictionary<string, string> values,
            string key,
            out string result)
        {
            result = null;
            if (values == null || string.IsNullOrWhiteSpace(key))
                return false;

            if (!values.TryGetValue(key, out string raw) || string.IsNullOrWhiteSpace(raw))
                return false;

            result = raw.Trim();
            return true;
        }

        /// <summary>
        /// 将 v2.5.0 管廊/分段/楼梯/连续栏杆扩展参数写入放置记忆快照字典（纯映射，零 CAD 依赖）。
        /// </summary>
        public static void WriteExtendedFields(
            IDictionary<string, string> dict,
            PlacementMemoryExtendedSnapshot snapshot)
        {
            if (dict == null || snapshot == null) return;
            var inv = CultureInfo.InvariantCulture;
            dict["RackTierCount"] = snapshot.RackTierCount.ToString(inv);
            dict["RackBaySpacingsText"] = snapshot.RackBaySpacingsText ?? string.Empty;
            dict["RackBraceMode"] = snapshot.RackBraceMode.ToString();
            dict["ZoneBaysXText"] = snapshot.ZoneBaysXText ?? string.Empty;
            dict["ZoneBaysYText"] = snapshot.ZoneBaysYText ?? string.Empty;
            dict["StairLayout"] = snapshot.StairLayout.ToString();
            dict["StairTurnLeft"] = snapshot.StairTurnLeft ? "true" : "false";
            dict["StairWellGap"] = snapshot.StairWellGap.ToString("R", inv);
            dict["SpiralStepCount"] = snapshot.SpiralStepCount.ToString(inv);
            dict["SpiralTreadMode"] = snapshot.SpiralTreadMode;
            dict["SpiralTreadDepth"] = snapshot.SpiralTreadDepth.ToString("R", inv);
            dict["SpiralTreadThickness"] = snapshot.SpiralTreadThickness.ToString("R", inv);
            dict["SpiralTreadLipHeight"] = snapshot.SpiralTreadLipHeight.ToString("R", inv);
            dict["SpiralAngleLeg"] = snapshot.SpiralAngleLeg.ToString("R", inv);
            dict["SpiralAngleThickness"] = snapshot.SpiralAngleThickness.ToString("R", inv);

            dict["SkipStartPost"] = snapshot.SkipStartPost ? "true" : "false";
        }

        /// <summary>
        /// 从放置记忆快照字典恢复 v2.5.0 管廊/分段/楼梯/连续栏杆扩展参数（带边界校验与枚举容错，缺键保留默认值）。
        /// </summary>
        public static void ApplyExtendedFields(
            IDictionary<string, string> saved,
            PlacementMemoryExtendedSnapshot target)
        {
            if (saved == null || target == null) return;

            if (TryParseBoundedInt(saved, "RackTierCount", 0, 6, out int rackTier) &&
                (rackTier == 0 || rackTier >= 2))
            {
                target.RackTierCount = rackTier;
            }
            if (saved.TryGetValue("RackBaySpacingsText", out string rackBaySpacings))
                target.RackBaySpacingsText = rackBaySpacings ?? string.Empty;
            if (TryParseEnum(saved, "RackBraceMode", out RackBraceMode rackBraceMode))
                target.RackBraceMode = rackBraceMode;
            if (saved.TryGetValue("ZoneBaysXText", out string zoneBaysX))
                target.ZoneBaysXText = zoneBaysX ?? string.Empty;
            if (saved.TryGetValue("ZoneBaysYText", out string zoneBaysY))
                target.ZoneBaysYText = zoneBaysY ?? string.Empty;
            if (TryParseEnum(saved, "StairLayout", out StairLayoutMode stairLayout))
                target.StairLayout = stairLayout;
            if (TryParseBool(saved, "StairTurnLeft", out bool stairTurnLeft))
                target.StairTurnLeft = stairTurnLeft;
            if (TryParseBoundedDouble(saved, "StairWellGap", 0.0, 1200.0, out double stairWellGap))
                target.StairWellGap = stairWellGap;
            if (saved.TryGetValue("SpiralStepCount", out string spiralStepCountText) && int.TryParse(spiralStepCountText, out int spiralStepCount) && spiralStepCount >= 0 && spiralStepCount <= 2000) target.SpiralStepCount = spiralStepCount;
            if (saved.TryGetValue("SpiralTreadMode", out string spiralTreadModeText) && (spiralTreadModeText == "FoldedPlate" || spiralTreadModeText == "WeldedAngle")) target.SpiralTreadMode = spiralTreadModeText;
            if (saved.TryGetValue("SpiralTreadDepth", out string spiralTreadDepthText) && double.TryParse(spiralTreadDepthText, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double spiralTreadDepth) && spiralTreadDepth > 0 && !double.IsInfinity(spiralTreadDepth)) target.SpiralTreadDepth = spiralTreadDepth;
            if (saved.TryGetValue("SpiralTreadThickness", out string spiralTreadThicknessText) && double.TryParse(spiralTreadThicknessText, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double spiralTreadThickness) && spiralTreadThickness > 0 && !double.IsInfinity(spiralTreadThickness)) target.SpiralTreadThickness = spiralTreadThickness;
            if (saved.TryGetValue("SpiralTreadLipHeight", out string spiralTreadLipHeightText) && double.TryParse(spiralTreadLipHeightText, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double spiralTreadLipHeight) && spiralTreadLipHeight > 0 && !double.IsInfinity(spiralTreadLipHeight)) target.SpiralTreadLipHeight = spiralTreadLipHeight;
            if (saved.TryGetValue("SpiralAngleLeg", out string spiralAngleLegText) && double.TryParse(spiralAngleLegText, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double spiralAngleLeg) && spiralAngleLeg > 0 && !double.IsInfinity(spiralAngleLeg)) target.SpiralAngleLeg = spiralAngleLeg;
            if (saved.TryGetValue("SpiralAngleThickness", out string spiralAngleThicknessText) && double.TryParse(spiralAngleThicknessText, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double spiralAngleThickness) && spiralAngleThickness > 0 && !double.IsInfinity(spiralAngleThickness)) target.SpiralAngleThickness = spiralAngleThickness;

            if (TryParseBool(saved, "SkipStartPost", out bool skipStartPost))
                target.SkipStartPost = skipStartPost;
        }

        private static PlacementMemoryDocument EnsureLoadedUnlocked()
        {
            string path = ResolveStoragePathUnlocked();
            if (_cachedDocument != null &&
                string.Equals(_loadedPath, path, StringComparison.OrdinalIgnoreCase))
            {
                return _cachedDocument;
            }

            PlacementMemoryDocument loaded = LoadFromDiskSafeUnlocked(path);
            NormalizeDocument(loaded);
            _cachedDocument = loaded;
            _loadedPath = path;
            return _cachedDocument;
        }

        private static PlacementMemoryDocument LoadFromDiskSafeUnlocked(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
                return CreateEmptyDocument();

            try
            {
                var settings = new XmlReaderSettings
                {
                    DtdProcessing = DtdProcessing.Prohibit,
                    IgnoreComments = true,
                    IgnoreWhitespace = true
                };

                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (XmlReader reader = XmlReader.Create(stream, settings))
                {
                    if (_serializer.Deserialize(reader) is PlacementMemoryDocument doc)
                        return doc;
                }
            }
            catch
            {
                // 损坏或非法 XML 时安全回退空快照，绝不崩溃。
            }

            return CreateEmptyDocument();
        }

        private static void PersistUnlocked(PlacementMemoryDocument doc)
        {
            string path = ResolveStoragePathUnlocked();
            if (string.IsNullOrWhiteSpace(path))
                return;

            string dir = Path.GetDirectoryName(path);
            string tmpPath = path + ".tmp";

            try
            {
                if (!string.IsNullOrEmpty(dir))
                    Directory.CreateDirectory(dir);

                var writerSettings = new XmlWriterSettings
                {
                    Encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
                    Indent = true,
                    IndentChars = "  "
                };

                using (var fs = new FileStream(tmpPath, FileMode.Create, FileAccess.Write, FileShare.None))
                using (XmlWriter writer = XmlWriter.Create(fs, writerSettings))
                {
                    _serializer.Serialize(writer, doc);
                }

                // 原子/安全替换目标文件，兼容 net48 与 net8.0-windows
                try
                {
                    if (File.Exists(path))
                    {
                        File.Replace(tmpPath, path, null);
                    }
                    else
                    {
                        File.Copy(tmpPath, path, overwrite: true);
                    }
                }
                catch
                {
                    File.Copy(tmpPath, path, overwrite: true);
                }
            }
            catch
            {
                // 写盘失败（如只读目录）不应中断建模命令。
            }
            finally
            {
                try
                {
                    if (File.Exists(tmpPath))
                        File.Delete(tmpPath);
                }
                catch
                {
                    // 忽略临时文件清理异常
                }
            }
        }

        private static PlacementMemoryDocument CreateEmptyDocument()
        {
            return new PlacementMemoryDocument
            {
                SchemaVersion = CurrentSchemaVersion,
                LastTypeName = string.Empty,
                RecentTypes = new List<string>(),
                Entries = new List<PlacementTypeRecord>()
            };
        }

        private static void NormalizeDocument(PlacementMemoryDocument doc)
        {
            if (doc.SchemaVersion <= 0)
                doc.SchemaVersion = CurrentSchemaVersion;

            if (doc.LastTypeName == null)
                doc.LastTypeName = string.Empty;
            else
                doc.LastTypeName = doc.LastTypeName.Trim();

            if (doc.RecentTypes == null)
                doc.RecentTypes = new List<string>();

            var dedupedRecent = new List<string>();
            var seenRecent = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < doc.RecentTypes.Count && dedupedRecent.Count < MaxRecentTypes; i++)
            {
                string item = doc.RecentTypes[i];
                if (string.IsNullOrWhiteSpace(item)) continue;
                string trimmed = item.Trim();
                if (seenRecent.Add(trimmed))
                    dedupedRecent.Add(trimmed);
            }
            doc.RecentTypes = dedupedRecent;

            if (doc.Entries == null)
                doc.Entries = new List<PlacementTypeRecord>();

            for (int i = doc.Entries.Count - 1; i >= 0; i--)
            {
                PlacementTypeRecord rec = doc.Entries[i];
                if (rec == null || string.IsNullOrWhiteSpace(rec.TypeName))
                {
                    doc.Entries.RemoveAt(i);
                    continue;
                }

                rec.TypeName = rec.TypeName.Trim();
                if (rec.Parameters == null)
                {
                    rec.Parameters = new List<PlacementParamEntry>();
                    continue;
                }

                for (int j = rec.Parameters.Count - 1; j >= 0; j--)
                {
                    PlacementParamEntry p = rec.Parameters[j];
                    if (p == null || !IsKeyAllowed(p.Key))
                    {
                        rec.Parameters.RemoveAt(j);
                    }
                }
            }
        }

        private static PlacementTypeRecord FindRecordUnlocked(PlacementMemoryDocument doc, string typeKey)
        {
            if (doc == null || doc.Entries == null) return null;
            for (int i = 0; i < doc.Entries.Count; i++)
            {
                PlacementTypeRecord rec = doc.Entries[i];
                if (rec != null && string.Equals(rec.TypeName, typeKey, StringComparison.OrdinalIgnoreCase))
                    return rec;
            }
            return null;
        }
    }

    [XmlRoot("PlacementMemory")]
    public sealed class PlacementMemoryDocument
    {
        public int SchemaVersion { get; set; } = PlacementMemoryStore.CurrentSchemaVersion;
        public string LastTypeName { get; set; } = string.Empty;

        [XmlArray("RecentTypes")]
        [XmlArrayItem("Type")]
        public List<string> RecentTypes { get; set; } = new List<string>();

        [XmlArray("Entries")]
        [XmlArrayItem("Structure")]
        public List<PlacementTypeRecord> Entries { get; set; } = new List<PlacementTypeRecord>();
    }

    public sealed class PlacementTypeRecord
    {
        [XmlAttribute("Type")]
        public string TypeName { get; set; } = string.Empty;

        [XmlArray("Parameters")]
        [XmlArrayItem("Param")]
        public List<PlacementParamEntry> Parameters { get; set; } = new List<PlacementParamEntry>();
    }

    public sealed class PlacementParamEntry
    {
        [XmlAttribute("Key")]
        public string Key { get; set; } = string.Empty;

        [XmlAttribute("Value")]
        public string Value { get; set; } = string.Empty;
    }

    /// <summary>放置记忆扩展参数载体（用于管廊/分段/楼梯/连续栏杆参数的纯映射与单元测试）。</summary>
    public sealed class PlacementMemoryExtendedSnapshot
    {
        public int RackTierCount { get; set; }
        public string RackBaySpacingsText { get; set; } = string.Empty;
        public RackBraceMode RackBraceMode { get; set; } = RackBraceMode.Both;
        public string ZoneBaysXText { get; set; } = string.Empty;
        public string ZoneBaysYText { get; set; } = string.Empty;
        public StairLayoutMode StairLayout { get; set; } = StairLayoutMode.SingleFlight;
        public bool StairTurnLeft { get; set; }
        public double StairWellGap { get; set; }
        public int SpiralStepCount { get; set; } = 0;
        public string SpiralTreadMode { get; set; } = "FoldedPlate";
        public double SpiralTreadDepth { get; set; } = 280.0;
        public double SpiralTreadThickness { get; set; } = 4.0;
        public double SpiralTreadLipHeight { get; set; } = 40.0;
        public double SpiralAngleLeg { get; set; } = 50.0;
        public double SpiralAngleThickness { get; set; } = 5.0;

        public bool SkipStartPost { get; set; }
    }
}

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using SteelStructureSuite.Domain.Connection;

namespace SteelStructureSuite.Services.Catalog
{
    /// <summary>螺栓规格目录项（GB/T 1228-2006 / GB/T 3632-2008 / GB/T 5780-2016 / GB/T 799-2020）</summary>
    public sealed class BoltCatalogItem
    {
        public string Designation { get; set; } = string.Empty;
        public string Standard { get; set; } = string.Empty;
        public string BoltKind { get; set; } = string.Empty;
        public int DiameterMm { get; set; }
        public double HoleDiameterMm { get; set; }
        public double EffectiveAreaMm2 { get; set; }
        public double Preload10_9Kn { get; set; }
        public double Preload8_8Kn { get; set; }
        public double HeadAcrossFlatsMm { get; set; }
        public double WasherOuterDiaMm { get; set; }
        public double NutHeightMm { get; set; }
        public double HeadHeightMm { get; set; }
        public double WasherThicknessMm { get; set; }
        public double WrenchClearanceMm { get; set; }
        public double UnitWeightBaseKg { get; set; }
        public double WeightPer10MmKg { get; set; }

        /// <summary>中文螺栓类型显示名称</summary>
        public string BoltKindDisplay => BoltCatalogService.GetKindDisplayName(BoltKind);

        public BoltCatalogItem Clone()
        {
            return new BoltCatalogItem
            {
                Designation = Designation ?? string.Empty,
                Standard = Standard ?? string.Empty,
                BoltKind = BoltKind ?? string.Empty,
                DiameterMm = DiameterMm,
                HoleDiameterMm = HoleDiameterMm,
                EffectiveAreaMm2 = EffectiveAreaMm2,
                Preload10_9Kn = Preload10_9Kn,
                Preload8_8Kn = Preload8_8Kn,
                HeadAcrossFlatsMm = HeadAcrossFlatsMm,
                WasherOuterDiaMm = WasherOuterDiaMm,
                NutHeightMm = NutHeightMm,
                HeadHeightMm = HeadHeightMm,
                WasherThicknessMm = WasherThicknessMm,
                WrenchClearanceMm = WrenchClearanceMm,
                UnitWeightBaseKg = UnitWeightBaseKg,
                WeightPer10MmKg = WeightPer10MmKg
            };
        }
    }

    /// <summary>国标高强螺栓、普通螺栓与地脚锚栓标准件查询及持久化服务</summary>
    public static class BoltCatalogService
    {
        private const string CsvHeader =
            "Designation,Standard,BoltKind,DiameterMm,HoleDiameterMm,EffectiveAreaMm2,Preload10_9Kn,Preload8_8Kn,HeadAcrossFlatsMm,WasherOuterDiaMm,NutHeightMm,HeadHeightMm,WasherThicknessMm,WrenchClearanceMm,UnitWeightBaseKg,WeightPer10MmKg";

        private static readonly object _syncLock = new object();
        private static string _customUserCatalogPath;
        private static List<BoltCatalogItem> _items = LoadInitialItems();

        /// <summary>获取用户自定义螺栓库 CSV 路径（默认位于 %AppData%\SteelStructureSuite\UserBoltCatalog.csv）</summary>
        public static string GetUserCatalogPath()
        {
            lock (_syncLock)
            {
                if (!string.IsNullOrWhiteSpace(_customUserCatalogPath))
                    return _customUserCatalogPath;
            }

            string dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "SteelStructureSuite");
            return Path.Combine(dir, "UserBoltCatalog.csv");
        }

        /// <summary>注入自定义用户 CSV 路径（供单元测试隔离持久化目录使用；传 null 恢复默认路径）并立即重载目录</summary>
        public static void SetUserCatalogPath(string customPath)
        {
            lock (_syncLock)
            {
                _customUserCatalogPath = string.IsNullOrWhiteSpace(customPath) ? null : customPath;
                _items = LoadInitialItemsCore();
            }
        }

        /// <summary>从当前配置的 CSV 路径重新加载螺栓库</summary>
        public static void Reload()
        {
            lock (_syncLock)
            {
                _items = LoadInitialItemsCore();
            }
        }

        public static IReadOnlyList<BoltCatalogItem> GetAll()
        {
            lock (_syncLock)
            {
                return _items.Select(x => x.Clone()).ToList();
            }
        }

        public static BoltCatalogItem GetByDesignation(string designation)
        {
            if (string.IsNullOrWhiteSpace(designation)) return null;
            string key = designation.Trim();
            lock (_syncLock)
            {
                var found = _items.FirstOrDefault(x =>
                    string.Equals(x.Designation, key, StringComparison.OrdinalIgnoreCase));
                return found?.Clone();
            }
        }

        // Geometry interchange uses the repository's shipped catalogue, not mutable user overrides.
        internal static BoltCatalogItem GetShippedByDesignation(string designation)
        {
            if(string.IsNullOrWhiteSpace(designation))return null;
            return ReadEmbeddedDefaultCsv().FirstOrDefault(x=>string.Equals(x.Designation,designation.Trim(),StringComparison.OrdinalIgnoreCase))?.Clone();
        }

        public static BoltCatalogItem GetByDiameter(int diameterMm, bool isAnchor = false)
        {
            string targetKind = isAnchor ? "Anchor" : "HighStrengthHex";
            lock (_syncLock)
            {
                var exact = _items.FirstOrDefault(x =>
                    x.DiameterMm == diameterMm &&
                    string.Equals(x.BoltKind, targetKind, StringComparison.OrdinalIgnoreCase));
                if (exact != null) return exact.Clone();
            }

            // 回退至近似直径并按标准公式估算
            double hole = isAnchor ? diameterMm + 6.0 : (diameterMm >= 27 ? diameterMm + 3.0 : diameterMm + 2.0);
            double area = Math.Round(0.7854 * Math.Pow(diameterMm - 0.9382 * 2.5, 2), 1);
            return new BoltCatalogItem
            {
                Designation = isAnchor ? $"M{diameterMm}A" : $"M{diameterMm}",
                Standard = isAnchor ? "GB/T 799-2020" : "GB/T 1228-2006",
                BoltKind = targetKind,
                DiameterMm = diameterMm,
                HoleDiameterMm = hole,
                EffectiveAreaMm2 = area,
                Preload10_9Kn = isAnchor ? 0 : Math.Round(0.9 * 0.9 * 0.9 * 900.0 * area / 1.2 / 1000.0 / 5.0) * 5.0,
                Preload8_8Kn = isAnchor ? 0 : Math.Round(0.9 * 0.9 * 0.9 * 640.0 * area / 1.2 / 1000.0 / 5.0) * 5.0,
                HeadAcrossFlatsMm = Math.Round(diameterMm * 1.6),
                WasherOuterDiaMm = Math.Round(diameterMm * 2.0),
                NutHeightMm = diameterMm,
                HeadHeightMm = Math.Round(diameterMm * 0.65),
                WasherThicknessMm = diameterMm >= 27 ? 5 : 4,
                WrenchClearanceMm = Math.Round(diameterMm * 1.8),
                UnitWeightBaseKg = 0.00062 * diameterMm * diameterMm,
                WeightPer10MmKg = 0.0000617 * diameterMm * diameterMm
            };
        }

        /// <summary>获取螺栓类型中文名称</summary>
        public static string GetKindDisplayName(string boltKind)
        {
            if (string.IsNullOrWhiteSpace(boltKind)) return string.Empty;
            switch (boltKind.Trim())
            {
                case "HighStrengthHex": return "高强六角螺栓";
                case "Torshear": return "扭剪型高强螺栓";
                case "Anchor": return "地脚锚栓";
                case "OrdinaryHex": return "普通六角螺栓";
                default: return boltKind.Trim();
            }
        }

        /// <summary>获取紧凑的螺栓类型简称（用于下拉框标签）</summary>
        public static string GetShortKindDisplayName(string boltKind)
        {
            if (string.IsNullOrWhiteSpace(boltKind)) return string.Empty;
            switch (boltKind.Trim())
            {
                case "HighStrengthHex": return "高强六角";
                case "Torshear": return "扭剪型";
                case "Anchor": return "地脚锚栓";
                case "OrdinaryHex": return "普通六角";
                default: return boltKind.Trim();
            }
        }

        /// <summary>格式化单个螺栓规格的下拉展示文本（如 "M20 (高强六角 · 孔Ø22)"）</summary>
        public static string FormatDisplayLabel(BoltCatalogItem bolt)
        {
            if (bolt == null) return string.Empty;
            string holeStr = bolt.HoleDiameterMm.ToString("0.#", CultureInfo.InvariantCulture);
            return $"{bolt.Designation} ({GetShortKindDisplayName(bolt.BoltKind)} · 孔Ø{holeStr})";
        }

        /// <summary>获取全部螺栓规格的下拉展示标签列表</summary>
        public static List<string> GetDisplayLabels()
        {
            lock (_syncLock)
            {
                return _items.Select(FormatDisplayLabel).ToList();
            }
        }

        /// <summary>从下拉展示文本或原始代号中解析出标准螺栓规格代号；无法匹配时返回 null</summary>
        public static string TryParseDesignationFromDisplay(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;
            string trimmed = text.Trim();

            var direct = GetByDesignation(trimmed);
            if (direct != null) return direct.Designation;

            int sepIdx = trimmed.IndexOfAny(new[] { ' ', '(', '（' });
            string token = sepIdx > 0 ? trimmed.Substring(0, sepIdx).Trim() : trimmed;
            if (string.IsNullOrWhiteSpace(token)) return null;

            var matched = GetByDesignation(token);
            return matched?.Designation;
        }

        /// <summary>新增或按规格代号原地更新螺栓条目，并持久化至用户 CSV</summary>
        public static void AddOrUpdate(BoltCatalogItem item)
        {
            if (item == null || string.IsNullOrWhiteSpace(item.Designation))
                throw new ArgumentException("螺栓规格代号不能为空。", nameof(item));

            var copy = item.Clone();
            copy.Designation = copy.Designation.Trim();
            copy.Standard = (copy.Standard ?? string.Empty).Trim();
            copy.BoltKind = string.IsNullOrWhiteSpace(copy.BoltKind) ? "HighStrengthHex" : copy.BoltKind.Trim();

            lock (_syncLock)
            {
                int idx = _items.FindIndex(x =>
                    string.Equals(x.Designation, copy.Designation, StringComparison.OrdinalIgnoreCase));
                if (idx >= 0)
                    _items[idx] = copy;
                else
                    _items.Add(copy);

                SaveToUserCsvCore(_items);
            }
        }

        /// <summary>按规格代号删除螺栓条目（至少保留 1 条记录），并持久化至用户 CSV</summary>
        public static bool Delete(string designation)
        {
            if (string.IsNullOrWhiteSpace(designation)) return false;
            string key = designation.Trim();

            lock (_syncLock)
            {
                if (_items.Count <= 1) return false;
                int idx = _items.FindIndex(x =>
                    string.Equals(x.Designation, key, StringComparison.OrdinalIgnoreCase));
                if (idx < 0) return false;

                _items.RemoveAt(idx);
                SaveToUserCsvCore(_items);
                return true;
            }
        }

        /// <summary>恢复为默认国标螺栓库并同步更新用户 CSV</summary>
        public static void ResetToDefault()
        {
            lock (_syncLock)
            {
                _items = LoadDefaultItems();
                SaveToUserCsvCore(_items);
            }
        }

        /// <summary>按 GB 50017 构造要求计算推荐最小端距/边距（1.5×孔径向上圆整至 5mm，且不小于 25mm）</summary>
        public static double GetRecommendedEdgeMarginMm(BoltCatalogItem bolt)
        {
            if (bolt == null) return 35.0;
            double hole = bolt.HoleDiameterMm > 0 ? bolt.HoleDiameterMm : bolt.DiameterMm + 2.0;
            double rounded = Math.Ceiling(hole * 1.5 / 5.0) * 5.0;
            return Math.Max(25.0, rounded);
        }

        /// <summary>按 JGJ 82-2011 计算高强螺栓公称长度并向上圆整至 5mm 级差</summary>
        public static int ComputeStandardBoltLengthMm(BoltCatalogItem bolt, double gripThicknessMm)
        {
            // L = L' + ΔL，ΔL = 螺母厚 + 2×垫圈厚 + 外露3扣丝(约 3*pitch ≈ 7~10mm)
            double threadAllowance = bolt.DiameterMm <= 20 ? 8.0 : (bolt.DiameterMm <= 24 ? 9.0 : 11.0);
            double raw = gripThicknessMm + bolt.NutHeightMm + 2.0 * bolt.WasherThicknessMm + threadAllowance;
            int rounded = (int)(Math.Ceiling(raw / 5.0) * 5.0);
            return Math.Max(rounded, bolt.DiameterMm * 2 + 15);
        }

        /// <summary>计算单套螺栓连接副理论重量 (kg)</summary>
        public static double ComputeUnitWeightKg(BoltCatalogItem bolt, int lengthMm)
        {
            return Math.Round(bolt.UnitWeightBaseKg + (lengthMm / 10.0) * bolt.WeightPer10MmKg, 4);
        }

        /// <summary>获取高强螺栓预拉力 P (kN)，GB 50017-2017 表 11.4.2-1</summary>
        public static double GetPreloadKn(BoltCatalogItem bolt, BoltGrade grade)
        {
            return grade switch
            {
                BoltGrade.Grade10_9S => bolt.Preload10_9Kn,
                BoltGrade.Grade8_8S => bolt.Preload8_8Kn,
                _ => 0.0
            };
        }

        // ---------------- CSV 加载与持久化内部实现 ----------------

        private static List<BoltCatalogItem> LoadInitialItems()
        {
            lock (_syncLock)
            {
                return LoadInitialItemsCore();
            }
        }

        private static List<BoltCatalogItem> LoadInitialItemsCore()
        {
            // 无头 CLI 可通过 AppContext 开关启用隔离目录（显式注入测试路径时仍优先使用测试路径）。
            bool isolated = AppContext.TryGetSwitch("SteelStructureSuite.IsolatedCatalog", out bool sw) && sw;
            if (isolated && string.IsNullOrWhiteSpace(_customUserCatalogPath))
            {
                return LoadDefaultItems();
            }

            try
            {
                string userPath = !string.IsNullOrWhiteSpace(_customUserCatalogPath)
                    ? _customUserCatalogPath
                    : Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                        "SteelStructureSuite",
                        "UserBoltCatalog.csv");

                if (File.Exists(userPath))
                {
                    var fromUser = ReadCsvFile(userPath);
                    if (fromUser.Count > 0)
                        return fromUser;
                }
            }
            catch
            {
                // 用户目录读取失败时回退默认库
            }

            return LoadDefaultItems();
        }

        private static List<BoltCatalogItem> LoadDefaultItems()
        {
            try
            {
                // 优先级：外置 Data/DefaultBoltCatalog.csv > 内嵌资源 > 内置国标默认数据。
                string defaultCsv = FindDefaultCatalogCsvPath();
                if (!string.IsNullOrEmpty(defaultCsv) && File.Exists(defaultCsv))
                {
                    var fromCsv = ReadCsvFile(defaultCsv);
                    if (fromCsv.Count > 0)
                        return fromCsv;
                }

                var fromEmbedded = ReadEmbeddedDefaultCsv();
                if (fromEmbedded.Count > 0)
                    return fromEmbedded;
            }
            catch
            {
                // 默认 CSV 读取异常时回退内置国标数据
            }

            return CreateBuiltInDefaults();
        }

        private static List<BoltCatalogItem> ReadEmbeddedDefaultCsv()
        {
            const string resourceName = "SteelStructureSuite.Data.DefaultBoltCatalog.csv";
            var asm = typeof(BoltCatalogService).Assembly;
            using (Stream stream = asm.GetManifestResourceStream(resourceName))
            {
                if (stream == null) return new List<BoltCatalogItem>();
                var lines = new List<string>();
                using (var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true))
                {
                    string line;
                    while ((line = reader.ReadLine()) != null)
                        lines.Add(line);
                }
                return ParseCsvLines(lines.ToArray());
            }
        }

        private static string FindDefaultCatalogCsvPath()
        {
            string loc = typeof(BoltCatalogService).Assembly.Location;
            string asmDir = !string.IsNullOrEmpty(loc)
                ? Path.GetDirectoryName(loc)
                : AppContext.BaseDirectory;
            if (string.IsNullOrEmpty(asmDir))
                asmDir = AppDomain.CurrentDomain.BaseDirectory;
            if (string.IsNullOrEmpty(asmDir))
                return null;

            string[] candidates =
            {
                Path.Combine(asmDir, "Data", "DefaultBoltCatalog.csv"),
                Path.GetFullPath(Path.Combine(asmDir, "..", "Data", "DefaultBoltCatalog.csv")),
                Path.Combine(asmDir, "DefaultBoltCatalog.csv")
            };

            foreach (string path in candidates)
            {
                if (File.Exists(path)) return path;
            }

            return candidates[0];
        }

        private static List<BoltCatalogItem> ReadCsvFile(string filePath)
        {
            string[] lines = File.ReadAllLines(filePath, Encoding.UTF8);
            return ParseCsvLines(lines);
        }

        private static List<BoltCatalogItem> ParseCsvLines(string[] lines)
        {
            var result = new List<BoltCatalogItem>();
            if (lines == null) return result;
            var inv = CultureInfo.InvariantCulture;

            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                if (string.IsNullOrWhiteSpace(line)) continue;
                if (i == 0 && line.IndexOf("Designation", StringComparison.OrdinalIgnoreCase) >= 0)
                    continue;

                string[] parts = line.Split(',');
                if (parts.Length < 16) continue;

                string designation = parts[0].Trim();
                if (string.IsNullOrEmpty(designation)) continue;

                if (!int.TryParse(parts[3].Trim(), NumberStyles.Integer, inv, out int dia) || dia <= 0)
                    continue;

                double ParseD(string s) =>
                    double.TryParse(s?.Trim(), NumberStyles.Float, inv, out double v) ? v : 0.0;

                var item = new BoltCatalogItem
                {
                    Designation = designation,
                    Standard = parts[1].Trim(),
                    BoltKind = parts[2].Trim(),
                    DiameterMm = dia,
                    HoleDiameterMm = ParseD(parts[4]),
                    EffectiveAreaMm2 = ParseD(parts[5]),
                    Preload10_9Kn = ParseD(parts[6]),
                    Preload8_8Kn = ParseD(parts[7]),
                    HeadAcrossFlatsMm = ParseD(parts[8]),
                    WasherOuterDiaMm = ParseD(parts[9]),
                    NutHeightMm = ParseD(parts[10]),
                    HeadHeightMm = ParseD(parts[11]),
                    WasherThicknessMm = ParseD(parts[12]),
                    WrenchClearanceMm = ParseD(parts[13]),
                    UnitWeightBaseKg = ParseD(parts[14]),
                    WeightPer10MmKg = ParseD(parts[15])
                };

                int existingIdx = result.FindIndex(x =>
                    string.Equals(x.Designation, item.Designation, StringComparison.OrdinalIgnoreCase));
                if (existingIdx >= 0)
                    result[existingIdx] = item;
                else
                    result.Add(item);
            }

            return result;
        }

        private static void SaveToUserCsvCore(List<BoltCatalogItem> items)
        {
            try
            {
                string userPath = !string.IsNullOrWhiteSpace(_customUserCatalogPath)
                    ? _customUserCatalogPath
                    : Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                        "SteelStructureSuite",
                        "UserBoltCatalog.csv");

                string dir = Path.GetDirectoryName(userPath);
                if (!string.IsNullOrEmpty(dir))
                    Directory.CreateDirectory(dir);

                var sb = new StringBuilder();
                sb.AppendLine(CsvHeader);
                var inv = CultureInfo.InvariantCulture;

                foreach (var b in items)
                {
                    string safeDesig = (b.Designation ?? string.Empty).Replace(",", " ");
                    string safeStd = (b.Standard ?? string.Empty).Replace(",", " ");
                    string safeKind = (b.BoltKind ?? string.Empty).Replace(",", " ");

                    sb.AppendFormat(
                        inv,
                        "{0},{1},{2},{3},{4:0.##},{5:0.##},{6:0.##},{7:0.##},{8:0.##},{9:0.##},{10:0.##},{11:0.##},{12:0.##},{13:0.##},{14:0.####},{15:0.####}\r\n",
                        safeDesig,
                        safeStd,
                        safeKind,
                        b.DiameterMm,
                        b.HoleDiameterMm,
                        b.EffectiveAreaMm2,
                        b.Preload10_9Kn,
                        b.Preload8_8Kn,
                        b.HeadAcrossFlatsMm,
                        b.WasherOuterDiaMm,
                        b.NutHeightMm,
                        b.HeadHeightMm,
                        b.WasherThicknessMm,
                        b.WrenchClearanceMm,
                        b.UnitWeightBaseKg,
                        b.WeightPer10MmKg);
                }

                File.WriteAllText(userPath, sb.ToString(), new UTF8Encoding(true));
            }
            catch
            {
                // 持久化失败时不阻断内存操作
            }
        }

        private static List<BoltCatalogItem> CreateBuiltInDefaults()
        {
            return new List<BoltCatalogItem>
            {
                new BoltCatalogItem { Designation="M16",  Standard="GB/T 1228-2006", BoltKind="HighStrengthHex", DiameterMm=16, HoleDiameterMm=17.5, EffectiveAreaMm2=157,  Preload10_9Kn=100, Preload8_8Kn=80,  HeadAcrossFlatsMm=27, WasherOuterDiaMm=34, NutHeightMm=16,   HeadHeightMm=10,   WasherThicknessMm=4,   WrenchClearanceMm=30, UnitWeightBaseKg=0.145, WeightPer10MmKg=0.0158 },
                new BoltCatalogItem { Designation="M20",  Standard="GB/T 1228-2006", BoltKind="HighStrengthHex", DiameterMm=20, HoleDiameterMm=22.0, EffectiveAreaMm2=245,  Preload10_9Kn=155, Preload8_8Kn=125, HeadAcrossFlatsMm=32, WasherOuterDiaMm=40, NutHeightMm=20,   HeadHeightMm=13,   WasherThicknessMm=4,   WrenchClearanceMm=35, UnitWeightBaseKg=0.245, WeightPer10MmKg=0.0247 },
                new BoltCatalogItem { Designation="M22",  Standard="GB/T 1228-2006", BoltKind="HighStrengthHex", DiameterMm=22, HoleDiameterMm=24.0, EffectiveAreaMm2=303,  Preload10_9Kn=190, Preload8_8Kn=150, HeadAcrossFlatsMm=36, WasherOuterDiaMm=44, NutHeightMm=22,   HeadHeightMm=14,   WasherThicknessMm=4,   WrenchClearanceMm=40, UnitWeightBaseKg=0.320, WeightPer10MmKg=0.0298 },
                new BoltCatalogItem { Designation="M24",  Standard="GB/T 1228-2006", BoltKind="HighStrengthHex", DiameterMm=24, HoleDiameterMm=26.0, EffectiveAreaMm2=353,  Preload10_9Kn=225, Preload8_8Kn=175, HeadAcrossFlatsMm=41, WasherOuterDiaMm=48, NutHeightMm=24,   HeadHeightMm=15,   WasherThicknessMm=4,   WrenchClearanceMm=45, UnitWeightBaseKg=0.415, WeightPer10MmKg=0.0355 },
                new BoltCatalogItem { Designation="M27",  Standard="GB/T 1228-2006", BoltKind="HighStrengthHex", DiameterMm=27, HoleDiameterMm=30.0, EffectiveAreaMm2=459,  Preload10_9Kn=290, Preload8_8Kn=230, HeadAcrossFlatsMm=46, WasherOuterDiaMm=54, NutHeightMm=27,   HeadHeightMm=17,   WasherThicknessMm=5,   WrenchClearanceMm=50, UnitWeightBaseKg=0.585, WeightPer10MmKg=0.0449 },
                new BoltCatalogItem { Designation="M30",  Standard="GB/T 1228-2006", BoltKind="HighStrengthHex", DiameterMm=30, HoleDiameterMm=33.0, EffectiveAreaMm2=561,  Preload10_9Kn=355, Preload8_8Kn=280, HeadAcrossFlatsMm=50, WasherOuterDiaMm=60, NutHeightMm=30,   HeadHeightMm=19,   WasherThicknessMm=5,   WrenchClearanceMm=55, UnitWeightBaseKg=0.780, WeightPer10MmKg=0.0555 },
                new BoltCatalogItem { Designation="M36",  Standard="GB/T 1228-2006", BoltKind="HighStrengthHex", DiameterMm=36, HoleDiameterMm=39.0, EffectiveAreaMm2=817,  Preload10_9Kn=515, Preload8_8Kn=410, HeadAcrossFlatsMm=60, WasherOuterDiaMm=72, NutHeightMm=36,   HeadHeightMm=23,   WasherThicknessMm=6,   WrenchClearanceMm=65, UnitWeightBaseKg=1.280, WeightPer10MmKg=0.0799 },
                new BoltCatalogItem { Designation="M16T", Standard="GB/T 3632-2008", BoltKind="Torshear",        DiameterMm=16, HoleDiameterMm=17.5, EffectiveAreaMm2=157,  Preload10_9Kn=100, Preload8_8Kn=80,  HeadAcrossFlatsMm=27, WasherOuterDiaMm=34, NutHeightMm=16,   HeadHeightMm=10,   WasherThicknessMm=4,   WrenchClearanceMm=30, UnitWeightBaseKg=0.135, WeightPer10MmKg=0.0158 },
                new BoltCatalogItem { Designation="M20T", Standard="GB/T 3632-2008", BoltKind="Torshear",        DiameterMm=20, HoleDiameterMm=22.0, EffectiveAreaMm2=245,  Preload10_9Kn=155, Preload8_8Kn=125, HeadAcrossFlatsMm=32, WasherOuterDiaMm=40, NutHeightMm=20,   HeadHeightMm=13,   WasherThicknessMm=4,   WrenchClearanceMm=35, UnitWeightBaseKg=0.230, WeightPer10MmKg=0.0247 },
                new BoltCatalogItem { Designation="M22T", Standard="GB/T 3632-2008", BoltKind="Torshear",        DiameterMm=22, HoleDiameterMm=24.0, EffectiveAreaMm2=303,  Preload10_9Kn=190, Preload8_8Kn=150, HeadAcrossFlatsMm=36, WasherOuterDiaMm=44, NutHeightMm=22,   HeadHeightMm=14,   WasherThicknessMm=4,   WrenchClearanceMm=40, UnitWeightBaseKg=0.305, WeightPer10MmKg=0.0298 },
                new BoltCatalogItem { Designation="M24T", Standard="GB/T 3632-2008", BoltKind="Torshear",        DiameterMm=24, HoleDiameterMm=26.0, EffectiveAreaMm2=353,  Preload10_9Kn=225, Preload8_8Kn=175, HeadAcrossFlatsMm=41, WasherOuterDiaMm=48, NutHeightMm=24,   HeadHeightMm=15,   WasherThicknessMm=4,   WrenchClearanceMm=45, UnitWeightBaseKg=0.395, WeightPer10MmKg=0.0355 },
                new BoltCatalogItem { Designation="M8",   Standard="GB/T 5780-2016", BoltKind="OrdinaryHex",     DiameterMm=8,  HoleDiameterMm=9.0,  EffectiveAreaMm2=36.6, Preload10_9Kn=0,   Preload8_8Kn=0,   HeadAcrossFlatsMm=13, WasherOuterDiaMm=16, NutHeightMm=6.8,  HeadHeightMm=5.3,  WasherThicknessMm=1.6, WrenchClearanceMm=18, UnitWeightBaseKg=0.020, WeightPer10MmKg=0.0039 },
                new BoltCatalogItem { Designation="M10",  Standard="GB/T 5780-2016", BoltKind="OrdinaryHex",     DiameterMm=10, HoleDiameterMm=11.0, EffectiveAreaMm2=58.0, Preload10_9Kn=0,   Preload8_8Kn=0,   HeadAcrossFlatsMm=16, WasherOuterDiaMm=20, NutHeightMm=8.4,  HeadHeightMm=6.4,  WasherThicknessMm=2.0, WrenchClearanceMm=22, UnitWeightBaseKg=0.036, WeightPer10MmKg=0.0062 },
                new BoltCatalogItem { Designation="M12",  Standard="GB/T 5780-2016", BoltKind="OrdinaryHex",     DiameterMm=12, HoleDiameterMm=13.5, EffectiveAreaMm2=84.3, Preload10_9Kn=0,   Preload8_8Kn=0,   HeadAcrossFlatsMm=18, WasherOuterDiaMm=24, NutHeightMm=10.8, HeadHeightMm=7.5,  WasherThicknessMm=2.5, WrenchClearanceMm=25, UnitWeightBaseKg=0.058, WeightPer10MmKg=0.0089 },
                new BoltCatalogItem { Designation="M16C", Standard="GB/T 5780-2016", BoltKind="OrdinaryHex",     DiameterMm=16, HoleDiameterMm=17.5, EffectiveAreaMm2=157,  Preload10_9Kn=0,   Preload8_8Kn=0,   HeadAcrossFlatsMm=24, WasherOuterDiaMm=30, NutHeightMm=14.8, HeadHeightMm=10.0, WasherThicknessMm=3.0, WrenchClearanceMm=30, UnitWeightBaseKg=0.118, WeightPer10MmKg=0.0158 },
                new BoltCatalogItem { Designation="M20C", Standard="GB/T 5780-2016", BoltKind="OrdinaryHex",     DiameterMm=20, HoleDiameterMm=22.0, EffectiveAreaMm2=245,  Preload10_9Kn=0,   Preload8_8Kn=0,   HeadAcrossFlatsMm=30, WasherOuterDiaMm=37, NutHeightMm=18.0, HeadHeightMm=12.5, WasherThicknessMm=3.0, WrenchClearanceMm=35, UnitWeightBaseKg=0.210, WeightPer10MmKg=0.0247 },
                new BoltCatalogItem { Designation="M24C", Standard="GB/T 5780-2016", BoltKind="OrdinaryHex",     DiameterMm=24, HoleDiameterMm=26.0, EffectiveAreaMm2=353,  Preload10_9Kn=0,   Preload8_8Kn=0,   HeadAcrossFlatsMm=36, WasherOuterDiaMm=44, NutHeightMm=21.5, HeadHeightMm=15.0, WasherThicknessMm=4.0, WrenchClearanceMm=45, UnitWeightBaseKg=0.360, WeightPer10MmKg=0.0355 },
                new BoltCatalogItem { Designation="M20A", Standard="GB/T 799-2020",  BoltKind="Anchor",          DiameterMm=20, HoleDiameterMm=26.0, EffectiveAreaMm2=245,  Preload10_9Kn=0,   Preload8_8Kn=0,   HeadAcrossFlatsMm=30, WasherOuterDiaMm=40, NutHeightMm=20,   HeadHeightMm=0,    WasherThicknessMm=6,   WrenchClearanceMm=45, UnitWeightBaseKg=0.360, WeightPer10MmKg=0.0247 },
                new BoltCatalogItem { Designation="M24A", Standard="GB/T 799-2020",  BoltKind="Anchor",          DiameterMm=24, HoleDiameterMm=30.0, EffectiveAreaMm2=353,  Preload10_9Kn=0,   Preload8_8Kn=0,   HeadAcrossFlatsMm=36, WasherOuterDiaMm=48, NutHeightMm=24,   HeadHeightMm=0,    WasherThicknessMm=6,   WrenchClearanceMm=50, UnitWeightBaseKg=0.520, WeightPer10MmKg=0.0355 },
                new BoltCatalogItem { Designation="M27A", Standard="GB/T 799-2020",  BoltKind="Anchor",          DiameterMm=27, HoleDiameterMm=33.0, EffectiveAreaMm2=459,  Preload10_9Kn=0,   Preload8_8Kn=0,   HeadAcrossFlatsMm=41, WasherOuterDiaMm=54, NutHeightMm=27,   HeadHeightMm=0,    WasherThicknessMm=6,   WrenchClearanceMm=55, UnitWeightBaseKg=0.690, WeightPer10MmKg=0.0449 },
                new BoltCatalogItem { Designation="M30A", Standard="GB/T 799-2020",  BoltKind="Anchor",          DiameterMm=30, HoleDiameterMm=38.0, EffectiveAreaMm2=561,  Preload10_9Kn=0,   Preload8_8Kn=0,   HeadAcrossFlatsMm=46, WasherOuterDiaMm=60, NutHeightMm=30,   HeadHeightMm=0,    WasherThicknessMm=8,   WrenchClearanceMm=60, UnitWeightBaseKg=0.890, WeightPer10MmKg=0.0555 },
                new BoltCatalogItem { Designation="M36A", Standard="GB/T 799-2020",  BoltKind="Anchor",          DiameterMm=36, HoleDiameterMm=44.0, EffectiveAreaMm2=817,  Preload10_9Kn=0,   Preload8_8Kn=0,   HeadAcrossFlatsMm=55, WasherOuterDiaMm=72, NutHeightMm=36,   HeadHeightMm=0,    WasherThicknessMm=8,   WrenchClearanceMm=70, UnitWeightBaseKg=1.380, WeightPer10MmKg=0.0799 }
            };
        }
    }
}

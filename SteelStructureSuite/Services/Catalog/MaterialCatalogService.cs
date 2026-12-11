using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace SteelStructureSuite.Services.Catalog
{
    /// <summary>钢材材质库条目（含密度、弹性模量、泊松比与许用应力）。</summary>
    public sealed class MaterialCatalogItem
    {
        public string Name { get; set; } = string.Empty;
        public string Category { get; set; } = "低合金高强钢";
        public double DensityKgPerM3 { get; set; } = 7850.0;
        public double ElasticModulusMpa { get; set; } = 206000.0;
        public double PoissonRatio { get; set; } = 0.30;
        public double AllowableStressMpa { get; set; } = 305.0;
        public string Standard { get; set; } = "GB/T 1591";
        public string Remark { get; set; } = string.Empty;

        public MaterialCatalogItem Clone()
        {
            return new MaterialCatalogItem
            {
                Name = Name ?? string.Empty,
                Category = Category ?? string.Empty,
                DensityKgPerM3 = DensityKgPerM3,
                ElasticModulusMpa = ElasticModulusMpa,
                PoissonRatio = PoissonRatio,
                AllowableStressMpa = AllowableStressMpa,
                Standard = Standard ?? string.Empty,
                Remark = Remark ?? string.Empty
            };
        }
    }

    /// <summary>
    /// 钢材材质库管理与持久化服务：
    /// 1. 内置常用碳钢/低合金高强钢（7850 kg/m³）与不锈钢（7930 kg/m³）等标准材质；
    /// 2. 持久化至 %AppData%\SteelStructureSuite\UserMaterialCatalog.csv；
    /// 3. 旧图 XData 仅存储材质名称，读取时通过 ResolveOrDefault 兼容回退默认 Q355B。
    /// </summary>
    public static class MaterialCatalogService
    {
        public const string DefaultMaterialName = "Q355B";

        private const string CsvHeader =
            "Name,Category,DensityKgPerM3,ElasticModulusMpa,PoissonRatio,AllowableStressMpa,Standard,Remark";

        private static readonly object _syncLock = new object();
        private static string _customUserCatalogPath;
        private static List<MaterialCatalogItem> _items = LoadInitialItems();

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
            return Path.Combine(dir, "UserMaterialCatalog.csv");
        }

        /// <summary>注入自定义用户 CSV 路径（供单元测试隔离持久化目录使用；传 null 恢复默认路径）并立即重载。</summary>
        public static void SetUserCatalogPath(string customPath)
        {
            lock (_syncLock)
            {
                _customUserCatalogPath = string.IsNullOrWhiteSpace(customPath) ? null : customPath;
                _items = LoadInitialItemsCore();
            }
        }

        public static void Reload()
        {
            lock (_syncLock)
            {
                _items = LoadInitialItemsCore();
            }
        }

        public static IReadOnlyList<MaterialCatalogItem> GetAll()
        {
            lock (_syncLock)
            {
                return _items.Select(x => x.Clone()).ToList();
            }
        }

        public static List<string> GetMaterialNames()
        {
            lock (_syncLock)
            {
                return _items.Select(x => x.Name).ToList();
            }
        }

        public static MaterialCatalogItem GetByName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return null;
            string key = name.Trim();
            lock (_syncLock)
            {
                var found = _items.FirstOrDefault(x =>
                    string.Equals(x.Name, key, StringComparison.OrdinalIgnoreCase));
                return found?.Clone();
            }
        }

        /// <summary>
        /// 按材质名称查找材质条目；若名称为空或在当前材质库中不存在，则回退默认材质（Q355B）。
        /// 用于旧图读取兼容与参数默认值校验。
        /// </summary>
        public static MaterialCatalogItem ResolveOrDefault(string name, string fallbackName = DefaultMaterialName)
        {
            var exact = GetByName(name);
            if (exact != null) return exact;

            var fb = GetByName(fallbackName);
            if (fb != null) return fb;

            var def = GetByName(DefaultMaterialName);
            if (def != null) return def;

            lock (_syncLock)
            {
                if (_items.Count > 0) return _items[0].Clone();
            }

            return new MaterialCatalogItem
            {
                Name = DefaultMaterialName,
                Category = "低合金高强钢",
                DensityKgPerM3 = 7850.0,
                ElasticModulusMpa = 206000.0,
                PoissonRatio = 0.30,
                AllowableStressMpa = 305.0,
                Standard = "GB/T 1591",
                Remark = "默认回退材质"
            };
        }

        /// <summary>获取指定材质密度 (kg/m³)；未命中时回退默认材质密度（7850 kg/m³）。</summary>
        public static double GetDensityKgPerM3(string materialName)
        {
            var item = ResolveOrDefault(materialName);
            return item.DensityKgPerM3 > 100.0 ? item.DensityKgPerM3 : 7850.0;
        }

        public static void AddOrUpdate(MaterialCatalogItem item)
        {
            if (item == null || string.IsNullOrWhiteSpace(item.Name))
                throw new ArgumentException("材质名称不能为空。", nameof(item));
            if (item.DensityKgPerM3 <= 0)
                throw new ArgumentException("材质密度必须大于 0。", nameof(item));
            if (item.ElasticModulusMpa <= 0)
                throw new ArgumentException("弹性模量必须大于 0。", nameof(item));
            if (item.PoissonRatio <= 0 || item.PoissonRatio >= 0.5)
                throw new ArgumentException("泊松比必须在 (0, 0.5) 之间。", nameof(item));
            if (item.AllowableStressMpa <= 0)
                throw new ArgumentException("许用应力必须大于 0。", nameof(item));

            var copy = item.Clone();
            copy.Name = copy.Name.Trim();
            copy.Category = string.IsNullOrWhiteSpace(copy.Category) ? "自定义钢材" : copy.Category.Trim();
            copy.Standard = (copy.Standard ?? string.Empty).Trim();
            copy.Remark = (copy.Remark ?? string.Empty).Trim();

            lock (_syncLock)
            {
                int idx = _items.FindIndex(x =>
                    string.Equals(x.Name, copy.Name, StringComparison.OrdinalIgnoreCase));
                if (idx >= 0)
                    _items[idx] = copy;
                else
                    _items.Add(copy);

                SaveToUserCsvCore(_items);
            }
        }

        public static bool Delete(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return false;
            string key = name.Trim();
            lock (_syncLock)
            {
                if (_items.Count <= 1) return false;
                int idx = _items.FindIndex(x =>
                    string.Equals(x.Name, key, StringComparison.OrdinalIgnoreCase));
                if (idx < 0) return false;

                _items.RemoveAt(idx);
                SaveToUserCsvCore(_items);
                return true;
            }
        }

        public static void ResetToDefault()
        {
            lock (_syncLock)
            {
                _items = CreateBuiltInDefaults();
                SaveToUserCsvCore(_items);
            }
        }

        private static List<MaterialCatalogItem> LoadInitialItems()
        {
            lock (_syncLock)
            {
                return LoadInitialItemsCore();
            }
        }

        private static List<MaterialCatalogItem> LoadInitialItemsCore()
        {
            try
            {
                string userPath = !string.IsNullOrWhiteSpace(_customUserCatalogPath)
                    ? _customUserCatalogPath
                    : Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                        "SteelStructureSuite",
                        "UserMaterialCatalog.csv");

                if (File.Exists(userPath))
                {
                    var fromUser = ReadCsvFile(userPath);
                    if (fromUser.Count > 0)
                        return fromUser;
                }
            }
            catch
            {
                // 用户目录读取失败时回退内置默认材质库
            }

            return CreateBuiltInDefaults();
        }

        private static List<MaterialCatalogItem> ReadCsvFile(string filePath)
        {
            var result = new List<MaterialCatalogItem>();
            string[] lines = File.ReadAllLines(filePath, Encoding.UTF8);
            var inv = CultureInfo.InvariantCulture;

            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                if (string.IsNullOrWhiteSpace(line)) continue;
                if (i == 0 && line.IndexOf("DensityKgPerM3", StringComparison.OrdinalIgnoreCase) >= 0)
                    continue;

                string[] parts = line.Split(',');
                if (parts.Length < 6) continue;

                string name = parts[0].Trim();
                if (string.IsNullOrEmpty(name)) continue;

                double density = ParseDouble(parts[2], 7850.0, inv);
                double modulus = ParseDouble(parts[3], 206000.0, inv);
                double poisson = ParseDouble(parts[4], 0.30, inv);
                double stress = ParseDouble(parts[5], 305.0, inv);

                result.Add(new MaterialCatalogItem
                {
                    Name = name,
                    Category = parts[1].Trim(),
                    DensityKgPerM3 = density > 0 ? density : 7850.0,
                    ElasticModulusMpa = modulus > 0 ? modulus : 206000.0,
                    PoissonRatio = poisson > 0 && poisson < 0.5 ? poisson : 0.30,
                    AllowableStressMpa = stress > 0 ? stress : 305.0,
                    Standard = parts.Length > 6 ? parts[6].Trim() : string.Empty,
                    Remark = parts.Length > 7 ? parts[7].Trim() : string.Empty
                });
            }

            return result;
        }

        private static void SaveToUserCsvCore(List<MaterialCatalogItem> items)
        {
            try
            {
                string path = !string.IsNullOrWhiteSpace(_customUserCatalogPath)
                    ? _customUserCatalogPath
                    : Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                        "SteelStructureSuite",
                        "UserMaterialCatalog.csv");

                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir))
                    Directory.CreateDirectory(dir);

                var inv = CultureInfo.InvariantCulture;
                var sb = new StringBuilder();
                sb.AppendLine(CsvHeader);
                foreach (var m in items)
                {
                    sb.Append(SanitizeCsv(m.Name)).Append(',')
                      .Append(SanitizeCsv(m.Category)).Append(',')
                      .Append(m.DensityKgPerM3.ToString("0.##", inv)).Append(',')
                      .Append(m.ElasticModulusMpa.ToString("0.##", inv)).Append(',')
                      .Append(m.PoissonRatio.ToString("0.###", inv)).Append(',')
                      .Append(m.AllowableStressMpa.ToString("0.##", inv)).Append(',')
                      .Append(SanitizeCsv(m.Standard)).Append(',')
                      .AppendLine(SanitizeCsv(m.Remark));
                }

                string tmp = path + ".tmp";
                File.WriteAllText(tmp, sb.ToString(), new UTF8Encoding(true));
                if (File.Exists(path)) File.Delete(path);
                File.Move(tmp, path);
            }
            catch
            {
                // 持久化异常不应中断界面操作
            }
        }

        private static string SanitizeCsv(string text)
        {
            return (text ?? string.Empty).Replace(',', '，').Replace('\r', ' ').Replace('\n', ' ').Trim();
        }

        private static double ParseDouble(string text, double fallback, CultureInfo inv)
        {
            return double.TryParse((text ?? string.Empty).Trim(), NumberStyles.Float, inv, out double v) ? v : fallback;
        }

        public static List<MaterialCatalogItem> CreateBuiltInDefaults()
        {
            return new List<MaterialCatalogItem>
            {
                new MaterialCatalogItem
                {
                    Name = "Q235B", Category = "碳素结构钢",
                    DensityKgPerM3 = 7850, ElasticModulusMpa = 206000, PoissonRatio = 0.30, AllowableStressMpa = 215,
                    Standard = "GB/T 700", Remark = "常规碳素结构钢（t≤16mm）"
                },
                new MaterialCatalogItem
                {
                    Name = "Q355B", Category = "低合金高强钢",
                    DensityKgPerM3 = 7850, ElasticModulusMpa = 206000, PoissonRatio = 0.30, AllowableStressMpa = 305,
                    Standard = "GB/T 1591", Remark = "主力结构钢（默认材质，t≤16mm）"
                },
                new MaterialCatalogItem
                {
                    Name = "Q355D", Category = "低合金高强钢",
                    DensityKgPerM3 = 7850, ElasticModulusMpa = 206000, PoissonRatio = 0.30, AllowableStressMpa = 305,
                    Standard = "GB/T 1591", Remark = "低温冲击韧性要求结构（-20℃）"
                },
                new MaterialCatalogItem
                {
                    Name = "Q345B", Category = "低合金高强钢",
                    DensityKgPerM3 = 7850, ElasticModulusMpa = 206000, PoissonRatio = 0.30, AllowableStressMpa = 295,
                    Standard = "GB/T 1591-2008", Remark = "兼容既有旧图与规范牌号"
                },
                new MaterialCatalogItem
                {
                    Name = "Q390B", Category = "低合金高强钢",
                    DensityKgPerM3 = 7850, ElasticModulusMpa = 206000, PoissonRatio = 0.30, AllowableStressMpa = 345,
                    Standard = "GB/T 1591", Remark = "重型框架与大跨度构件"
                },
                new MaterialCatalogItem
                {
                    Name = "Q420B", Category = "低合金高强钢",
                    DensityKgPerM3 = 7850, ElasticModulusMpa = 206000, PoissonRatio = 0.30, AllowableStressMpa = 375,
                    Standard = "GB/T 1591", Remark = "高强重载柱梁与桁架"
                },
                new MaterialCatalogItem
                {
                    Name = "Q460C", Category = "低合金高强钢",
                    DensityKgPerM3 = 7850, ElasticModulusMpa = 206000, PoissonRatio = 0.30, AllowableStressMpa = 410,
                    Standard = "GB/T 1591", Remark = "特重型大跨度钢结构"
                },
                new MaterialCatalogItem
                {
                    Name = "S30408", Category = "奥氏体不锈钢",
                    DensityKgPerM3 = 7930, ElasticModulusMpa = 193000, PoissonRatio = 0.30, AllowableStressMpa = 205,
                    Standard = "GB/T 24511", Remark = "304 不锈钢（化工/防腐/水处理）"
                },
                new MaterialCatalogItem
                {
                    Name = "S31608", Category = "奥氏体不锈钢",
                    DensityKgPerM3 = 7930, ElasticModulusMpa = 193000, PoissonRatio = 0.30, AllowableStressMpa = 205,
                    Standard = "GB/T 24511", Remark = "316 不锈钢（强腐蚀/沿海工况）"
                },
                new MaterialCatalogItem
                {
                    Name = "15CrMoR", Category = "耐热合金钢",
                    DensityKgPerM3 = 7850, ElasticModulusMpa = 200000, PoissonRatio = 0.30, AllowableStressMpa = 245,
                    Standard = "GB/T 713", Remark = "中高温压力容器与设备支座用钢"
                }
            };
        }
    }
}

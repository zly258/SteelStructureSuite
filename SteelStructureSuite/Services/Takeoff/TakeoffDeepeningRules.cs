using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using SteelStructureSuite.Domain.Models;

namespace SteelStructureSuite.Services.Takeoff
{
    /// <summary>紧固件（螺栓/螺母/垫片）打包采购汇总行（含损耗）。</summary>
    public sealed class FastenerPackRow
    {
        public string Designation { get; set; } = string.Empty;
        public string Grade { get; set; } = "10.9S";
        public int NetBoltCount { get; set; }
        public int OrderBoltCount { get; set; }
        public int NutCount { get; set; }
        public int WasherCount { get; set; }
        public double WastagePercent { get; set; }
        /// <summary>规格或等级缺失时标记为未指定。</summary>
        public bool IsSpecUnspecified { get; set; }
        /// <summary>提示信息（如规格未定告警）。</summary>
        public string Note { get; set; } = string.Empty;
    }

    /// <summary>焊缝与耗材估算结果（经验系数口径，仅供投标/备料估算）。</summary>
    public sealed class WeldConsumableEstimate
    {
        public double TotalSteelWeightKg { get; set; }
        public double EstimatedWeldLengthM { get; set; }
        public double EstimatedFillerMetalKg { get; set; }
        public double FireproofCoatingAreaM2 { get; set; }
    }

    /// <summary>参考造价汇总（用户自定义单价口径）。</summary>
    public sealed class CostPricingOptions
    {
        public double SteelUnitPricePerTon { get; set; } = 4800.0;
        public double FabricationPricePerTon { get; set; } = 2200.0;
        public double CorrosionPaintPricePerM2 { get; set; } = 45.0;
        public double FireproofPricePerM2 { get; set; } = 85.0;
        public double BoltSetUnitPrice { get; set; } = 8.5;
        public double FastenerWastagePercent { get; set; } = 5.0;
        /// <summary>每吨钢构折算焊缝长度（m/t），默认 18.0。</summary>
        public double WeldMetersPerTon { get; set; } = 18.0;
        /// <summary>每吨钢构折算焊材用量（kg/t），默认 16.0。</summary>
        public double FillerKgPerTon { get; set; } = 16.0;
        /// <summary>防火涂装面积系数（0~1），默认 1.0。</summary>
        public double FireproofAreaRatio { get; set; } = 1.0;
        /// <summary>焊材单价（元/kg），默认 0 保持既有造价口径兼容。</summary>
        public double FillerMetalUnitPricePerKg { get; set; } = 0.0;
    }

    public sealed class CostSummaryResult
    {
        public double SteelMaterialCost { get; set; }
        public double FabricationCost { get; set; }
        public double CorrosionPaintCost { get; set; }
        public double FireproofCost { get; set; }
        public double FastenerCost { get; set; }
        public double FillerMetalCost { get; set; }
        public double TotalEstimatedCost =>
            Math.Round(SteelMaterialCost + FabricationCost + CorrosionPaintCost + FireproofCost + FastenerCost + FillerMetalCost, 2);
    }

    /// <summary>
    /// BOM 深化计算纯规则（紧固件打包含损耗、焊缝/焊材经验估算、防火涂装面积与参考造价），零 CAD 依赖。
    /// </summary>
    public static class TakeoffDeepeningRules
    {
        private static readonly Regex ConcreteGradeRegex = new Regex(@"^C\d{2}(\b|[^\w])", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private enum FastenerCategory
        {
            StandardBolt = 0,
            TensionControlHighStrengthBolt = 1,
            AnchorBolt = 2,
            ShearStud = 3
        }

        /// <summary>判断明细项是否为混凝土构件（避免将带体积的钢板/花纹钢板误判为混凝土）。</summary>
        public static bool IsConcreteItem(MemberPartBillItem x)
        {
            if (x == null) return false;
            string shape = x.ShapeTypeName ?? string.Empty;
            string role = x.PartRole ?? string.Empty;
            if (shape.Contains("混凝土") || role.Contains("混凝土")) return true;
            string mat = (x.Material ?? string.Empty).Trim();
            return mat.Length >= 3 && ConcreteGradeRegex.IsMatch(mat);
        }

        private static bool ContainsAnyIgnoreCase(string text, params string[] keywords)
        {
            if (string.IsNullOrEmpty(text)) return false;
            foreach (var kw in keywords)
            {
                if (text.IndexOf(kw, StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
            return false;
        }

        private static bool IsFastenerItem(MemberPartBillItem x)
        {
            if (x == null) return false;
            string shape = x.ShapeTypeName ?? string.Empty;
            string role = x.PartRole ?? string.Empty;
            string section = x.SectionName ?? string.Empty;
            return ContainsAnyIgnoreCase(shape, "螺栓", "锚栓", "地脚", "栓钉", "螺杆", "螺柱", "Bolt", "Anchor", "Stud") ||
                   ContainsAnyIgnoreCase(role, "螺栓", "锚栓", "地脚", "栓钉", "螺杆", "螺柱", "Bolt", "Anchor", "Stud") ||
                   ContainsAnyIgnoreCase(section, "螺栓", "锚栓", "地脚", "栓钉", "螺杆", "螺柱", "Bolt", "Anchor", "Stud");
        }

        private static FastenerCategory GetFastenerCategory(MemberPartBillItem x)
        {
            string shape = x.ShapeTypeName ?? string.Empty;
            string role = x.PartRole ?? string.Empty;
            string section = x.SectionName ?? string.Empty;
            string grade = x.Material ?? string.Empty;
            if (ContainsAnyIgnoreCase(shape, "栓钉", "剪力钉", "Stud") ||
                ContainsAnyIgnoreCase(role, "栓钉", "剪力钉", "Stud") ||
                ContainsAnyIgnoreCase(section, "栓钉", "剪力钉", "Stud"))
            {
                return FastenerCategory.ShearStud;
            }
            if (ContainsAnyIgnoreCase(shape, "锚栓", "地脚", "Anchor") ||
                ContainsAnyIgnoreCase(role, "锚栓", "地脚", "Anchor") ||
                ContainsAnyIgnoreCase(section, "锚栓", "地脚", "Anchor"))
            {
                return FastenerCategory.AnchorBolt;
            }
            if ((ContainsAnyIgnoreCase(shape, "扭剪", "TC型") ||
                 ContainsAnyIgnoreCase(role, "扭剪", "TC型") ||
                 ContainsAnyIgnoreCase(section, "扭剪", "TC型")) &&
                grade.IndexOf("10.9", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return FastenerCategory.TensionControlHighStrengthBolt;
            }
            return FastenerCategory.StandardBolt;
        }

        /// <summary>从材料明细中聚合紧固件打包清单（按规格/等级/类别合并，按损耗率向上取整，区分锚栓与扭剪型高强螺栓配比）。</summary>
        public static List<FastenerPackRow> BuildFastenerPackingList(
            IEnumerable<MemberPartBillItem> items,
            double wastagePercent = 5.0)
        {
            var rows = new List<FastenerPackRow>();
            if (items == null) return rows;
            double wasteFactor = 1.0 + Math.Max(0.0, Math.Min(30.0, wastagePercent)) * 0.01;

            var boltItems = items.Where(x => x != null && x.Count > 0 && IsFastenerItem(x));

            var grouped = boltItems
                .GroupBy(x => new
                {
                    Spec = string.IsNullOrWhiteSpace(x.SectionName) ? "规格未定" : x.SectionName.Trim(),
                    Grade = string.IsNullOrWhiteSpace(x.Material) ? "等级未定" : x.Material.Trim(),
                    Category = GetFastenerCategory(x)
                })
                .OrderBy(g => g.Key.Spec, StringComparer.OrdinalIgnoreCase)
                .ThenBy(g => g.Key.Grade, StringComparer.OrdinalIgnoreCase)
                .ThenBy(g => g.Key.Category);

            foreach (var g in grouped)
            {
                int net = g.Sum(x => x.Count);
                int order = (int)Math.Ceiling(net * wasteFactor);
                int nutCount;
                int washerCount;
                switch (g.Key.Category)
                {
                    case FastenerCategory.ShearStud:
                        nutCount = 0;
                        washerCount = 0;
                        break;
                    case FastenerCategory.AnchorBolt:
                        nutCount = order * 2;
                        washerCount = order;
                        break;
                    case FastenerCategory.TensionControlHighStrengthBolt:
                        nutCount = order;
                        washerCount = order;
                        break;
                    default:
                        nutCount = order;
                        washerCount = order * 2;
                        break;
                }
                bool unspecified = g.Key.Spec == "规格未定" || g.Key.Grade == "等级未定";
                rows.Add(new FastenerPackRow
                {
                    Designation = g.Key.Spec,
                    Grade = g.Key.Grade,
                    NetBoltCount = net,
                    OrderBoltCount = order,
                    NutCount = nutCount,
                    WasherCount = washerCount,
                    WastagePercent = Math.Round(wastagePercent, 1),
                    IsSpecUnspecified = unspecified,
                    Note = unspecified ? "规格或等级未指定，请核对图纸" : string.Empty
                });
            }
            return rows;
        }

        /// <summary>
        /// 按钢结构主体总重与防腐表面积估算车间/现场焊缝长度、焊材用量与防火涂装面积（排除混凝土及紧固件以免重复计入）。
        /// 经验口径：每吨钢构约 18m 折算角焊缝 / 16kg 焊材（可通过参数调整）。
        /// </summary>
        public static WeldConsumableEstimate EstimateWeldAndConsumables(
            IEnumerable<MemberPartBillItem> items,
            double weldMetersPerTon = 18.0,
            double fillerKgPerTon = 16.0,
            double fireproofAreaRatio = 1.0)
        {
            if (items == null) return new WeldConsumableEstimate();
            var steelOnly = items.Where(x => x != null && !IsConcreteItem(x) && !IsFastenerItem(x)).ToList();
            double totalKg = steelOnly.Sum(x => x.TotalWeightKg);
            double totalSurface = steelOnly.Sum(x => x.TotalSurfaceAreaM2);
            double tons = totalKg * 0.001;

            return new WeldConsumableEstimate
            {
                TotalSteelWeightKg = Math.Round(totalKg, 2),
                EstimatedWeldLengthM = Math.Round(tons * Math.Max(0.0, weldMetersPerTon), 2),
                EstimatedFillerMetalKg = Math.Round(tons * Math.Max(0.0, fillerKgPerTon), 2),
                FireproofCoatingAreaM2 = Math.Round(totalSurface * Math.Max(0.0, fireproofAreaRatio), 2)
            };
        }

        /// <summary>按用户单价估算钢材、制作、防腐、防火、紧固件与焊材参考总造价（主体钢材已排除紧固件与混凝土，避免双重计价）。</summary>
        public static CostSummaryResult BuildCostSummary(
            IEnumerable<MemberPartBillItem> items,
            CostPricingOptions pricing = null)
        {
            pricing = pricing ?? new CostPricingOptions();
            var list = items?.ToList() ?? new List<MemberPartBillItem>();
            WeldConsumableEstimate est = EstimateWeldAndConsumables(
                list,
                pricing.WeldMetersPerTon,
                pricing.FillerKgPerTon,
                pricing.FireproofAreaRatio);
            List<FastenerPackRow> fasteners = BuildFastenerPackingList(list, pricing.FastenerWastagePercent);
            double tons = est.TotalSteelWeightKg * 0.001;
            double corrosionArea = list.Where(x => x != null && !IsConcreteItem(x) && !IsFastenerItem(x)).Sum(x => x.TotalSurfaceAreaM2);
            int totalBoltSets = fasteners.Sum(f => f.OrderBoltCount);

            return new CostSummaryResult
            {
                SteelMaterialCost = Math.Round(tons * Math.Max(0.0, pricing.SteelUnitPricePerTon), 2),
                FabricationCost = Math.Round(tons * Math.Max(0.0, pricing.FabricationPricePerTon), 2),
                CorrosionPaintCost = Math.Round(corrosionArea * Math.Max(0.0, pricing.CorrosionPaintPricePerM2), 2),
                FireproofCost = Math.Round(est.FireproofCoatingAreaM2 * Math.Max(0.0, pricing.FireproofPricePerM2), 2),
                FastenerCost = Math.Round(totalBoltSets * Math.Max(0.0, pricing.BoltSetUnitPrice), 2),
                FillerMetalCost = Math.Round(est.EstimatedFillerMetalKg * Math.Max(0.0, pricing.FillerMetalUnitPricePerKg), 2)
            };
        }
    }
}

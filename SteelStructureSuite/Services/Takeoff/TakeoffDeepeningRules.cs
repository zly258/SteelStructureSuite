using System;
using System.Collections.Generic;
using System.Linq;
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
    }

    public sealed class CostSummaryResult
    {
        public double SteelMaterialCost { get; set; }
        public double FabricationCost { get; set; }
        public double CorrosionPaintCost { get; set; }
        public double FireproofCost { get; set; }
        public double FastenerCost { get; set; }
        public double TotalEstimatedCost =>
            Math.Round(SteelMaterialCost + FabricationCost + CorrosionPaintCost + FireproofCost + FastenerCost, 2);
    }

    /// <summary>
    /// BOM 深化计算纯规则（紧固件打包含损耗、焊缝/焊材经验估算、防火涂装面积与参考造价），零 CAD 依赖。
    /// </summary>
    public static class TakeoffDeepeningRules
    {
        private static bool IsFastenerItem(MemberPartBillItem x)
        {
            return x != null &&
                   ((x.ShapeTypeName ?? string.Empty).Contains("螺栓") ||
                    (x.ShapeTypeName ?? string.Empty).Contains("锚栓") ||
                    (x.PartRole ?? string.Empty).Contains("螺栓") ||
                    (x.PartRole ?? string.Empty).Contains("锚栓"));
        }

        /// <summary>从材料明细中聚合紧固件打包清单（按规格/等级合并，按损耗率向上取整，配螺母与双垫片）。</summary>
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
                    Spec = string.IsNullOrWhiteSpace(x.SectionName) ? "M20" : x.SectionName.Trim(),
                    Grade = string.IsNullOrWhiteSpace(x.Material) ? "10.9S" : x.Material.Trim()
                })
                .OrderBy(g => g.Key.Spec, StringComparer.OrdinalIgnoreCase);

            foreach (var g in grouped)
            {
                int net = g.Sum(x => x.Count);
                int order = (int)Math.Ceiling(net * wasteFactor);
                rows.Add(new FastenerPackRow
                {
                    Designation = g.Key.Spec,
                    Grade = g.Key.Grade,
                    NetBoltCount = net,
                    OrderBoltCount = order,
                    NutCount = order,
                    WasherCount = order * 2,
                    WastagePercent = Math.Round(wastagePercent, 1)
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
            var steelOnly = items.Where(x => x != null && x.TotalVolumeM3 <= 0.0 && !IsFastenerItem(x)).ToList();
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

        /// <summary>按用户单价估算钢材、制作、防腐、防火与紧固件参考总造价（主体钢材已排除紧固件，避免双重计价）。</summary>
        public static CostSummaryResult BuildCostSummary(
            IEnumerable<MemberPartBillItem> items,
            CostPricingOptions pricing = null)
        {
            pricing = pricing ?? new CostPricingOptions();
            var list = items?.ToList() ?? new List<MemberPartBillItem>();
            WeldConsumableEstimate est = EstimateWeldAndConsumables(list);
            List<FastenerPackRow> fasteners = BuildFastenerPackingList(list, pricing.FastenerWastagePercent);
            double tons = est.TotalSteelWeightKg * 0.001;
            double corrosionArea = list.Where(x => x != null && x.TotalVolumeM3 <= 0.0 && !IsFastenerItem(x)).Sum(x => x.TotalSurfaceAreaM2);
            int totalBoltSets = fasteners.Sum(f => f.OrderBoltCount);

            return new CostSummaryResult
            {
                SteelMaterialCost = Math.Round(tons * Math.Max(0.0, pricing.SteelUnitPricePerTon), 2),
                FabricationCost = Math.Round(tons * Math.Max(0.0, pricing.FabricationPricePerTon), 2),
                CorrosionPaintCost = Math.Round(corrosionArea * Math.Max(0.0, pricing.CorrosionPaintPricePerM2), 2),
                FireproofCost = Math.Round(est.FireproofCoatingAreaM2 * Math.Max(0.0, pricing.FireproofPricePerM2), 2),
                FastenerCost = Math.Round(totalBoltSets * Math.Max(0.0, pricing.BoltSetUnitPrice), 2)
            };
        }
    }
}

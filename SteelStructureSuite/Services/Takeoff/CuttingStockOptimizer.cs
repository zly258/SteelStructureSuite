using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using SteelStructureSuite.Domain.Models;

namespace SteelStructureSuite.Services.Takeoff
{
    /// <summary>型钢定尺下料套材优化参数。</summary>
    public sealed class CuttingStockOptions
    {
        /// <summary>标准原材定尺长度（mm），常见为 6000、9000、12000。</summary>
        public double StockLengthMm { get; set; } = 6000.0;

        /// <summary>每刀锯缝损耗（mm），默认 3mm。</summary>
        public double KerfMm { get; set; } = 3.0;

        /// <summary>可复用余料最小长度（mm），默认 500mm；仅用于标记余料是否值得回收，不改变套材排布。</summary>
        public double ReusableRemnantMinMm { get; set; } = 500.0;

        /// <summary>超定尺件对接时每道拼接的损耗余量（mm），默认 0；用于把超长件折算成标准定尺根数。</summary>
        public double OversizeJointAllowanceMm { get; set; } = 0.0;
    }

    /// <summary>单根原材的切割方案。</summary>
    public sealed class CuttingBarPlan
    {
        public int BarIndex { get; set; }
        public List<double> CutsMm { get; } = new List<double>();
        public double UsedLengthMm { get; set; }
        public double RemnantMm { get; set; }
        public bool IsReusableRemnant { get; set; }
        public bool IsOversizeSinglePiece { get; set; }
        /// <summary>超定尺件为满足长度所需的标准定尺根数（对接）；普通根为 0。</summary>
        public int OversizeStockBarCount { get; set; }

        public string FormatPattern()
        {
            string cuts = string.Join(" + ", CutsMm.Select(c => c.ToString("0", CultureInfo.InvariantCulture)));
            return IsOversizeSinglePiece
                ? $"#{BarIndex}: {cuts} (超定尺,需{OversizeStockBarCount}根对接)"
                : $"#{BarIndex}: {cuts} [余{RemnantMm:0}]";
        }
    }

    /// <summary>按截面规格+材质汇总的定尺下料套材结果行。</summary>
    public sealed class CuttingStockSummaryRow
    {
        public int Index { get; set; }
        public string SectionName { get; set; }
        public string Material { get; set; }
        public int PieceCount { get; set; }
        public double NetLengthM { get; set; }
        public double StockLengthMm { get; set; }
        public int StockBarCount { get; set; }
        public double StockTotalLengthM { get; set; }
        public double UtilizationPercent { get; set; }
        public double WastePercent { get; set; }
        public int OversizePieceCount { get; set; }
        public string CuttingPlanSummary { get; set; }
        public List<CuttingBarPlan> Bars { get; } = new List<CuttingBarPlan>();
    }

    /// <summary>
    /// 一维型钢定尺下料套材优化器（First-Fit Decreasing + 锯缝损耗控制）。
    /// 说明：FFD 为贪心启发式，追求接近最优而非严格最优；超定尺件按标准定尺根数折算采购量。
    /// 纯算法类，不依赖 AutoCAD 运行时，可独立执行单元测试。
    /// </summary>
    public static class CuttingStockOptimizer
    {
        public static List<CuttingStockSummaryRow> Optimize(
            IEnumerable<MemberPartBillItem> detailedItems,
            CuttingStockOptions options = null)
        {
            var result = new List<CuttingStockSummaryRow>();
            if (detailedItems == null) return result;

            options = options ?? new CuttingStockOptions();
            double stockLen = Math.Max(1000.0, options.StockLengthMm);
            double kerf = Math.Max(0.0, Math.Min(20.0, options.KerfMm));
            double reusableMin = Math.Max(0.0, options.ReusableRemnantMinMm);
            double jointAllowance = Math.Max(0.0, options.OversizeJointAllowanceMm);

            // 仅统计线材型钢（排除混凝土、板件、螺栓等非定尺线材）
            var groups = detailedItems
                .Where(x => x != null
                            && x.Count > 0
                            && x.SingleLengthMm > 1.0
                            && x.UnitWeightKgPerM > 0.0
                            && x.TotalVolumeM3 <= 0.0)
                .GroupBy(x => new
                {
                    Section = (x.SectionName ?? string.Empty).Trim(),
                    Material = (x.Material ?? string.Empty).Trim()
                })
                .OrderBy(g => g.Key.Section, StringComparer.OrdinalIgnoreCase)
                .ThenBy(g => g.Key.Material, StringComparer.OrdinalIgnoreCase);

            int index = 1;
            foreach (var g in groups)
            {
                var allCuts = new List<double>();
                foreach (var item in g)
                {
                    for (int i = 0; i < item.Count; i++)
                    {
                        allCuts.Add(Math.Round(item.SingleLengthMm, 1));
                    }
                }
                if (allCuts.Count == 0) continue;

                // 降序排列（FFD 核心）
                allCuts.Sort((a, b) => b.CompareTo(a));

                var bars = new List<CuttingBarPlan>();
                int oversizeCount = 0;
                int oversizeStockBars = 0;

                foreach (double cut in allCuts)
                {
                    if (cut > stockLen + 1e-6)
                    {
                        oversizeCount++;
                        // 超定尺件需用多根标准定尺对接：按 ceil((长度+拼接余量)/定尺) 折算采购根数。
                        int barsNeeded = (int)Math.Ceiling((cut + jointAllowance - 1e-6) / stockLen);
                        if (barsNeeded < 2) barsNeeded = 2;
                        oversizeStockBars += barsNeeded;

                        var overBar = new CuttingBarPlan
                        {
                            BarIndex = bars.Count + 1,
                            UsedLengthMm = cut,
                            RemnantMm = 0.0,
                            IsOversizeSinglePiece = true,
                            OversizeStockBarCount = barsNeeded
                        };
                        overBar.CutsMm.Add(cut);
                        bars.Add(overBar);
                        continue;
                    }

                    // 在已有标准定尺原材中寻找第一个能放下的根（First-Fit）
                    CuttingBarPlan targetBar = null;
                    foreach (var bar in bars)
                    {
                        if (bar.IsOversizeSinglePiece) continue;
                        double needed = bar.CutsMm.Count == 0 ? cut : (cut + kerf);
                        if (bar.RemnantMm + 1e-6 >= needed)
                        {
                            targetBar = bar;
                            break;
                        }
                    }

                    if (targetBar == null)
                    {
                        targetBar = new CuttingBarPlan
                        {
                            BarIndex = bars.Count + 1,
                            UsedLengthMm = cut,
                            RemnantMm = Math.Max(0.0, stockLen - cut),
                            IsReusableRemnant = (stockLen - cut) >= reusableMin
                        };
                        targetBar.CutsMm.Add(cut);
                        bars.Add(targetBar);
                    }
                    else
                    {
                        double delta = cut + kerf;
                        targetBar.CutsMm.Add(cut);
                        targetBar.UsedLengthMm += delta;
                        targetBar.RemnantMm = Math.Max(0.0, stockLen - targetBar.UsedLengthMm);
                        targetBar.IsReusableRemnant = targetBar.RemnantMm >= reusableMin;
                    }
                }

                // 收尾锯缝：一根上只要有剩余余料（含仅一段的根），最后一段与余料之间也要切一刀，
                // 因此每根补计 1 个 kerf（无余料的满料根不收尾刀）。
                foreach (var bar in bars)
                {
                    if (bar.IsOversizeSinglePiece) continue;
                    if (bar.RemnantMm > 1e-6)
                    {
                        bar.UsedLengthMm = Math.Min(stockLen, bar.UsedLengthMm + kerf);
                        bar.RemnantMm = Math.Max(0.0, stockLen - bar.UsedLengthMm);
                        bar.IsReusableRemnant = bar.RemnantMm >= reusableMin && bar.RemnantMm > 1e-6;
                    }
                }

                double netLengthM = Math.Round(allCuts.Sum() * 0.001, 2);
                int stdBarCount = bars.Count(b => !b.IsOversizeSinglePiece);
                int totalStockBars = stdBarCount + oversizeStockBars;
                double stockTotalM = Math.Round(totalStockBars * (stockLen * 0.001), 2);

                double utilization = stockTotalM > 1e-6
                    ? Math.Min(100.0, Math.Round((netLengthM / stockTotalM) * 100.0, 1))
                    : 0.0;
                double waste = Math.Max(0.0, Math.Round(100.0 - utilization, 1));

                var summaryParts = bars.Take(4).Select(b => b.FormatPattern()).ToList();
                if (bars.Count > 4)
                    summaryParts.Add($"… 共 {totalStockBars} 根原材");

                var row = new CuttingStockSummaryRow
                {
                    Index = index++,
                    SectionName = g.Key.Section,
                    Material = g.Key.Material,
                    PieceCount = allCuts.Count,
                    NetLengthM = netLengthM,
                    StockLengthMm = stockLen,
                    StockBarCount = totalStockBars,
                    StockTotalLengthM = stockTotalM,
                    UtilizationPercent = utilization,
                    WastePercent = waste,
                    OversizePieceCount = oversizeCount,
                    CuttingPlanSummary = string.Join("；", summaryParts)
                };
                row.Bars.AddRange(bars);
                result.Add(row);
            }

            return result;
        }
    }
}

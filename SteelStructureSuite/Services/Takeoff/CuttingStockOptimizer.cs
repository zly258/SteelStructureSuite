using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using SteelStructureSuite.Domain.Models;

namespace SteelStructureSuite.Services.Takeoff
{
    /// <summary>可复用余料库存条目（用于跨项目余料优先回灌套料）。</summary>
    public sealed class RemnantInventoryItem
    {
        public string SectionName { get; set; } = string.Empty;
        public string Material { get; set; } = string.Empty;
        public double LengthMm { get; set; }
        public int Count { get; set; } = 1;
    }

    /// <summary>型钢定尺下料套材优化参数。</summary>
    public sealed class CuttingStockOptions
    {
        /// <summary>标准原材定尺长度（mm），常见为 6000、9000、12000。</summary>
        public double StockLengthMm { get; set; } = 6000.0;

        /// <summary>可选多定尺混排长度列表（如 [6000, 9000, 12000]）；为空时回退使用单值 StockLengthMm。</summary>
        public List<double> StockLengthsMm { get; set; } = new List<double>();

        /// <summary>可选历史可复用余料库存（匹配同截面+同材质时优先 Best-Fit 消耗）。</summary>
        public List<RemnantInventoryItem> AvailableRemnants { get; set; } = new List<RemnantInventoryItem>();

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
        public double StockLengthMm { get; set; }
        public bool IsFromRemnant { get; set; }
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
            if (IsOversizeSinglePiece)
                return $"#{BarIndex}: {cuts} (超定尺,需{OversizeStockBarCount}根对接)";
            string prefix = IsFromRemnant ? $"#{BarIndex}[余料{StockLengthMm:0}]" : $"#{BarIndex}[{StockLengthMm:0}]";
            return $"{prefix}: {cuts} [余{RemnantMm:0}]";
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
        public int UsedRemnantCount { get; set; }
        public string StockLengthBreakdown { get; set; } = string.Empty;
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
            var stockLengths = (options.StockLengthsMm != null && options.StockLengthsMm.Count > 0)
                ? options.StockLengthsMm.Where(v => v >= 1000.0).Select(v => Math.Round(v, 1)).Distinct().OrderBy(v => v).ToList()
                : new List<double>();
            if (stockLengths.Count == 0)
                stockLengths.Add(Math.Max(1000.0, options.StockLengthMm));
            double maxStockLen = stockLengths[stockLengths.Count - 1];
            double kerf = Math.Max(0.0, Math.Min(20.0, options.KerfMm));
            double reusableMin = Math.Max(0.0, options.ReusableRemnantMinMm);
            double jointAllowance = Math.Max(0.0, options.OversizeJointAllowanceMm);

            // 仅统计线材型钢（排除混凝土、板件、螺栓等非定尺线材）
            var groups = detailedItems
                .Where(x => x != null
                            && x.Count > 0
                            && x.SingleLengthMm > 1.0
                            && x.UnitWeightKgPerM > 0.0
                            && !TakeoffDeepeningRules.IsConcreteItem(x))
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
                int usedRemnantCount = 0;

                // 复制该规格+材质可用的历史余料池（按长度升序，便于 Best-Fit 最小余料消耗）
                var remnantPool = new List<double>();
                if (options.AvailableRemnants != null)
                {
                    foreach (var rem in options.AvailableRemnants)
                    {
                        if (rem == null || rem.Count <= 0 || rem.LengthMm <= 1.0) continue;
                        if (!string.Equals((rem.SectionName ?? string.Empty).Trim(), g.Key.Section, StringComparison.OrdinalIgnoreCase)) continue;
                        if (!string.Equals((rem.Material ?? string.Empty).Trim(), g.Key.Material, StringComparison.OrdinalIgnoreCase)) continue;
                        for (int k = 0; k < rem.Count; k++) remnantPool.Add(Math.Round(rem.LengthMm, 1));
                    }
                    remnantPool.Sort();
                }

                for (int ci = 0; ci < allCuts.Count; ci++)
                {
                    double cut = allCuts[ci];
                    if (cut > maxStockLen + 1e-6)
                    {
                        oversizeCount++;
                        int barsNeeded = (int)Math.Ceiling((cut + jointAllowance - 1e-6) / maxStockLen);
                        if (barsNeeded < 2) barsNeeded = 2;
                        oversizeStockBars += barsNeeded;

                        var overBar = new CuttingBarPlan
                        {
                            BarIndex = bars.Count + 1,
                            StockLengthMm = maxStockLen,
                            UsedLengthMm = cut,
                            RemnantMm = 0.0,
                            IsOversizeSinglePiece = true,
                            OversizeStockBarCount = barsNeeded
                        };
                        overBar.CutsMm.Add(cut);
                        bars.Add(overBar);
                        continue;
                    }

                    // 1) 在已有开启的根中优先 Best-Fit（剩余最少者）
                    CuttingBarPlan targetBar = null;
                    double bestRem = double.MaxValue;
                    foreach (var bar in bars)
                    {
                        if (bar.IsOversizeSinglePiece) continue;
                        double needed = bar.CutsMm.Count == 0 ? cut : (cut + kerf);
                        if (bar.RemnantMm + 1e-6 >= needed && bar.RemnantMm - needed < bestRem)
                        {
                            targetBar = bar;
                            bestRem = bar.RemnantMm - needed;
                        }
                    }

                    if (targetBar != null)
                    {
                        double delta = cut + kerf;
                        targetBar.CutsMm.Add(cut);
                        targetBar.UsedLengthMm += delta;
                        targetBar.RemnantMm = Math.Max(0.0, targetBar.StockLengthMm - targetBar.UsedLengthMm);
                        targetBar.IsReusableRemnant = targetBar.RemnantMm >= reusableMin;
                        continue;
                    }

                    // 2) 优先从历史余料库中 Best-Fit 消耗
                    int remIdx = remnantPool.FindIndex(len => len + 1e-6 >= cut);
                    if (remIdx >= 0)
                    {
                        double remStock = remnantPool[remIdx];
                        remnantPool.RemoveAt(remIdx);
                        usedRemnantCount++;
                        var remBar = new CuttingBarPlan
                        {
                            BarIndex = bars.Count + 1,
                            StockLengthMm = remStock,
                            IsFromRemnant = true,
                            UsedLengthMm = cut,
                            RemnantMm = Math.Max(0.0, remStock - cut),
                            IsReusableRemnant = (remStock - cut) >= reusableMin
                        };
                        remBar.CutsMm.Add(cut);
                        bars.Add(remBar);
                        continue;
                    }

                    // 3) 多定尺混排：从候选定尺中选择能放下当前切段且综合利用率最优的定尺
                    double chosenStock = ChooseOptimalStockLength(stockLengths, allCuts, ci, kerf, remnantPool);
                    var newBar = new CuttingBarPlan
                    {
                        BarIndex = bars.Count + 1,
                        StockLengthMm = chosenStock,
                        UsedLengthMm = cut,
                        RemnantMm = Math.Max(0.0, chosenStock - cut),
                        IsReusableRemnant = (chosenStock - cut) >= reusableMin
                    };
                    newBar.CutsMm.Add(cut);
                    bars.Add(newBar);
                }

                // 收尾锯缝
                foreach (var bar in bars)
                {
                    if (bar.IsOversizeSinglePiece) continue;
                    if (bar.RemnantMm > 1e-6)
                    {
                        bar.UsedLengthMm = Math.Min(bar.StockLengthMm, bar.UsedLengthMm + kerf);
                        bar.RemnantMm = Math.Max(0.0, bar.StockLengthMm - bar.UsedLengthMm);
                        bar.IsReusableRemnant = bar.RemnantMm >= reusableMin && bar.RemnantMm > 1e-6;
                    }
                }

                double netLengthM = Math.Round(allCuts.Sum() * 0.001, 2);
                int stdBarCount = bars.Count(b => !b.IsOversizeSinglePiece && !b.IsFromRemnant);
                int totalStockBars = stdBarCount + oversizeStockBars;
                double stockTotalMm = bars.Where(b => !b.IsOversizeSinglePiece).Sum(b => b.StockLengthMm)
                                      + oversizeStockBars * maxStockLen;
                double stockTotalM = Math.Round(stockTotalMm * 0.001, 2);

                double utilization = stockTotalM > 1e-6
                    ? Math.Min(100.0, Math.Round((netLengthM / stockTotalM) * 100.0, 1))
                    : 0.0;
                double waste = Math.Max(0.0, Math.Round(100.0 - utilization, 1));

                string breakdown = string.Join(", ",
                    bars.Where(b => !b.IsOversizeSinglePiece)
                        .GroupBy(b => new { Len = b.StockLengthMm, b.IsFromRemnant })
                        .OrderBy(x => x.Key.IsFromRemnant ? 0 : 1)
                        .ThenBy(x => x.Key.Len)
                        .Select(x => x.Key.IsFromRemnant
                            ? $"余料{x.Key.Len:0}×{x.Count()}"
                            : $"{x.Key.Len:0}×{x.Count()}"));

                var summaryParts = bars.Take(4).Select(b => b.FormatPattern()).ToList();
                if (bars.Count > 4)
                    summaryParts.Add($"… 共 {totalStockBars + usedRemnantCount} 根原材/余料");

                double reportedStockLen = bars
                    .Where(b => !b.IsOversizeSinglePiece && !b.IsFromRemnant)
                    .GroupBy(b => b.StockLengthMm)
                    .OrderByDescending(x => x.Count())
                    .ThenBy(x => x.Key)
                    .Select(x => x.Key)
                    .FirstOrDefault();
                if (reportedStockLen <= 0.0) reportedStockLen = maxStockLen;

                var row = new CuttingStockSummaryRow
                {
                    Index = index++,
                    SectionName = g.Key.Section,
                    Material = g.Key.Material,
                    PieceCount = allCuts.Count,
                    NetLengthM = netLengthM,
                    StockLengthMm = reportedStockLen,
                    StockBarCount = totalStockBars,
                    UsedRemnantCount = usedRemnantCount,
                    StockLengthBreakdown = breakdown,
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

        private static double ChooseOptimalStockLength(
            IReadOnlyList<double> stockLengths,
            IReadOnlyList<double> allCuts,
            int startIndex,
            double kerf,
            IReadOnlyList<double> remnantPool)
        {
            double cur = allCuts[startIndex];
            if (stockLengths.Count == 1) return stockLengths[0];

            // 预标记可由现有余料消化（不消耗新采购原材）的后续切段，避免为它们盲目升档买更长定尺
            var remainingRemnants = remnantPool != null ? new List<double>(remnantPool) : new List<double>();
            var lookaheadCuts = new List<double>();
            for (int j = startIndex + 1; j < allCuts.Count; j++)
            {
                double cand = allCuts[j];
                int rIdx = remainingRemnants.FindIndex(r => r + 1e-6 >= cand);
                if (rIdx >= 0)
                {
                    remainingRemnants.RemoveAt(rIdx);
                    continue;
                }
                lookaheadCuts.Add(cand);
            }

            double bestStock = stockLengths[stockLengths.Count - 1];
            double bestWasteRatio = double.MaxValue;
            for (int i = 0; i < stockLengths.Count; i++)
            {
                double sLen = stockLengths[i];
                if (sLen + 1e-6 < cur) continue;

                double used = cur;
                double net = cur;
                for (int j = 0; j < lookaheadCuts.Count; j++)
                {
                    double cand = lookaheadCuts[j];
                    if (used + kerf + cand <= sLen + 1e-6)
                    {
                        used += kerf + cand;
                        net += cand;
                    }
                }
                double ratio = (sLen - net) / sLen;
                if (ratio < bestWasteRatio - 1e-6)
                {
                    bestWasteRatio = ratio;
                    bestStock = sLen;
                }
            }
            return bestStock;
        }
    }
}

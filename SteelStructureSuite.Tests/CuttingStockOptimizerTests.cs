using System.Collections.Generic;
using System.Linq;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Services.Takeoff;
using Xunit;

namespace SteelStructureSuite.Tests
{
    public class CuttingStockOptimizerTests
    {
        [Fact]
        public void Optimize_FirstFitDecreasing_CombinesShortCutsWithKerf()
        {
            var items = new List<MemberPartBillItem>
            {
                new MemberPartBillItem
                {
                    SectionName = "HW200x200x8x12",
                    Material = "Q355B",
                    Count = 2,
                    SingleLengthMm = 3500,
                    UnitWeightKgPerM = 49.9
                },
                new MemberPartBillItem
                {
                    SectionName = "HW200x200x8x12",
                    Material = "Q355B",
                    Count = 2,
                    SingleLengthMm = 2400,
                    UnitWeightKgPerM = 49.9
                }
            };

            var rows = CuttingStockOptimizer.Optimize(items, new CuttingStockOptions
            {
                StockLengthMm = 6000,
                KerfMm = 3.0
            });

            Assert.Single(rows);
            var row = rows[0];
            // 3500 + 3 + 2400 = 5903 <= 6000，两根 6000mm 即可切完 4 段
            Assert.Equal(4, row.PieceCount);
            Assert.Equal(2, row.StockBarCount);
            Assert.Equal(11.8, row.NetLengthM);
            Assert.True(row.UtilizationPercent > 95.0);
        }

        [Fact]
        public void Optimize_MarksOversizePieceAndExcludesConcrete()
        {
            var items = new List<MemberPartBillItem>
            {
                new MemberPartBillItem
                {
                    SectionName = "HN300x150x6.5x9",
                    Material = "Q235B",
                    Count = 1,
                    SingleLengthMm = 7500,
                    UnitWeightKgPerM = 36.7
                },
                new MemberPartBillItem
                {
                    SectionName = "C30 混凝土",
                    Material = "C30",
                    Count = 1,
                    SingleLengthMm = 0,
                    UnitWeightKgPerM = 0,
                    TotalVolumeM3 = 0.25
                }
            };

            var rows = CuttingStockOptimizer.Optimize(items, new CuttingStockOptions { StockLengthMm = 6000 });

            Assert.Single(rows);
            Assert.Equal(1, rows[0].OversizePieceCount);
            Assert.Equal(1, rows[0].StockBarCount);
            Assert.Contains("超定尺", rows[0].CuttingPlanSummary);
        }
    }
}

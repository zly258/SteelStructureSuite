using System.Collections.Generic;
using System.Linq;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Services.Takeoff;
using Xunit;

namespace SteelStructureSuite.Tests
{
    public class TakeoffDeepeningRulesTests
    {
        [Fact]
        public void SteelPlatesWithVolume_AreIncludedInWeldAndCost_WhileConcreteIsExcluded()
        {
            var items = new List<MemberPartBillItem>
            {
                new MemberPartBillItem
                {
                    ParentTag = "PL-01",
                    PartRole = "钢板",
                    ShapeTypeName = "钢板",
                    SectionName = "PL12x1000x2000",
                    Material = "Q355B",
                    Count = 1,
                    SingleLengthMm = 2000,
                    UnitWeightKgPerM = 0,
                    TotalWeightKg = 188.4,
                    TotalSurfaceAreaM2 = 4.0,
                    TotalVolumeM3 = 0.024
                },
                new MemberPartBillItem
                {
                    ParentTag = "PL-02",
                    PartRole = "花纹钢板",
                    ShapeTypeName = "花纹钢板",
                    SectionName = "花纹钢板6x1000x2000",
                    Material = "Q235B",
                    Count = 1,
                    SingleLengthMm = 2000,
                    UnitWeightKgPerM = 0,
                    TotalWeightKg = 97.6,
                    TotalSurfaceAreaM2 = 4.0,
                    TotalVolumeM3 = 0.012
                },
                new MemberPartBillItem
                {
                    ParentTag = "PL-03",
                    PartRole = "90°连续单折钢板",
                    ShapeTypeName = "单折钢板",
                    SectionName = "PL8折板",
                    Material = "Q355B",
                    Count = 1,
                    SingleLengthMm = 1500,
                    UnitWeightKgPerM = 0,
                    TotalWeightKg = 114.0,
                    TotalSurfaceAreaM2 = 2.0,
                    TotalVolumeM3 = 0.0145
                },
                new MemberPartBillItem
                {
                    ParentTag = "FD-01",
                    PartRole = "混凝土基础",
                    ShapeTypeName = "混凝土",
                    SectionName = "1000x1000x800",
                    Material = "C30",
                    Count = 1,
                    TotalWeightKg = 1920.0,
                    TotalSurfaceAreaM2 = 4.2,
                    TotalVolumeM3 = 0.8
                },
                new MemberPartBillItem
                {
                    ParentTag = "FD-02",
                    PartRole = "垫层",
                    ShapeTypeName = "垫层",
                    SectionName = "1200x1200x100",
                    Material = "C20",
                    Count = 1,
                    TotalWeightKg = 345.0,
                    TotalSurfaceAreaM2 = 1.9,
                    TotalVolumeM3 = 0.144
                }
            };

            Assert.False(TakeoffDeepeningRules.IsConcreteItem(items[0]));
            Assert.False(TakeoffDeepeningRules.IsConcreteItem(items[1]));
            Assert.False(TakeoffDeepeningRules.IsConcreteItem(items[2]));
            Assert.True(TakeoffDeepeningRules.IsConcreteItem(items[3]));
            Assert.True(TakeoffDeepeningRules.IsConcreteItem(items[4]));

            var est = TakeoffDeepeningRules.EstimateWeldAndConsumables(items);
            Assert.Equal(400.0, est.TotalSteelWeightKg, 2);
            Assert.Equal(7.2, est.EstimatedWeldLengthM, 2);
            Assert.Equal(6.4, est.EstimatedFillerMetalKg, 2);
            Assert.Equal(10.0, est.FireproofCoatingAreaM2, 2);

            var cost = TakeoffDeepeningRules.BuildCostSummary(items, new CostPricingOptions
            {
                SteelUnitPricePerTon = 5000,
                FabricationPricePerTon = 2000,
                CorrosionPaintPricePerM2 = 50,
                FireproofPricePerM2 = 80,
                WeldMetersPerTon = 20,
                FillerKgPerTon = 15,
                FireproofAreaRatio = 0.5,
                FillerMetalUnitPricePerKg = 10
            });
            Assert.Equal(2000.0, cost.SteelMaterialCost, 2);
            Assert.Equal(800.0, cost.FabricationCost, 2);
            Assert.Equal(500.0, cost.CorrosionPaintCost, 2);
            Assert.Equal(400.0, cost.FireproofCost, 2); // 10 * 0.5 * 80
            Assert.Equal(60.0, cost.FillerMetalCost, 2); // 0.4 * 15 * 10
            Assert.Equal(3760.0, cost.TotalEstimatedCost, 2);
        }

        [Fact]
        public void FastenerPackingList_HandlesUnspecifiedAndCategories()
        {
            var items = new List<MemberPartBillItem>
            {
                new MemberPartBillItem { ShapeTypeName = "螺栓", SectionName = "", Material = "", Count = 10 },
                new MemberPartBillItem { ShapeTypeName = "高强螺栓", SectionName = "扭剪M22", Material = "10.9S", Count = 10 },
                new MemberPartBillItem { ShapeTypeName = "地脚锚栓", SectionName = "M24", Material = "Q235B", Count = 4 },
                new MemberPartBillItem { ShapeTypeName = "连接件", PartRole = "Stud栓钉", SectionName = "Φ19x100", Material = "ML15", Count = 20 }
            };

            var rows = TakeoffDeepeningRules.BuildFastenerPackingList(items, wastagePercent: 0);
            Assert.Equal(4, rows.Count);

            var unspecified = rows.Single(r => r.Designation == "规格未定");
            Assert.Equal("等级未定", unspecified.Grade);
            Assert.True(unspecified.IsSpecUnspecified);
            Assert.False(string.IsNullOrEmpty(unspecified.Note));
            Assert.Equal(10, unspecified.NutCount);
            Assert.Equal(20, unspecified.WasherCount);

            var tcBolt = rows.Single(r => r.Designation == "扭剪M22");
            Assert.Equal(10, tcBolt.NutCount);
            Assert.Equal(10, tcBolt.WasherCount);
            Assert.False(tcBolt.IsSpecUnspecified);

            var anchor = rows.Single(r => r.Designation == "M24");
            Assert.Equal(8, anchor.NutCount);
            Assert.Equal(4, anchor.WasherCount);

            var stud = rows.Single(r => r.Designation == "Φ19x100");
            Assert.Equal(20, stud.OrderBoltCount);
            Assert.Equal(0, stud.NutCount);
            Assert.Equal(0, stud.WasherCount);
        }

        [Fact]
        public void CuttingStockOptimizer_IncludesSteelAndExcludesConcrete()
        {
            var items = new List<MemberPartBillItem>
            {
                new MemberPartBillItem
                {
                    ShapeTypeName = "型钢",
                    SectionName = "HW200x200x8x12",
                    Material = "Q355B",
                    Count = 2,
                    SingleLengthMm = 3000,
                    UnitWeightKgPerM = 49.9,
                    TotalVolumeM3 = 0.01 // 即使带体积也不应被误排除
                },
                new MemberPartBillItem
                {
                    ShapeTypeName = "混凝土",
                    SectionName = "500x500",
                    Material = "C30",
                    Count = 1,
                    SingleLengthMm = 3000,
                    UnitWeightKgPerM = 600,
                    TotalVolumeM3 = 0.75
                }
            };

            var res = CuttingStockOptimizer.Optimize(items);
            Assert.Single(res);
            Assert.Equal("HW200x200x8x12", res[0].SectionName);
            Assert.Equal(2, res[0].PieceCount);
        }
    }
}

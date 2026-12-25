using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Services.Drawing;
using SteelStructureSuite.Services.Export;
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
            // 7500mm 在 6000mm 定尺下需 2 根对接，采购根数必须按 2 根计
            Assert.Equal(2, rows[0].StockBarCount);
            Assert.Equal(12.0, rows[0].StockTotalLengthM);
            Assert.Contains("超定尺", rows[0].CuttingPlanSummary);
        }

        [Fact]
        public void Optimize_OversizePiecesConvertToMultipleStockBars()
        {
            var items = new List<MemberPartBillItem>
            {
                new MemberPartBillItem
                {
                    SectionName = "HN300x150x6.5x9",
                    Material = "Q355B",
                    Count = 1,
                    SingleLengthMm = 7500,
                    UnitWeightKgPerM = 36.7
                },
                new MemberPartBillItem
                {
                    SectionName = "HN300x150x6.5x9",
                    Material = "Q355B",
                    Count = 1,
                    SingleLengthMm = 13000,
                    UnitWeightKgPerM = 36.7
                }
            };

            var rows = CuttingStockOptimizer.Optimize(items, new CuttingStockOptions { StockLengthMm = 6000, KerfMm = 3.0 });

            Assert.Single(rows);
            var row = rows[0];
            Assert.Equal(2, row.OversizePieceCount);
            // 7500 -> ceil(7500/6000)=2 根；13000 -> ceil(13000/6000)=3 根，合计 5 根
            Assert.Equal(5, row.StockBarCount);
            Assert.Equal(30.0, row.StockTotalLengthM);
            Assert.Contains("需2根对接", row.CuttingPlanSummary);
            Assert.Contains("需3根对接", row.CuttingPlanSummary);
        }

        [Fact]
        public void Optimize_ChargesTrailingKerfWhenRemnantRemains()
        {
            var items = new List<MemberPartBillItem>
            {
                new MemberPartBillItem
                {
                    SectionName = "HW200x200x8x12",
                    Material = "Q355B",
                    Count = 1,
                    SingleLengthMm = 5000,
                    UnitWeightKgPerM = 49.9
                }
            };

            var rows = CuttingStockOptimizer.Optimize(items, new CuttingStockOptions
            {
                StockLengthMm = 6000,
                KerfMm = 3.0
            });

            var bar = Assert.Single(rows[0].Bars);
            // 单段 5000 切下后，与剩余余料之间还需一刀，故余量 = 6000 - 5000 - 3 = 997
            Assert.Equal(5003.0, bar.UsedLengthMm, 3);
            Assert.Equal(997.0, bar.RemnantMm, 3);
            Assert.True(bar.IsReusableRemnant);
        }

        [Fact]
        public void Optimize_MultiStockLengthsAndRemnantReuse_MinimizesWaste()
        {
            var items = new List<MemberPartBillItem>
            {
                new MemberPartBillItem { SectionName = "HW200x200x8x12", Material = "Q355B", Count = 1, SingleLengthMm = 8200, UnitWeightKgPerM = 49.9 },
                new MemberPartBillItem { SectionName = "HW200x200x8x12", Material = "Q355B", Count = 1, SingleLengthMm = 2800, UnitWeightKgPerM = 49.9 }
            };

            var rows = CuttingStockOptimizer.Optimize(items, new CuttingStockOptions
            {
                StockLengthsMm = new List<double> { 6000, 9000, 12000 },
                AvailableRemnants = new List<RemnantInventoryItem>
                {
                    new RemnantInventoryItem { SectionName = "HW200x200x8x12", Material = "Q355B", LengthMm = 3000, Count = 1 }
                },
                KerfMm = 3.0
            });

            var row = Assert.Single(rows);
            Assert.Equal(1, row.UsedRemnantCount);
            Assert.Equal(1, row.StockBarCount);
            Assert.Equal(9000.0, row.StockLengthMm);
            Assert.Contains("余料3000", row.StockLengthBreakdown);
            Assert.Contains("9000×1", row.StockLengthBreakdown);
        }

        [Fact]
        public void Optimize_MultiStockSingleChoice_ReportsActualDominantStockLength()
        {
            var items = new List<MemberPartBillItem>
            {
                new MemberPartBillItem { SectionName = "HN300x150x6.5x9", Material = "Q235B", Count = 2, SingleLengthMm = 2900, UnitWeightKgPerM = 36.7 }
            };
            var rows = CuttingStockOptimizer.Optimize(items, new CuttingStockOptions
            {
                StockLengthsMm = new List<double> { 6000, 9000 },
                KerfMm = 3.0
            });
            var row = Assert.Single(rows);
            Assert.Equal(6000.0, row.StockLengthMm);
            Assert.Contains("6000×1", row.StockLengthBreakdown);
        }

        [Fact]
        public void PlateNestingExporter_GroupsByThicknessRotatesAndExportsDxfPackage()
        {
            var parts = new List<PlatePartSpec>
            {
                new PlatePartSpec { PartMark = "PL-A", ThicknessMm = 12, Material = "Q355B", WidthMm = 1200, LengthMm = 2000, Quantity = 2 },
                new PlatePartSpec { PartMark = "PL-B", ThicknessMm = 20, Material = "Q235B", WidthMm = 3000, LengthMm = 9000, Quantity = 1 }
            };

            var result = PlateNestingExporter.OptimizePlates(parts);
            Assert.Equal(3, result.TotalPartCount);
            Assert.Single(result.Sheets);
            Assert.Single(result.OversizeParts);
            Assert.True(result.OverallUtilizationPercent > 30.0);

            string dxf = PlateNestingExporter.BuildSheetDxfContent(result.Sheets[0]);
            Assert.Contains("AC1015", dxf);
            Assert.Contains("$HANDSEED", dxf);
            Assert.Contains("AcDbPolyline", dxf);
            Assert.Contains("LWPOLYLINE", dxf);
            Assert.Contains("PL-A", dxf);
            Assert.Contains("STOCK_BORDER", dxf);
            Assert.Contains("BLOCKS", dxf);
            Assert.Contains("OBJECTS", dxf);

            string tempDir = Path.Combine(Path.GetTempPath(), $"sss_nest_{Guid.NewGuid():N}");
            try
            {
                var files = PlateNestingExporter.ExportPerThicknessDxfPackage(result, tempDir);
                Assert.Equal(2, files.Count);
                Assert.True(files.All(File.Exists));
                Assert.Contains("UtilizationPercent", File.ReadAllText(Path.Combine(tempDir, "PlateNestingSummary.csv"), Encoding.UTF8));
            }
            finally
            {
                if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
            }
        }

        [Fact]
        public void PlateNestingExporter_NormalizesContourBboxAndSanitizesSlashMaterial()
        {
            // 传入大于 WidthMm/LengthMm 的异形轮廓，确保旋转 90° 后仍严格落在原板内
            var parts = new List<PlatePartSpec>
            {
                new PlatePartSpec
                {
                    PartMark = "ROT-L",
                    Material = "Q355B/Z15",
                    ThicknessMm = 16,
                    WidthMm = 1600,
                    LengthMm = 300,
                    Quantity = 1,
                    ContourPoints = new List<Tuple<double, double>>
                    {
                        Tuple.Create(0.0, 0.0), Tuple.Create(500.0, 0.0),
                        Tuple.Create(500.0, 1600.0), Tuple.Create(0.0, 1600.0)
                    }
                }
            };
            var result = PlateNestingExporter.OptimizePlates(parts, new PlateNestingOptions { AllowRotate90 = true });
            var sheet = Assert.Single(result.Sheets);
            var placed = Assert.Single(sheet.Placements);
            Assert.True(placed.WorldContourPoints.All(p => p.Item1 >= 0.0 && p.Item2 >= 0.0 &&
                                                           p.Item1 <= sheet.StockLengthMm && p.Item2 <= sheet.StockWidthMm));

            string tempDir = Path.Combine(Path.GetTempPath(), $"sss_nest_slash_{Guid.NewGuid():N}");
            try
            {
                var files = PlateNestingExporter.ExportPerThicknessDxfPackage(result, tempDir);
                Assert.Equal(2, files.Count);
                Assert.Contains("Q355B_Z15", Path.GetFileName(files[0]));
                Assert.True(File.Exists(files[0]));
            }
            finally
            {
                if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
            }
        }

        [Fact]
        public void DstvNcExportService_WritesScribeLinesAndBatchManifest()
        {
            var part = new DstvNcExportService.DstvBatchPartSpec
            {
                PartMark = "GL-01",
                Material = "Q355B",
                Section = new SectionProfile("HN300x150x6.5x9", SectionShapeType.HBeam, 300, 150, 6.5, 9),
                LengthMm = 4200,
                Quantity = 2
            };
            part.Holes.Add(new DstvNcExportService.DstvHoleSpec { Face = "v", XMm = 100, YMm = 150, DiameterMm = 22 });
            part.ScribeLines.Add(new DstvNcExportService.DstvScribeLineSpec { Face = "v", X1Mm = 500, Y1Mm = 0, X2Mm = 500, Y2Mm = 300, Label = "STIFF-1" });

            var commaPart = new DstvNcExportService.DstvBatchPartSpec
            {
                PartMark = "C,1",
                Material = "Q355B",
                Section = new SectionProfile("HN300x150x6.5x9", SectionShapeType.HBeam, 300, 150, 6.5, 9),
                LengthMm = 1000
            };

            var files = DstvNcExportService.BuildBatchNc1Package(new[] { part, commaPart }, out string manifest);
            Assert.Equal(2, files.Count);
            string nc1 = files["GL-01.nc1"];
            Assert.Contains("SI", nc1);
            Assert.Contains("STIFF-1", nc1);
            Assert.Contains("ScribeLineCount", manifest);
            Assert.Contains("GL-01.nc1", manifest);
            Assert.Contains("\"C,1.nc1\",\"C,1\"", manifest);
        }

        [Fact]
        public void VectorPdfDocument_GeneratesValidMultiPagePdfWithCjkAndDashedLines()
        {
            var doc = new VectorPdfDocument();
            doc.AddPage(420, 297);
            doc.DrawLine(20, 20, 200, 20, 0.5, 0, 0, 0, PdfLineStyle.Dashed);
            doc.DrawCircle(100, 100, 30, 0.5, 47, 111, 159, PdfLineStyle.Solid);
            doc.DrawText(40, 200, "钢结构施工详图 ST-101", 12, 0, 0, 0, 0);
            doc.AddPage(297, 210);
            doc.DrawText(20, 100, "Sheet 2", 10);

            byte[] bytes = doc.BuildBytes();
            string ascii = Encoding.ASCII.GetString(bytes);
            Assert.StartsWith("%PDF-1.4", ascii);
            Assert.Contains("/Count 2", ascii);
            Assert.Contains("/STSong-Light", ascii);
            Assert.Contains("/UniGB-UCS2-H", ascii);
            Assert.Contains("[4 2.5] 0 d", ascii);
            Assert.Contains("%%EOF", ascii);

            VectorPdfDocument.ComputeFrameTransform(
                new PdfSheetFrame { FrameWidth = 8400, FrameHeight = 5940, PaperWidthMm = 420, PaperHeightMm = 297 },
                5.0,
                out double scale,
                out double offX,
                out double offY);
            Assert.True(scale > 0.0);
            Assert.True(offX >= 10.0);
            Assert.True(offY >= 10.0);
        }

        [Fact]
        public void DrawingLabelLayoutSolver_And_TakeoffDeepeningRules_WorkCorrectly()
        {
            var boxes = new List<LabelBox2D>
            {
                new LabelBox2D { Id = "VIEW", X = 0, Y = 0, Width = 100, Height = 50, Fixed = true },
                new LabelBox2D { Id = "L1", X = 10, Y = 40, Width = 40, Height = 12 },
                new LabelBox2D { Id = "L2", X = 10, Y = 42, Width = 40, Height = 12 }
            };
            int shifts = DrawingLabelLayoutSolver.Resolve2DLabelOverlaps(boxes, 2.0, 0.0, 120.0);
            Assert.True(shifts > 0);
            Assert.False(boxes[1].Overlaps(boxes[2], 1.5));
            Assert.Equal("±0.000", DrawingLabelLayoutSolver.BuildElevationMarkerSpec(0).FormattedText);
            Assert.Equal("+4.500", DrawingLabelLayoutSolver.BuildElevationMarkerSpec(4500).FormattedText);
            Assert.Equal("5.0%", DrawingLabelLayoutSolver.FormatSlopeRatio(500, 10000, true));
            Assert.Equal("1:20", DrawingLabelLayoutSolver.FormatSlopeRatio(500, 10000, false));

            var bom = new List<MemberPartBillItem>
            {
                new MemberPartBillItem { SectionName = "HW200x200x8x12", ShapeTypeName = "H型钢", Material = "Q355B", Count = 1, TotalWeightKg = 1000, TotalSurfaceAreaM2 = 20 },
                new MemberPartBillItem { SectionName = "M20x65", PartRole = "高强螺栓", ShapeTypeName = "螺栓", Material = "10.9S", Count = 20, TotalWeightKg = 6 }
            };
            var fasteners = TakeoffDeepeningRules.BuildFastenerPackingList(bom, 5.0);
            var f = Assert.Single(fasteners);
            Assert.Equal(21, f.OrderBoltCount);
            Assert.Equal(42, f.WasherCount);

            var est = TakeoffDeepeningRules.EstimateWeldAndConsumables(bom);
            Assert.Equal(1000.0, est.TotalSteelWeightKg);
            Assert.Equal(18.0, est.EstimatedWeldLengthM);
            Assert.Equal(16.0, est.EstimatedFillerMetalKg);
            Assert.Equal(20.0, est.FireproofCoatingAreaM2);

            var cost = TakeoffDeepeningRules.BuildCostSummary(bom);
            Assert.Equal(4800.0, cost.SteelMaterialCost);
            Assert.Equal(2200.0, cost.FabricationCost);
            Assert.True(cost.TotalEstimatedCost > 0);
        }

        [Fact]
        public void DrawingLabelLayoutSolver_BoundedAroundFixedBox_ConvergesWithoutOverlap()
        {
            // 上方空间不足以容纳 3 个 12mm 框时，必须能向空余的下方翻转重排且 0 重叠
            var boxes = new List<LabelBox2D>
            {
                new LabelBox2D { Id = "F", X = 10, Y = 50, Width = 40, Height = 20, Fixed = true },
                new LabelBox2D { Id = "A", X = 10, Y = 52, Width = 40, Height = 12 },
                new LabelBox2D { Id = "B", X = 10, Y = 55, Width = 40, Height = 12 },
                new LabelBox2D { Id = "C", X = 10, Y = 56, Width = 40, Height = 12 }
            };
            int shifts = DrawingLabelLayoutSolver.Resolve2DLabelOverlaps(boxes, 2.0, minYBound: 0.0, maxYBound: 90.0);
            Assert.True(shifts > 0);
            Assert.All(boxes, b => Assert.InRange(b.Y, -1e-6, 90.0 - b.Height + 1e-6));
            for (int i = 0; i < boxes.Count; i++)
                for (int j = i + 1; j < boxes.Count; j++)
                    Assert.False(boxes[i].Overlaps(boxes[j], 1.99), $"{boxes[i].Id} overlaps {boxes[j].Id}");
        }
    }
}

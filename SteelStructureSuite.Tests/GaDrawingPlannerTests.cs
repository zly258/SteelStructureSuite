using System.Collections.Generic;
using System.Linq;
using SteelStructureSuite.Domain.Models;
using Xunit;

namespace SteelStructureSuite.Tests
{
    /// <summary>全模型总图规划器（GaDrawingPlanner）纯逻辑单元测试。</summary>
    public class GaDrawingPlannerTests
    {
        [Theory]
        [InlineData(0.0, "±0.000")]
        [InlineData(0.2, "±0.000")]
        [InlineData(-0.2, "±0.000")]
        [InlineData(4500.0, "+4.500")]
        [InlineData(-1200.0, "-1.200")]
        [InlineData(12345.0, "+12.345")]
        public void FormatElevationLabel_FollowsGbRules(double elevationMm, string expected)
        {
            Assert.Equal(expected, GaDrawingPlanner.FormatElevationLabel(elevationMm));
        }

        [Fact]
        public void ExtractGridInfo_Supports2DAnd3DGrids()
        {
            // 二维轴网不应输出楼层标高
            var p2d = new AxisGridParams
            {
                Mode = AxisGridMode.TwoDimensional,
                OriginX = 1000,
                OriginY = 2000,
                XSpacings = new List<double> { 6000, 6000 },
                YLabelMode = AxisGridLabelMode.Alphabetic,
                YStartLetter = "A",
                YSpacings = new List<double> { 8000 }
            };
            var g2d = GaDrawingPlanner.ExtractGridInfo(p2d);
            Assert.False(g2d.IsFrom3DGrid);
            Assert.Equal(new[] { "1", "2", "3" }, g2d.XAxes.Select(a => a.Label).ToArray());
            Assert.Equal(new[] { 1000.0, 7000.0, 13000.0 }, g2d.XAxes.Select(a => a.CoordMm).ToArray());
            Assert.Equal(new[] { "A", "B" }, g2d.YAxes.Select(a => a.Label).ToArray());
            Assert.Equal(new[] { 2000.0, 10000.0 }, g2d.YAxes.Select(a => a.CoordMm).ToArray());
            Assert.Empty(g2d.Levels);

            // 三维轴网应合并重复标高并按绝对标高升序排列
            var p3d = new AxisGridParams
            {
                Mode = AxisGridMode.ThreeDimensional,
                OriginX = 0,
                OriginY = 0,
                OriginZ = 500,
                XSpacings = new List<double> { 6000 },
                YSpacings = new List<double> { 6000 },
                Levels = new List<double> { 4000, 0, 8000, 4000.4 },
                LevelLabels = new List<string> { "二层", "一层", "", "重复层" }
            };
            var g3d = GaDrawingPlanner.ExtractGridInfo(p3d);
            Assert.True(g3d.IsFrom3DGrid);
            Assert.Equal(3, g3d.Levels.Count);
            Assert.Equal(new[] { 500.0, 4500.0, 8500.0 }, g3d.Levels.Select(l => l.ElevationMm).ToArray());
            Assert.Equal(new[] { "一层", "二层", "+8.500" }, g3d.Levels.Select(l => l.Label).ToArray());
        }

        [Fact]
        public void BuildFallbackGridFromLines_ExtractsOrthogonalAxesAndLabels()
        {
            var lines = new List<AxisGridSourceLine>
            {
                new AxisGridSourceLine { X1 = 0, Y1 = -1000, X2 = 0, Y2 = 13000 },
                new AxisGridSourceLine { X1 = 6000, Y1 = -1000, X2 = 6000, Y2 = 13000 },
                new AxisGridSourceLine { X1 = -1000, Y1 = 0, X2 = 7000, Y2 = 0 },
                new AxisGridSourceLine { X1 = -1000, Y1 = 12000, X2 = 7000, Y2 = 12000 },
                // 短线应被过滤
                new AxisGridSourceLine { X1 = 3000, Y1 = 0, X2 = 3000, Y2 = 50 }
            };
            var texts = new List<AxisGridSourceText>
            {
                new AxisGridSourceText { X = 10, Y = -1400, Text = "1" },
                new AxisGridSourceText { X = 5990, Y = -1400, Text = "2" },
                new AxisGridSourceText { X = -1400, Y = 5, Text = "A" },
                new AxisGridSourceText { X = -1400, Y = 11995, Text = "B" }
            };

            var grid = GaDrawingPlanner.BuildFallbackGridFromLines(lines, texts, 0, 9000);
            Assert.Equal(new[] { "1", "2" }, grid.XAxes.Select(a => a.Label).ToArray());
            Assert.Equal(new[] { "A", "B" }, grid.YAxes.Select(a => a.Label).ToArray());
            Assert.Equal(2, grid.Levels.Count);
            Assert.Equal("±0.000", grid.Levels[0].Label);
            Assert.Equal("+9.000", grid.Levels[1].Label);
        }

        [Fact]
        public void ParseAxisSelectionAndCustomLevels_HandlesDelimitersAndDeduplication()
        {
            var axes = GaDrawingPlanner.ParseAxisSelection("1, 3；a  3; 1");
            Assert.Equal(new[] { "1", "3", "a" }, axes);

            var levels = GaDrawingPlanner.ParseCustomLevels("3500, 7200；3500.2 abc -500");
            Assert.Equal(new[] { 3500.0, 7200.0, -500.0 }, levels);
        }

        [Fact]
        public void BuildSheetPlan_BuildsFullGaSetWithLevelsElevationsAndSections()
        {
            var grid = GaDrawingPlanner.ExtractGridInfo(new AxisGridParams
            {
                Mode = AxisGridMode.ThreeDimensional,
                OriginX = 0,
                OriginY = 0,
                OriginZ = 0,
                XSpacings = new List<double> { 6000, 6000 },
                YLabelMode = AxisGridLabelMode.Alphabetic,
                YStartLetter = "A",
                YSpacings = new List<double> { 8000 },
                Levels = new List<double> { 0, 4500, 9000 }
            });

            var opts = new GaDrawingOptions
            {
                DrawingNoPrefix = "ST-",
                IncludeOverallPlan = true,
                IncludeLevelPlans = true,
                IncludeFrontElevation = true,
                IncludeBackElevation = true,
                IncludeLeftElevation = true,
                IncludeRightElevation = true,
                SectionXAxisLabels = "2",
                SectionYAxisLabels = "A",
                CustomSectionLevelsMm = "2200",
                IncludeDefaultMidSections = true
            };

            var sheets = GaDrawingPlanner.BuildSheetPlan(opts, grid, -500, 12500, -500, 8500, 0, 9000);
            // 1 总平面 + 3 楼层平面 + 4 立面 + 1 X轴剖面 + 1 Y轴剖面 + 1 自定义水平剖切 = 11 张（指定轴号时不额外生成默认中剖面）
            Assert.Equal(11, sheets.Count);
            Assert.Equal("ST-01", sheets[0].DrawingNo);
            Assert.Equal(GaViewKind.PlanOverall, sheets[0].ViewKind);
            Assert.Equal(3, sheets.Count(s => s.ViewKind == GaViewKind.PlanLevel));
            Assert.Contains("1~3", sheets.First(s => s.ViewKind == GaViewKind.ElevationFront).Title);
            Assert.Contains("A~B", sheets.First(s => s.ViewKind == GaViewKind.ElevationLeft).Title);

            var secX = sheets.Single(s => s.ViewKind == GaViewKind.SectionAxisX);
            Assert.Equal(6000.0, secX.CutPlaneCoordMm);
            Assert.Equal("1", secX.SectionSymbol);
            Assert.True(secX.IsSectionCut);

            var secY = sheets.Single(s => s.ViewKind == GaViewKind.SectionAxisY);
            Assert.Equal(0.0, secY.CutPlaneCoordMm);
            Assert.Equal("2", secY.SectionSymbol);

            var secZ = sheets.Single(s => s.ViewKind == GaViewKind.SectionLevelZ);
            Assert.Equal(2200.0, secZ.CutPlaneCoordMm);
        }

        [Fact]
        public void BuildSheetPlan_EmitsDefaultMidSectionsWhenNoAxesRequested()
        {
            var opts = new GaDrawingOptions
            {
                IncludeOverallPlan = true,
                IncludeLevelPlans = false,
                IncludeFrontElevation = false,
                IncludeBackElevation = false,
                IncludeLeftElevation = false,
                IncludeRightElevation = false,
                IncludeDefaultMidSections = true
            };
            var sheets = GaDrawingPlanner.BuildSheetPlan(opts, null, 0, 10000, 0, 8000, 0, 6000);
            Assert.Equal(3, sheets.Count);
            Assert.Equal(GaViewKind.PlanOverall, sheets[0].ViewKind);
            Assert.Equal(GaViewKind.SectionAxisX, sheets[1].ViewKind);
            Assert.Equal(5000.0, sheets[1].CutPlaneCoordMm);
            Assert.Equal(GaViewKind.SectionAxisY, sheets[2].ViewKind);
            Assert.Equal(4000.0, sheets[2].CutPlaneCoordMm);
        }

        [Fact]
        public void PickStandardScale_SelectsSmallestFittingScaleAndRoundsLargeOnes()
        {
            Assert.Equal(20.0, GaDrawingPlanner.PickStandardScale(1000, 500, 600, 400));
            Assert.Equal(40.0, GaDrawingPlanner.PickStandardScale(18000, 12000, 500, 300));
            Assert.Equal(50.0, GaDrawingPlanner.PickStandardScale(21000, 12000, 500, 300));
            Assert.Equal(100.0, GaDrawingPlanner.PickStandardScale(40000, 20000, 500, 300));
            Assert.Equal(700.0, GaDrawingPlanner.PickStandardScale(650000, 100000, 1000, 500));
        }

        [Fact]
        public void DeduplicateLabels_PrefersHigherPriorityAndEnforcesSpacing()
        {
            var list = new List<GaLabelCandidate>
            {
                new GaLabelCandidate { X = 100, Y = 100, Text = "PL1", Priority = 0 },
                new GaLabelCandidate { X = 120, Y = 110, Text = "KZ1", Priority = 4 },
                new GaLabelCandidate { X = 500, Y = 100, Text = "KL1", Priority = 3 },
                new GaLabelCandidate { X = 510, Y = 120, Text = "   ", Priority = 5 }
            };
            var result = GaDrawingPlanner.DeduplicateLabels(list, minDx: 100, minDy: 50, maxLabels: 10);
            Assert.Equal(new[] { "KZ1", "KL1" }, result.Select(r => r.Text).ToArray());
        }
    }
}

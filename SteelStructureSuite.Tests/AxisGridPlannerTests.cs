using System.Collections.Generic;
using System.Linq;
using SteelStructureSuite.Domain.Models;
using Xunit;

namespace SteelStructureSuite.Tests
{
    public class AxisGridPlannerTests
    {
        [Fact]
        public void NearbyGrid_IsClippedToStructureWindowAndKeepsAxisLabels()
        {
            var lines = new List<AxisGridSourceLine>
            {
                new AxisGridSourceLine { X1 = 0, Y1 = -1000, X2 = 0, Y2 = 4000 },
                new AxisGridSourceLine { X1 = 6000, Y1 = -1000, X2 = 6000, Y2 = 4000 },
                new AxisGridSourceLine { X1 = -1000, Y1 = 0, X2 = 7000, Y2 = 0 }
            };
            var texts = new List<AxisGridSourceText>
            {
                new AxisGridSourceText { X = 0, Y = -1900, Text = "1" },
                new AxisGridSourceText { X = 6000, Y = -1900, Text = "2" },
                new AxisGridSourceText { X = -1900, Y = 0, Text = "A" }
            };

            AxisGridDetailPlan plan = AxisGridDetailPlanner.Build(
                lines, texts,
                minX: 0, maxX: 6000, minY: 0, maxY: 3000,
                pad: 500, nearMargin: 6000);

            Assert.NotNull(plan);
            Assert.Equal(3, plan.Lines.Count);
            Assert.Equal(-500.0, plan.MinX, 3);
            Assert.Equal(6500.0, plan.MaxX, 3);
            Assert.Equal(-500.0, plan.MinY, 3);
            Assert.Equal(3500.0, plan.MaxY, 3);

            Assert.Equal("1", plan.Lines.First(l => l.IsVertical && l.X1 == 0).Text);
            Assert.Equal("2", plan.Lines.First(l => l.IsVertical && l.X1 == 6000).Text);
            Assert.Equal("A", plan.Lines.First(l => !l.IsVertical).Text);
        }

        [Fact]
        public void FarawayGrid_DoesNotAttachToDetailDrawing()
        {
            var lines = new List<AxisGridSourceLine>
            {
                new AxisGridSourceLine { X1 = 50000, Y1 = 0, X2 = 50000, Y2 = 4000 }
            };

            AxisGridDetailPlan plan = AxisGridDetailPlanner.Build(
                lines, new List<AxisGridSourceText>(),
                minX: 0, maxX: 6000, minY: 0, maxY: 3000,
                pad: 500, nearMargin: 6000);

            Assert.Null(plan);
        }

        [Fact]
        public void TwoDimensional_GeneratesAxisLinesBubblesAndCustomNumbers()
        {
            var parameters = new AxisGridParams
            {
                Mode = AxisGridMode.TwoDimensional,
                XStartNumber = 1,
                XNumberStep = 1,
                XNumberDigits = 3,
                XSpacings = new List<double> { 6000, 6000, 6000 },
                YLabelMode = AxisGridLabelMode.Numeric,
                YStartNumber = 10,
                YNumberStep = 5,
                YSpacings = new List<double> { 5000, 5000 }
            };

            AxisGridGeometry geometry = AxisGridPlanner.Build(parameters);

            Assert.Equal(new[] { "001", "002", "003", "004" }, geometry.XLabels);
            Assert.Equal(new[] { "10", "15", "20" }, geometry.YLabels);
            Assert.Equal(3 + 4, geometry.Segments.Count);
            Assert.Equal(7, geometry.Bubbles.Count);
            Assert.Equal(0, geometry.VerticalAxisCount);
        }

        [Fact]
        public void YLetterNumbering_SkipsIoZWhenRequested()
        {
            List<string> labels = AxisGridParams.BuildLetterLabels("H", 1, skipIoZ: true, count: 4);
            Assert.Equal(new[] { "H", "J", "K", "L" }, labels);

            List<string> keepAll = AxisGridParams.BuildLetterLabels("H", 1, skipIoZ: false, count: 3);
            Assert.Equal(new[] { "H", "I", "J" }, keepAll);
        }

        [Fact]
        public void Slope_TiltsAxisLinesAndKeepsPerpendicularLinesLevel()
        {
            var parameters = new AxisGridParams
            {
                Mode = AxisGridMode.TwoDimensional,
                XSpacings = new List<double> { 6000, 6000, 6000 },
                YSpacings = new List<double> { 5000 },
                SlopePercent = 2,
                SlopeDirection = AxisGridSlopeDirection.AlongX
            };

            AxisGridGeometry geometry = AxisGridPlanner.Build(parameters);

            AxisGridSegment alongX = geometry.Segments.First(s =>
                s.Start.Y == s.End.Y && s.Start.X < s.End.X);
            Assert.Equal(-20.0, alongX.Start.Z, 3);
            Assert.Equal(380.0, alongX.End.Z, 3);

            AxisGridSegment alongY = geometry.Segments.First(s =>
                s.Start.X == 6000 && s.End.X == 6000);
            Assert.Equal(alongY.Start.Z, alongY.End.Z, 6);
            Assert.Equal(120.0, alongY.Start.Z, 3);
        }

        [Fact]
        public void ThreeDimensional_AddsVerticalAxesAndLevelLabels()
        {
            var parameters = new AxisGridParams
            {
                Mode = AxisGridMode.ThreeDimensional,
                XSpacings = new List<double> { 6000, 6000, 6000 },
                YSpacings = new List<double> { 5000, 5000 },
                Levels = new List<double> { 0, 4000 }
            };

            AxisGridGeometry geometry = AxisGridPlanner.Build(parameters);

            Assert.Equal(2 * 7 + 4 * 3, geometry.Segments.Count);
            Assert.Equal(12, geometry.VerticalAxisCount);
            Assert.Equal(new[] { "±0.000", "+4.000" }, geometry.LevelLabels.Select(l => l.Text));
        }

        [Fact]
        public void Parsers_SupportSpacesCommasAndRepeatNotation()
        {
            Assert.True(AxisGridParams.TryParseSpacings("3*6000, 3000 2000", out List<double> values, out _));
            Assert.Equal(new[] { 6000.0, 6000.0, 6000.0, 3000.0, 2000.0 }, values);

            Assert.True(AxisGridParams.TryParseLevels("-500 0 2*4000", out List<double> levels, out _));
            Assert.Equal(new[] { -500.0, 0.0, 4000.0, 4000.0 }, levels);

            Assert.False(AxisGridParams.TryParseSpacings("6000 0 6000", out _, out string error));
            Assert.False(string.IsNullOrWhiteSpace(error));
        }
    }
}

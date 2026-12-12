using System;
using System.Collections.Generic;
using System.Linq;
using SteelStructureSuite.Domain.Engineering;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Standards;
using SteelStructureSuite.Services.Engineering;
using Xunit;

namespace SteelStructureSuite.Tests
{
    public class SteelBridgeAndExplodeTests
    {
        [Theory]
        [InlineData(ParametricStructureType.SteelBoxGirderBridge, "JTG D64-2015", "GB/T 714-2015", "JTG/T 3650-2020")]
        [InlineData(ParametricStructureType.SteelTiedArchBridge, "JTG D64-2015", "GB 50923-2013", "JTG/T 3650-2020")]
        [InlineData(ParametricStructureType.SteelTrussGirderBridge, "JTG D64-2015", "GB/T 714-2015", "GB 50017-2017")]
        public void SteelBridges_Execute_ProducesCompleteStepsBomWeightCodeDrawingAndReport(
            ParametricStructureType type,
            string expectedCode1,
            string expectedCode2,
            string expectedCode3)
        {
            Assert.True(ParametricComponentEngineeringService.Supports(type));
            Assert.Equal(CalculationFamily.SteelBridge, ParametricComponentEngineeringService.GetFamily(type));

            ParametricComponentDesignInput input = ParametricComponentDesignInput.CreateDefaultFor(type);
            Assert.NotNull(input);
            Assert.Equal(type, input.ComponentType);

            ParametricComponentResult res = ParametricComponentEngineeringService.Execute(input);
            Assert.NotNull(res);
            Assert.NotNull(res.Steps);
            Assert.True(res.Steps.Count >= 6, $"{type}: expected >= 6 calculation steps, got {res.Steps.Count}");
            Assert.All(res.Steps, step =>
            {
                Assert.False(string.IsNullOrWhiteSpace(step.Name));
                Assert.False(string.IsNullOrWhiteSpace(step.ClauseReference));
                Assert.False(string.IsNullOrWhiteSpace(step.Formula));
                Assert.False(string.IsNullOrWhiteSpace(step.Substitution));
                Assert.False(double.IsNaN(step.UtilizationRatio) || double.IsInfinity(step.UtilizationRatio));
            });

            Assert.NotNull(res.BomItems);
            Assert.True(res.BomItems.Count >= 5, $"{type}: expected >= 5 BOM rows");
            Assert.All(res.BomItems, item =>
            {
                Assert.True(item.Quantity > 0);
                Assert.True(item.TotalWeightKg > 0.0);
            });

            Assert.True(res.TotalWeightKg > 1000.0, $"{type}: steel bridge total weight should be > 1000 kg, got {res.TotalWeightKg}");
            Assert.False(string.IsNullOrWhiteSpace(res.GoverningCode));
            Assert.Contains(expectedCode1, res.GoverningCode);
            Assert.Contains(expectedCode2, res.GoverningCode);
            Assert.Contains(expectedCode3, res.GoverningCode);

            Assert.NotNull(res.DrawingSheet);
            Assert.NotEmpty(res.DrawingSheet.Lines);
            Assert.NotEmpty(res.DrawingSheet.Dimensions);
            Assert.False(string.IsNullOrWhiteSpace(res.DxfContent));
            Assert.False(string.IsNullOrWhiteSpace(res.HtmlReport));
            Assert.Contains("人工复核", res.HtmlReport);
        }

        [Fact]
        public void SteelBridges_DefaultInputs_MatchEngineeringDimensions()
        {
            var box = ParametricComponentDesignInput.CreateDefaultFor(ParametricStructureType.SteelBoxGirderBridge);
            Assert.Equal(30000.0, box.SpanMm);
            Assert.Equal(12000.0, box.WidthMm);
            Assert.Equal(1800.0, box.SectionHeightMm);
            Assert.Equal(14.0, box.WebThicknessMm);
            Assert.Equal(20.0, box.FlangeThicknessMm);

            var arch = ParametricComponentDesignInput.CreateDefaultFor(ParametricStructureType.SteelTiedArchBridge);
            Assert.Equal(80000.0, arch.SpanMm);
            Assert.Equal(12000.0, arch.WidthMm);
            Assert.Equal(16000.0, arch.HeightMm);
            Assert.Equal(800.0, arch.DiameterMm);
            Assert.Equal(20.0, arch.WallThicknessMm);
            Assert.Equal(17, arch.GridCountX);

            var truss = ParametricComponentDesignInput.CreateDefaultFor(ParametricStructureType.SteelTrussGirderBridge);
            Assert.Equal(60000.0, truss.SpanMm);
            Assert.Equal(10000.0, truss.WidthMm);
            Assert.Equal(8000.0, truss.HeightMm);
            Assert.Equal(8, truss.GridCountX);
        }

        [Theory]
        [InlineData(ParametricStructureType.SteelBoxGirderBridge, 30000.0, 12000.0, 1800.0, 12)]
        [InlineData(ParametricStructureType.SteelTiedArchBridge, 80000.0, 12000.0, 16000.0, 17)]
        [InlineData(ParametricStructureType.SteelTrussGirderBridge, 60000.0, 10000.0, 8000.0, 8)]
        public void SteelBridges_DecomposeBridgeMembers_ProducesMultipleValidSegments(
            ParametricStructureType type,
            double spanMm,
            double widthMm,
            double heightMm,
            int bayCount)
        {
            List<BridgeMemberSegment> segs = SteelBridgeGeometryHelper.BuildBridgeMemberSegments(
                type, spanMm, widthMm, heightMm, bayCount);

            Assert.NotNull(segs);
            Assert.True(segs.Count >= 20, $"{type}: expected >= 20 decomposed bridge members, got {segs.Count}");
            Assert.All(segs, s =>
            {
                Assert.False(string.IsNullOrWhiteSpace(s.Name));
                Assert.True(s.Length3D >= 100.0, $"{type}/{s.Name}: invalid length {s.Length3D}");
            });
        }

        [Fact]
        public void ExtendedComponentXDataParser_ParsesComponentIdTypeAndName_WithoutChangingFormat()
        {
            var values = new[]
            {
                "ComponentId=GXL-01",
                "ComponentType=SteelBoxGirderBridge",
                "ComponentName=钢箱梁桥",
                "GoverningCode=JTG D64-2015"
            };

            bool ok = SteelBridgeGeometryHelper.TryParseExtendedComponentXDataValues(
                values, out string cid, out string ctype, out string cname);

            Assert.True(ok);
            Assert.Equal("GXL-01", cid);
            Assert.Equal("SteelBoxGirderBridge", ctype);
            Assert.Equal("钢箱梁桥", cname);

            Assert.False(SteelBridgeGeometryHelper.TryParseExtendedComponentXDataValues(
                Array.Empty<string>(), out _, out _, out _));
            Assert.False(SteelBridgeGeometryHelper.TryParseExtendedComponentXDataValues(
                new[] { "UnrelatedKey=123" }, out _, out _, out _));
        }

        [Fact]
        public void MenuRegistry_ContainsSteelBridgeGroupAndRenamedExplodeCommand_WithoutDuplicates()
        {
            var audit = ComponentStandardRegistry.AuditMenuArchitecture();
            Assert.True(audit.IsClean);
            Assert.Empty(audit.DuplicateCommands);

            var panels = ComponentStandardRegistry.BuildOptimizedMenuPanels();
            var modelingPanel = panels.First(p => p.PanelId == "PANEL_PARAMETRIC");
            var bridgeGroup = modelingPanel.Groups.FirstOrDefault(g => g.GroupId == "GRP_BRIDGES");
            Assert.NotNull(bridgeGroup);
            Assert.Equal("钢桥工程", bridgeGroup.Title);

            var cmds = bridgeGroup.Items.Select(i => i.CommandName).ToArray();
            Assert.Equal(new[] { "SS_BRIDGE_BOXGIRDER", "SS_BRIDGE_TIEDARCH", "SS_BRIDGE_TRUSSGIRDER" }, cmds);

            var explodeEntry = ComponentStandardRegistry.GetByCommand("SS_EXPLODE_ZONE");
            Assert.NotNull(explodeEntry);
            Assert.Equal("拆为单件", explodeEntry.DisplayName);
        }
    }
}

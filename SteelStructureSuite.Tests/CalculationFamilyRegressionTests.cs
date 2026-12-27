using System;
using SteelStructureSuite.Domain.Connection;
using SteelStructureSuite.Domain.Engineering;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Services.Engineering;
using Xunit;

namespace SteelStructureSuite.Tests
{
    public class CalculationFamilyRegressionTests
    {
        private static void AssertWithinRelativeTolerance(double expected, double actual, double maxRelErr, string label)
        {
            double denom = Math.Max(1e-6, Math.Abs(expected));
            double relErr = Math.Abs(actual - expected) / denom;
            Assert.True(relErr <= maxRelErr,
                string.Format("{0}: expected={1:G6}, actual={2:G6}, relErr={3:P2} > {4:P2}",
                    label, expected, actual, relErr, maxRelErr));
        }

        [Theory]
        [InlineData(ParametricStructureType.SpaceGridTruss, 13260.8, 0.95, 8)]
        [InlineData(ParametricStructureType.BoxGirderBeam, 4412.18, 0.9183, 6)]
        [InlineData(ParametricStructureType.LatticeLacedColumn, 1033.0, 0.9483, 5)]
        [InlineData(ParametricStructureType.PurlinGirtSystem, 55.11, 0.5109, 6)]
        [InlineData(ParametricStructureType.MonorailHoistBeam, 380.97, 0.5444, 5)]
        [InlineData(ParametricStructureType.SteelChimneyStack, 12032.59, 1.2085, 6)]
        [InlineData(ParametricStructureType.EquipmentSkidBase, 1662.78, 0.9904, 6)]
        [InlineData(ParametricStructureType.SteelSiloHopper, 22248.31, 0.70, 5)]
        public void Special8Types_MatchBaselineWithin2Percent(
            ParametricStructureType type,
            double expectedWeightKg,
            double expectedMaxRatio,
            int expectedSteps)
        {
            ParametricComponentDesignInput inp = ParametricComponentDesignInput.CreateDefaultFor(type);
            ParametricComponentResult res = ParametricComponentEngineeringService.Execute(inp);

            AssertWithinRelativeTolerance(expectedWeightKg, res.TotalWeightKg, 0.02, type + ".TotalWeightKg");
            AssertWithinRelativeTolerance(expectedMaxRatio, res.MaxUtilizationRatio, 0.02, type + ".MaxUtilizationRatio");
            Assert.Equal(expectedSteps, res.Steps.Count);
        }

        [Theory]
        [InlineData(ParametricStructureType.SingleSlopePortalFrame, 2361.65, 0.6183, 4)]
        [InlineData(ParametricStructureType.CranePortalFrame, 4853.78, 0.3978, 4)]
        [InlineData(ParametricStructureType.GableEndColumn, 279.06, 1.1214, 3)]
        [InlineData(ParametricStructureType.WallGirtBeam, 47.85, 0.7648, 3)]
        [InlineData(ParametricStructureType.EccentricBracedFrame, 2661.66, 0.3639, 3)]
        [InlineData(ParametricStructureType.CompositeFloorBeam, 625.68, 0.72, 4)]
        [InlineData(ParametricStructureType.DiagonalSquarePyramidGrid, 6461.02, 0.734, 4)]
        [InlineData(ParametricStructureType.BeamStringStructure, 16394.61, 0.4906, 4)]
        [InlineData(ParametricStructureType.MultiTierPipeRack, 11710.04, 0.3291, 3)]
        [InlineData(ParametricStructureType.StorageTankShell, 49983.93, 0.60, 3)]
        [InlineData(ParametricStructureType.FixedPvMountingRack, 205.01, 0.5768, 3)]
        [InlineData(ParametricStructureType.WindTurbineTower, 123504.26, 2.5691, 3)]
        [InlineData(ParametricStructureType.PedestrianOverpassBridge, 24224.38, 0.8309, 4)]
        [InlineData(ParametricStructureType.BillboardTrafficPole, 648.83, 0.4909, 3)]
        [InlineData(ParametricStructureType.SubstationTransformerGantry, 11825.26, 0.1512, 5)]
        [InlineData(ParametricStructureType.SpacePlatform, 839.98, 0.6780, 4)]
        [InlineData(ParametricStructureType.PlatformAssembly, 3037.77, 0.2591, 4)]
        [InlineData(ParametricStructureType.SteelColumn, 479.81, 2.1475, 5)]
        [InlineData(ParametricStructureType.PipeCantileverSupport, 31.27, 1.0000, 5)]
        public void Round3SampleTypes_MatchBaselineWithin2Percent(
            ParametricStructureType type,
            double expectedWeightKg,
            double expectedMaxRatio,
            int minBaselineSteps)
        {
            ParametricComponentDesignInput inp = ParametricComponentDesignInput.CreateDefaultFor(type);
            ParametricComponentResult res = ParametricComponentEngineeringService.Execute(inp);

            AssertWithinRelativeTolerance(expectedWeightKg, res.TotalWeightKg, 0.02, type + ".TotalWeightKg");
            AssertWithinRelativeTolerance(expectedMaxRatio, res.MaxUtilizationRatio, 0.02, type + ".MaxUtilizationRatio");
            Assert.True(res.Steps.Count >= Math.Max(4, minBaselineSteps),
                type + " expected >= " + Math.Max(4, minBaselineSteps) + " steps, got " + res.Steps.Count);
        }

        [Theory]
        [InlineData(2.0)]
        [InlineData(3.175)]
        [InlineData(20.0)]
        public void SteelPlate_EngineeringChecksUseActualPlateGeometry(double thickness)
        {
            var input = ParametricComponentDesignInput.CreateDefaultFor(ParametricStructureType.SteelPlate);
            input.SpanMm = 127;
            input.WidthMm = 76.2;
            input.WallThicknessMm = thickness;
            var result = ParametricComponentEngineeringService.Execute(input);
            var strength = Assert.Single(result.Steps, s => s.StepId == "PL-01");
            var construction = Assert.Single(result.Steps, s => s.StepId == "PL-04");
            // The true short edge, not the generic 100mm floor, controls the result.
            double expectedStress = input.ImportanceFactorGamma0 * (input.AreaLoadKnPerM2 * 1e-3)
                                  * input.WidthMm * input.WidthMm * 0.085 / (thickness * thickness / 6.0);
            Assert.Equal(Math.Round(expectedStress, 3), strength.DemandValue, 3);
            if (thickness < 4.0)
                Assert.Equal(CheckSeverity.Fail, construction.Status);
        }

        [Theory]
        [InlineData(ParametricStructureType.PipeSpringHanger, 41.32, 0.7692, 5)]
        [InlineData(ParametricStructureType.PipeConstantSpringHanger, 64.48, 0.84, 6)]
        [InlineData(ParametricStructureType.PipeGuideStopSupport, 12.25, 0.5831, 5)]
        [InlineData(ParametricStructureType.PipeAnchorFixedSupport, 28.99, 0.3333, 5)]
        [InlineData(ParametricStructureType.PipeSlidingPtfeShoe, 11.79, 1.1144, 6)]
        [InlineData(ParametricStructureType.PipeCryogenicInsulatedSupport, 30.48, 0.8912, 5)]
        [InlineData(ParametricStructureType.PipeRiserClampSupport, 11.64, 0.3814, 5)]
        [InlineData(ParametricStructureType.PipeSwayBraceSnubber, 16.42, 0.4677, 5)]
        public void DedicatedPipeSupport8Types_MatchBaselineWithin2Percent(
            ParametricStructureType type,
            double expectedWeightKg,
            double expectedMaxRatio,
            int expectedSteps)
        {
            var inp = new PipeSupportDesignInput { SupportType = type };
            PipeSupportEngineeringResult res = PipeSupportEngineeringService.Execute(inp);

            AssertWithinRelativeTolerance(expectedWeightKg, res.TotalWeightKg, 0.02, type + ".TotalWeightKg");
            AssertWithinRelativeTolerance(expectedMaxRatio, res.MaxUtilizationRatio, 0.02, type + ".MaxUtilizationRatio");
            Assert.Equal(expectedSteps, res.Steps.Count);
        }
    }
}

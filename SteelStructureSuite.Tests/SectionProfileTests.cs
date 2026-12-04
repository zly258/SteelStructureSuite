using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;
using Xunit;

namespace SteelStructureSuite.Tests
{
    public class SectionProfileTests
    {
        [Fact]
        public void HBeam_CalculatedAreaAndWeight_AreConsistent()
        {
            var profile = new SectionProfile("HW200x200x8x12", SectionShapeType.HBeam, 200, 200, 8, 12);
            double areaCm2 = profile.AreaCm2;
            double weightKgM = profile.UnitWeightKgPerM;

            Assert.True(areaCm2 > 60.0 && areaCm2 < 70.0);
            Assert.True(weightKgM > 47.0 && weightKgM < 53.0);
        }

        [Fact]
        public void ManualHandbookProperties_OverrideCalculatedValues_AndSurviveClone()
        {
            var profile = new SectionProfile("HW200x200x8x12", SectionShapeType.HBeam, 200, 200, 8, 12)
                .WithHandbookProps(areaCm2: 63.53, weightKgPerM: 49.9, surfaceM2PerM: 1.15);

            var cloned = profile.Clone();

            Assert.True(cloned.HasManualProperties);
            Assert.Equal(63.53, cloned.AreaCm2);
            Assert.Equal(49.9, cloned.UnitWeightKgPerM);
            Assert.Equal(1.15, cloned.UnitSurfaceM2PerM);
        }

        [Fact]
        public void DrawingOptions_Clone_PreservesTitleBlockMetadata()
        {
            var opts = new DrawingGenerationOptions
            {
                ProjectName = "化工厂管廊改造",
                DrawingNoPrefix = "ST-",
                Designer = "张工",
                Reviewer = "李工",
                Approver = "王总"
            };

            var copy = opts.Clone();

            Assert.Equal("化工厂管廊改造", copy.ProjectName);
            Assert.Equal("ST-", copy.DrawingNoPrefix);
            Assert.Equal("张工", copy.Designer);
            Assert.Equal("李工", copy.Reviewer);
            Assert.Equal("王总", copy.Approver);
        }
    }
}

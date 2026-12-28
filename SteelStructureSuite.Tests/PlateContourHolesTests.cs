using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Services.Dsl;
using Xunit;

namespace SteelStructureSuite.Tests
{
    public class PlateContourHolesTests
    {
        [Fact]
        public void ValidCircularHoleSuffixRetainsOuterDimensions()
        {
            string contour = "0,0;120,0;120,80;0,80|C:20,20,12;80,50,18";
            Assert.True(PlateContourHoles.TryRead(contour,out var holes));
            Assert.Equal(2,holes.Count);
            Assert.Equal(12,holes[0][2]);
            Assert.True(DslSemanticValidator.TryGetSimplePlateOutline(contour,out var w,out var h));
            Assert.Equal(120,w);
            Assert.Equal(80,h);
        }
        [Theory]
        [InlineData("C:0,20,10")]
        [InlineData("C:140,40,10")]
        [InlineData("C:20,20,20;30,20,20")]
        [InlineData("C:NaN,20,10")]
        [InlineData("C:20,20,-1")]
        public void RejectUnrepresentableHoles(string holes)
        {
            Assert.False(DslSemanticValidator.TryGetSimplePlateOutline("0,0;120,0;120,80;0,80|"+holes,out _,out _));
        }
    }
}

using System;
using System.Linq;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Services.Dsl;
using Xunit;
namespace SteelStructureSuite.Tests
{
    public class PlateGridTests
    {
        private const string Outer="0,0;1800,0;1800,875;0,875";
        [Fact]
        public void CompactGridRetainsExactPitchAndNetArea()
        {
            string contour=Outer+"|G:50,50,10,100,100,18,8";
            Assert.True(contour.Length<250);
            Assert.True(PlateContourHoles.TryRead(contour,out var holes));
            Assert.Equal(144,holes.Count);
            Assert.Equal(new[]{50d,50d,10d},holes.First());
            Assert.Equal(new[]{1750d,750d,10d},holes.Last());
            Assert.Equal(144*Math.PI*25,holes.Sum(PlateContourHoles.HoleArea),6);
            Assert.True(DslSemanticValidator.TryGetSimplePlateOutline(contour,out var w,out var h));
            Assert.Equal(1800,w);Assert.Equal(875,h);
        }
        [Fact]
        public void CompactSlotGridUsesTrueCapsulesAndRejectsTangency()
        {
            string outer="-250,-200;250,-200;250,200;-250,200";
            string raw=outer+"|J:-200,-150,33,40,0,400,300,2,2;-75,-150,33,40,0,150,300,2,2;-200,-40,33,40,90,400,80,2,2";
            Assert.True(PlateContourHoles.TryRead(raw,out var holes));
            Assert.Equal(12,holes.Count);
            Assert.Equal(12*(Math.PI*33*33/4+7*33),holes.Sum(PlateContourHoles.HoleArea),6);
            Assert.False(PlateContourHoles.TryRead(raw+";-200,0,33,40,90,1,1,1,1",out _));
            Assert.False(PlateContourHoles.TryRead(outer+"|J:0,0,33,40,0,40,100,2,1",out _));
        }
        [Fact]
        public void MultipleSubGridsPreserveDifferentHoleDiameters()
        {
            string raw=Outer+"|G:50,50,10,100,100,2,2;800,400,160,200,210,1,2";
            Assert.True(PlateContourHoles.TryRead(raw,out var holes));
            Assert.Equal(6,holes.Count);
            Assert.Equal(2,holes.Count(h=>h[2]==160));
            Assert.False(PlateContourHoles.TryRead(raw+";800,400,10,100,100,1,1",out _));
        }
        [Theory]
        [InlineData("G:50,50,10,100,100,18,8")]
        [InlineData("G:50,50,10,110,100,16,8")]
        public void ValidGridIsAccepted(string suffix)
        {
            Assert.True(PlateContourHoles.TryRead(Outer+"|"+suffix,out _));
        }
        [Theory]
        [InlineData("G:5,50,10,100,100,18,8")]
        [InlineData("G:50,50,10,100,100,19,8")]
        [InlineData("G:50,50,10,10,100,18,8")]
        [InlineData("G:50,50,10,100,-100,18,8")]
        [InlineData("G:50,50,10,100,100,18.1,8")]
        [InlineData("G:50,50,10,100,100,17,16")]
        [InlineData("G:50,50,10,100,100,0,8")]
        [InlineData("G:50,NaN,10,100,100,18,8")]
        [InlineData("G:50,50,10,100,100,18,8|C:20,20,10")]
        public void InvalidGridFailsClosed(string suffix)
        {
            Assert.False(PlateContourHoles.TryRead(Outer+"|"+suffix,out _));
        }
    }
}

using System;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;
using Xunit;
namespace SteelStructureSuite.Tests
{
    public class ShallowPrismaticEndCutTests
    {
        [Fact]
        public void RealShallowPlanesKeepOriginalFinishSupports()
        {
            var sec=new SectionProfile("Rect",SectionShapeType.RectTube,200,300,16,16);
            double angle=Math.Atan(.002)*180/Math.PI;
            Assert.True(MemberEndCutGeometry.TryPlanWithAllowance(sec,6000,0,-angle,0,angle,out var q,out var sh,out var a));
            Assert.Equal(-.002,q[1],8);Assert.Equal(.002,q[3],8);
            Assert.Equal(.2,sh[0],8);Assert.Equal(.2,sh[1],8);
            Assert.Equal(2*Math.Sqrt(1+.002*.002),a[0],8);Assert.Equal(a[0],a[1],8);
            Assert.True(MemberEndCutGeometry.TryModelArea(sec,out var area));
            Assert.True(area*(6000-sh[0]-sh[1])>0);
            Assert.True((2*sh[0]+a[0])/Math.Sqrt(1+.002*.002)>2);
            Assert.True(MemberEndCutGeometry.TryPlanWithAllowance(sec,6000,0,0,0,angle,out q,out sh,out a));
            Assert.Equal(0,a[0]);Assert.Equal(0,sh[0]);
        }
        [Theory]
        [InlineData(0.00000001)]
        [InlineData(61)]
        public void RejectDegenerateOrOutOfRange(double a)
        {
            var s=new SectionProfile("Rect",SectionShapeType.RectTube,200,300,16,16);
            Assert.False(MemberEndCutGeometry.TryPlanWithAllowance(s,6000,0,a,0,0,out _,out _,out _));
        }
        [Fact]
        public void NoShallowAllowanceOnAsymmetricOrUnverifiedShape()
        {
            var s=new SectionProfile("L",SectionShapeType.Angle,100,100,8,8);
            Assert.False(MemberEndCutGeometry.TryPlanWithAllowance(s,6000,0,.1145914,0,0,out _,out _,out _));
        }
    }
}

// SPDX-License-Identifier: GPL-3.0-only
using System;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;
using Xunit;

namespace SteelStructureSuite.Tests
{
    public class TaperedChannelFlangeMachiningTests
    {
        private static SectionProfile Channel() => new SectionProfile("UPN200",SectionShapeType.Channel,200,75,8.5,11.5)
        {FlangeSlopeDeg=Math.Atan(.08)*180/Math.PI,RootRadiusMm=11.5,ToeRadiusMm=6,FlangeThicknessGaugeMm=37.5};

        [Fact]
        public void CircularFlangeBoreIntegratesTrueTaper()
        {
            var s=Channel();
            Assert.True(MemberMachiningGeometry.TryPlan("H,FlangeTop,100,0,18;H,FlangeBottom,300,10,18;H,Web,400,0,14",s,600,0,0,0,0,out var f,out var err),err);
            Assert.Equal(3,f.Count);
            Assert.Equal(11.5,f[0].Thickness,8);
            Assert.Equal(94.25,f[0].NormalCenter,8);
            Assert.Equal(13.14,f[0].CutterLength,8);
            Assert.Equal(Math.PI*81*11.5,f[0].RemovedVolume,8);
            Assert.Equal(10.7,f[1].Thickness,8);
            Assert.Equal(-94.65,f[1].NormalCenter,8);
            Assert.Equal(Math.PI*81*10.7,f[1].RemovedVolume,8);
            Assert.Equal(8.5,f[2].Thickness,8);
            Assert.False(MemberMachiningGeometry.TryFace(s,"FlangeTop",out _,out _,out _,out _,out _,out _,out _)); // Flat-seat auto-connected bolts must still fail closed.
        }
        [Theory]
        [InlineData("H,FlangeTop,100,-12,18")]
        [InlineData("H,FlangeTop,100,25,18")]
        [InlineData("S,FlangeTop,100,0,18,30,0")]
        [InlineData("R,FlangeBottom,100,0,10,20")]
        [InlineData("N,FlangeBottom,100,25,20,30")]
        [InlineData("H,FlangeBottom,2,0,18")]
        public void RejectsRootToeAndUnsupportedMachining(string text)
        {
            Assert.False(MemberMachiningGeometry.TryPlan(text,Channel(),600,0,0,0,0,out _,out _));
        }
    }
}

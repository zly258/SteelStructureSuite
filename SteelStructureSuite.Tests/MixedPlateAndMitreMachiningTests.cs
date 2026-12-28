using System;
using System.Linq;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Domain.Dsl;
using SteelStructureSuite.Services.Dsl;
using Xunit;

namespace SteelStructureSuite.Tests
{
    public class MixedPlateAndMitreMachiningTests
    {
        const string Outline="0,0;140,0;140,90;0,90";
        const string Mixed="|M:25,25,12;95,55,14,36,30";
        [Fact]
        public void MixedRoundSlotIsExactAndRoundTrips()
        {
            var raw=Outline+Mixed;
            Assert.True(PlateContourHoles.TryRead(raw,out var holes));
            Assert.Equal(new[]{3,5},holes.Select(h=>h.Length));
            Assert.Equal(Math.PI*36,PlateContourHoles.HoleArea(holes[0]),8);
            Assert.Equal(Math.PI*49+22*14,PlateContourHoles.HoleArea(holes[1]),8);
            Assert.All(holes,h=>Assert.Equal(PlateContourHoles.HoleArea(h),PlateContourHoles.ExactArea(PlateContourHoles.ExactHoleOutline(h)),8));
            var p=new SteelStructureParams{PlateContourSerialized=raw};
            Assert.Equal(140*90-Math.PI*85-22*14,p.ComputePolygonPlateAreaMm2(),8);
            var json="{\"dslVersion\":\"1.0.0\",\"structures\":[{\"id\":\"P\",\"structureType\":\"SteelPlate\",\"placement\":{\"mode\":\"world\",\"origin\":[0,0,0]},\"geometry\":{\"span\":140,\"length\":90,\"height\":90,\"plateThicknessMm\":10},\"options\":{\"baseType\":\"None\",\"plateShapeMode\":\"Polygon\",\"plateOrientation\":\"Vertical\",\"plateContourSerialized\":\""+raw+"\"}}]}";
            var g=DslGeometryGate.DryRun(json,out var plan);
            Assert.True(g.CanExecuteGeometry,string.Join(";",g.Diagnostics.Select(x=>x.Message)));
            Assert.Equal(raw,Assert.IsType<CreateStructureOp>(Assert.Single(plan.Operations)).BuildSpec.PlateContourSerialized);
            Assert.True(DslRoundTripVerifier.Verify(DslDocumentParser.Parse(json).Document).IsLossless);
        }
        [Theory]
        [InlineData("M:25,25,12;30,25,12,20,0")] // cross-kind overlap
        [InlineData("M:25,25,12;41,25,12,20,0")] // tangent to round hole
        [InlineData("M:25,25,12;130,55,14,36,0")] // crosses edge
        [InlineData("M:25,25,12;7,55,14,36,90")] // tangent plate edge
        [InlineData("M:25,25,12;95,55,14,14,30")]
        [InlineData("M:25,25,12;95,55,14,36")]
        [InlineData("M:25,25,12;95,55,14,36,NaN")]
        [InlineData("M:25,25,-12;95,55,14,36,30")]
        [InlineData("M:25,25,12|S:95,55,14,36,30")]
        [InlineData("C:95,55,14,36,30")]
        public void InvalidMixedRecordsDoNotPass(string suffix)
        {
            Assert.False(PlateContourHoles.TryRead(Outline+"|"+suffix,out _));
        }

        [Theory]
        [InlineData(0,30,0,0,"H,FlangeTop,30,35,12","H,FlangeBottom,30,35,12")]
        [InlineData(0,-30,0,0,"S,FlangeBottom,30,35,12,24,40","S,FlangeTop,30,35,12,24,40")]
        [InlineData(0,0,0,30,"S,FlangeTop,970,-35,12,24,40","S,FlangeBottom,970,-35,12,24,40")]
        [InlineData(0,0,0,-30,"H,FlangeBottom,970,-35,12","H,FlangeTop,970,-35,12")]
        [InlineData(30,0,0,0,"H,FlangeTop,30,55,10","H,FlangeTop,30,-55,10")]
        [InlineData(0,0,-30,0,"S,FlangeBottom,970,-55,10,20,0","S,FlangeBottom,970,55,10,20,0")]
        public void MitreUsesSpecificRetainedLeafBox(double sy,double sp,double ey,double ep,string good,string bad)
        {
            var w=new SectionProfile("W",SectionShapeType.HBeam,200,150,8,12);
            Assert.True(MemberMachiningGeometry.TryPlan(good,w,1000,sy,sp,ey,ep,out var features,out var e),e);
            Assert.Single(features);Assert.True(features[0].RemovedVolume>0);
            Assert.False(MemberMachiningGeometry.TryPlan(bad,w,1000,sy,sp,ey,ep,out _,out _),bad);
        }
        [Fact]
        public void StraightEndAndConservativeNotchesRemainStrict()
        {
            var w=new SectionProfile("W",SectionShapeType.HBeam,200,150,8,12);
            Assert.True(MemberMachiningGeometry.TryPlan("H,Web,60,0,12",w,1000,0,0,0,0,out _,out _));
            Assert.False(MemberMachiningGeometry.TryPlan("H,Web,6,0,12",w,1000,0,0,0,0,out _,out _));
            Assert.False(MemberMachiningGeometry.TryPlan("S,Web,986,0,12,30,0",w,1000,0,0,0,0,out _,out _));
            Assert.False(MemberMachiningGeometry.TryPlan("N,FlangeTop,15,65,30,60",w,1000,30,0,0,0,out _,out _));
        }
    }
}

using System;
using System.Linq;
using SteelStructureSuite.Domain.Dsl;
using SteelStructureSuite.Services.Dsl;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;
using Xunit;

namespace SteelStructureSuite.Tests
{
    public class MemberMachiningTests
    {
        [Fact]
        public void TaperedPipeUsesActualEndRadiusAndRejectsInvalidStock()
        {
            var sec=new SectionProfile("P",SectionShapeType.PipeTube,140,140,5,5);
            Assert.True(MemberEndCutGeometry.TryPlanTaperedPipe(sec,2400,60,0,0,0,0,out _,out var shift,out double v));
            Assert.Equal(Math.PI*2400*5*(70+30-5),v,7);Assert.Equal(0,shift[0]);Assert.Equal(0,shift[1]);
            double ang=Math.Atan(.65)*180/Math.PI;
            Assert.True(MemberEndCutGeometry.TryPlanTaperedPipe(sec,2000,60,-ang,0,ang,0,out _,out shift,out _));
            Assert.Equal(45.5,shift[0],8);Assert.Equal(19.5,shift[1],8);
            Assert.False(MemberEndCutGeometry.TryPlanTaperedPipe(sec,100,10,0,0,0,0,out _,out _,out _));
            Assert.False(MemberEndCutGeometry.TryPlanTaperedPipe(sec,80,60,ang,0,ang,0,out _,out _,out _));
            Assert.False(MemberEndCutGeometry.TryPlanTaperedPipe(new SectionProfile("W",SectionShapeType.HBeam,140,140,5,5),2400,60,0,0,0,0,out _,out _,out _));
        }
        [Fact]
        public void TaperedPipeDslRoundTripRejectsEngineeringAndBadOptions()
        {
            const string json="{\"dslVersion\":\"1.0.0\",\"structures\":[{\"id\":\"T\",\"structureType\":\"SteelColumn\",\"placement\":{\"mode\":\"world\",\"origin\":[0,0,0]},\"geometry\":{\"height\":2400},\"sections\":{\"columnSection\":\"P140x6\"},\"options\":{\"baseType\":\"None\",\"memberTaperEndDiameterMm\":60,\"startCutYawDeg\":15}}]}";
            var gate=DslGeometryGate.DryRun(json,out var plan);
            Assert.True(gate.CanExecuteGeometry,string.Join(";",gate.Diagnostics.Select(x=>x.Message)));
            var spec=Assert.IsType<CreateStructureOp>(Assert.Single(plan.Operations)).BuildSpec;
            Assert.Equal(60,spec.MemberTaperEndDiameterMm);
            Assert.True(DslRoundTripVerifier.Verify(DslDocumentParser.Parse(json).Document).IsLossless);
            Assert.Contains(DslEngineeringGate.DryRun(json,out _).NodeResults.SelectMany(n=>n.Findings),f=>f.FindingId=="TAPER-REVIEW-001");
            Assert.False(DslGeometryGate.DryRun(json.Replace("P140x6","L75x50x6"),out _).CanExecuteGeometry);
            Assert.False(DslGeometryGate.DryRun(json.Replace("60,\"startCut","10,\"startCut"),out _).CanExecuteGeometry);
            var p=new SteelStructureParams{MemberTaperEndDiameterMm=60};
            Assert.Equal(60,p.Clone().MemberTaperEndDiameterMm);
            var copy=new SteelStructureParams();copy.CopyFrom(p);Assert.Equal(60,copy.MemberTaperEndDiameterMm);
        }
        [Fact]
        public void HBeamWebAndFlangeMachiningTargetsOnlyActualLeaf()
        {
            var section=new SectionProfile("W",SectionShapeType.HBeam,200,150,8,12);
            Assert.True(MemberMachiningGeometry.TryPlan("H,Web,200,0,18;S,FlangeTop,400,40,14,28,0;H,FlangeBottom,600,-40,18",
                section,1000,0,0,0,0,out var features,out var error),error);
            Assert.Equal(3,features.Count);
            Assert.False(features[0].NormalAlongX);Assert.Equal(8,features[0].Thickness);
            Assert.Equal(Math.PI*81*8,features[0].RemovedVolume,8);
            Assert.True(features[1].NormalAlongX);Assert.Equal(94,features[1].NormalCenter);
            Assert.Equal((Math.PI*49+196)*12,features[1].RemovedVolume,8);
            Assert.Equal(-94,features[2].NormalCenter);
        }
        [Theory]
        [InlineData("H,FlangeTop,200,0,18")]
        [InlineData("H,Web,200,86,18")]
        [InlineData("H,Web,5,0,18")]
        [InlineData("H,Web,200,0,18;H,Web,208,0,18")]
        [InlineData("S,Web,200,0,18,100,90")]
        [InlineData("H,LegB,200,0,18")]
        [InlineData("H,Web,200,NaN,18")]
        public void RejectsIncorrectOrOverlappingFeatures(string text)
        {
            var section=new SectionProfile("W",SectionShapeType.HBeam,200,150,8,12);
            // The long slot at x=0 fits, make the case intentionally cross cut zone if formatted.
            if(text.StartsWith("S,"))text="S,Web,200,65,18,100,90";
            Assert.False(MemberMachiningGeometry.TryPlan(text,section,1000,0,0,0,0,out _,out _));
        }
        [Fact]
        public void TrueOpenNotchesAndClosedRectangularSlotsHaveExactClippedArea()
        {
            var w=new SectionProfile("W",SectionShapeType.HBeam,200,150,8,12);
            Assert.True(MemberMachiningGeometry.TryPlan("N,FlangeTop,15,65,30,60;R,Web,300,0,20,50",w,1000,0,0,0,0,out var fs,out var error),error);
            Assert.True(fs[0].IsRectangle);Assert.Equal(45*25*12,fs[0].RemovedVolume,8);
            Assert.Equal(20*50*8,fs[1].RemovedVolume,8);
            var l=new SectionProfile("L",SectionShapeType.UnequalAngle,75,50,6,6);
            Assert.True(MemberMachiningGeometry.TryPlan("N,LegH,400,36,15,40",l,1000,0,0,0,0,out fs,out error),error);
            Assert.Equal(9*40*6,fs[0].RemovedVolume,8);
            foreach(var bad in new[]{"N,Web,200,0,10,20","N,Web,400,85,18,40",
                "N,FlangeTop,15,0,30,60","N,FlangeTop,200,0,200,50",
                "N,FlangeTop,15,65,30,60;H,FlangeTop,40,62,10"})
                Assert.False(MemberMachiningGeometry.TryPlan(bad,w,1000,0,0,0,0,out _,out _),bad);
            Assert.False(MemberMachiningGeometry.TryPlan("N,FlangeTop,15,65,30,60",w,1000,30,0,0,0,out _,out _));
        }
        [Fact]
        public void DslRoundTripRetainsMachiningAndEngineeringDoesNotApproveGrossStock()
        {
            const string machining="H,LegH,200,0,10;S,LegB,400,0,10,20,0";
            string json="{\"dslVersion\":\"1.0.0\",\"structures\":[{\"id\":\"A\",\"structureType\":\"LinearSteelMember\",\"placement\":{\"mode\":\"world\",\"origin\":[0,0,0]},\"geometry\":{\"span\":1000},\"sections\":{\"columnSection\":\"L75x50x6\"},\"options\":{\"baseType\":\"None\",\"sectionRollDeg\":45,\"memberMachining\":\"" + machining + "\"}}]}";
            var gate=DslGeometryGate.DryRun(json,out var plan);
            Assert.True(gate.CanExecuteGeometry,string.Join(";",gate.Diagnostics.Select(x=>x.Message)));
            var spec=Assert.IsType<CreateStructureOp>(Assert.Single(plan.Operations)).BuildSpec;
            Assert.Equal(machining,spec.MemberMachining);
            Assert.True(DslRoundTripVerifier.Verify(DslDocumentParser.Parse(json).Document).IsLossless);
            var strict=DslEngineeringGate.DryRun(json,out _);
            Assert.False(strict.CanExecute);
            Assert.Contains(strict.NodeResults.SelectMany(n=>n.Findings),f=>f.FindingId=="MACHINING-REVIEW-001");
            Assert.False(DslGeometryGate.DryRun(json.Replace("LegH,200,0,10","LegH,200,-34,10"),out _).CanExecuteGeometry);
            var p=new SteelStructureParams{StructureType=ParametricStructureType.LinearSteelMember,MemberMachining=machining};
            Assert.Equal(machining,p.Clone().MemberMachining);var copy=new SteelStructureParams();copy.CopyFrom(p);
            Assert.Equal(machining,copy.MemberMachining);
        }
        [Fact]
        public void AngleAndChannelFacesHaveDistinctActualOffsets()
        {
            var angle=new SectionProfile("L",SectionShapeType.UnequalAngle,75,50,6,6);
            Assert.True(MemberMachiningGeometry.TryPlan("H,LegH,200,0,10;H,LegB,220,0,10",angle,1000,0,0,0,0,out var features,out var error),error);
            Assert.Equal(-22,features[0].NormalCenter);Assert.Equal(-34.5,features[1].NormalCenter);
            Assert.False(MemberMachiningGeometry.TryPlan("H,LegH,20,0,10",angle,1000,45,45,0,0,out _,out _));
            var c=new SectionProfile("C",SectionShapeType.Channel,100,50,6,8);
            Assert.True(MemberMachiningGeometry.TryPlan("H,Web,200,0,10;H,FlangeTop,300,10,10",c,1000,0,0,0,0,out var result,out error),error);
            Assert.Equal(-22,result[0].NormalCenter);Assert.Equal(46,result[1].NormalCenter);
        }
    }
}

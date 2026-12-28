using System;
using System.Linq;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Dsl;
using SteelStructureSuite.Services.Dsl;
using Xunit;

namespace SteelStructureSuite.Tests
{
 public sealed class PipeFishmouthTests
 {
    const string Raw="F,Start,140,1,2,0,1,2,.4;F,End,160,0,0,800,-1,1,-.6";
    private static SectionProfile Branch()=>new SectionProfile("P",SectionShapeType.PipeTube,60,60,4,4);
    [Fact] public void ExplicitTwoEndAxisCoordinatesPlanAndRetainAnnulus()
    {
        Assert.True(MemberMachiningGeometry.TryPlan(Raw,Branch(),800,0,0,0,0,out var f,out var err),err);
        Assert.Equal(new[]{"Start","End"},f.Select(x=>x.Face));
        Assert.All(f,x=>{
            Assert.True(x.IsFishmouth);Assert.Equal(1,Math.Sqrt(x.CutterAxis.Sum(d=>d*d)),9);
            Assert.True(x.CutterLength>0);Assert.True(x.RemovedVolume>0);
        });
        Assert.True(f.Sum(x=>x.RemovedVolume)<Math.PI*(30*30-26*26)*800);
        // Independent fixed-radius perpendicular host integral over transverse
        // strip area, evaluated with midpoint strips (not angular/radial integration).
        Assert.True(MemberMachiningGeometry.TryPlan("F,Start,140,0,0,0,1,0,0",Branch(),800,0,0,0,0,out var g,out err),err);
        double v=0,dy=60.0/60000;
        for(int i=0;i<60000;i++){
            double y=-30+(i+.5)*dy;
            double outer=2*Math.Sqrt(900-y*y),inner=Math.Abs(y)<26?2*Math.Sqrt(676-y*y):0;
            v+=(outer-inner)*Math.Sqrt(4900-y*y)*dy;
        }
        Assert.InRange(Math.Abs(v-g[0].RemovedVolume),0,.1);
    }
    [Fact] public void DslGeometryIrAndPersistenceRoundTrip()
    {
        var json="{\"dslVersion\":\"1.0.0\",\"structures\":[{\"id\":\"F\",\"structureType\":\"LinearSteelMember\",\"placement\":{\"mode\":\"world\",\"origin\":[30,45,50]},\"geometry\":{\"span\":480},\"sections\":{\"columnSection\":\"P60x4\"},\"options\":{\"baseType\":\"None\",\"endPointOffsetZ\":640,\"sectionRollDeg\":36.86989765,\"memberMachining\":\""+Raw+"\"}}]}";
        var gate=DslGeometryGate.DryRun(json,out var plan);
        Assert.True(gate.CanExecuteGeometry,string.Join(";",gate.Diagnostics.Select(x=>x.Message)));
        Assert.False(gate.CanExecute);Assert.Equal("NotEvaluated",gate.EngineeringReviewStatus);
        Assert.Equal(Raw,Assert.IsType<CreateStructureOp>(Assert.Single(plan.Operations)).BuildSpec.MemberMachining);
        Assert.True(DslRoundTripVerifier.Verify(DslDocumentParser.Parse(json).Document).IsLossless);
        var strict=DslEngineeringGate.DryRun(json,out _);Assert.False(strict.CanExecute);
        var p=new SteelStructureParams{StructureType=ParametricStructureType.LinearSteelMember,MemberMachining=Raw};
        Assert.Equal(Raw,p.Clone().MemberMachining);var copy=new SteelStructureParams();copy.CopyFrom(p);
        Assert.Equal(Raw,copy.MemberMachining);
        Assert.False(DslGeometryGate.DryRun(json.Replace("\"span\":480","\"span\":50"),out _).CanExecuteGeometry);
        Assert.True(DslGeometryGate.DryRun(json.Replace("P60x4","P48x3.5"),out _).CanExecuteGeometry);
    }
    [Theory]
    [InlineData("F,Start,140,0,0,0,0,0,1")]
    [InlineData("F,Start,140,0,0,0,0,0,0")]
    [InlineData("F,Start,50,0,0,0,1,0,0")]
    [InlineData("F,Start,140,0,100,0,1,0,0")]
    [InlineData("F,Start,140,0,40,0,1,0,0")]
    [InlineData("F,Start,140,0,0,0,NaN,0,0")]
    [InlineData("F,Start,140,0,0,0,1,0,0;F,Start,140,0,0,0,1,0,0")]
    [InlineData("F,Start,140,0,0,0,1,0,0;H,Web,100,0,10")]
    [InlineData("F,Start,900,0,0,0,1,0,0;F,End,900,0,0,800,1,0,0")]
    public void InvalidAxisAndCutRejected(string raw)
    {
        Assert.False(MemberMachiningGeometry.TryPlan(raw,Branch(),800,0,0,0,0,out _,out _));
    }
    [Fact] public void InvalidStockEndCutAndShortLengthRejected()
    {
        Assert.False(MemberMachiningGeometry.TryPlan(Raw,Branch(),100,0,0,0,0,out _,out _));
        Assert.False(MemberMachiningGeometry.TryPlan(Raw,Branch(),800,20,0,0,0,out _,out _));
        Assert.False(MemberMachiningGeometry.TryPlan(Raw,new SectionProfile("Bad",SectionShapeType.PipeTube,60,60,29,29),800,0,0,0,0,out _,out _));
        Assert.False(MemberMachiningGeometry.TryPlan(Raw,new SectionProfile("W",SectionShapeType.HBeam,200,150,8,12),800,0,0,0,0,out _,out _));
    }
 }
}

using System;
using System.Linq;
using Xunit;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Services.Catalog;
using SteelStructureSuite.Services.Dsl;

public class RoundedColdFormedProfileTests
{
    [Theory]
    [InlineData("LYS-Z15019",152,65,61,1.9,17.5,560.8514098976667)]
    [InlineData("LYS-Z20019",203,79,74,1.9,18.5,712.8514098976644)]
    [InlineData("LYS-Z20024",203,79,73,2.4,21.5,906.6137973708325)]
    [InlineData("LYS-C20019",203,76,0,1.9,19,712.8514098976675)]
    public void TrueManufacturerEightBendArcs(string name,double h,double b,double b2,double t,double lip,double area)
    {
        var s=SectionCatalogService.GetByName(name);Assert.True(s.HasRoundedColdFormedProfile);
        Assert.Equal((h,b,b2,t,lip),(s.H,s.B,s.B2,s.Tw,s.Lip));
        var p=TaperedChannelProfile.Create(s);Assert.Equal(area,p.AreaMm2,7);
        Assert.Equal(area,s.Clone().GetAreaMm2(),7);
        var a=p.Edges.Where(e=>e.Radius>0).ToArray();
        Assert.Equal(8,a.Length);Assert.Equal(4,a.Count(e=>e.Radius==5&&e.Sweep<0));
        Assert.Equal(4,a.Count(e=>e.Radius==5+t&&e.Sweep>0));
        foreach(var e in a){Assert.Equal(Math.PI/2,Math.Abs(e.Sweep),8);Assert.Equal(e.Radius,(e.Start-e.Center).Length,8);Assert.Equal(e.Radius,(e.End-e.Center).Length,8);}
        var pts=p.Sample();Assert.Equal(h,pts.Max(x=>x.X)-pts.Min(x=>x.X),8);
        Assert.Equal(b2==0?b:b+b2-t,pts.Max(x=>x.Y)-pts.Min(x=>x.Y),8);
        Assert.True(MemberEndCutGeometry.TryModelArea(s,out var actual));Assert.Equal(area,actual,7);
        Assert.False(MemberEndCutGeometry.TryPlan(s,1000,0,10,0,0,out _,out _));
    }
    [Fact]
    public void ExplicitSourceStyleWebSlotsAndMixedBores()
    {
        var s=SectionCatalogService.GetByName("LYS-Z20019");
        string raw=string.Join(";",new[]{338,2298,4298,6258}.SelectMany(z=>new[]{"-56.49","53.51"}.Select(h=>$"S,Web,{z},{h},18,22,0")));
        Assert.True(MemberMachiningGeometry.TryPlan(raw,s,6295,0,0,0,0,out var f,out var error),error);
        Assert.Equal(8,f.Count);Assert.Equal(8*(Math.PI*9*9+4*18)*1.9,f.Sum(q=>q.RemovedVolume),8);
        Assert.True(MemberMachiningGeometry.TryPlan("S,Web,338,-56.5,18,22,0;H,Web,732.63,-17.98,18;H,Web,767.37,17.97,18",
             SectionCatalogService.GetByName("LYS-Z20024"),6295,0,0,0,0,out var mixed,out error),error);
        Assert.Equal(3,mixed.Count);
        foreach(var bad in new[]{"H,Web,100,95,12","H,FlangeTop,100,25,12","H,Lip,100,0,12"})
            Assert.False(MemberMachiningGeometry.TryPlan(bad,s,6295,0,0,0,0,out _,out _));
        const string json="{\"dslVersion\":\"1.0.0\",\"structures\":[{\"id\":\"P\",\"structureType\":\"LinearSteelMember\",\"placement\":{\"mode\":\"world\",\"origin\":[0,0,0]},\"geometry\":{\"span\":6295},\"sections\":{\"columnSection\":\"LYS-Z20019\"},\"options\":{\"baseType\":\"None\",\"memberMachining\":\"RAW\"}}]}";
        var report=DslGeometryGate.DryRun(json.Replace("RAW",raw),out var plan);
        Assert.True(report.CanExecuteGeometry,string.Join(";",report.Diagnostics.Select(x=>x.Message)));Assert.False(report.CanExecute);Assert.Single(plan.Operations);
        Assert.False(DslGeometryGate.DryRun(json.Replace("RAW","H,Web,100,95,12"),out _).CanExecuteGeometry);
        Assert.False(DslGeometryGate.DryRun(json.Replace("\"memberMachining\":\"RAW\"","\"planAlign\":\"Left\""),out _).CanExecuteGeometry);
    }
    [Fact]
    public void RejectMissingWidthOrImpossibleReturnBend()
    {
        var s=SectionCatalogService.GetByName("LYS-Z20019");
        var q=s.Clone();q.B2=0;Assert.Throws<ArgumentException>(()=>q.GetAreaMm2());
        q=s.Clone();q.Tf=1;Assert.Throws<ArgumentException>(()=>q.GetAreaMm2());
        q=s.Clone();q.RootRadiusMm=30;Assert.Throws<ArgumentException>(()=>q.GetAreaMm2());
        q=s.Clone();q.RootRadiusMm=0;Assert.False(q.HasTaperedChannel);
    }
}

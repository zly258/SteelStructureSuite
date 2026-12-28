using System;
using System.Linq;
using Xunit;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Services.Catalog;
using SteelStructureSuite.Services.Dsl;

public class ParallelRolledRootFilletTests
{
    [Theory]
    [InlineData("360UB50.7",356,171,7.3,11.5,11.4,4)]
    [InlineData("360UB44.7",352,171,6.9,9.7,11.4,4)]
    [InlineData("250UB31.4",252,146,6.1,8.6,8.9,4)]
    [InlineData("150PFC",150,75,6,9.5,10,2)]
    public void ExactRootContourNominalStockAndMitres(string name,double h,double b,double tw,double tf,double r,int roots)
    {
        var s=SectionCatalogService.GetByName(name);
        Assert.True(s.HasParallelRolledRootFillets);
        var p=TaperedChannelProfile.Create(s);
        double sharp=(h-2*tf)*tw+2*b*tf;
        double expected=sharp+roots*(1-Math.PI/4)*r*r;
        Assert.Equal(expected,p.AreaMm2,8);
        Assert.Equal(expected,s.Clone().GetAreaMm2(),8);
        var arcs=p.Edges.Where(e=>e.Radius>0).ToArray();
        Assert.Equal(roots,arcs.Length);
        foreach(var a in arcs){
            Assert.Equal(r,a.Radius,9);
            Assert.Equal(r,(a.Start-a.Center).Length,9);
            Assert.Equal(r,(a.End-a.Center).Length,9);
            Assert.Equal(-Math.PI/2,a.Sweep,9);
        }
        Assert.Equal(2*h+4*b-2*tw+roots*(Math.PI/2-2)*r,p.PerimeterMm,8);
        var points=p.Sample();
        Assert.Equal(h,points.Max(x=>x.X)-points.Min(x=>x.X),9);
        Assert.Equal(b,points.Max(x=>x.Y)-points.Min(x=>x.Y),9);
        Assert.True(MemberEndCutGeometry.TryModelArea(s,out var actual));Assert.Equal(expected,actual,8);
        Assert.True(MemberEndCutGeometry.TrySupport(s,.5,-.2,out double lo,out double hi));
        Assert.Equal((.5*h+.2*b)/2,hi,8); Assert.Equal(-hi,lo,8);
        Assert.True(MemberEndCutGeometry.TryPlan(s,2000,17,10,-16,8,out _,out _));
    }
    [Fact]
    public void SourceNominalColumnHolesAndStrictRootKeepout()
    {
        var sec=SectionCatalogService.GetByName("360UB50.7");
        string raw=string.Join(";",new[]{5589,5669,6010,6090}.SelectMany(z=>new[]{-50,50}.Select(y=>$"H,FlangeBottom,{z},{y},22")));
        Assert.True(MemberMachiningGeometry.TryPlan(raw,sec,6180,0,0,0,0,out var features,out string error),error);
        Assert.Equal(8,features.Count);Assert.Equal(8*Math.PI*11*11*11.5,features.Sum(f=>f.RemovedVolume),8);
        foreach(string invalid in new[]{"H,FlangeBottom,1000,13,12","H,Web,1000,159,12","N,FlangeTop,1000,3,10,20"})
            Assert.False(MemberMachiningGeometry.TryPlan(invalid,sec,6180,0,0,0,0,out _,out _));
        Assert.True(MemberMachiningGeometry.TryPlan("S,Web,1000,70,14,30,10;H,FlangeTop,1300,-50,18",sec,6180,0,0,0,0,out _,out _));
        var c=SectionCatalogService.GetByName("150PFC");
        Assert.True(MemberMachiningGeometry.TryPlan("H,FlangeTop,100,12,14;H,Web,250,30,14",c,1000,0,0,0,0,out _,out _));
        Assert.False(MemberMachiningGeometry.TryPlan("H,FlangeTop,100,-24,12",c,1000,0,0,0,0,out _,out _));
        const string template="{\"dslVersion\":\"1.0.0\",\"structures\":[{\"id\":\"A\",\"structureType\":\"SteelColumn\",\"placement\":{\"mode\":\"world\",\"origin\":[0,0,0]},\"geometry\":{\"height\":6180},\"sections\":{\"columnSection\":\"360UB50.7\"},\"options\":{\"baseType\":\"None\",\"memberMachining\":\"RAW\"}}]}";
        var report=DslGeometryGate.DryRun(template.Replace("RAW",raw),out var plan);
        Assert.True(report.CanExecuteGeometry,string.Join(";",report.Diagnostics.Select(x=>x.Message)));
        Assert.False(report.CanExecute);
        Assert.Single(plan.Operations);
        Assert.False(DslGeometryGate.DryRun(template.Replace("RAW","H,FlangeBottom,1000,13,12"),out _).CanExecuteGeometry);
    }
    [Fact]
    public void InvalidMixedOrOversizedRadiusNeverFallsBack()
    {
        var good=SectionCatalogService.GetByName("360UB50.7");
        var p=good.Clone(); p.RootRadiusMm=90; Assert.Throws<ArgumentException>(()=>p.GetAreaMm2());
        Assert.False(MemberEndCutGeometry.TryModelArea(p,out _));
        p=good.Clone(); p.FlangeSlopeDeg=1;Assert.Throws<ArgumentException>(()=>p.GetAreaMm2());
        p=good.Clone(); p.B2=160;Assert.Throws<ArgumentException>(()=>p.GetAreaMm2());
        p=good.Clone(); p.RootRadiusMm=double.NaN;Assert.Throws<ArgumentException>(()=>p.GetAreaMm2());
        p=good.Clone();p.RootRadiusMm=0;Assert.False(p.HasTaperedChannel);
        Assert.Equal((good.H-2*good.Tf)*good.Tw+2*good.B*good.Tf,p.GetAreaMm2(),8);
        var c=SectionCatalogService.GetByName("150PFC");
        const string curve="{\"dslVersion\":\"1.0.0\",\"structures\":[{\"id\":\"A\",\"structureType\":\"ArcSteelMember\",\"placement\":{\"mode\":\"world\",\"origin\":[0,0,0]},\"geometry\":{\"span\":1500,\"subHeight\":75},\"sections\":{\"columnSection\":\"150PFC\"},\"options\":{\"baseType\":\"None\"}}]}";
        Assert.False(DslGeometryGate.DryRun(curve,out _).CanExecuteGeometry);
    }
}

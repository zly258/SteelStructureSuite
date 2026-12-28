using System;
using System.Linq;
using Xunit;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Services.Catalog;

public class TaperedIBeamTests
{
    [Theory]
    [InlineData("ISMB200",200,100,5.7,10,11,5.5,26.425,3081.7937332529823,24.2)]
    [InlineData("ISMB250",250,125,6.9,12.5,13,6.5,32.975,4755.426784460782,37.3)]
    public void ExactIS808Section(string name,double h,double b,double tw,double tf,double root,double toe,double gauge,double area,double publishedMass)
    {
        var p=SectionCatalogService.GetByName(name);
        Assert.Equal(SectionShapeType.IBeam,p.Shape); Assert.True(p.HasTaperedChannel);
        Assert.Equal(h,p.H);Assert.Equal(b,p.B);Assert.Equal(tw,p.Tw);Assert.Equal(tf,p.Tf);
        Assert.Equal(root,p.RootRadiusMm);Assert.Equal(toe,p.ToeRadiusMm);Assert.Equal(gauge,p.FlangeThicknessGaugeMm);
        var contour=TaperedChannelProfile.Create(p);Assert.Equal(area,contour.AreaMm2,7);
        Assert.Equal(publishedMass,Math.Round(area*.00785,1));Assert.Equal(area,p.GetAreaMm2(),7);
        Assert.Equal(area,p.Clone().GetAreaMm2(),7);
        var arcs=contour.Edges.Where(x=>x.Radius>0).ToArray();
        Assert.Equal(8,arcs.Length);Assert.Equal(4,arcs.Count(x=>x.Radius==root));Assert.Equal(4,arcs.Count(x=>x.Radius==toe));
        Assert.Equal(4,arcs.Count(x=>x.Sweep<0));
        foreach(var a in arcs){Assert.Equal(a.Radius,(a.Start-a.Center).Length,8);Assert.Equal(a.Radius,(a.End-a.Center).Length,8);Assert.Equal(82,Math.Abs(a.Sweep)*180/Math.PI,7);}
        var pts=contour.Sample();Assert.Equal(h,pts.Max(x=>x.X)-pts.Min(x=>x.X),9);Assert.Equal(b,pts.Max(x=>x.Y)-pts.Min(x=>x.Y),9);
        Assert.True(MemberEndCutGeometry.TryModelArea(p,out var realArea));Assert.Equal(area,realArea,7);
        Assert.True(MemberEndCutGeometry.TrySupport(p,.6,-.4,out var lo,out var hi));Assert.Equal((.6*h+.4*b)/2,hi,8);Assert.Equal(-hi,lo,8);
        Assert.True(MemberEndCutGeometry.TryPlan(p,1000,20,10,-15,8,out _,out _));
        Assert.False(MemberMachiningGeometry.TryFace(p,"FlangeTop",out _,out _,out _,out _,out _,out _,out _));
    }
    [Fact]
    public void InvalidGaugeNeverBecomesPlainIBeam()
    {
        var p=SectionCatalogService.GetByName("ISMB250").Clone();p.FlangeThicknessGaugeMm=p.B/2;
        Assert.Throws<ArgumentException>(()=>p.GetAreaMm2());Assert.False(MemberEndCutGeometry.TryModelArea(p,out _));
        p.FlangeThicknessGaugeMm=32.975;p.ToeRadiusMm=0;Assert.Throws<ArgumentException>(()=>p.GetAreaMm2());
        p.ToeRadiusMm=6.5;p.Shape=SectionShapeType.HBeam;Assert.Throws<ArgumentException>(()=>p.GetAreaMm2());
    }
}

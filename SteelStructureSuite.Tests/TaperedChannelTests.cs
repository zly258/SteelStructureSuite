using System;
using System.Linq;
using System.IO;
using Xunit;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Services.Catalog;

public class TaperedChannelTests
{
    [Theory]
    [InlineData("ISMC125",1669.8614658646088,13.10,125,65)]
    [InlineData("ISMC150",2133.9450981545815,16.80,150,75)]
    public void CatalogueAnalyticGeometry(string name,double area,double mass,double h,double b)
    {
        var s=SectionCatalogService.GetByName(name);
        Assert.True(s.HasTaperedChannel);
        var p=TaperedChannelProfile.Create(s);
        Assert.Equal(area,p.AreaMm2,7);
        Assert.Equal(area,s.GetAreaMm2(),7);
        Assert.Equal(mass,s.UnitWeightKgPerM,2);
        Assert.Equal(area,s.Clone().GetAreaMm2(),7);
        var arcs=p.Edges.Where(e=>e.Radius>0).ToArray();
        Assert.Equal(4,arcs.Length);
        Assert.Equal(2,arcs.Count(e=>e.Sweep<0));
        foreach(var e in arcs)
        {
            Assert.Equal(e.Radius,(e.Start-e.Center).Length,9);
            Assert.Equal(e.Radius,(e.End-e.Center).Length,9);
            Assert.Equal(84,Math.Abs(e.Sweep)*180/Math.PI,8);
        }
        var sample=p.Sample();
        Assert.Equal(h,sample.Max(v=>v.X)-sample.Min(v=>v.X),9);
        Assert.Equal(b,sample.Max(v=>v.Y)-sample.Min(v=>v.Y),9);
        Assert.True(MemberEndCutGeometry.TryModelArea(s,out var stock)); Assert.Equal(area,stock,7);
        Assert.True(MemberEndCutGeometry.TrySupport(s,.6,-.4,out var lo,out var hi));
        Assert.Equal((.6*h+.4*b)/2,hi,8); Assert.Equal(-hi,lo,8);
        Assert.False(MemberMachiningGeometry.TryFace(s,"FlangeTop",out _,out _,out _,out _,out _,out _,out _));
    }

    [Theory]
    [InlineData(75.0)]
    [InlineData(95.0)]
    [InlineData(360.0)]
    public void CircularRevolutionAnalyticMomentAndVolume(double sweep)
    {
        var sec=SectionCatalogService.GetByName("ISMC125");
        var p=TaperedChannelProfile.Create(sec);
        var pts=p.Sample(1e-6);
        double area=0,moment=0;
        for(int i=0;i<pts.Count;i++)
        {
            var a=pts[i];var b=pts[(i+1)%pts.Count];double cross=a.Cross(b);
            area+=cross/2;moment+=(a.Y+b.Y)*cross/6;
        }
        Assert.InRange(Math.Abs(area-p.AreaMm2),0,1e-3);
        Assert.InRange(Math.Abs(moment-p.FirstMomentY),0,.02);
        foreach(int sign in new[]{1,-1})
        {
            double v=p.CircularVolumeMm3(1479.55,sweep,sec.B,sign);
            double expected=(1479.55*area+sign*moment)*sweep*Math.PI/180;
            Assert.InRange(Math.Abs(v-expected),0,2.0);
        }
        Assert.Throws<ArgumentException>(()=>p.CircularVolumeMm3(sec.B/2,sweep,sec.B,1));
        Assert.Throws<ArgumentException>(()=>p.CircularVolumeMm3(1000,361,sec.B,1));
        Assert.Throws<ArgumentException>(()=>p.CircularVolumeMm3(1000,90,sec.B,0));
    }

    [Fact]
    public void CircularChannelDslGeometryGateRequiresExactExplicitInputs()
    {
        const string json="{\"dslVersion\":\"1.0.0\",\"structures\":[{\"id\":\"A\",\"structureType\":\"ArcSteelMember\",\"placement\":{\"mode\":\"world\",\"origin\":[300,400,500],\"rotationDeg\":20},\"geometry\":{\"span\":1479.55,\"subHeight\":75},\"sections\":{\"columnSection\":\"ISMC125\"},\"options\":{\"baseType\":\"None\",\"sectionOrientation\":\"Vertical180\"}}]}";
        var r=SteelStructureSuite.Services.Dsl.DslGeometryGate.DryRun(json,out var plan);
        Assert.True(r.CanExecuteGeometry,string.Join(";",r.Diagnostics.Select(d=>d.Message)));
        Assert.False(r.CanExecute);
        var spec=((SteelStructureSuite.Services.Dsl.CreateStructureOp)plan.Operations.Single()).BuildSpec;
        Assert.Equal(1479.55,spec.Span);Assert.Equal(75,spec.SubHeight);Assert.Equal("Vertical180",spec.SectionOrientation);
        foreach(var invalid in new[]{json.Replace("1479.55","30"),json.Replace("75}","361}"),json.Replace("Vertical180","Flat90"),json.Replace("ISMC125","HW200x200x8x12")})
            Assert.False(SteelStructureSuite.Services.Dsl.DslGeometryGate.DryRun(invalid,out _).CanExecuteGeometry);
    }

    [Fact]
    public void InvalidExplicitFieldsNeverBecomeLegacyStock()
    {
        var p=SectionCatalogService.GetByName("ISMC125").Clone();
        p.ToeRadiusMm=0;
        Assert.Throws<ArgumentException>(()=>p.GetAreaMm2());
        Assert.False(MemberEndCutGeometry.TryModelArea(p,out _));
        p.ToeRadiusMm=100;Assert.Throws<ArgumentException>(()=>p.GetAreaMm2());
        p.ToeRadiusMm=2.4;p.Shape=SectionShapeType.HBeam;Assert.Throws<ArgumentException>(()=>p.GetAreaMm2());
    }

    [Fact]
    public void UnsupportedManufacturingIsNotSilentAndLegacyStillWorks()
    {
        var sec=SectionCatalogService.GetByName("ISMC125");
        Assert.Throws<NotSupportedException>(()=>SteelStructureSuite.Services.Export.DstvNcExportService.BuildNc1Content("T","Q355",sec,1000));
        var input=new SteelStructureSuite.Domain.Connection.ConnectionDesignInput{MainSection=sec};
        Assert.Throws<NotSupportedException>(()=>SteelStructureSuite.Services.Connection.ConnectionCalculationService.Calculate(input));
        Assert.Throws<NotSupportedException>(()=>SteelStructureSuite.Services.Connection.ConnectionReviewService.Review(input));
        var legacy=new SectionProfile("LEGACY",SectionShapeType.Channel,125,65,5.3,8.2);
        Assert.False(legacy.HasTaperedChannel);
        Assert.Equal(1641.58,legacy.GetAreaMm2(),6);
        Assert.Contains("AK",SteelStructureSuite.Services.Export.DstvNcExportService.BuildNc1Content("L","Q355",legacy,1000));
        Assert.True(MemberMachiningGeometry.TryFace(legacy,"FlangeTop",out _,out _,out _,out _,out _,out _,out _));
    }

    [Fact]
    public void CsvRoundtripAndOldCacheDoNotDiscardGeometry()
    {
        string file=Path.GetTempFileName();
        try
        {
            SectionCatalogService.ExportCatalogToCsv(file);
            var lines=File.ReadAllLines(file);
            string row=lines.Single(x=>x.StartsWith("ISMC125,",StringComparison.Ordinal));
            var map=new System.Collections.Generic.Dictionary<SectionShapeType,System.Collections.Generic.List<SectionProfile>>();
            var import=typeof(SectionCatalogService).GetMethod("ImportFromCsvLinesInto",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static);
            import.Invoke(null,new object[]{map,new[]{lines[0],row}});
            var s=map[SectionShapeType.Channel].Single();
            Assert.Equal(35.15,s.FlangeThicknessGaugeMm,8);Assert.Equal(9.5,s.RootRadiusMm,8);Assert.Equal(2.4,s.ToeRadiusMm,8);Assert.Equal(6,s.FlangeSlopeDeg,8);
            string old=string.Join(",",row.Split(',').Take(14));
            import.Invoke(null,new object[]{map,new[]{string.Join(",",lines[0].Split(',').Take(14)),old}});
            Assert.True(map[SectionShapeType.Channel].Single().HasTaperedChannel);
        }
        finally{File.Delete(file);}
    }
}

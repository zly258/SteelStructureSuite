using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Xunit;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Services.Catalog;

public class RoundedTubeTests
{
    private static SectionProfile StandardNominal()=>new SectionProfile("TEST_EN10219_RHS100x50x5",SectionShapeType.RectTube,100,50,5,5){OuterCornerRadiusMm=10,InnerCornerRadiusMm=5};
    [Fact]
    public void IndependentStandardAreaPerimeterAndSupport()
    {
        var s=StandardNominal();var r=RoundedTubeProfile.Create(s);
        // EN10219-2:2019 Annex A.3 and B.3, 100x50x5 nominal.
        double area=1400-(4-Math.PI)*75;
        Assert.Equal(area,r.AreaMm2,9);Assert.Equal(area,s.GetAreaMm2(),9);
        Assert.Equal(area,s.Clone().GetAreaMm2(),9);
        Assert.Equal(10.5,Math.Round(area*.00785,1));
        Assert.Equal(0.283,s.GetCalculatedUnitSurfaceM2PerM(),3);
        foreach(bool inner in new[]{false,true})
        {
            var edges=r.Loop(inner);Assert.Equal(8,edges.Count);Assert.Equal(4,edges.Count(e=>e.Radius>0));
            foreach(var e in edges.Where(x=>x.Radius>0))
            {Assert.Equal(e.Radius,(e.Start-e.Center).Length,9);Assert.Equal(e.Radius,(e.End-e.Center).Length,9);}
        }
        Assert.True(MemberEndCutGeometry.TrySupport(s,.6,.4,out var lo,out var hi));
        double bound=.6*40+.4*15+10*Math.Sqrt(.52);
        Assert.Equal(bound,hi,9);Assert.Equal(-hi,lo,9);Assert.True(hi<40);
        Assert.True(MemberEndCutGeometry.TryModelArea(s,out var stock));Assert.Equal(area,stock,9);
        Assert.True(MemberEndCutGeometry.TryPlan(s,1000,20,10,-15,8,out var slopes,out var shifts));
        Assert.Equal(r.Support(slopes[1],slopes[0]),shifts[0],9);
        Assert.Equal(r.Support(slopes[3],slopes[2]),shifts[1],9);
    }
    [Fact]
    public void PartialOrInconsistentGeometryNeverUsesLegacy()
    {
        var p=StandardNominal();
        p.InnerCornerRadiusMm=0; Assert.Throws<ArgumentException>(()=>p.GetAreaMm2());
        Assert.False(MemberEndCutGeometry.TrySupport(p,1,1,out _,out _));
        p.InnerCornerRadiusMm=4; Assert.Throws<ArgumentException>(()=>p.GetAreaMm2());
        p.InnerCornerRadiusMm=5;p.Shape=SectionShapeType.Channel;Assert.Throws<ArgumentException>(()=>p.GetAreaMm2());
        p=StandardNominal();p.Tf=4;Assert.Throws<ArgumentException>(()=>p.GetAreaMm2());
        p=StandardNominal();p.OuterCornerRadiusMm=p.InnerCornerRadiusMm=0;Assert.Equal(1400,p.GetAreaMm2(),9);
    }
    [Fact]
    public void CsvAndXlsxPreserveRadiusAndOldCacheCannotOverwrite()
    {
        var p=StandardNominal();var map=new Dictionary<SectionShapeType,List<SectionProfile>>{{SectionShapeType.RectTube,new List<SectionProfile>{p}}};
        var svc=typeof(SectionCatalogService);const BindingFlags bf=BindingFlags.NonPublic|BindingFlags.Static;
        string file=Path.GetTempFileName();
        try
        {
            svc.GetMethod("ExportTablesToCsv",bf).Invoke(null,new object[]{map,file});
            string[] rows=File.ReadAllLines(file);
            Assert.Equal(20,rows[0].Split(',').Length);
            var imported=new Dictionary<SectionShapeType,List<SectionProfile>>();
            var read=svc.GetMethod("ImportFromCsvLinesInto",bf);
            read.Invoke(null,new object[]{imported,rows});
            var copy=imported[SectionShapeType.RectTube].Single();
            Assert.Equal(10,copy.OuterCornerRadiusMm);Assert.Equal(5,copy.InnerCornerRadiusMm);
            var old=rows.Select(x=>string.Join(",",x.Split(',').Take(18))).ToArray();
            read.Invoke(null,new object[]{imported,old});Assert.True(imported[SectionShapeType.RectTube].Single().HasRoundedTube);
            string xml=(string)svc.GetMethod("BuildSectionSheetXml",bf).Invoke(null,new object[]{map[SectionShapeType.RectTube]});
            Assert.Contains("<c r=\"S2\"><v>10</v></c>",xml);Assert.Contains("<c r=\"T2\"><v>5</v></c>",xml);
        }
        finally{File.Delete(file);}
    }
}

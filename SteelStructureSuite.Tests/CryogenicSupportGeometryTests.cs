using System;
using System.Linq;
using SteelStructureSuite.Domain.Engineering;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Services.Engineering;
using Xunit;

namespace SteelStructureSuite.Tests
{
    public class CryogenicSupportGeometryTests
    {
        [Theory]
        [InlineData(168.3,100,380,360,200,12,12)]
        [InlineData(273.0,120,460,480,240,12,16)]
        [InlineData(406.4,150,560,640,280,12,20)]
        [InlineData(219.1,140,350,350,200,12,16)]
        [InlineData(60.3,40,300,180,100,10,12)]
        [InlineData(914.4,220,700,850,320,18,24)]
        public void ColdShoe_PreservesBoreHeightAndDimensions(double od,double insul,double l,double b,double h,double t,double m)
        {
            var g=new CryogenicSupportGeometry(od,insul,l,b,h,t,m);
            Assert.Equal(od/2,g.PipeRadius,8);
            Assert.Equal(h,g.CenterZ-g.PipeRadius,8);
            Assert.Equal(insul,g.InsulationRadius-g.PipeRadius,8);
            Assert.Equal(l,g.Length,8);
            Assert.Equal(b,g.BaseWidth,8);
            Assert.True(g.MinWebHeight>0);
            Assert.True(g.WebVolume>0);
            Assert.True(g.LugNetVolume>0);
            Assert.True(g.BandStation+g.BandWidth/2<g.Length/2);
            Assert.True(g.BoltY-g.HoleRadius>g.BandRadius);
            var bill=g.Bill("Q355B").ToList();
            Assert.Equal(7,bill.Count);
            Assert.All(bill,x=>Assert.True(x.Volume>0 && x.Count>0));
            Assert.Equal(4,bill.Single(x=>x.Role=="紧固螺栓副").Count);
            Assert.Equal(2,bill.Single(x=>x.Role.Contains("PIR")).Count);
        }

        [Theory]
        [InlineData(219.1,140,350,350,120,12,16)]
        [InlineData(219.1,140,50,350,200,12,16)]
        [InlineData(219.1,0,350,350,200,12,16)]
        public void ColdShoe_RejectsImpossibleEnvelope(double od,double insul,double l,double b,double h,double t,double m)
        {
            Assert.Throws<ArgumentException>(()=>new CryogenicSupportGeometry(od,insul,l,b,h,t,m));
        }

        [Fact]
        public void DedicatedEngineering_BomUsesSharedGeometryAndNotFalseStandardCode()
        {
            var inp=new PipeSupportDesignInput{
                SupportType=ParametricStructureType.PipeCryogenicInsulatedSupport,
                PipeDnMm=200,PipeOuterDiaMm=219.1,InsulationThicknessMm=140,
                ShoeLengthMm=350,SupportHeightMm=200,PlateThicknessMm=12,
                BoltDiameterMm=16,BoltCount=4,OperatingTempC=-104,VerticalLoadKn=18};
            var res=PipeSupportEngineeringService.Execute(inp);
            Assert.StartsWith("CR-",res.SelectedModelCode);
            Assert.Equal(7,res.Parts.Count);
            Assert.True(res.TotalWeightKg>0);
        }
    }
}

using System;
using Xunit;
using SteelStructureSuite.Services.Dsl;
using System.Linq;
namespace SteelStructureSuite.Tests
{
    public class DslExplicitContourTests
    {
        const string One=@"{""dslVersion"":""1.0.0"",""structures"":[{""id"":""A"",""structureType"":""ProfileExtrusion"",""material"":""Explicit"",
        ""placement"":{""mode"":""world"",""origin"":[0,0,0]},
        ""profileExtrusion"":{""profile"":[[0,0],[100,0],[100,100],[0,100]],""profileBulges"":[0,0,1,0],
        ""holes"":[[50,50,20]],""axisX"":[1,0,0],""axisY"":[0,1,0],""direction"":[0,0,1],""lengthMm"":10,""role"":""plate""}}]}";
        [Fact]public void TrueCircularBoundaryAndHoleUsesAnalyticVolume()
        {
            var r=DslGeometryGate.DryRun(One,out var p);
            Assert.True(r.CanExecuteGeometry,string.Join("; ",r.Diagnostics.Select(x=>x.Message)));
            var op=Assert.IsType<CreateProfileExtrusionOp>(Assert.Single(p.Operations));
            Assert.Equal((10000+Math.PI*1250-Math.PI*100)*10,op.VolumeMm3,5);
            Assert.Equal(150,op.Bounds[1][1],6);
        }
        [Theory]
        [InlineData("[50,50,20]","[5,50,20]")]
        [InlineData("[50,50,20]","[50,151,20]")]
        [InlineData("[50,50,20]","[50,50,20],[55,50,20]")]
        [InlineData("[0,0,1,0]","[0,0,1.1,0]")]
        [InlineData("[100,0],[100,100]","[100,100],[100,0]")]
        public void InvalidContourRejected(string s,string t)=>Assert.False(DslGeometryGate.DryRun(One.Replace(s,t),out _).CanExecuteGeometry);
        [Fact] public void SourceTrimReferenceMustBeEarlierAndUnique()
        {
            const string two=@"{""id"":""B"",""structureType"":""ProfileExtrusion"",""material"":""Explicit"",""placement"":{""mode"":""world"",""origin"":[0,0,0]},
            ""profileExtrusion"":{""profile"":[[0,0],[30,0],[30,30],[0,30]],""axisX"":[1,0,0],""axisY"":[0,1,0],""direction"":[0,0,1],""lengthMm"":20,""role"":""plate"",""trimAgainst"":[""A""]}}";
            string both=One.Substring(0,One.Length-2)+","+two+"]}";
            Assert.True(DslGeometryGate.DryRun(both,out var p).CanExecuteGeometry);
            Assert.Equal(new[]{"A"},p.Operations.Last().DependsOn);
            Assert.False(DslGeometryGate.DryRun(both.Replace("\"trimAgainst\":[\"A\"]","\"trimAgainst\":[\"UNKNOWN\"]"),out _).CanExecuteGeometry);
        }
    }
}

// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Linq;
using Xunit;
using SteelStructureSuite.Services.Dsl;
namespace SteelStructureSuite.Tests
{
    public class DslFullTurnAnnularProfileTests
    {
        const string Source=@"{""dslVersion"":""1.0.0"",""structures"":[{""id"":""COLLAR"",""structureType"":""ProfileRevolution"",""material"":""Specified"",""placement"":{""mode"":""world"",""origin"":[0,0,0]},""profileRevolution"":{""axis"":[0,0,1],""radialDirection"":[1,0,0],""radiusMm"":1,""sweepDeg"":360,""profile"":[[5,0],[9,0],[11,2],[11,4],[5,4]],""role"":""plate""}}]}";
        [Theory]
        [InlineData("360")]
        [InlineData("-360")]
        public void FullTurnExplicitRosetteUsesTrueAnalyticRing(string sweep)
        {
            var r=DslGeometryGate.DryRun(Source.Replace("\"sweepDeg\":360","\"sweepDeg\":"+sweep),out var p);
            Assert.True(r.CanExecuteGeometry,string.Join(";",r.Diagnostics.Select(x=>x.Message)));
            Assert.False(r.CanExecute);
            var op=Assert.IsType<CreateProfileRevolutionOp>(Assert.Single(p.Operations));
            double expected=Math.PI*((144-36)*4-(144*2-(144+120+100)*2d/3));
            Assert.Equal(expected,op.VolumeMm3,6);
            Assert.Equal(-12d,op.Bounds[0][0],6);Assert.Equal(-12d,op.Bounds[0][1],6);
            Assert.Equal(12d,op.Bounds[1][0],6);Assert.Equal(12d,op.Bounds[1][1],6);
            Assert.Equal(0d,op.Bounds[0][2],6);Assert.Equal(4d,op.Bounds[1][2],6);
        }
        [Theory]
        [InlineData("359.9999")]
        [InlineData("360.001")]
        [InlineData("720")]
        [InlineData("0")]
        public void RejectFalseCloseOrNonzeroMultipleTurns(string sweep)=>Assert.False(DslGeometryGate.DryRun(Source.Replace("\"sweepDeg\":360","\"sweepDeg\":"+sweep),out _).CanExecuteGeometry);
        [Fact]
        public void RejectAxisCrossingAndFullTurnTube()
        {
            Assert.False(DslGeometryGate.DryRun(Source.Replace("[5,0]","[-1,0]"),out _).CanExecuteGeometry);
            string tube=Source.Replace("\"radiusMm\":1","\"radiusMm\":10").Replace("\"profile\":[[5,0],[9,0],[11,2],[11,4],[5,4]]","\"circularTube\":{\"outerDiameterMm\":4,\"wallThicknessMm\":1}");
            Assert.False(DslGeometryGate.DryRun(tube,out _).CanExecuteGeometry);
        }
    }
}

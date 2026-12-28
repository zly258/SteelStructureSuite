using Xunit;
using SteelStructureSuite.Services.Dsl;
using System;
using System.Linq;

namespace SteelStructureSuite.Tests
{
    public class DslProfileRevolutionTests
    {
        const string Arc=@"{""dslVersion"":""1.0.0"",""metadata"":{""units"":{""length"":""mm""}},""structures"":[
        {""id"":""BEND"",""structureType"":""ProfileRevolution"",""material"":""Specified"",""placement"":{""mode"":""world"",""origin"":[150,0,950]},
        ""profileRevolution"":{""axis"":[0,1,0],""radialDirection"":[-1,0,0],""radiusMm"":150,""sweepDeg"":90,
        ""circularTube"":{""outerDiameterMm"":48.3,""wallThicknessMm"":5},""role"":""member""}}]}";
        [Fact] public void TubeArcUsesActualRadiusAndHollowProfile()
        {
            var r=DslGeometryGate.DryRun(Arc,out var plan);
            Assert.True(r.CanExecuteGeometry,string.Join(";",r.Diagnostics.Select(x=>x.Message)));
            Assert.False(r.CanExecute);
            var op=Assert.IsType<CreateProfileRevolutionOp>(Assert.Single(plan.Operations));
            double expected=Math.PI*(24.15*24.15-19.15*19.15)*Math.PI/2*150;
            Assert.Equal(expected,op.VolumeMm3,6);
            Assert.Equal(-24.15,op.Bounds[0][0],6);Assert.Equal(950,op.Bounds[0][2],6);
            Assert.Equal(150,op.Bounds[1][0],6);Assert.Equal(1124.15,op.Bounds[1][2],6);
            Assert.False(DslEngineeringGate.DryRun(Arc,out _).CanExecute);
        }
        [Fact] public void SignedAngleAndShallowCamberNoMinimumDegreeClamping()
        {
            Assert.True(DslGeometryGate.DryRun(Arc.Replace("\"sweepDeg\":90","\"sweepDeg\":-90"),out var neg).CanExecuteGeometry);
            var op=Assert.IsType<CreateProfileRevolutionOp>(Assert.Single(neg.Operations));
            Assert.Equal(775.85,op.Bounds[0][2],6);
            Assert.True(DslGeometryGate.DryRun(Arc.Replace("\"sweepDeg\":90","\"sweepDeg\":0.50289").Replace("\"radiusMm\":150","\"radiusMm\":2077100"),out var shallow).CanExecuteGeometry);
            var a=Assert.IsType<CreateProfileRevolutionOp>(Assert.Single(shallow.Operations));
            Assert.Equal(0.50289,a.Source.ProfileRevolution.SweepDeg);
        }
        [Theory]
        [InlineData("\"wallThicknessMm\":5","\"wallThicknessMm\":30")]
        [InlineData("\"radiusMm\":150","\"radiusMm\":20")]
        [InlineData("\"axis\":[0,1,0]","\"axis\":[-1,0,0]")]
        [InlineData("\"sweepDeg\":90","\"sweepDeg\":0")]
        public void InvalidArcRejected(string a,string b)=>Assert.False(DslGeometryGate.DryRun(Arc.Replace(a,b),out _).CanExecuteGeometry);
        [Fact] public void MixedIndependentStockAndArcStillRequiresRealSection()
        {
            string other=@"{""id"":""COL"",""structureType"":""SteelColumn"",""placement"":{""mode"":""world"",""origin"":[0,0,0]},""geometry"":{""height"":900},""sections"":{""columnSection"":""HW200x200x8x12""},""options"":{""baseType"":""None""}}";
            string mixed=Arc.Substring(0,Arc.Length-2)+","+other+"]}";
            Assert.True(DslGeometryGate.DryRun(mixed,out var p).CanExecuteGeometry);
            Assert.Equal(2,p.Operations.Count);
            Assert.False(DslGeometryGate.DryRun(mixed.Replace("HW200x200x8x12","INVALID"),out _).CanExecuteGeometry);
        }
    }
}

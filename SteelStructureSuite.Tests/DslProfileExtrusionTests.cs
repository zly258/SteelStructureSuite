using Xunit;
using SteelStructureSuite.Services.Dsl;
using System;
using System.Linq;

namespace SteelStructureSuite.Tests
{
    public class DslProfileExtrusionTests
    {
        const string Dsl = @"{""dslVersion"":""1.0.0"",""metadata"":{""units"":{""length"":""mm""}},
        ""structures"":[{""id"":""explicit1"",""structureType"":""ProfileExtrusion"",""material"":""Source grade"",
        ""placement"":{""mode"":""world"",""origin"":[10,20,30]},
        ""profileExtrusion"":{""profile"":[[0,0],[40,0],[40,20],[0,20]],""axisX"":[1,0,0],""axisY"":[0,1,0],""direction"":[0.6,0,0.8],""lengthMm"":100,""role"":""plate""}}]}";
        [Fact] public void SlantExtrusionHasTrueDirectionalVolumeBounds()
        {
            var r=DslGeometryGate.DryRun(Dsl,out var plan);
            Assert.True(r.CanExecuteGeometry,string.Join(";",r.Diagnostics.Select(x=>x.Message)));
            Assert.False(r.CanExecute);Assert.True(plan.GeometryOnlyUnreviewed);
            var op=Assert.IsType<CreateProfileExtrusionOp>(Assert.Single(plan.Operations));
            Assert.Equal(64000,op.VolumeMm3,6);
            Assert.Equal(new double[]{10,20,30},op.Bounds[0]);
            Assert.Equal(new double[]{110,40,110},op.Bounds[1]);
            var edited=DslGeometryGate.DryRun(Dsl.Replace("\"lengthMm\":100","\"lengthMm\":200"),out var bigger);
            Assert.True(edited.CanExecuteGeometry);
            Assert.Equal(128000,Assert.IsType<CreateProfileExtrusionOp>(Assert.Single(bigger.Operations)).VolumeMm3,6);
            Assert.False(DslEngineeringGate.DryRun(Dsl,out _).CanExecute);
        }
        [Theory]
        [InlineData("\"lengthMm\":100","\"lengthMm\":0")]
        [InlineData("[0.6,0,0.8]","[1,0,0]")]
        [InlineData("[1,0,0],\"axisY\":[0,1,0]","[1,0,0],\"axisY\":[1,0,0]")]
        [InlineData("[40,0],[40,20]","[40,20],[40,0]")]
        [InlineData("\"role\":\"plate\"","\"role\":\"plate\",\"unknown\":1")]
        [InlineData("\"length\":\"mm\"","\"length\":\"in\"")]
        public void InvalidDataIsRejected(string from,string to)
        {
            Assert.False(DslGeometryGate.DryRun(Dsl.Replace(from,to),out _).CanExecuteGeometry);
        }
    }
}

using System;
using System.Linq;
using SteelStructureSuite.Services.Dsl;
using Xunit;

namespace SteelStructureSuite.Tests
{
    public class DslEllipsoidalHeadTests
    {
        const string Standard2To1Horizontal = @"{""dslVersion"":""1.0.0"",""metadata"":{""units"":{""length"":""mm""}},""structures"":[
        {""id"":""HEAD_L"",""structureType"":""EllipsoidalHead"",""material"":""Q345R"",""placement"":{""mode"":""world"",""origin"":[0,0,0]},
        ""ellipsoidalHead"":{""outerDiameterMm"":2600,""riseMm"":650,""wallThicknessMm"":10,""straightFlangeMm"":40,""axis"":[1,0,0],""role"":""plate""}}]}";

        [Fact]
        public void Standard2To1HorizontalHead_AnalyticVolumeAndBounds()
        {
            var r = DslGeometryGate.DryRun(Standard2To1Horizontal, out var plan);
            Assert.True(r.CanExecuteGeometry, string.Join(";", r.Diagnostics.Select(x => x.Message)));
            Assert.False(r.CanExecute);
            var op = Assert.IsType<CreateEllipsoidalHeadOp>(Assert.Single(plan.Operations));

            double ao = 1300, bo = 650, ai = 1290, bi = 640, h1 = 40;
            double expected = (2.0 / 3.0) * Math.PI * (ao * ao * bo - ai * ai * bi) + Math.PI * (ao * ao - ai * ai) * h1;
            Assert.Equal(expected, op.VolumeMm3, 4);
            Assert.Equal(-40, op.Bounds[0][0], 6);
            Assert.Equal(650, op.Bounds[1][0], 6);
            Assert.Equal(-1300, op.Bounds[0][1], 6);
            Assert.Equal(1300, op.Bounds[1][1], 6);
            Assert.Equal(-1300, op.Bounds[0][2], 6);
            Assert.Equal(1300, op.Bounds[1][2], 6);
            Assert.False(DslEngineeringGate.DryRun(Standard2To1Horizontal, out _).CanExecute);
        }

        [Fact]
        public void TiltedAxisAndProlateHead_PassDryRun()
        {
            double inv = 1.0 / Math.Sqrt(3.0);
            string json = $@"{{""dslVersion"":""1.0.0"",""metadata"":{{""units"":{{""length"":""mm""}}}},""structures"":[
            {{""id"":""HEAD_T"",""structureType"":""EllipsoidalHead"",""material"":""Q345R"",""placement"":{{""mode"":""world"",""origin"":[100,200,300]}},
            ""ellipsoidalHead"":{{""outerDiameterMm"":1000,""riseMm"":800,""wallThicknessMm"":8,""straightFlangeMm"":0,""axis"":[{inv:R},{inv:R},{inv:R}],""role"":""plate""}}}}]}}";
            var r = DslGeometryGate.DryRun(json, out var plan);
            Assert.True(r.CanExecuteGeometry, string.Join(";", r.Diagnostics.Select(x => x.Message)));
            var op = Assert.IsType<CreateEllipsoidalHeadOp>(Assert.Single(plan.Operations));
            double ao = 500, bo = 800, ai = 492, bi = 792;
            Assert.Equal((2.0 / 3.0) * Math.PI * (ao * ao * bo - ai * ai * bi), op.VolumeMm3, 4);
            Assert.True(op.Bounds[1][0] > 100 && op.Bounds[0][0] < 100);
        }

        [Theory]
        [InlineData("\"wallThicknessMm\":10", "\"wallThicknessMm\":700")]
        [InlineData("\"axis\":[1,0,0]", "\"axis\":[1,1,0]")]
        [InlineData("\"outerDiameterMm\":2600", "\"outerDiameterMm\":5")]
        [InlineData("\"role\":\"plate\"", "\"role\":\"\"")]
        public void InvalidHead_Rejected(string a, string b)
            => Assert.False(DslGeometryGate.DryRun(Standard2To1Horizontal.Replace(a, b), out _).CanExecuteGeometry);

        [Fact]
        public void ProfileRevolution_CurveSegments_EllipseArcAndLine_PassDryRun()
        {
            const string curved = @"{""dslVersion"":""1.0.0"",""metadata"":{""units"":{""length"":""mm""}},""structures"":[
            {""id"":""REV_HEAD"",""structureType"":""ProfileRevolution"",""material"":""Q345R"",""placement"":{""mode"":""world"",""origin"":[0,0,0]},
            ""profileRevolution"":{""axis"":[0,0,1],""radialDirection"":[1,0,0],""radiusMm"":0.0001,""sweepDeg"":360,""role"":""plate"",
            ""curveSegments"":[
                {""type"":""ellipseArc"",""center"":[0,0],""semiAxisR"":500,""semiAxisZ"":250,""startAngleDeg"":0,""endAngleDeg"":90},
                {""type"":""line"",""start"":[0,250],""end"":[0,242]},
                {""type"":""ellipseArc"",""center"":[0,0],""semiAxisR"":492,""semiAxisZ"":242,""startAngleDeg"":90,""endAngleDeg"":0},
                {""type"":""line"",""start"":[492,0],""end"":[500,0]}
            ]}}]}";
            var r = DslGeometryGate.DryRun(curved, out var plan);
            Assert.True(r.CanExecuteGeometry, string.Join(";", r.Diagnostics.Select(x => x.Message)));
            var op = Assert.IsType<CreateProfileRevolutionOp>(Assert.Single(plan.Operations));
            Assert.True(op.IsCurvedProfile);
            Assert.True(op.TouchesRevolutionAxis);
            double expected = (2.0 / 3.0) * Math.PI * (500.0 * 500.0 * 250.0 - 492.0 * 492.0 * 242.0);
            Assert.InRange(op.VolumeMm3, expected * 0.99, expected * 1.01);
        }
    }
}

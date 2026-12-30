using SteelStructureSuite.Domain.Dsl;
using System;
using System.IO;
using System.Linq;
using SteelStructureSuite.Services.Dsl;
using SteelStructureSuite.Services.Drawing;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Connection;
using Xunit;

namespace SteelStructureSuite.Tests
{
    public sealed class DslGeometryGateTests
    {
        private const string Rod = "{\"dslVersion\":\"1.0.0\",\"structures\":[{\"id\":\"R\",\"structureType\":\"LinearSteelMember\",\"placement\":{\"mode\":\"world\",\"origin\":[0,0,0]},\"geometry\":{\"span\":70},\"sections\":{\"columnSection\":\"D16\"},\"options\":{\"baseType\":\"None\"}}]}";
        [Theory]
        [InlineData(19.05, true)]
        [InlineData(1, true)]
        [InlineData(0.5, false)]
        public void GeometryGate_PreservesExplicitShortVerticalStock(double height, bool expected)
        {
            string json=Rod.Replace("LinearSteelMember","SteelColumn").Replace("\"span\":70","\"height\":"+height.ToString(System.Globalization.CultureInfo.InvariantCulture));
            var report=DslGeometryGate.DryRun(json,out var plan);
            Assert.Equal(expected,report.CanExecuteGeometry);
            if(expected) Assert.Equal(height,Assert.IsType<CreateStructureOp>(Assert.Single(plan.Operations)).BuildSpec.Height);
        }

        [Theory]
        [InlineData(-1450.5, 2492.0, 5250.75, 42.5)]
        [InlineData(8000, -9900, -500, -90.0)]
        [InlineData(0, 0, 0, 0)]
        public void GeometryGate_PreservesAbsoluteWorldPlacementAndDirection(double x, double y, double z, double angle)
        {
            string placement = string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "\"origin\":[{0},{1},{2}],\"rotationDeg\":{3}", x, y, z, angle);
            var report = DslGeometryGate.DryRun(Rod.Replace("\"origin\":[0,0,0]", placement), out var plan);
            Assert.True(report.CanExecuteGeometry, string.Join(";", report.Diagnostics.Select(d => d.Message)));
            var origin = Assert.IsType<CreateStructureOp>(Assert.Single(plan.Operations)).BuildSpec.Origin;
            Assert.Equal(x, origin.X);
            Assert.Equal(y, origin.Y);
            Assert.Equal(z, origin.Z);
            Assert.Equal(angle * Math.PI / 180.0, origin.RotationRad, 8);
        }

        [Fact]
        public void GeometryGate_NeverMakesEngineeredApprovalOrDefaultLoads()
        {
            var r=DslGeometryGate.DryRun(Rod,out var p);
            Assert.True(r.CanExecuteGeometry,string.Join(";",r.Diagnostics.Select(x=>x.Message)));
            Assert.False(r.CanExecute);
            Assert.Equal("NotEvaluated",r.EngineeringReviewStatus);
            Assert.Equal(0,r.FailCount);
            Assert.True(p.GeometryOnlyUnreviewed);
            Assert.Equal("strict",p.Policy.Mode);
            var op=Assert.IsType<CreateStructureOp>(Assert.Single(p.Operations));
            Assert.Equal(70,op.BuildSpec.Span);
            Assert.Null(op.EngineeringInput);
            Assert.Equal("UNSPECIFIED",op.BuildSpec.Material);
            Assert.Throws<InvalidOperationException>(()=>DslEngineeringGate.Evaluate(p));
            var strictBefore = DslEngineeringGate.DryRun(Rod,out var strictPlanBefore);
            Assert.True(strictPlanBefore!=null);
            Assert.False(strictPlanBefore.GeometryOnlyUnreviewed);
            Assert.NotNull(Assert.IsType<CreateStructureOp>(Assert.Single(strictPlanBefore.Operations)).EngineeringInput);
            var again = DslEngineeringGate.DryRun(Rod,out _);
            Assert.Equal(strictBefore.FailCount,again.FailCount);
            Assert.Equal(strictBefore.CanExecute,again.CanExecute);
            var trace=DslTraceSerializer.BuildTraceRecord(p,new DslExecutionSymbolTable(),Rod);
            Assert.Equal("NotEvaluated",DslTraceSerializer.ParseNodRows(DslTraceSerializer.FormatNodRows(trace)).EngineeringReviewStatus);
        }

        [Fact]
        public void GeometryMarkerSurvivesCloneAndPreventsMixedDrawingReuse()
        {
            var p=new SteelStructureParams { StructureType=ParametricStructureType.LinearSteelMember, GeometryOnlyUnreviewed=true };
            var copy=p.Clone();
            Assert.True(copy.GeometryOnlyUnreviewed);
            var reviewed=p.Clone(); reviewed.GeometryOnlyUnreviewed=false;
            Assert.NotEqual(BatchDrawingPlan.SignatureOf(p),BatchDrawingPlan.SignatureOf(reviewed));
            Assert.Equal(2,BatchDrawingPlan.Build(new[]{p,reviewed}).SheetCount);
            copy.EndCutYawDeg=45;
            Assert.NotEqual(BatchDrawingPlan.SignatureOf(p),BatchDrawingPlan.SignatureOf(copy));
        }

        [Fact]
        public void BatchDrawingSignatureSeparatesPlateHolesAndThickness()
        {
            var p=new SteelStructureParams{StructureType=ParametricStructureType.SteelPlate,
                PlateThickness=8, PlateContourSerialized="0,0;100,0;100,80;0,80|C:20,20,12"};
            var q=p.Clone();q.PlateContourSerialized="0,0;100,0;100,80;0,80|C:60,20,12";
            var t=p.Clone();t.PlateThickness=10;
            Assert.Equal(3,BatchDrawingPlan.Build(new[]{p,q,t}).SheetCount);
            Assert.Equal(1,BatchDrawingPlan.Build(new[]{p,p.Clone()}).SheetCount);
        }
        [Fact]
        public void CompactArcsAndPitchedHolesPreserveGeometryAndRejectBadRows()
        {
            string arc="A:0,0,106.35,-45,270;A:0,0,100,225,-270";
            Assert.True(DslSemanticValidator.TryGetSimplePlateOutline(arc,out var w,out var h));
            Assert.InRange(w,212.5,212.71);
            Assert.InRange(h,181.5,212.71);
            string row="0,0;63.5,0;63.5,6337.3;0,6337.3|R:31.75,203.2,22.225,0,304.8,21";
            Assert.True(DslSemanticValidator.TryGetSimplePlateOutline(row,out _,out _));
            Assert.True(PlateContourHoles.TryRead(row,out var holes));
            Assert.Equal(21,holes.Count);
            Assert.Equal(6299.2,holes[20][1],5);
            Assert.False(PlateContourHoles.TryRead("0,0;100,0;100,100;0,100|R:30,30,10,0,0,2",out _));
            Assert.False(DslSemanticValidator.TryGetSimplePlateOutline("A:0,0,106.35,0,360;A:0,0,100,225,-270",out _,out _));
        }
        [Fact]
        public void BentPlateFaceMachiningAndArcHaveExplicitGeometryContract()
        {
            const string raw="0,0;0,100;100,100|F:1,50,25,10,18,0";
            Assert.True(PlateContourHoles.TryPathFootprint(raw,8,out var outline));
            Assert.Equal(6,outline.Count);
            Assert.True(PlateContourHoles.TryReadFaceHoles(raw,8,50,out var faces));
            Assert.Single(faces);
            Assert.False(PlateContourHoles.TryReadFaceHoles("0,0;0,100;100,100|F:1,4,25,10,18,0",8,50,out _));
            Assert.False(PlateContourHoles.TryReadFaceHoles("A:0,0,100,-45,270|F:1,50,25,10,18,0",8,50,out _));
            Assert.True(PlateContourHoles.TryPathFootprint("A:0,0,100,-45,270",6,out _));
            Assert.True(PlateContourHoles.TryPathLength("A:0,0,100,-45,270",out double developed));
            Assert.Equal(150*Math.PI,developed,8);
            Assert.True(PlateContourHoles.TryPathFootprint("XZ:0,0;0,100;100,100",8,out _));
            Assert.True(PlateContourHoles.TryRead("0,0;100,0;100,100;0,100|S:50,50,10,18,0",out var slots));
            Assert.Equal(Math.PI*25+80,PlateContourHoles.HoleArea(Assert.Single(slots)),6);
            Assert.False(PlateContourHoles.TryRead("0,0;100,0;100,100;0,100|S:95,50,10,18,0",out _));
        }
        [Theory]
        [InlineData("\"span\":70","\"span\":49")]
        [InlineData("\"span\":70","\"span\":70,\"span\":90")]
        [InlineData("\"span\":70","\"span\":70,\"fakeLength\":1")]
        [InlineData("\"span\":70","")]
        [InlineData("\"columnSection\":\"D16\"","\"columnSection\":\"NONEXISTENT\"")]
        [InlineData("\"baseType\":\"None\"","\"baseType\":\"None\",\"plateBoltEnabled\":true")]
        [InlineData("\"baseType\":\"None\"","\"baseType\":\"None\",\"plateHoleByGuess\":8")]
        [InlineData("\"origin\":[0,0,0]","\"origin\":[0,0]")]
        [InlineData("LinearSteelMember","UnknownStructureType")]
        public void GeometryGate_RejectsUnsupportedOrImplicitGeometry(string from,string to)
        {
            var r=DslGeometryGate.DryRun(Rod.Replace(from,to),out var plan);
            Assert.False(r.CanExecuteGeometry);
            Assert.False(r.CanExecute);
            Assert.Null(plan);
            Assert.True(r.FailCount>0);
        }

        [Fact]
        public void GeometryGate_RegisteredNativeTypeEmitsUnreviewedWarningWithoutApproval()
        {
            var r=DslGeometryGate.DryRun(Rod.Replace("LinearSteelMember","PortalFrame"),out var plan);
            Assert.True(r.CanExecuteGeometry,string.Join(";",r.Diagnostics.Select(d=>d.Message)));
            Assert.False(r.CanExecute);
            Assert.Equal("NotEvaluated",r.EngineeringReviewStatus);
            Assert.NotNull(plan);
            Assert.True(plan.GeometryOnlyUnreviewed);
            Assert.Contains(r.Diagnostics,d=>d.Code=="DSL-GEOM-NATIVE-UNREVIEWED"&&d.Severity==CheckSeverity.Warning);
        }

        [Theory]
        [InlineData("Vertical")]
        [InlineData("Flat90")]
        [InlineData("Vertical180")]
        [InlineData("Flat270")]
        public void GeometryGate_PreservesIndependentMemberOrientationAndAlignment(string orientation)
        {
            string raw = Rod.Replace("\"baseType\":\"None\"", "\"baseType\":\"None\",\"sectionOrientation\":\"" + orientation + "\",\"sectionAlign\":\"Top\",\"planAlign\":\"Left\"");
            var gate = DslGeometryGate.DryRun(raw, out var plan);
            Assert.True(gate.CanExecuteGeometry);
            var spec = Assert.IsType<CreateStructureOp>(Assert.Single(plan.Operations)).BuildSpec;
            Assert.Equal(orientation, spec.SectionOrientation);
            Assert.Equal("Top", spec.SectionAlign);
            Assert.Equal("Left", spec.PlanAlign);
        }

        [Theory]
        [InlineData(27.5)]
        [InlineData(-63.25)]
        [InlineData(0.0)]
        public void ArbitraryRollSurvivesGeometryGateIrCloneAndRoundTrip(double angle)
        {
            string raw=Rod.Replace("\"baseType\":\"None\"", "\"baseType\":\"None\",\"sectionRollDeg\":"+angle.ToString(System.Globalization.CultureInfo.InvariantCulture));
            var gate=DslGeometryGate.DryRun(raw,out var plan);
            Assert.True(gate.CanExecuteGeometry);
            Assert.Equal(angle,Assert.IsType<CreateStructureOp>(Assert.Single(plan.Operations)).BuildSpec.SectionRollDeg);
            if(Math.Abs(angle)>1e-9)
            {
                var engineering=DslEngineeringGate.DryRun(raw,out _);
                Assert.False(engineering.CanExecute);
                Assert.Contains(engineering.NodeResults.SelectMany(n=>n.Findings),f=>f.FindingId=="ROLL-REVIEW-001");
            }
            var parsed=DslDocumentParser.Parse(raw);
            Assert.True(DslRoundTripVerifier.Verify(parsed.Document).IsLossless);
            var p=new SteelStructureParams{StructureType=ParametricStructureType.LinearSteelMember,SectionRollDeg=angle};
            Assert.True(p.HasValidExplicitSectionRoll());
            Assert.Equal(angle,p.Clone().SectionRollDeg);
            var dst=new SteelStructureParams();dst.CopyFrom(p);Assert.Equal(angle,dst.SectionRollDeg);
            dst.PlanAlign=PlanBaselineAlignment.Right;Assert.False(dst.HasValidExplicitSectionRoll());
        }
        [Fact]
        public void ColumnRollAndEndCutRetainLocalFrame()
        {
            string raw=Rod.Replace("LinearSteelMember","SteelColumn").Replace("\"span\":70","\"height\":1000")
                .Replace("D16","L75x50x6").Replace("\"baseType\":\"None\"","\"baseType\":\"None\",\"sectionRollDeg\":45,\"startCutYawDeg\":30");
            Assert.True(DslGeometryGate.DryRun(raw,out var plan).CanExecuteGeometry);
            var spec=Assert.IsType<CreateStructureOp>(Assert.Single(plan.Operations)).BuildSpec;
            Assert.Equal(45,spec.SectionRollDeg);Assert.Equal(30,spec.StartCutYawDeg);
            Assert.True(DslRoundTripVerifier.Verify(DslDocumentParser.Parse(raw).Document).IsLossless);
        }
        [Theory]
        [InlineData("\"sectionRollDeg\":361")]
        [InlineData("\"sectionRollDeg\":-361")]
        [InlineData("\"sectionRollDeg\":30,\"sectionOrientation\":\"Flat90\"")]
        [InlineData("\"sectionRollDeg\":30,\"sectionAlign\":\"Top\"")]
        public void ArbitraryRollRejectsInvalidOrConflictingFields(string extra)
        {
            string raw=Rod.Replace("\"baseType\":\"None\"", "\"baseType\":\"None\","+extra);
            Assert.False(DslGeometryGate.DryRun(raw,out _).CanExecuteGeometry);
            Assert.False(DslEngineeringGate.DryRun(raw,out _).CanExecute);
        }

        [Theory]
        [InlineData("sectionOrientation", "NotAnOrientation")]
        [InlineData("sectionOrientation", "1")]
        [InlineData("sectionAlign", "Invalid")]
        [InlineData("planAlign", "Invalid")]
        public void NativeGate_RejectsInvalidPlacementEnumInsteadOfFallingBack(string field, string value)
        {
            string raw = Rod.Replace("\"baseType\":\"None\"", "\"baseType\":\"None\",\"" + field + "\":\"" + value + "\"");
            Assert.False(DslGeometryGate.DryRun(raw, out _).CanExecuteGeometry);
            Assert.False(DslEngineeringGate.DryRun(raw, out _).CanExecute);
        }

        [Fact]
        public void GeometryReferenceDoesNotHydrateMissingEngineeringLoads()
        {
            string raw=Rod.Replace("\"dslVersion\":\"1.0.0\"","\"dslVersion\":\"1.0.0\",\"metadata\":{\"tags\":[\"geometry-reference\"]}");
            foreach(var input in new[]{raw,raw.Replace("\"id\":\"R\"","\"id\":\"R\",\"engineering\":{\"uniformLoadKnPerM\":0}")})
            {
                var strict=DslEngineeringGate.DryRun(input,out var plan);
                Assert.Null(plan);Assert.False(strict.CanExecute);Assert.Equal("NotEvaluated",strict.EngineeringReviewStatus);
                Assert.Contains(strict.Diagnostics,d=>d.Code=="DSL-ENGINEERING-INPUT-MISSING");
            }
            Assert.True(DslGeometryGate.DryRun(raw,out var geometry).CanExecuteGeometry);
            Assert.All(geometry.Operations.OfType<CreateStructureOp>(),o=>Assert.Null(o.EngineeringInput));
        }

        [Fact]
        public void GeometryGate_SectionKeyMisplacedInBeamSection_ExplainsColumnSection()
        {
            string raw = Rod.Replace("\"columnSection\":\"D16\"", "\"beamSection\":\"D16\"");
            var report = DslGeometryGate.DryRun(raw, out _);
            Assert.False(report.CanExecuteGeometry);
            Assert.Contains(report.Diagnostics, d => d.Code == "DSL-GEOM-001" &&
                d.Path == "$.structures[0].sections.columnSection" &&
                d.Message.Contains("columnSection") && d.Message.Contains("beamSection"));
        }

        [Fact]
        public void GeometryGate_RejectsWeakPolicy()
        {
            var raw=Rod.Replace("\"structures\"","\"validationPolicy\":{\"mode\":\"warn\",\"allowSectionFallback\":true},\"structures\"");
            Assert.False(DslGeometryGate.DryRun(raw,out _).CanExecuteGeometry);
        }

        [Theory]
        [InlineData("\"dslVersion\":\"1.0.0\"", "\"dslVersion\":\"1.0.0\",\"fakeRoot\":1")]
        [InlineData("\"id\":\"R\"", "\"id\":\"R\",\"unknownField\":1")]
        [InlineData("\"baseType\":\"None\"", "\"baseType\":\"None\",\"bogusOption\":1")]
        [InlineData("\"origin\":[0,0,0]", "\"origin\":[0,0,0],\"hostRef\":\"X\"")]
        public void Parser_RejectsUnknownOrIncompatibleFieldsWithStrictSchema(string from, string to)
        {
            string raw = Rod.Replace(from, to);
            var parse = DslDocumentParser.Parse(raw);
            Assert.False(parse.IsSuccess);
            Assert.Contains(parse.Diagnostics, d => d.Code == "DSL-SCHEMA-001" && d.Severity == CheckSeverity.Fail);
            Assert.False(DslGeometryGate.DryRun(raw, out _).CanExecuteGeometry);
        }

        [Fact]
        public void Parser_AcceptsLegacyAxisGridNameAndLabelMode()
        {
            const string raw = @"{""dslVersion"":""1.0.0"",""axisGrids"":[{
              ""id"":""G1"",""name"":""主轴网"",""mode"":""TwoDimensional"",""origin"":[0,0,0],
              ""xAxis"":{""labelMode"":""Numeric"",""startNumber"":1,""spacings"":[6000]},
              ""yAxis"":{""labelMode"":""Alphabetic"",""startLetter"":""A"",""spacings"":[6000]},
              ""levels"":[0]}],
              ""structures"":[{""id"":""R"",""structureType"":""LinearSteelMember"",
                ""placement"":{""mode"":""world"",""origin"":[0,0,0],""rotationDeg"":0},
                ""geometry"":{""span"":3000},""sections"":{""columnSection"":""D16""},""options"":{""baseType"":""None""}}]}";
            var parse = DslDocumentParser.Parse(raw);
            Assert.True(parse.IsSuccess, string.Join(";", parse.Diagnostics.Select(d => d.Message)));
            Assert.Equal("主轴网", parse.Document.AxisGrids[0].Name);
        }

        [Fact]
        public void GeometryGate_ExplicitGeometryWithAxisGridAndGroup_CompilesAllOperations()
        {
            const string json = @"{
              ""dslVersion"": ""1.0.0"",
              ""minSuiteVersion"": ""2.6.0"",
              ""axisGrids"": [{
                ""id"": ""GRID-PLATFORM"", ""name"": ""子轴网"",
                ""origin"": [0, 0, 0],
                ""xAxis"": { ""labelMode"": ""Numeric"", ""startNumber"": 1, ""spacings"": [2600, 6400] },
                ""yAxis"": { ""labelMode"": ""Alphabetic"", ""startLetter"": ""A"", ""spacings"": [4000, 2300] },
                ""levels"": [0, 4300]
              }],
              ""gridModelings"": [],
              ""structures"": [{
                ""id"": ""P1"", ""structureType"": ""ProfileExtrusion"", ""material"": ""Q235B"",
                ""placement"": { ""mode"": ""world"", ""origin"": [0, 0, 0], ""rotationDeg"": 0 },
                ""profileExtrusion"": {
                  ""profile"": [[-150,-150],[150,-150],[150,150],[-150,150]],
                  ""axisX"": [1,0,0], ""axisY"": [0,1,0], ""direction"": [0,0,1],
                  ""lengthMm"": 16, ""role"": ""plate"", ""sourceId"": ""P1""
                }
              }],
              ""connections"": [],
              ""assemblyGroups"": [{ ""groupName"": ""G-PLAT"", ""memberRefs"": [""P1""] }]
            }";
            var report = DslGeometryGate.DryRun(json, out var plan);
            Assert.True(report.CanExecuteGeometry, string.Join(";", report.Diagnostics.Select(d => d.Message)));
            Assert.NotNull(plan);
            Assert.Single(plan.Operations.OfType<CreateAxisGridOp>());
            Assert.Single(plan.Operations.OfType<CreateProfileExtrusionOp>());
            Assert.Single(plan.Operations.OfType<AssignAssemblyGroupOp>());
        }

        [Fact]
        public void GeometryGate_RoundingVectorDeviationIsNormalizedWithPassInfo()
        {
            const string json = @"{
              ""dslVersion"": ""1.0.0"",
              ""structures"": [{
                ""id"": ""P2"", ""structureType"": ""ProfileExtrusion"", ""material"": ""Q235B"",
                ""placement"": { ""mode"": ""world"", ""origin"": [0, 0, 0] },
                ""profileExtrusion"": {
                  ""profile"": [[-10,-10],[10,-10],[10,10],[-10,10]],
                  ""axisX"": [1.0001, 0, 0], ""axisY"": [0.00005, 1, 0], ""direction"": [0, 0, 0.99995],
                  ""lengthMm"": 100, ""role"": ""plate""
                }
              }]
            }";
            var report = DslGeometryGate.DryRun(json, out var plan);
            Assert.True(report.CanExecuteGeometry, string.Join(";", report.Diagnostics.Select(d => d.Message)));
            Assert.NotNull(plan);
            Assert.Contains(report.Diagnostics, d => d.Code == "DSL-GEOM-VECTOR-INFO" && d.Severity == CheckSeverity.Pass);

            const string collinear = @"{""dslVersion"":""1.0.0"",""structures"":[{
              ""id"":""P3"",""structureType"":""ProfileExtrusion"",""material"":""Q235B"",
              ""placement"":{""mode"":""world"",""origin"":[0,0,0]},
              ""profileExtrusion"":{""profile"":[[-10,-10],[10,-10],[10,10],[-10,10]],
                ""axisX"":[1,0,0],""axisY"":[1,0,0],""direction"":[0,0,1],""lengthMm"":100,""role"":""plate""}}]}";
            Assert.False(DslGeometryGate.DryRun(collinear, out _).CanExecuteGeometry);
        }

        private static string SharedFixturePath(string name)
        {
            string dir = AppContext.BaseDirectory;
            for (int i = 0; i < 8 && !string.IsNullOrEmpty(dir); i++)
            {
                string candidate = Path.Combine(dir, "skills", "steelstructure-dsl", "tests", "fixtures", name);
                if (File.Exists(candidate)) return candidate;
                dir = Path.GetDirectoryName(dir);
            }
            throw new FileNotFoundException("找不到共享测试夹具：" + name);
        }

        [Fact]
        public void SharedContractFixtures_ValidPassAndThreeRegressionsRejected()
        {
            string valid = File.ReadAllText(SharedFixturePath("valid_linear_member.dsl.json"));
            var validParse = DslDocumentParser.Parse(valid);
            Assert.True(validParse.IsSuccess, string.Join(";", validParse.Diagnostics.Select(d => d.Message)));
            Assert.True(DslGeometryGate.DryRun(valid, out _).CanExecuteGeometry);

            string decompose = File.ReadAllText(SharedFixturePath("forbidden_decompose_true.dsl.json"));
            var decomposeParse = DslDocumentParser.Parse(decompose);
            Assert.False(decomposeParse.IsSuccess);
            Assert.Contains(decomposeParse.Diagnostics, d => d.Code == "DSL-CONTRACT-001" &&
                d.Path == "$.structures[0].decomposeToMembers");
            Assert.False(DslGeometryGate.DryRun(decompose, out _).CanExecuteGeometry);

            string misplaced = File.ReadAllText(SharedFixturePath("misplaced_section_key.dsl.json"));
            var misplacedGate = DslGeometryGate.DryRun(misplaced, out _);
            Assert.False(misplacedGate.CanExecuteGeometry);
            Assert.Contains(misplacedGate.Diagnostics, d => d.Severity == CheckSeverity.Fail &&
                d.Path == "$.structures[0].sections.columnSection");

            string trd = File.ReadAllText(SharedFixturePath("trd_z_profile_self_intersect.dsl.json"));
            var trdGate = DslGeometryGate.DryRun(trd, out _);
            Assert.False(trdGate.CanExecuteGeometry);
            Assert.Contains(trdGate.Diagnostics, d => d.Severity == CheckSeverity.Fail &&
                d.Message.Contains("self-intersection"));
        }
    }
}

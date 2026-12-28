using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SteelStructureSuite.Domain.Dsl;
using SteelStructureSuite.Services.Dsl;
using Xunit;

namespace SteelStructureSuite.Tests
{
    public sealed class DslThroughBoltTests
    {
        const string Sample = """
        {"dslVersion":"1.0.0","structures":[
          {"id":"A","structureType":"LinearSteelMember","placement":{"mode":"world","origin":[0,0,0]},"geometry":{"span":360},"sections":{"columnSection":"L100x100x8"},"options":{"baseType":"None","memberMachining":"H,LegH,100,15,22;H,LegH,230,15,22"}},
          {"id":"P","structureType":"SteelPlate","placement":{"mode":"world","origin":[0,56,0]},"geometry":{"plateThicknessMm":12},"options":{"plateShapeMode":"Polygon","plateOrientation":"Vertical","plateContourSerialized":"30,-15;300,-15;300,45;30,45|C:100,15,22;230,15,22"}}
        ],"connections":[
          {"id":"B1","connectionType":"ThroughBolt","placement":{"mode":"world","origin":[100,46,15]},"members":{"mainRef":"A","secondaryRef":"P"},"detailing":{"boltDesignation":"M20","boltLengthMm":55,"washerBoreMm":22,"nutAcrossFlatsMm":32}},
          {"id":"B2","connectionType":"ThroughBolt","placement":{"mode":"world","origin":[230,46,15]},"members":{"mainRef":"A","secondaryRef":"P"},"detailing":{"boltDesignation":"M20","boltLengthMm":55,"washerBoreMm":22,"nutAcrossFlatsMm":32}}
        ]}
        """;

        [Fact] public void ExplicitThroughBoltIsGeometryOnlyAndPreservesRealBore()
        {
            var result=DslGeometryGate.DryRun(Sample,out var plan);
            Assert.True(result.CanExecuteGeometry,string.Join(";",result.Diagnostics.Select(d=>d.Message)));
            Assert.False(result.CanExecute);Assert.Equal("NotEvaluated",result.EngineeringReviewStatus);
            var bolts=plan.Operations.OfType<CreateThroughBoltOp>().ToArray();Assert.Equal(2,bolts.Length);
            foreach(var b in bolts)
            {
                Assert.Equal(8,b.MemberThickness);Assert.Equal(12,b.PlateThickness);
                Assert.Equal(22,b.MemberHole);Assert.Equal(22,b.PlateHole);
                Assert.Equal(new[]{0d,1d,0d},b.Axis);Assert.Equal(new[]{1d,0d,0d},b.HeadX);
                Assert.Equal(55,b.Length);Assert.Equal(20,b.Diameter);Assert.Equal(40,b.WasherOuter);
                Assert.Equal(4,b.WasherThickness);Assert.Equal(32,b.HeadAcrossFlats);
                Assert.Equal(13,b.HeadHeight);Assert.Equal(20,b.NutHeight);
            }
            Assert.All(plan.Operations.OfType<CreateStructureOp>(),s=>Assert.Null(s.EngineeringInput));
            var strict=DslEngineeringGate.DryRun(Sample,out _);Assert.False(strict.CanExecute);Assert.Equal("NotEvaluated",strict.EngineeringReviewStatus);
            var doc=DslDocumentParser.Parse(Sample).Document;
            var json=DslJsonCodec.SerializeWithDataContract(doc);
            var reread=DslDocumentParser.Parse(json).Document;
            Assert.Equal(55,reread.Connections[0].Detailing.BoltLengthMm);
            Assert.Equal(22,reread.Connections[0].Detailing.WasherBoreMm);
            Assert.Equal(32,reread.Connections[0].Detailing.NutAcrossFlatsMm);
            Assert.True(DslGeometryGate.DryRun(json,out _).CanExecuteGeometry);
        }

        [Theory]
        [InlineData("[100,46,15]","[100,45,15]")]
        [InlineData("[0,56,0]","[0,57,0]")]
        [InlineData("C:100,15,22","C:101,15,22")]
        [InlineData("C:100,15,22","C:100,15,24")]
        [InlineData("C:100,15,22","C:100,15,22;124,15,14")]
        [InlineData("\"boltLengthMm\":55","\"boltLengthMm\":47")]
        [InlineData("\"boltDesignation\":\"M20\"","\"boltDesignation\":\"M20T\"")]
        [InlineData("30,-15;300,-15;300,45;30,45","30,3;300,3;300,45;30,45")]
        [InlineData("H,LegH,100,15,22","S,LegH,100,15,22,25,0")]
        [InlineData("\"washerBoreMm\":22","\"washerBoreMm\":19")]
        [InlineData("\"members\":{\"mainRef\":\"A\"","\"loads\":{},\"members\":{\"mainRef\":\"A\"")]
        public void RejectsMisalignedGapWrongBoreUnsupportedGeometryOrLoad(string from,string to)
        {
            var result=DslGeometryGate.DryRun(Sample.Replace(from,to),out var plan);
            Assert.False(result.CanExecuteGeometry);Assert.Null(plan);
        }

        [Fact] public void IndependentFoldedPlateAndThroughBoltsCanCoexistButFoldIsNotFlatHost()
        {
            var d=DslDocumentParser.Parse(Sample).Document;
            const string fold = """
              {"dslVersion":"1.0.0","structures":[{"id":"F","structureType":"SteelPlate","placement":{"mode":"world","origin":[10000,10000,0],"rotationDeg":37},"geometry":{"height":220,"plateThicknessMm":6},"options":{"plateShapeMode":"PathExtruded","plateOrientation":"Vertical","planAlign":"Center","plateSurfaceType":"Plain","plateContourSerialized":"B90:12,25,-35,17|A:0,0;220,0;220,70;150,100;0,100|B:0,0;220,0;180,85;20,85|HA:50,50,16;170,40,20|HB:90,40,14"}}]}
            """;
            d.Structures.Add(DslDocumentParser.Parse(fold).Document.Structures.Single());
            var r=DslGeometryGate.DryRun(DslJsonCodec.SerializeDocument(d),out var plan);
            Assert.True(r.CanExecuteGeometry,string.Join(";",r.Diagnostics.Select(x=>x.Message)));
            Assert.Equal(3,plan.Operations.OfType<CreateStructureOp>().Count());
            Assert.Equal(2,plan.Operations.OfType<CreateThroughBoltOp>().Count());
            Assert.Equal("NotEvaluated",r.EngineeringReviewStatus);
            d.Connections[0].Members.SecondaryRef="F";
            Assert.False(DslGeometryGate.DryRun(DslJsonCodec.SerializeDocument(d),out _).CanExecuteGeometry);
        }

        [Fact] public void ExplicitProfilesAndOrdinaryThroughBoltHostsMayCoexist()
        {
            var d=DslDocumentParser.Parse(Sample).Document;
            const string explicitStock="""
              {"dslVersion":"1.0.0","structures":[{"id":"X","structureType":"ProfileExtrusion","material":"Q355B","placement":{"mode":"world","origin":[10000,10000,0]},"profileExtrusion":{"profile":[[0,0],[40,0],[40,20],[0,20]],"axisX":[1,0,0],"axisY":[0,1,0],"direction":[0,0,1],"lengthMm":10,"role":"plate"}}]}
              """;
            var x=DslDocumentParser.Parse(explicitStock).Document.Structures.Single();d.Structures.Add(x);
            var r=DslGeometryGate.DryRun(DslJsonCodec.SerializeDocument(d),out var plan);
            Assert.True(r.CanExecuteGeometry,string.Join(";",r.Diagnostics.Select(q=>q.Message)));
            Assert.Equal(new[]{"A","P","X","B1","B2"},plan.Operations.Select(o=>o.SourceNodeId));
            Assert.False(r.CanExecute);Assert.Equal("NotEvaluated",r.EngineeringReviewStatus);
            d.Connections[0].Members.SecondaryRef="X";
            Assert.False(DslGeometryGate.DryRun(DslJsonCodec.SerializeDocument(d),out _).CanExecuteGeometry);
            d.Structures=new List<DslStructureSpec>{x};
            Assert.False(DslGeometryGate.DryRun(DslJsonCodec.SerializeDocument(d),out _).CanExecuteGeometry);
        }

        [Fact] public void WorldRotationRemainsCoaxial()
        {
            var d=DslDocumentParser.Parse(Sample).Document;
            foreach(var s in d.Structures){s.Placement.RotationDeg=90;s.Placement.Origin=new List<double>{-s.Placement.Origin[1]+1000,s.Placement.Origin[0]-2000,s.Placement.Origin[2]+100};}
            foreach(var c in d.Connections){var p=c.Placement.Origin;c.Placement.Origin=new List<double>{-p[1]+1000,p[0]-2000,p[2]+100};}
            var r=DslGeometryGate.DryRun(DslJsonCodec.SerializeDocument(d),out var plan);
            Assert.True(r.CanExecuteGeometry,string.Join(";",r.Diagnostics.Select(x=>x.Message)));
            var bolt=plan.Operations.OfType<CreateThroughBoltOp>().First();Assert.Equal(-1,bolt.Axis[0],9);Assert.Equal(0,bolt.Axis[1],9);
            Assert.Equal(954,bolt.Center[0],8);
        }
    }
}

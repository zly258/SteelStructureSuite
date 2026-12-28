// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Linq;
using SteelStructureSuite.Domain.Dsl;
using SteelStructureSuite.Services.Dsl;
using Xunit;
namespace SteelStructureSuite.Tests
{
    public class DslCircularTubePathTests
    {
        private const string Source="{\"dslVersion\":\"1.0.0\",\"metadata\":{\"projectName\":\"Original synthetic continuous tube and cope regression\",\"units\":{\"length\":\"mm\",\"angle\":\"deg\"}},\"structures\":[{\"id\":\"R\",\"tag\":\"R\",\"structureType\":\"CircularTubePath\",\"material\":\"UNSPECIFIED\",\"placement\":{\"mode\":\"world\",\"origin\":[0,270,0]},\"circularTubePath\":{\"axisX\":[1,0,0],\"axisY\":[0,0,1],\"points\":[[120,680],[-80,680],[-80,1300],[1690,2775],[1690,2050],[1490,2050]],\"cornerRadiiMm\":[90,90,90,90],\"outerDiameterMm\":48.3,\"wallThicknessMm\":3.2,\"startCapMm\":3.2,\"endCapMm\":3.2,\"role\":\"rail\"}},{\"id\":\"POST\",\"tag\":\"POST\",\"structureType\":\"ProfileExtrusion\",\"material\":\"UNSPECIFIED\",\"placement\":{\"mode\":\"world\",\"origin\":[800,240,910]},\"profileExtrusion\":{\"role\":\"rail\",\"axisX\":[1,0,0],\"axisY\":[0,1,0],\"direction\":[0,0,1],\"profile\":[[0,0],[10,0],[10,60],[0,60]],\"lengthMm\":1177.5,\"clipPlanes\":[{\"point\":[805,270,2037.5],\"normal\":[0,0.7071067811865475,-0.7071067811865475]},{\"point\":[805,270,2037.5],\"normal\":[0,-0.7071067811865475,-0.7071067811865475]}],\"trimTubeOuterEnvelopeAgainst\":[\"R\"]}}]}";
        [Fact]
        public void GeometryOnlyPathHasAnalyticTangentSegmentsAndEarlierEnvelopeCope()
        {
            var gate=DslGeometryGate.DryRun(Source,out var plan);
            Assert.True(gate.CanExecuteGeometry,string.Join(";",gate.Diagnostics.Select(a=>a.Message)));
            Assert.Equal(2,plan.Operations.Count);
            var op=Assert.IsType<CreateCircularTubePathOp>(plan.Operations[0]);
            Assert.Equal(9,op.Segments.Count);
            Assert.Equal(3785.8953514842265,op.CenterlineLengthMm,7);
            Assert.Equal(1725329.362874718,op.VolumeMm3,5);
            var cope=Assert.IsType<CreateProfileExtrusionOp>(plan.Operations[1]);
            Assert.Equal("R",Assert.Single(cope.DependsOn));
            Assert.Equal("R",Assert.Single(cope.Spec.TrimTubeOuterEnvelopeAgainst));
            Assert.False(DslEngineeringGate.DryRun(Source,out _).CanExecute);
            Assert.True(DslRoundTripVerifier.Verify(DslDocumentParser.Parse(Source).Document).IsLossless);
        }
        [Fact]
        public void RejectsUnknownCutterInvalidBendAndUnstatedCaps()
        {
            Assert.False(DslGeometryGate.DryRun(Source.Replace("\"trimTubeOuterEnvelopeAgainst\":[\"R\"]","\"trimTubeOuterEnvelopeAgainst\":[\"OTHER\"]"),out _).CanExecuteGeometry);
            Assert.False(DslGeometryGate.DryRun(Source.Replace("[90,90,90,90]","[20,20,20,20]"),out _).CanExecuteGeometry);
            Assert.False(DslGeometryGate.DryRun(Source.Replace("\"startCapMm\":3.2,",""),out _).CanExecuteGeometry);
            Assert.False(DslGeometryGate.DryRun(Source.Replace("[[120,680],[-80,680],[-80,1300],[1690,2775],[1690,2050],[1490,2050]]","[[0,0],[500,0],[500,500],[0,500],[0,100],[600,100]]"),out _).CanExecuteGeometry);
        }
    }
}

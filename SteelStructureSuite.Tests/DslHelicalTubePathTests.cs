// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using SteelStructureSuite.Domain.Dsl;
using SteelStructureSuite.Services.Dsl;
using Xunit;
namespace SteelStructureSuite.Tests
{
 public class DslHelicalTubePathTests
 {
   const string Source = "{\"dslVersion\":\"1.0.0\",\"structures\":[{\"id\":\"R\",\"structureType\":\"CircularTubePath\",\"material\":\"UNSPECIFIED\",\"placement\":{\"mode\":\"world\",\"origin\":[0,0,0]},\"circularTubePath\":{\"axisX\":[1,0,0],\"axisY\":[0,1,0],\"helixRadiusMm\":350,\"helixRiseMm\":1200,\"helixSweepDeg\":180,\"outerDiameterMm\":38,\"wallThicknessMm\":3,\"startCapMm\":2,\"endCapMm\":2,\"role\":\"continuous helical tube\"}},{\"id\":\"P\",\"structureType\":\"ProfileExtrusion\",\"material\":\"UNSPECIFIED\",\"placement\":{\"mode\":\"world\",\"origin\":[0,350,300]},\"profileExtrusion\":{\"role\":\"cope stock\",\"axisX\":[1,0,0],\"axisY\":[0,1,0],\"direction\":[0,0,1],\"profile\":[[-2,-10],[2,-10],[2,10],[-2,10]],\"lengthMm\":300,\"trimTubeOuterEnvelopeAgainst\":[\"R\"]}}]}";
   [Fact] public void ExclusiveHelixVolumeGeometryGateAndActualCopeContract()
   {
     var g=DslGeometryGate.DryRun(Source,out var plan);
     Assert.True(g.CanExecuteGeometry,string.Join(";",g.Diagnostics.Select(x=>x.Message)));
     var op=Assert.IsType<CreateCircularTubePathOp>(plan.Operations[0]);
     double L=Math.Sqrt(350*350*Math.PI*Math.PI+1200*1200);
     Assert.Equal(L,op.CenterlineLengthMm,8);
     Assert.Equal(Math.PI*((19*19-16*16)*L+16*16*4),op.VolumeMm3,7);
     Assert.Empty(op.Segments);
     Assert.Equal("R",Assert.Single(Assert.IsType<CreateProfileExtrusionOp>(plan.Operations[1]).DependsOn));
     Assert.False(g.CanExecute);
     Assert.True(DslRoundTripVerifier.Verify(DslDocumentParser.Parse(Source).Document).IsLossless);
     var other=Source.Replace("\"helixSweepDeg\":180","\"helixSweepDeg\":-180");
     Assert.True(DslGeometryGate.DryRun(other,out _).CanExecuteGeometry);
   }
   [Fact] public void StrictRejectBadAndMixedModes()
   {
     foreach(var s in new[]{Source.Replace("\"helixRadiusMm\":350","\"helixRadiusMm\":19"),Source.Replace("\"helixRiseMm\":1200","\"helixRiseMm\":1"),
       Source.Replace("\"helixSweepDeg\":180","\"helixSweepDeg\":0"),Source.Replace("\"helixSweepDeg\":180","\"helixSweepDeg\":1090"),
       Source.Replace("\"helixSweepDeg\":180","\"helixSweepDeg\":180,\"points\":[[0,0],[1,1]]"),Source.Replace("\"helixRadiusMm\":350,",""),
       Source.Replace("\"wallThicknessMm\":3","\"wallThicknessMm\":20"),Source.Replace("\"startCapMm\":2","\"startCapMm\":-1")})
       Assert.False(DslGeometryGate.DryRun(s,out _).CanExecuteGeometry,s);
   }
   [Fact] public void ActualSidecarMaintainsExplicitHelixAndCopeRodStation()
   {
     var r=JsonNode.Parse("{\"version\":1,\"sourceSha256\":\"\",\"parameters\":[{\"name\":\"Rise\",\"type\":\"length\",\"defaultValue\":\"1200\",\"min\":1200,\"max\":1280}],\"bindings\":[{\"nodeId\":\"R\",\"target\":\"circularTubePath.helixRiseMm\",\"constant\":0,\"terms\":[{\"parameter\":\"Rise\",\"coefficient\":1}]},{\"nodeId\":\"P\",\"target\":\"profileExtrusion.lengthMm\",\"constant\":-300,\"terms\":[{\"parameter\":\"Rise\",\"coefficient\":0.5}]}],\"constraints\":[],\"contacts\":[[\"R\",\"P\"]]}");
     r["sourceSha256"]=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Source))).ToLowerInvariant();
     var edited=DslAssemblyParameters.Resolve(Source,r.ToJsonString(),new Dictionary<string,string>{{"Rise","1280"}});
     var g=DslGeometryGate.DryRun(edited,out var plan);
     Assert.True(g.CanExecuteGeometry,string.Join(";",g.Diagnostics.Select(x=>x.Message)));
     Assert.Equal(1280,Assert.IsType<CreateCircularTubePathOp>(plan.Operations[0]).Source.CircularTubePath.HelixRiseMm.Value);
     Assert.Equal(340,Assert.IsType<CreateProfileExtrusionOp>(plan.Operations[1]).Spec.LengthMm);
   }
 }
}

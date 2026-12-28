using Xunit;using SteelStructureSuite.Domain.Dsl;using SteelStructureSuite.Services.Dsl;using System;using System.Linq;using System.Collections.Generic;using System.Security.Cryptography;using System.Text;
namespace SteelStructureSuite.Tests
{
 public class DslWeldedGratingTests
 {
  const string Round=@"{""dslVersion"":""1.0.0"",""structures"":[{""id"":""G"",""structureType"":""WeldedGratingPanel"",""placement"":{""mode"":""world"",""origin"":[10,20,200],""rotationDeg"":30},""material"":""Q235B"",""weldedGratingPanel"":{""role"":""grating"",""lengthMm"":260,""widthMm"":980,""bearingDepthMm"":25,""bearingThicknessMm"":3,""bearingPitchMm"":30,""crossbarShape"":""Round"",""crossbarDiameterMm"":10,""crossbarPitchMm"":100,""bandThicknessMm"":6}}]}";
  [Fact]public void RoundAndFlatExactPlans(){
   var report=DslGeometryGate.DryRun(Round,out var plan);Assert.True(report.CanExecuteGeometry,string.Join(";",report.Diagnostics.Select(x=>x.Message)));
   var op=Assert.IsType<CreateWeldedGratingOp>(Assert.Single(plan.Operations));
   Assert.Equal(8,op.BearingCount);Assert.Equal(9,op.CrossbarCount);Assert.Equal(1107536.2697409256,op.VolumeMm3,6);
   Assert.Equal(-480,op.Bounds[0][0],7);Assert.Equal(998.70489570875,op.Bounds[1][1],7);
   var flat=Round.Replace("\"Round\",\"crossbarDiameterMm\":10","\"Flat\",\"crossbarDepthMm\":15,\"crossbarThicknessMm\":2");
   Assert.True(DslGeometryGate.DryRun(flat,out var f).CanExecuteGeometry);
   Assert.Equal(1009680,Assert.IsType<CreateWeldedGratingOp>(Assert.Single(f.Operations)).VolumeMm3,7);
   Assert.False(DslEngineeringGate.DryRun(Round,out _).CanExecute);
   Assert.True(DslRoundTripVerifier.Verify(DslDocumentParser.Parse(Round).Document).IsLossless);
  }
  [Fact]public void InvalidDimensionsOrShapeRejected(){
   foreach(var bad in new[]{Round.Replace("\"crossbarDiameterMm\":10","\"crossbarDiameterMm\":30"),Round.Replace("\"bearingPitchMm\":30","\"bearingPitchMm\":3"),Round.Replace("\"lengthMm\":260","\"lengthMm\":50"),Round.Replace("\"crossbarDiameterMm\":10","\"crossbarDiameterMm\":10,\"crossbarDepthMm\":5"),Round.Replace("\"crossbarShape\":\"Round\"","\"crossbarShape\":\"Solid\""),Round.Replace("\"role\":\"grating\"","\"role\":\"grating\",\"bogus\":1")})
    Assert.False(DslGeometryGate.DryRun(bad,out _).CanExecuteGeometry,bad);
  }
  [Fact]public void ParameterEditReplansRatherThanScaling(){
   string hash=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Round))).ToLowerInvariant();
   string recipe="{\"version\":1,\"sourceSha256\":\""+hash+"\",\"parameters\":[{\"name\":\"PanelWidth\",\"type\":\"length\",\"defaultValue\":\"980\",\"min\":500,\"max\":1300}],\"bindings\":[{\"nodeId\":\"G\",\"target\":\"gratingWidthMm\",\"terms\":[{\"parameter\":\"PanelWidth\",\"coefficient\":1}]}]}";
   string edited=DslAssemblyParameters.Resolve(Round,recipe,new Dictionary<string,string>{{"PanelWidth","1200"}});
   Assert.True(DslGeometryGate.DryRun(edited,out var plan).CanExecuteGeometry);var op=Assert.IsType<CreateWeldedGratingOp>(Assert.Single(plan.Operations));
   Assert.Equal(1200,op.Source.WeldedGratingPanel.WidthMm);Assert.Equal(11,op.CrossbarCount);Assert.Equal(100,op.Source.WeldedGratingPanel.CrossbarPitchMm);
  }
 }
}

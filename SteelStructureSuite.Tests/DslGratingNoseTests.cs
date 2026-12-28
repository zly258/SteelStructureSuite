// SPDX-License-Identifier: GPL-3.0-only
using System.Linq;
using SteelStructureSuite.Services.Dsl;
using SteelStructureSuite.Domain.Dsl;
using Xunit;
namespace SteelStructureSuite.Tests {
 public class DslGratingNoseTests {
  private const string Source="{\"dslVersion\":\"1.0.0\",\"structures\":[{\"id\":\"T\",\"structureType\":\"WeldedGratingPanel\",\"material\":\"UNSPECIFIED\",\"placement\":{\"mode\":\"world\",\"origin\":[0,0,0]},\"weldedGratingPanel\":{\"role\":\"grating\",\"lengthMm\":280,\"widthMm\":720,\"bearingDepthMm\":32,\"bearingThicknessMm\":3,\"bearingPitchMm\":31,\"crossbarShape\":\"Flat\",\"crossbarThicknessMm\":2,\"crossbarDepthMm\":16,\"crossbarPitchMm\":37,\"bandThicknessMm\":4,\"bearingCount\":7,\"crossbarCount\":19,\"noseProjectionMm\":40,\"noseThicknessMm\":2.5}}]}";
  [Fact] public void ExactFoldedNoseAnalyticMaterial() {
   var gate=DslGeometryGate.DryRun(Source,out var plan);
   Assert.True(gate.CanExecuteGeometry,string.Join(";",gate.Diagnostics.Select(a=>a.Message)));
   var op=Assert.IsType<CreateWeldedGratingOp>(Assert.Single(plan.Operations));
   Assert.Equal(7,op.BearingCount);Assert.Equal(19,op.CrossbarCount);
   double expect=(2.5*720+4*720+8*(280-2.5-4))*32+7*3*712*32+19*2*16*(236-21)+37.5*712*2.5+19*2*37.5*13.5;
   Assert.Equal(expect,op.VolumeMm3,6);
   Assert.False(DslGeometryGate.DryRun(Source.Replace("\"noseThicknessMm\":2.5","\"noseThicknessMm\":20"),out _).CanExecuteGeometry);
   Assert.True(DslRoundTripVerifier.Verify(DslDocumentParser.Parse(Source).Document).IsLossless);
  }
 }
}

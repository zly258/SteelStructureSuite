// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Linq;
using SteelStructureSuite.Services.Dsl;
using SteelStructureSuite.Domain.Dsl;
using Xunit;
namespace SteelStructureSuite.Tests
{
 public class DslSphericalCapTests
 {
  const string Source="{\"dslVersion\":\"1.0.0\",\"structures\":[{\"id\":\"C\",\"structureType\":\"SphericalCap\",\"material\":\"UNSPECIFIED\",\"placement\":{\"mode\":\"world\",\"origin\":[20,40,60]},\"sphericalCap\":{\"baseDiameterMm\":70,\"riseMm\":16,\"wallThicknessMm\":3.1,\"axis\":[0,0.6,0.8],\"role\":\"cap\"}}]}";
  [Fact] public void ExactShellMaterialAndTiltedBounds()
  {
   var gate=DslGeometryGate.DryRun(Source,out var plan);
   Assert.True(gate.CanExecuteGeometry,string.Join(";",gate.Diagnostics.Select(a=>a.Message)));
   var op=Assert.IsType<CreateSphericalCapOp>(Assert.Single(plan.Operations));
   double R=(35*35+16*16)/(2d*16),ri=R-3.1,hi=16-3.1;
   Assert.Equal(Math.PI*(16*16*(R-16d/3)-hi*hi*(ri-hi/3)),op.VolumeMm3,8);
   Assert.True(op.InnerBaseRadiusMm<31);
   Assert.Equal(-15d,op.Bounds[0][0],7);Assert.Equal(55d,op.Bounds[1][0],7);
   Assert.True(DslRoundTripVerifier.Verify(DslDocumentParser.Parse(Source).Document).IsLossless);
   Assert.False(DslEngineeringGate.DryRun(Source,out _).CanExecute);
   Assert.False(DslGeometryGate.DryRun(Source.Replace("\"wallThicknessMm\":3.1","\"wallThicknessMm\":16"),out _).CanExecuteGeometry);
   Assert.False(DslGeometryGate.DryRun(Source.Replace("\"riseMm\":16","\"riseMm\":40"),out _).CanExecuteGeometry);
  }
 }
}

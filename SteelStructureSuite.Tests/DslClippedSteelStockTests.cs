// SPDX-License-Identifier: GPL-3.0-only
using System.Linq;
using SteelStructureSuite.Services.Dsl;
using SteelStructureSuite.Domain.Dsl;
using Xunit;
namespace SteelStructureSuite.Tests
{
    public class DslClippedSteelStockTests
    {
        private const string Source="{\"dslVersion\":\"1.0.0\",\"metadata\":{\"projectName\":\"Synthetic clipped catalog regression, not a source drawing\",\"units\":{\"length\":\"mm\",\"angle\":\"deg\"}},\"structures\":[{\"id\":\"S1\",\"structureType\":\"ClippedSteelStock\",\"material\":\"UNSPECIFIED\",\"placement\":{\"mode\":\"world\",\"origin\":[0,-450,0],\"rotationDeg\":0},\"clippedSteelStock\":{\"section\":\"UPN200\",\"spanMm\":1730,\"deltaZMm\":615,\"sectionRollDeg\":0,\"memberMachining\":\"H,Web,340,0,16;H,Web,610,0,16;H,Web,880,0,16;H,Web,1220,0,16;H,FlangeTop,480,0,18;H,FlangeTop,990,0,18;H,FlangeTop,1440,0,18\",\"clipPlanes\":[{\"point\":[90,0,0],\"normal\":[1,0,0]},{\"point\":[0,0,-15],\"normal\":[0,0,1]},{\"point\":[1620,0,0],\"normal\":[-1,0,0]}],\"role\":\"beam\"}},{\"id\":\"S2\",\"structureType\":\"ClippedSteelStock\",\"material\":\"UNSPECIFIED\",\"placement\":{\"mode\":\"world\",\"origin\":[0,450,0],\"rotationDeg\":0},\"clippedSteelStock\":{\"section\":\"UPN200\",\"spanMm\":1730,\"deltaZMm\":615,\"sectionRollDeg\":180,\"memberMachining\":\"H,Web,340,0,16;H,Web,610,0,16;H,Web,880,0,16;H,Web,1220,0,16;H,FlangeBottom,480,0,18;H,FlangeBottom,990,0,18;H,FlangeBottom,1440,0,18\",\"clipPlanes\":[{\"point\":[90,0,0],\"normal\":[1,0,0]},{\"point\":[0,0,-15],\"normal\":[0,0,1]},{\"point\":[1620,0,0],\"normal\":[-1,0,0]}],\"role\":\"beam\"}}]}";
        [Fact]
        public void ActualClippedCatalogStockWithRealMachining()
        {
            var gate=DslGeometryGate.DryRun(Source,out var plan);
            Assert.True(gate.CanExecuteGeometry,string.Join(";",gate.Diagnostics.Select(a=>a.Message)));
            Assert.Equal(2,plan.Operations.Count);
            foreach(var ir in plan.Operations)
            {
                var op=Assert.IsType<CreateClippedSteelStockOp>(ir);
                Assert.Equal(5893732.162894774,op.BeforeClipVolumeMm3,3);
                Assert.Equal(3,op.Source.ClippedSteelStock.ClipPlanes.Count);
                Assert.Equal(7,op.Source.ClippedSteelStock.MemberMachining.Split(';').Length);
            }
            Assert.True(DslRoundTripVerifier.Verify(DslDocumentParser.Parse(Source).Document).IsLossless);
            Assert.False(DslEngineeringGate.DryRun(Source,out _).CanExecute);
        }
        [Fact]
        public void RejectsUnsupportedCatalogSection()
        {
            Assert.False(DslGeometryGate.DryRun(Source.Replace("UPN200","ISMB250"),out _).CanExecuteGeometry);
        }
    }
}

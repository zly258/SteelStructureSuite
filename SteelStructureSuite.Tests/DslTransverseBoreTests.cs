// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Linq;
using Xunit;
using SteelStructureSuite.Services.Dsl;
public class DslTransverseBoreTests
{
    const string JSON="{\"dslVersion\":\"1.0.0\",\"structures\":[{\"id\":\"stock\",\"structureType\":\"ProfileExtrusion\",\"material\":\"Q355B\",\"placement\":{\"mode\":\"world\",\"origin\":[0,0,0]},\"profileExtrusion\":{\"profile\":[[0,0],[10,0],[10,10],[0,10]],\"axisX\":[1,0,0],\"axisY\":[0,1,0],\"direction\":[0,0,1],\"lengthMm\":10,\"role\":\"stock\",\"transverseBores\":[{\"center\":[5,5,5],\"axis\":[1,0,0],\"diameterMm\":4,\"depthMm\":10,\"expectedRemovedVolumeMm3\":125.66370614359172}]}}]}";
    [Fact] public void ExactTransverseBoreContract()
    {
        var r=DslGeometryGate.DryRun(JSON,out var p);
        Assert.True(r.CanExecuteGeometry,string.Join(";",r.Diagnostics.Select(x=>x.Message)));
        Assert.False(r.CanExecute);
        var op=Assert.IsType<CreateProfileExtrusionOp>(Assert.Single(p.Operations));
        var b=Assert.Single(op.Spec.TransverseBores);
        Assert.Equal(Math.PI*40,b.ExpectedRemovedVolumeMm3,8);
    }
    [Fact] public void RejectInvalidAxisVolumeDepthOrCenter()
    {
        foreach(var j in new[]{JSON.Replace("\"axis\":[1,0,0]","\"axis\":[0,0,1]"),JSON.Replace("\"depthMm\":10","\"depthMm\":7"),JSON.Replace("\"center\":[5,5,5]","\"center\":[20,5,5]"),JSON.Replace("125.66370614359172","900"),JSON.Replace("\"depthMm\":10","\"depthMm\":10,\"unknown\":1")})
            Assert.False(DslGeometryGate.DryRun(j,out _).CanExecuteGeometry,j);
    }
}

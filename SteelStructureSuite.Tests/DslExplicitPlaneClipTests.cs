// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Linq;
using Xunit;
using SteelStructureSuite.Services.Dsl;
public class DslExplicitPlaneClipTests
{
    const string JSON="{\"dslVersion\":\"1.0.0\",\"structures\":[{\"id\":\"cut\",\"structureType\":\"ProfileExtrusion\",\"material\":\"Q355B\",\"placement\":{\"mode\":\"world\",\"origin\":[0,0,0]},\"profileExtrusion\":{\"profile\":[[0,0],[10,0],[10,10],[0,10]],\"axisX\":[1,0,0],\"axisY\":[0,1,0],\"direction\":[0,0,1],\"lengthMm\":10,\"role\":\"stock\",\"clipPlanes\":[{\"point\":[5,0,0],\"normal\":[1,0,0]},{\"point\":[0,7,0],\"normal\":[0,-1,0]}]}}]}";
    [Fact] public void KeepPositiveHalfSpaceContract()
    {
        var r=DslGeometryGate.DryRun(JSON,out var p);
        Assert.True(r.CanExecuteGeometry,string.Join(";",r.Diagnostics.Select(x=>x.Message)));
        Assert.False(r.CanExecute);
        var op=Assert.IsType<CreateProfileExtrusionOp>(Assert.Single(p.Operations));
        Assert.Equal(2,op.Spec.ClipPlanes.Count);
        Assert.Equal(1000,op.VolumeMm3,8); // stock pre-clip analytic volume; actual clip is native operation.
        Assert.Equal(-1,op.Spec.ClipPlanes[1].Normal[1]);
    }
    [Fact] public void RejectNoOpInvalidOrUnexpectedFields()
    {
        foreach(var j in new[]{
            JSON.Replace("\"point\":[5,0,0]","\"point\":[0,0,0]"),
            JSON.Replace("\"point\":[5,0,0]","\"point\":[20,0,0]"),
            JSON.Replace("\"normal\":[1,0,0]","\"normal\":[2,0,0]"),
            JSON.Replace("\"normal\":[1,0,0]","\"normal\":[1,0,0],\"unknown\":true")})
            Assert.False(DslGeometryGate.DryRun(j,out _).CanExecuteGeometry,j);
    }
}

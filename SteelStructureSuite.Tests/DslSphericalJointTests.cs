// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Linq;
using Xunit;
using SteelStructureSuite.Services.Dsl;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Services.Catalog;
public class DslSphericalJointTests
{
    const string Json="{\"dslVersion\":\"1.0.0\",\"structures\":[{\"id\":\"joint\",\"structureType\":\"SphericalJoint\",\"material\":\"S235JR\",\"placement\":{\"mode\":\"world\",\"origin\":[100,200,300]},\"sphericalJoint\":{\"outerDiameterMm\":78,\"wallThicknessMm\":3,\"boreDiameterMm\":42.4,\"boreAxis\":[1,0,0],\"role\":\"ball\"}}]}";
    [Fact] public void ActualBoreBoundsAndVolume()
    {
        var r=DslGeometryGate.DryRun(Json,out var plan);
        Assert.True(r.CanExecuteGeometry,string.Join(";",r.Diagnostics.Select(x=>x.Message)));
        Assert.False(r.CanExecute);
        var op=Assert.IsType<CreateSphericalJointOp>(Assert.Single(plan.Operations));
        double e=4*Math.PI/3*(Math.Pow(39*39-21.2*21.2,1.5)-Math.Pow(36*36-21.2*21.2,1.5));
        Assert.Equal(e,op.VolumeMm3,7);
        Assert.Equal(100-Math.Sqrt(39*39-21.2*21.2),op.Bounds[0][0],8);
        Assert.Equal(161,op.Bounds[0][1]);Assert.Equal(339,op.Bounds[1][2]);
    }
    [Fact] public void InvalidGeometryOrHiddenFieldsRejected()
    {
        foreach(string j in new[]{Json.Replace("\"boreAxis\":[1,0,0]","\"boreAxis\":[2,0,0]"),
            Json.Replace("\"wallThicknessMm\":3,",""),Json.Replace("\"outerDiameterMm\":78","\"outerDiameterMm\":40"),
            Json.Replace("\"wallThicknessMm\":3","\"wallThicknessMm\":40"),
            Json.Replace("\"role\":\"ball\"","\"role\":\"ball\",\"other\":1")})
            Assert.False(DslGeometryGate.DryRun(j,out _).CanExecuteGeometry,j);
    }
    [Theory]
    [InlineData("PFC180x70x7x10.9",180,70,7,10.9,10.9)]
    [InlineData("PFC200x75x7.5x11.4",200,75,7.5,11.4,11.4)]
    public void ParallelFlangeTrueTangentRoots(string name,double h,double b,double tw,double tf,double radius)
    {
        var s=SectionCatalogService.GetByName(name);
        Assert.Equal(0,s.FlangeSlopeDeg);Assert.Equal(radius,s.RootRadiusMm);
        var p=TaperedChannelProfile.Create(s);
        double e=h*tw+2*(b-tw)*tf+2*(1-Math.PI/4)*radius*radius;
        Assert.Equal(e,p.AreaMm2,7);
        Assert.Equal(2,p.Edges.Count(x=>x.Radius>0));
    }
}

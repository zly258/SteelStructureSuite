// SPDX-License-Identifier: GPL-3.0-only
using System.Linq;
using Xunit;
using SteelStructureSuite.Services.Dsl;
public class DslSphericalFitTests
{
    const string Ball="{\"id\":\"ball\",\"structureType\":\"SphericalJoint\",\"material\":\"steel\",\"placement\":{\"mode\":\"world\",\"origin\":[0,0,100]},\"sphericalJoint\":{\"outerDiameterMm\":78,\"wallThicknessMm\":3,\"boreDiameterMm\":44.4,\"boreAxis\":[0.8,0,-0.6],\"role\":\"rail_ball\"}}";
    const string Tube="{\"id\":\"post\",\"structureType\":\"ProfileExtrusion\",\"material\":\"steel\",\"placement\":{\"mode\":\"world\",\"origin\":[0,0,0]},\"profileExtrusion\":{\"axisX\":[1,0,0],\"axisY\":[0,1,0],\"direction\":[0,0,1],\"profile\":[[21.2,0],[0,21.2],[-21.2,0],[0,-21.2]],\"profileBulges\":[0.414213562373095,0.414213562373095,0.414213562373095,0.414213562373095],\"holes\":[[0,0,36]],\"role\":\"rail\",\"lengthMm\":68,\"sphereFitAgainst\":[\"ball\"]}}";
    static string Doc(string b,string t)=>"{\"dslVersion\":\"1.0.0\",\"structures\":["+b+","+t+"]}";
    [Fact] public void ActualPoleFitDependency()
    {
        var r=DslGeometryGate.DryRun(Doc(Ball,Tube),out var p);
        Assert.True(r.CanExecuteGeometry,string.Join(";",r.Diagnostics.Select(x=>x.Message)));
        Assert.False(r.CanExecute);
        var op=Assert.IsType<CreateProfileExtrusionOp>(p.Operations[1]);
        Assert.Equal(new[]{"ball"},op.DependsOn);
    }
    [Fact] public void InvalidReferencesOrPoleGeometryRejected()
    {
        foreach(var j in new[]{Doc(Tube,Ball),Doc(Ball.Replace("[0,0,100]","[1,0,100]"),Tube),Doc(Ball.Replace("[0,0,100]","[0,0,60]"),Tube),
            Doc(Ball.Replace("[0,0,100]","[0,0,110]"),Tube),Doc(Ball,Tube.Replace("[[0,0,36]]","[[1,0,36]]"))})
            Assert.False(DslGeometryGate.DryRun(j,out _).CanExecuteGeometry,j);
    }
}

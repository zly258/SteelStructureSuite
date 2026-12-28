// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using SteelStructureSuite.Services.Dsl;
using Xunit;
namespace SteelStructureSuite.Tests
{
 public class DslWorldFeatureBindingTests
 {
  [Fact] public void WholeProfileShiftRequiresExplicitWorldBoreAndPlaneCoordinates()
  {
   const string source="{\"dslVersion\":\"1.0.0\",\"structures\":[{\"id\":\"P\",\"structureType\":\"ProfileExtrusion\",\"material\":\"UNSPECIFIED\",\"placement\":{\"mode\":\"world\",\"origin\":[0,0,0]},\"profileExtrusion\":{\"role\":\"plate\",\"axisX\":[1,0,0],\"axisY\":[0,1,0],\"direction\":[0,0,1],\"profile\":[[0,0],[20,0],[20,100],[0,100]],\"lengthMm\":100,\"clipPlanes\":[{\"point\":[10,0,0],\"normal\":[1,0,0]}],\"transverseBores\":[{\"center\":[15,50,50],\"axis\":[1,0,0],\"diameterMm\":12,\"depthMm\":10,\"expectedRemovedVolumeMm3\":1130.9733552923256}]}}]}";
   var recipe=JsonNode.Parse("{\"version\":1,\"sourceSha256\":\"\",\"parameters\":[{\"name\":\"Shift\",\"type\":\"length\",\"defaultValue\":\"0\",\"min\":0,\"max\":20}],\"bindings\":[{\"nodeId\":\"P\",\"target\":\"originX\",\"constant\":0,\"terms\":[{\"parameter\":\"Shift\",\"coefficient\":1}]},{\"nodeId\":\"P\",\"target\":\"profileExtrusion.clipPlanes[0].point[0]\",\"constant\":10,\"terms\":[{\"parameter\":\"Shift\",\"coefficient\":1}]},{\"nodeId\":\"P\",\"target\":\"profileExtrusion.transverseBores[0].center[0]\",\"constant\":15,\"terms\":[{\"parameter\":\"Shift\",\"coefficient\":1}]}],\"constraints\":[],\"contacts\":[]}");
   recipe["sourceSha256"]=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(source))).ToLowerInvariant();
   var changed=DslAssemblyParameters.Resolve(source,recipe.ToJsonString(),new Dictionary<string,string>{{"Shift","20"}});
   var node=JsonNode.Parse(changed)["structures"][0];
   Assert.Equal(20d,node["placement"]["origin"][0].GetValue<double>());
   Assert.Equal(30d,node["profileExtrusion"]["clipPlanes"][0]["point"][0].GetValue<double>());
   Assert.Equal(35d,node["profileExtrusion"]["transverseBores"][0]["center"][0].GetValue<double>());
   for(int i=1;i<=2;i++){
    var invalid=JsonNode.Parse(recipe.ToJsonString());invalid["bindings"].AsArray().RemoveAt(i);
    Assert.Throws<ArgumentException>(()=>DslAssemblyParameters.Resolve(source,invalid.ToJsonString()));
   }
  }
 }
}

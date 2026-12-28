using System;using System.Linq;using Xunit;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Services.Catalog;
using SteelStructureSuite.Services.Dsl;
public class TaperedWebMachiningTests{
 [Fact]public void ExactChannelWebUsesRootTangencies(){
  var s=SectionCatalogService.GetByName("ISMC150");
  Assert.True(MemberMachiningGeometry.TryFace(s,"Web",out var n,out var c,out var t,out var lo,out var hi,out _,out _));
  Assert.False(n);Assert.Equal(-34.65,c,8);Assert.Equal(5.7,t,8);
  Assert.Equal(-53.35409780506591,lo,8);Assert.Equal(-lo,hi,8);
  string text="H,Web,120,-25,18;H,Web,120,25,18;S,Web,300,0,14,35,20;R,Web,450,0,12,20";
  Assert.True(MemberMachiningGeometry.TryPlan(text,s,900,0,0,0,0,out var features,out var error),error);
  Assert.Equal(6822.193484472444,features.Sum(f=>f.RemovedVolume),7);
  foreach(var bad in new[]{"H,Web,120,48,18","S,Web,350,45,14,35,90","R,Web,450,-65,12,20","H,FlangeTop,120,-35,18","N,Web,1,0,12,20","H,Web,899,0,18"})
   Assert.False(MemberMachiningGeometry.TryPlan(bad,s,900,0,0,0,0,out _,out _),bad);
  Assert.True(MemberMachiningGeometry.TryPlan("H,FlangeTop,120,0,18",s,900,0,0,0,0,out var flange,out _));
  Assert.True(flange[0].RemovedVolume>0);
  Assert.False(MemberMachiningGeometry.TryFace(s,"FlangeTop",out _,out _,out _,out _,out _,out _,out _)); // Automatic flat-seat bolt stays rejected.
  const string json="{\"dslVersion\":\"1.0.0\",\"structures\":[{\"id\":\"A\",\"structureType\":\"LinearSteelMember\",\"placement\":{\"mode\":\"world\",\"origin\":[0,0,0]},\"geometry\":{\"span\":900},\"sections\":{\"columnSection\":\"ISMC150\"},\"options\":{\"baseType\":\"None\",\"memberMachining\":\"H,Web,120,-25,18;H,Web,120,25,18\"}}]}";
  Assert.True(DslGeometryGate.DryRun(json,out _).CanExecuteGeometry);
  Assert.False(DslGeometryGate.DryRun(json.Replace("-25,18","48,18"),out _).CanExecuteGeometry);
 }
}

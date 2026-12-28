using System;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;
using Xunit;
namespace SteelStructureSuite.Tests
{
 public class EqualPipeFishmouthTests
 {
  [Fact] public void CenteredPerpendicularExactEqualOD()
  {
   var s=new SectionProfile("Pipe",SectionShapeType.PipeTube,48.3,48.3,5,5);
   Assert.True(MemberMachiningGeometry.TryPlan("F,Start,48.3,0,0,0,1,0,0;F,End,48.3,0,0,900,1,0,0",s,900,0,0,0,0,out var f,out var error),error);
   Assert.Equal(2,f.Count);Assert.True(f[0].RemovedVolume>100);Assert.Equal(f[0].RemovedVolume,f[1].RemovedVolume,6);
  }
  [Fact] public void CenteredEqualODObliqueAndOppositeMiter()
  {
   var s=new SectionProfile("Pipe",SectionShapeType.PipeTube,42.4,42.4,3.2,3.2);
   string f="F,End,42.4,0,0,500,230,0,200";
   Assert.True(MemberMachiningGeometry.TryPlan(f,s,500,0,41,0,0,out var a,out var error),error);
   Assert.Equal(7963.946057283393,a[0].RemovedVolume,6);
   Assert.False(MemberMachiningGeometry.TryPlan(f,s,500,0,0,0,41,out _,out _));
   Assert.False(MemberMachiningGeometry.TryPlan(f,s,100,0,41,0,0,out _,out _));
   Assert.False(MemberMachiningGeometry.TryPlan(f+";F,Start,42.4,0,0,0,230,0,200",s,500,0,41,0,0,out _,out _));
  }
  [Theory]
  [InlineData("F,Start,48.3,0,0.01,0,1,0,0")]
  [InlineData("F,Start,48.3,0,0,0,.01,0,1")]
  [InlineData("F,Start,48.29,0,0,0,1,0,0")]
  public void RefuseNonCoaxialLimit(string raw)
  {
   var s=new SectionProfile("Pipe",SectionShapeType.PipeTube,48.3,48.3,5,5);
   Assert.False(MemberMachiningGeometry.TryPlan(raw,s,900,0,0,0,0,out _,out _));
  }
 }
}

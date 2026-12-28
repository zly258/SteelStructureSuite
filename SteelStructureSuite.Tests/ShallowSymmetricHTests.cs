using System;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;
using Xunit;
namespace SteelStructureSuite.Tests{
 public class ShallowSymmetricHTests{
  [Fact]public void TrueFilletedHShallowRetainsStockAndFinishPlanes(){
   var sec=new SectionProfile("UC",SectionShapeType.HBeam,161.8,154.4,8,11.5){RootRadiusMm=7.6};
   double angle=Math.Atan(.002)*180/Math.PI;
   Assert.True(MemberEndCutGeometry.TryPlanWithAllowance(sec,600,0,-angle,0,angle,out var slopes,out var shifts,out var allowance));
   Assert.Equal(.1618,shifts[0],8);Assert.Equal(shifts[0],shifts[1],8);
   Assert.True(allowance[0]>2&&allowance[1]>2);
   Assert.True(MemberEndCutGeometry.TryModelArea(sec,out var area));Assert.True(area>4650&&area<4750);
   Assert.True(area*(600-shifts[0]-shifts[1])>0);
  }
  [Fact]public void NoShallowAllowanceOnUnequalOrAmbiguousSection(){
   var sec=new SectionProfile("U",SectionShapeType.WeldedHBeamUnequal,200,150,8,12){B2=160,Tf2=14};
   Assert.False(MemberEndCutGeometry.TryPlanWithAllowance(sec,600,0,.11459,0,0,out _,out _,out _));
   var ambiguous=new SectionProfile("H",SectionShapeType.HBeam,200,150,8,12){B2=160};
   Assert.False(MemberEndCutGeometry.TryPlanWithAllowance(ambiguous,600,0,.11459,0,0,out _,out _,out _));
  }
 }
}

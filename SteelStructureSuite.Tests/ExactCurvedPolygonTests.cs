using System;
using System.Linq;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Domain.Dsl;
using SteelStructureSuite.Services.Dsl;
using Xunit;

namespace SteelStructureSuite.Tests
{
 public sealed class ExactCurvedPolygonTests
 {
   const string Raw="0,0;A:80,0,20,180,-180;160,0;160,120;0,120";
   const string Holes="|M:35,40,12;105,65,14,36,25";
   [Fact] public void ExactConcaveArcBoundsAreaAndMixedHoleNet()
   {
       Assert.True(PlateContourHoles.TryExactPolygonOutline(Raw,out var e,out var w,out var h));
       Assert.Equal(160,w,8);Assert.Equal(120,h,8);
       Assert.Equal(160*120-200*Math.PI,PlateContourHoles.ExactArea(e),8);
       var arc=Assert.Single(e,x=>x.Center!=null);Assert.Equal(20,arc.Radius,8);Assert.Equal(-1,arc.Bulge,8);
       Assert.True(PlateContourHoles.TryRead(Raw+Holes,out var holes));
       Assert.Equal(2,holes.Count);
       var p=new SteelStructureParams{PlateContourSerialized=Raw+Holes};
       Assert.Equal(160*120-Math.PI*(200+36+49)-14*22,p.ComputePolygonPlateAreaMm2(),8);
       Assert.True(DslSemanticValidator.TryGetSimplePlateOutline(Raw+Holes,out w,out h));
       string json="{\"dslVersion\":\"1.0.0\",\"structures\":[{\"id\":\"P\",\"structureType\":\"SteelPlate\",\"geometry\":{\"span\":160,\"length\":120,\"height\":120,\"plateThicknessMm\":10},\"placement\":{\"mode\":\"world\",\"origin\":[0,0,0]},\"options\":{\"baseType\":\"None\",\"plateShapeMode\":\"Polygon\",\"plateOrientation\":\"Vertical\",\"plateContourSerialized\":\""+Raw+Holes+"\"}}]}";
       var g=DslGeometryGate.DryRun(json,out var plan);Assert.True(g.CanExecuteGeometry,string.Join(";",g.Diagnostics.Select(x=>x.Message)));
       Assert.Equal(Raw+Holes,Assert.IsType<CreateStructureOp>(Assert.Single(plan.Operations)).BuildSpec.PlateContourSerialized);
       Assert.True(DslRoundTripVerifier.Verify(DslDocumentParser.Parse(json).Document).IsLossless);
   }
   [Fact] public void AdjacentSemicirclesMakeOneCircle()
   {
       Assert.True(PlateContourHoles.TryExactPolygonOutline("A:0,0,60,0,180;A:0,0,60,180,180",out var e,out var w,out var h));
       Assert.Equal(2,e.Count);Assert.Equal(120,w,8);Assert.Equal(120,h,8);
       Assert.Equal(Math.PI*3600,PlateContourHoles.ExactArea(e),8);
   }
   [Theory]
   [InlineData("0,0;A:80,0,20,180,-180;160,0;160,20;0,20")] // exact tangency
   [InlineData("0,0;A:80,0,20,180,-180;160,0;160,120;80,10;0,120")] // line intersects arc
   [InlineData("A:0,0,60,0,180;A:0,0,60,180,-180")] // reversed overlap
   public void ExactSelfContactRejected(string raw)
   {
       Assert.False(PlateContourHoles.TryExactPolygonOutline(raw,out _,out _,out _));
       Assert.False(DslSemanticValidator.TryGetSimplePlateOutline(raw,out _,out _));
   }
   [Theory]
   [InlineData("|C:80,30,20")] // hole tangent to exact apex
   [InlineData("|S:80,30,20,40,0")] // capsule tangent to exact apex
   [InlineData("|C:80,10,4")] // outside in concave notch
   public void HoleMustBeInsideExactArc(string suffix)
   {
       Assert.False(PlateContourHoles.TryRead(Raw+suffix,out _));
       Assert.False(DslSemanticValidator.TryGetSimplePlateOutline(Raw+suffix,out _,out _));
   }
 }
}

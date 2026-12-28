using System;
using System.Linq;
using Autodesk.AutoCAD.Geometry;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Dsl;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Domain.Engineering;
using SteelStructureSuite.Services.Dsl;
using SteelStructureSuite.Services.Engineering;
using SteelStructureSuite.Services.Templates;
using Xunit;
namespace SteelStructureSuite.Tests
{
    public sealed class FoldedPlate90RegressionTests
    {
        const string Raw="B90:12,25,-35,17|A:0,0;220,0;220,70;150,100;0,100|B:0,0;220,0;180,85;20,85|HA:50,50,16;170,40,20|HB:90,40,14";
        private const string Json="{\"dslVersion\":\"1.0.0\",\"structures\":[{\"id\":\"F\",\"structureType\":\"SteelPlate\",\"placement\":{\"mode\":\"world\",\"origin\":[15,50,-20],\"rotationDeg\":37},\"geometry\":{\"height\":220,\"plateThicknessMm\":6},\"material\":\"Q235B\",\"options\":{\"plateShapeMode\":\"PathExtruded\",\"plateOrientation\":\"Vertical\",\"planAlign\":\"Center\",\"plateSurfaceType\":\"Plain\",\"plateContourSerialized\":\""+Raw+"\"}}]}";
        [Fact]
        public void IndependentVolumeExactBendAndFrame()
        {
            Assert.True(FoldedPlate90Geometry.TryParse(Raw,6,220,out var f));
            // A = 220*100 - 70*30/2, B = (220+160)*85/2.
            double expected=6*(220*100-70*30/2+190*85-Math.PI*(8*8+10*10+7*7))+Math.PI/4*(18*18-12*12)*220;
            Assert.Equal(expected,f.Volume,7);
            Assert.Equal(Math.PI/4*(18*18-12*12),PlateContourHoles.ExactArea(f.BendEdges()),8);
            Assert.Equal(2,f.BendEdges().Count(e=>e.Center!=null));
            Assert.Equal(3,f.HolesA.Count+f.HolesB.Count);
            var x=f.Rotate(1,0,0);var y=f.Rotate(0,1,0);var z=f.Rotate(0,0,1);
            Assert.Equal(1,x.Select(v=>v*v).Sum(),10);
            Assert.Equal(1,y.Select(v=>v*v).Sum(),10);
            Assert.Equal(0,x.Zip(y,(a,b)=>a*b).Sum(),10);
            Assert.Equal(z[0],x[1]*y[2]-x[2]*y[1],10);
            Assert.Equal(0.573576436351046,x[2],10);
            Assert.True(f.SurfaceArea>0);
            Assert.NotEmpty(f.WireSegments());
        }
        [Theory]
        [InlineData("B90:0,0,0,0")]
        [InlineData("B90:12,361,0,0")]
        [InlineData("B90:12,NaN,0,0")]
        [InlineData("B90:12,25,-35,17|A:0,0;220,0;220,70;150,100;0,100|B:0,0;219,0;180,85;20,85")]
        [InlineData("B90:12,25,-35,17|A:0,0;220,0;0,100;220,100|B:0,0;220,0;180,85;20,85")]
        [InlineData("B90:12,25,-35,17|A:0,0;220,0;220,70;150,100;0,100|B:0,0;220,0;180,85;20,85|HA:50,4,16")]
        [InlineData("B90:12,25,-35,17|A:0,0;220,0;220,70;150,100;0,100|B:0,0;220,0;180,85;20,85|HA:50,50,16;60,50,16")]
        public void RejectsInvalidExactContract(string raw)=>Assert.False(FoldedPlate90Geometry.TryParse(raw,6,220,out _));
        [Fact]
        public void GeometryGateRoundTripAndNoEngineering()
        {
            var r=DslGeometryGate.DryRun(Json,out var plan);
            Assert.True(r.CanExecuteGeometry,string.Join(";",r.Diagnostics.Select(x=>x.Message)));
            Assert.False(r.CanExecute);Assert.Equal("NotEvaluated",r.EngineeringReviewStatus);
            var p=Assert.IsType<CreateStructureOp>(Assert.Single(plan.Operations));
            Assert.Equal(Raw,p.BuildSpec.PlateContourSerialized);
            Assert.Equal(6,p.BuildSpec.PlateThicknessMm);Assert.Equal(220,p.BuildSpec.Height);Assert.Null(p.EngineeringInput);
            Assert.True(DslRoundTripVerifier.Verify(DslDocumentParser.Parse(Json).Document).IsLossless);
            var strict=DslEngineeringGate.DryRun(Json,out _);Assert.False(strict.CanExecute);
            Assert.Equal("NotEvaluated",strict.EngineeringReviewStatus);
            Assert.Contains(strict.NodeResults.SelectMany(n=>n.Findings),f=>f.FindingId=="FOLD90-REVIEW-001");
            var warn=DslEngineeringGate.DryRun(Json.Replace("{\"dslVersion\":","{\"validationPolicy\":{\"mode\":\"warn\",\"enforceEngineeringReview\":false},\"dslVersion\":"),out _);
            Assert.False(warn.CanExecute);Assert.Equal("NotEvaluated",warn.EngineeringReviewStatus);
            Assert.False(DslGeometryGate.DryRun(Json.Replace("PathExtruded","Polygon"),out _).CanExecuteGeometry);
            Assert.False(DslGeometryGate.DryRun(Json.Replace("\"height\":220","\"height\":215"),out _).CanExecuteGeometry);
            var input=ParametricComponentDesignInput.CreateDefaultFor(ParametricStructureType.SteelPlate);input.IsFoldedPlate90=true;
            var review=ParametricComponentEngineeringService.Execute(input);Assert.False(review.IsSafe);
            Assert.Empty(review.Steps);Assert.Empty(review.BomItems);Assert.Empty(review.DxfContent);
        }
        [Fact]
        public void CloneTemplateAndOutlineOverwriteGuard()
        {
            var p=new SteelStructureParams{StructureType=ParametricStructureType.SteelPlate,PlateShapeMode=SteelPlateShapeMode.PathExtruded,
                PlateOrientation=SteelPlateOrientation.Vertical,PlateThickness=6,Height=220,PlateContourSerialized=Raw,GeometryOnlyUnreviewed=true};
            var cloned=p.Clone();Assert.Equal(Raw,cloned.PlateContourSerialized);
            Assert.Throws<InvalidOperationException>(()=>p.SetPlateContourPoints(new[]{new Point2d(0,0),new Point2d(220,0)}));
            Assert.Equal(Raw,p.PlateContourSerialized);
            var from=AssemblyTemplateMember.FromParams(p,Point3d.Origin).ToParams(Point3d.Origin,0);
            Assert.Equal(Raw,from.PlateContourSerialized);Assert.Equal(6,from.PlateThickness);Assert.Equal(220,from.Height);
            Assert.True(from.GeometryOnlyUnreviewed);
        }
    }
}

using System.Linq;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Domain.Engineering;
using SteelStructureSuite.Services.Modeling;
using SteelStructureSuite.Services.Dsl;
using Xunit;

namespace SteelStructureSuite.Tests
{
    public sealed class SpiralStairFeedbackTests
    {
        private static SteelStructureParams Case(double h = 10000, double sweep = 720) =>
            new SteelStructureParams { StructureType = ParametricStructureType.SpiralStair, Span=7000, Length=850,
                Height=h, SubHeight=sweep, ColumnSection="C20a", BeamSection="P48x3.5" };

        [Fact]
        public void TenMetre720Degrees_UsesFullSweepAndRealStepCount()
        {
            var p=Case();
            var g=new SpiralStairGeometry(p);
            Assert.Equal(165,g.Steps);
            Assert.Equal(10000,g.Steps*g.Rise,6);
            Assert.Equal(850,g.Width,6);
            Assert.Equal(720,g.SweepRad*180/System.Math.PI,6);
            Assert.True(g.OuterArcRun<280);
            Assert.True(g.TurnClearance>4000);
            Assert.True(new SpiralStairGeometry(Case(10000,360)).Steps<g.Steps);
            Assert.True(new SpiralStairGeometry(Case(30000,720)).Steps>g.Steps);
            p.SpiralStepCount=111;
            p.SpiralTreadMode="WeldedAngle";
            var manual=new SpiralStairGeometry(p);
            Assert.True(manual.Welded);
            Assert.Equal(111,manual.Steps);
            Assert.Equal(111,new SpiralStairGeometry(p.Clone()).Steps);
        }

        [Fact]
        public void UnsupportedNativeHelixSweep_IsRejectedInsteadOfInflated()
        {
            Assert.Throws<System.ArgumentException>(()=>new SpiralStairGeometry(Case(10000,17)));
            Assert.Throws<System.ArgumentException>(()=>new SpiralStairGeometry(Case(.5,720)));
        }

        [Fact]
        public void TreadSpecification_MatchesCommonFoldedPlateAndWeldedAnglePractice()
        {
            var p=Case();
            var folded=new SpiralStairGeometry(p);
            Assert.Equal("FoldedPlate",p.SpiralTreadMode);
            Assert.Equal(280,p.SpiralTreadDepth,6);
            Assert.Equal(4,p.SpiralTreadThickness,6);
            Assert.Equal(40,p.SpiralTreadLipHeight,6);
            Assert.Contains("4mm",folded.TreadSpecification);
            Assert.Contains("280",folded.TreadSpecification);
            Assert.Contains("翻边 40",folded.TreadSpecification);
            p.SpiralTreadMode="WeldedAngle";
            var welded=new SpiralStairGeometry(p);
            Assert.Equal(50,p.SpiralAngleLeg,6);
            Assert.Equal(5,p.SpiralAngleThickness,6);
            Assert.Contains("L50×50×5",welded.TreadSpecification);
            Assert.Contains("角钢焊接",welded.TreadSpecification);
            p.SpiralStepCount=12;
            Assert.Equal(12,new SpiralStairGeometry(p).Steps);
        }

        [Fact]
        public void RealTwoTurnExampleCanUseGeometryOnlyWithoutEngineeringLoads()
        {
            const string raw="{\"dslVersion\":\"1.0.0\",\"structures\":[{\"id\":\"S\",\"structureType\":\"SpiralStair\",\"placement\":{\"mode\":\"world\",\"origin\":[0,0,0]},\"geometry\":{\"span\":7000,\"length\":850,\"height\":10000,\"subHeight\":720},\"sections\":{\"columnSection\":\"C20a\",\"beamSection\":\"P48x3.5\"},\"options\":{\"baseType\":\"None\",\"spiralStepCount\":165,\"spiralTreadMode\":\"FoldedPlate\"}}]}";
            var r=DslGeometryGate.DryRun(raw,out var plan);
            Assert.True(r.CanExecuteGeometry,string.Join(";",r.Diagnostics.Select(x=>x.Message)));
            Assert.Contains(r.Diagnostics,x=>x.Code=="DSL-SPIRAL-DIM-REVIEW");
            Assert.Null(Assert.IsType<CreateStructureOp>(Assert.Single(plan.Operations)).EngineeringInput);
        }

        [Fact]
        public void SkeletonAndDslRoundtrip_PreserveExplicitTreadParameters()
        {
            var g=StructureSkeletonBuilder.BuildStructureSkeleton(new SkeletonInput
            {
                StructureType=ParametricStructureType.SpiralStair,Span=7000,Length=850,Height=10000,SubHeight=720,
                SpiralStepCount=165
            });
            Assert.True(g.Members.Count>=165*4);
            var opt=DslRoundTripVerifier.BuildStructureOptions("Center","Vertical","Center",
                spiralStepCount:165,spiralTreadMode:"WeldedAngle",spiralTreadDepth:280,
                spiralTreadThickness:4,spiralTreadLipHeight:40,spiralAngleLeg:50,spiralAngleThickness:5);
            Assert.Equal(165,opt.SpiralStepCount);
            Assert.Equal("WeldedAngle",opt.SpiralTreadMode);
            Assert.Equal(50,opt.SpiralAngleLeg);
        }
    }
}

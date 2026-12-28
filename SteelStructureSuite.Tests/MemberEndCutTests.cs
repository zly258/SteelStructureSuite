using System.Linq;
using SteelStructureSuite.Domain.Dsl;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Services.Dsl;
using Xunit;

namespace SteelStructureSuite.Tests
{
    public class MemberEndCutTests
    {
        [Fact] public void PlanPreservesStockLengthAndRejectsOvercut()
        {
            var section = new SectionProfile { Shape=SectionShapeType.RectTube,H=140,B=80,Tw=4,Tf=4 };
            Assert.True(MemberEndCutGeometry.TryPlan(section,1000,45,0,0,-45,out var slopes,out var shifts));
            Assert.Equal(1,slopes[0],10);
            Assert.Equal(-1,slopes[3],10);
            Assert.Equal(40,shifts[0],8);
            Assert.Equal(70,shifts[1],8);
            Assert.False(MemberEndCutGeometry.TryPlan(section,100,45,0,45,0,out _,out _));
            Assert.False(MemberEndCutGeometry.TryPlan(section,1000,61,0,0,0,out _,out _));
            Assert.False(MemberEndCutGeometry.TryPlan(section,1000,double.NaN,0,0,0,out _,out _));
        }
        [Fact] public void StationCut_PreservesComplementarySectionsAndRejectsTooShort()
        {
            var box = new SectionProfile { Shape=SectionShapeType.RectTube,H=140,B=80,Tw=4,Tf=4 };
            Assert.True(MemberStationCutMath.TryPlan(box,false,1000,0,400,1,.5,0,0,0,0,out var p,out _));
            Assert.Equal(.49,p.FirstStockFraction,12);
            Assert.Equal(.31,p.SecondStartFraction,12);
            Assert.Equal(-45,p.FirstEndPitchDeg,12);
            Assert.Equal(45,p.SecondStartPitchDeg,12);
            Assert.Equal(-p.FirstEndYawDeg,p.SecondStartYawDeg,12);
            var edited=new SteelStructureParams{StructureType=ParametricStructureType.LinearSteelMember,Span=490,EndCutPitchDeg=p.FirstEndPitchDeg,EndCutYawDeg=p.FirstEndYawDeg};
            var reloaded=edited.Clone();reloaded.Span=650;
            Assert.Equal(p.FirstEndPitchDeg,reloaded.EndCutPitchDeg);
            Assert.Equal(p.FirstEndYawDeg,reloaded.EndCutYawDeg);
            Assert.True(MemberEndCutGeometry.TryPlan(box,reloaded.Span,0,0,reloaded.EndCutYawDeg,reloaded.EndCutPitchDeg,out _,out _));
            var copied=new SteelStructureParams();copied.CopyFrom(reloaded);
            Assert.Equal(p.FirstEndYawDeg,copied.EndCutYawDeg);
            Assert.False(MemberStationCutMath.TryPlan(box,false,1000,0,20,0,0,0,0,0,0,out _,out _));
            Assert.True(MemberStationCutMath.TryPlan(box,false,1000,0,20,0,0,0,0,0,0,out var cut,out _,false,true));
            Assert.Equal(.02,cut.SecondStartFraction,12);
            Assert.False(MemberStationCutMath.TryPlan(box,true,1000,0,200,0,0,0,0,0,0,out _,out _));
            Assert.False(MemberStationCutMath.TryPlan(box,false,1000,0,80,1,.5,0,0,0,0,out _,out _));
            var i=new SectionProfile{Shape=SectionShapeType.HBeam,H=200,B=150,Tw=8,Tf=12};
            Assert.True(MemberStationCutMath.TryPlan(i,false,800,600,500,0,0,0,0,0,0,out var q,out _));
            Assert.Equal(.5,q.FirstStockFraction,12);
            Assert.Equal(.5,q.SecondStartFraction,12);
            Assert.True(MemberStationCutMath.TryPlan(i,false,800,600,500,.5,0,0,0,0,0,out var oblique,out _));
            Assert.Equal(.55,oblique.FirstStockFraction,12);
            Assert.Equal(.45,oblique.SecondStartFraction,12);
        }
        [Fact] public void AsymmetricAngleUsesTrueMaterialExtremes()
        {
            var angle=new SectionProfile("L75x50x6",SectionShapeType.UnequalAngle,75,50,6,6);
            Assert.True(MemberEndCutGeometry.TrySupport(angle,1,1,out var min,out var max));
            Assert.Equal(-62.5,min,10); Assert.Equal(18.5,max,10);
            Assert.True(MemberEndCutGeometry.TryModelArea(angle,out var area)); Assert.Equal(714,area,10);
            Assert.True(MemberStationCutMath.TryPlan(angle,false,1000,0,400,1,1,0,0,0,0,out var p,out _));
            Assert.Equal(.4625,p.FirstStockFraction,12); Assert.Equal(.3815,p.SecondStartFraction,12);
            Assert.True(MemberEndCutGeometry.TryPlan(angle,1000,45,45,-45,-45,out _,out var offsets));
            Assert.Equal(18.5,offsets[0],10); Assert.Equal(62.5,offsets[1],10);
            Assert.False(MemberEndCutGeometry.TryPlan(angle,160,45,45,-45,-45,out _,out _));
        }
        [Fact] public void CircularAndUnequalFlangeUseActualProfileSupport()
        {
            var pipe=new SectionProfile("CHS",SectionShapeType.PipeTube,100,100,5,5);
            Assert.True(MemberEndCutGeometry.TrySupport(pipe,.6,.8,out var min,out var max));
            Assert.Equal(-50,min,10); Assert.Equal(50,max,10);
            var h=new SectionProfile("BHU",SectionShapeType.WeldedHBeamUnequal,200,80,6,8,160,10);
            Assert.True(MemberEndCutGeometry.TrySupport(h,1,1,out min,out max));
            Assert.Equal(-180,min,10); Assert.Equal(140,max,10);
            var t=new SectionProfile("T",SectionShapeType.TBeam,100,80,6,8);
            Assert.True(MemberEndCutGeometry.TrySupport(t,1,1,out min,out max));
            Assert.Equal(-53,min,10); Assert.Equal(90,max,10);
            foreach(var unsupported in new[]{SectionShapeType.CastellatedHBeam,SectionShapeType.CorrugatedWebHBeam,SectionShapeType.DoubleAngle})
            {
                h.Shape=unsupported;
                Assert.False(MemberEndCutGeometry.TryPlan(h,1000,45,0,0,0,out _,out _));
            }
        }
        [Theory]
        [InlineData("SHS80x80x4")]
        [InlineData("W8x18")]
        [InlineData("L75x50x6")]
        public void MiterFieldsSurviveNativeParsingAndIr(string profile)
        {
            string json = "{\"dslVersion\":\"1.0.0\",\"structures\":[{\"id\":\"CUT-1\",\"structureType\":\"LinearSteelMember\",\"placement\":{\"mode\":\"world\",\"origin\":[0,0,0]},\"geometry\":{\"span\":1000},\"sections\":{\"columnSection\":\"SHS80x80x4\"},\"options\":{\"baseType\":\"None\",\"startCutYawDeg\":45,\"endCutPitchDeg\":-45}}]}";
            var parsed=DslDocumentParser.Parse(json.Replace("SHS80x80x4",profile));
            var doc=parsed.Document;
            Assert.Equal(45,doc.Structures[0].Options.StartCutYawDeg);
            var semantic=DslSemanticValidator.ValidateAndHydrate(doc);
            Assert.True(semantic.IsValid,string.Join(";",semantic.Diagnostics.Select(x=>x.Message)));
            var plan=DslIrCompiler.Compile(semantic);
            var build=plan.Operations.OfType<CreateStructureOp>().Single().BuildSpec;
            Assert.Equal(45,build.StartCutYawDeg);
            Assert.Equal(-45,build.EndCutPitchDeg);
            Assert.True(DslRoundTripVerifier.Verify(doc).IsLossless);
            doc.Structures[0].Options.StartCutYawDeg=90;
            Assert.Contains(DslSemanticValidator.ValidateAndHydrate(doc).Diagnostics,d=>d.Code=="DSL-MITER-001");
        }
    }
}

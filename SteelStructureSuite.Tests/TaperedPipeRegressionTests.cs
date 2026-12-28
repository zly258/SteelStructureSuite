using System;
using System.Linq;
using SteelStructureSuite.Domain.Dsl;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Domain.Engineering;
using SteelStructureSuite.Services.Dsl;
using SteelStructureSuite.Services.Engineering;
using Xunit;
namespace SteelStructureSuite.Tests
{
    public class TaperedPipeRegressionTests
    {
        [Theory]
        [InlineData(60,110,7,1700,19,-11,23,14)]
        [InlineData(110,60,7,1700,-19,11,-23,-14)]
        [InlineData(105,105,5,1200,30,10,-12,16)]
        public void TrueTaperGrossVolumeAndIndependentEndMiterIntegral(double r0,double r1,double t,double l,double sy,double sp,double ey,double ep)
        {
            var s=new SectionProfile("synthetic",SectionShapeType.PipeTube,2*r0,2*r0,t,t);
            Assert.True(MemberEndCutGeometry.TryPlanTaperedPipe(s,l,2*r1,sy,sp,ey,ep,out var slopes,out var shifts,out double gross));
            Assert.Equal(Math.PI*l*t*(r0+r1-t),gross,7);
            double k=(r1-r0)/l,startQ=Math.Sqrt(slopes[0]*slopes[0]+slopes[1]*slopes[1]),endQ=Math.Sqrt(slopes[2]*slopes[2]+slopes[3]*slopes[3]);
            Assert.Equal(startQ*r0,shifts[0],8);Assert.Equal(endQ*r1,shifts[1],8);
            double a=MemberEndCutGeometry.TaperedEndRemovedVolume(r0,t,k,startQ);
            double b=MemberEndCutGeometry.TaperedEndRemovedVolume(r1,t,-k,endQ);
            Assert.True(a>0&&b>0&&a+b<gross);
            Assert.InRange(Math.Abs(a-Midpoint(r0,t,k,startQ)),0,Math.Max(.01,a*2e-6));
            Assert.InRange(Math.Abs(b-Midpoint(r1,t,-k,endQ)),0,Math.Max(.01,b*2e-6));
            if(r0==r1)Assert.Equal(Math.PI*t*(2*r0-t)*r0*startQ,a,5);
            Assert.True(MemberEndCutGeometry.TryTaperedPipeBill(s,l,2*r1,out var kg,out var kgM,out var outside));
            Assert.Equal(gross*7.85e-6,kg,8);Assert.Equal(kg*1000/l,kgM,8);
            Assert.Equal(Math.PI*(r0+r1)*Math.Sqrt(l*l+(r1-r0)*(r1-r0))*1e-6,outside,8);
        }
        // Independent uniform midpoint integration (not the adaptive Simpson routine).
        private static double Midpoint(double r,double t,double k,double q)
        {
            double depth=2*q*r/(1-q*k),sum=0;const int n=120000;
            for(int i=0;i<n;i++)
            {
                double z=depth*(i+.5)/n,rad=r+k*z,x=r-z/q;
                double disk(double rr)
                {
                    if(x>=rr)return Math.PI*rr*rr;if(x<=-rr)return 0;
                    double h=Math.Sqrt(Math.Max(0,rr*rr-x*x));
                    return rr*rr*(Math.PI-Math.Acos(x/rr))+x*h;
                }
                sum+=disk(rad)-disk(rad-t);
            }
            return sum*depth/n;
        }
        [Theory]
        [InlineData(-1,120,140,1000,0,0)]
        [InlineData(0,120,140,1000,0,0)]
        [InlineData(6,12,140,1000,0,0)]
        [InlineData(6,120,141,1000,0,0)]
        [InlineData(6,120,140,1000,61,0)]
        [InlineData(6,120,140,2,30,30)]
        [InlineData(6,100001,140,1000,0,0)]
        public void RejectsInvalidThicknessDiameterSectionOrCuts(double wall,double endDia,double B,double length,double sy,double ey)
        {
            var sec=new SectionProfile("P",SectionShapeType.PipeTube,140,B,wall,wall);
            Assert.False(MemberEndCutGeometry.TryPlanTaperedPipe(sec,length,endDia,sy,0,ey,0,out _,out _,out _));
        }
        [Fact]
        public void SyntheticWorldSlopeTaperRoundTripAndDirectEngineeringFailure()
        {
            const string text="{\"dslVersion\":\"1.0.0\",\"structures\":[{\"id\":\"T\",\"structureType\":\"LinearSteelMember\",\"placement\":{\"mode\":\"world\",\"origin\":[10,20,30],\"rotationDeg\":37},\"geometry\":{\"span\":1500},\"sections\":{\"columnSection\":\"P140x6\"},\"options\":{\"baseType\":\"None\",\"endPointOffsetZ\":315,\"sectionRollDeg\":-30,\"memberTaperEndDiameterMm\":96,\"startCutYawDeg\":17,\"startCutPitchDeg\":-9,\"endCutYawDeg\":-21,\"endCutPitchDeg\":13}}]}";
            var gate=DslGeometryGate.DryRun(text,out var plan);
            Assert.True(gate.CanExecuteGeometry,string.Join(";",gate.Diagnostics.Select(x=>x.Message)));
            var s=Assert.IsType<CreateStructureOp>(Assert.Single(plan.Operations)).BuildSpec;
            Assert.Equal(96,s.MemberTaperEndDiameterMm);Assert.Equal(17,s.StartCutYawDeg);Assert.Equal(-9,s.StartCutPitchDeg);
            Assert.Equal(-21,s.EndCutYawDeg);Assert.Equal(13,s.EndCutPitchDeg);Assert.Equal(-30,s.SectionRollDeg);
            Assert.True(DslRoundTripVerifier.Verify(DslDocumentParser.Parse(text).Document).IsLossless);
            Assert.Contains("memberTaperEndDiameterMm",DslCapabilityCatalogExporter.ExportDslSchemaJson());
            Assert.False(DslGeometryGate.DryRun(text.Replace("96,","0,"),out _).CanExecuteGeometry);
            Assert.False(DslGeometryGate.DryRun(text.Replace("\"startCutYawDeg\":17","\"memberMachining\":\"H,Web,400,0,12\",\"startCutYawDeg\":17"),out _).CanExecuteGeometry);
            Assert.False(DslGeometryGate.DryRun(text.Replace("P140x6","UNKNOWN-SYNTHETIC"),out _).CanExecuteGeometry);
            var strict=DslEngineeringGate.DryRun(text,out _);Assert.False(strict.CanExecute);
            Assert.Contains(strict.NodeResults.SelectMany(n=>n.Findings),r=>r.FindingId=="TAPER-REVIEW-001");
            var warn=DslEngineeringGate.DryRun(text.Replace("{\"dslVersion\":","{\"validationPolicy\":{\"mode\":\"warn\",\"enforceEngineeringReview\":false},\"dslVersion\":"),out _);
            Assert.False(warn.CanExecute);
            Assert.Contains(warn.NodeResults.SelectMany(n=>n.Findings),r=>r.FindingId=="TAPER-REVIEW-001");
            Assert.Equal("NotEvaluated",warn.EngineeringReviewStatus);
            var input=ParametricComponentDesignInput.CreateDefaultFor(ParametricStructureType.LinearSteelMember);
            input.MemberTaperEndDiameterMm=96;
            var review=ParametricComponentEngineeringService.Execute(input);
            Assert.False(review.IsSafe);Assert.Equal(1,review.Review.FailCount);Assert.Empty(review.Steps);
            Assert.Empty(review.BomItems);Assert.Empty(review.DxfContent);
            Assert.Contains("未评估",review.HtmlReport);
        }
    }
}

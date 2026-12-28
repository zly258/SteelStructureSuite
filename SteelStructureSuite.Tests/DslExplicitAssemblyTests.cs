using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Xunit;
using SteelStructureSuite.Services.Dsl;
namespace SteelStructureSuite.Tests
{
    public class DslExplicitAssemblyTests
    {
        const string Source="""
          {"dslVersion":"1.0.0","metadata":{"units":{"length":"mm","angle":"deg"}},"structures":[
          {"id":"P1","tag":"P1","structureType":"ProfileExtrusion","material":"Q355B","placement":{"mode":"world","origin":[0,0,0]},"profileExtrusion":{"profile":[[0,0],[40,0],[40,20],[0,20]],"axisX":[1,0,0],"axisY":[0,1,0],"direction":[0,0,1],"lengthMm":10,"role":"plate","holes":[[20,10,4]]}},
          {"id":"B1","tag":"B1","structureType":"ProfileRevolution","material":"Q355B","placement":{"mode":"world","origin":[0,0,30]},"profileRevolution":{"axis":[0,0,1],"radialDirection":[1,0,0],"radiusMm":150,"sweepDeg":90,"role":"member","circularTube":{"outerDiameterMm":48.3,"wallThicknessMm":5}}}]}
          """;
        static string Recipe(string target="profileExtrusion.lengthMm",string node="P1",string parameter="T",double coefficient=1,double offset=0)
        {
            return JsonSerializer.Serialize(new {version=1,sourceSha256=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Source))).ToLowerInvariant(),parameters=new[]{new{name="T",type="length",defaultValue="10",min=8d,max=20d},new{name="A",type="angle",defaultValue="90",min=60d,max=120d}},bindings=new[]{new{nodeId=node,target,constant=offset,terms=new[]{new{parameter,coefficient}}}}});
        }
        [Fact] public void ExactExtrusionAndRevolutionMaterialize()
        {
            string changed=DslAssemblyParameters.Resolve(Source,Recipe(),new Dictionary<string,string>{{"T","12"}});
            Assert.True(DslGeometryGate.DryRun(changed,out var plan).CanExecuteGeometry);
            Assert.Equal(12,plan.Operations.OfType<CreateProfileExtrusionOp>().Single().Spec.LengthMm);
            changed=DslAssemblyParameters.Resolve(Source,Recipe("profileRevolution.sweepDeg","B1","A"),new Dictionary<string,string>{{"A","100"}});
            Assert.True(DslGeometryGate.DryRun(changed,out plan).CanExecuteGeometry);
            Assert.Equal(100,plan.Operations.OfType<CreateProfileRevolutionOp>().Single().Source.ProfileRevolution.SweepDeg);
        }
        [Theory]
        [InlineData("profileExtrusion.profile[00][0]","P1","T",0,0)]
        [InlineData("profileExtrusion.profile[0][2]","P1","T",0,0)]
        [InlineData("profileExtrusion.sourceId","P1","T",0,0)]
        [InlineData("profileExtrusion.lengthMm","P1","A",0,10)]
        [InlineData("profileRevolution.sweepDeg","B1","T",9,0)]
        [InlineData("profileExtrusion.lengthMm","P1","T",2,0)]
        public void RejectNoncanonicalWrongUnitAndWrongDefault(string target,string node,string param,double coeff,double offset)
            =>Assert.ThrowsAny<Exception>(()=>DslAssemblyParameters.Resolve(Source,Recipe(target,node,param,coeff,offset)));

        [Fact] public void MachiningStationIsSourceBoundAndGeometryRechecked()
        {
            const string source="""{"dslVersion":"1.0.0","structures":[{"id":"A","structureType":"LinearSteelMember","placement":{"mode":"world","origin":[0,0,0]},"geometry":{"span":360},"sections":{"columnSection":"L100x100x8"},"options":{"baseType":"None","memberMachining":"H,LegH,100,15,22;H,LegH,230,15,22"}}]}""";
            string Recipe(string target="options.memberMachining[1].station",double coefficient=1)
                =>JsonSerializer.Serialize(new {version=1,sourceSha256=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(source))).ToLowerInvariant(),parameters=new[]{new{name="S",type="length",defaultValue="230",min=100d,max=400d}},bindings=new[]{new{nodeId="A",target,terms=new[]{new{parameter="S",coefficient}}}}});
            var edited=DslAssemblyParameters.Resolve(source,Recipe(),new Dictionary<string,string>{{"S","280"}});
            Assert.Contains("H,LegH,100,15,22;H,LegH,280,15,22",edited);
            Assert.True(DslGeometryGate.DryRun(edited,out _).CanExecuteGeometry);
            var outside=DslAssemblyParameters.Resolve(source,Recipe(),new Dictionary<string,string>{{"S","400"}});
            Assert.False(DslGeometryGate.DryRun(outside,out _).CanExecuteGeometry);
            Assert.ThrowsAny<Exception>(()=>DslAssemblyParameters.Resolve(source,Recipe("options.memberMachining[2].station")));
            Assert.ThrowsAny<Exception>(()=>DslAssemblyParameters.Resolve(source,Recipe("options.memberMachining[01].station")));
            Assert.ThrowsAny<Exception>(()=>DslAssemblyParameters.Resolve(source,Recipe(coefficient:2)));
        }
    }
}

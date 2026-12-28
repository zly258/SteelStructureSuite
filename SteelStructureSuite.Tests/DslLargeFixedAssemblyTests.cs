using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using SteelStructureSuite.Services.Dsl;
using Xunit;
namespace SteelStructureSuite.Tests
{
    public class DslLargeFixedAssemblyTests
    {
        static string Source(int count,string kind="LinearSteelMember")=>JsonSerializer.Serialize(new{dslVersion="1.0.0",structures=Enumerable.Range(1,count).Select(i=>new{id="M"+i,tag="M"+i,structureType=kind,placement=new{mode="world",origin=new[]{10d*i,0d,0d}},options=new{endPointOffsetZ=10d}})});
        static string Recipe(string source,double coeff=1)=>JsonSerializer.Serialize(new {version=1,sourceSha256=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(source))).ToLowerInvariant(),parameters=new[]{new{name="Rise",type="length",defaultValue="10",min=5,max=20}},bindings=new[]{new{nodeId="M1",target="endPointOffsetZ",terms=new[]{new{parameter="Rise",coefficient=coeff}}}}});
        [Fact] public void FixedLargeLimitAndExactSlopeBinding()
        {
            var single=Source(1);Assert.NotEmpty(DslAssemblyParameters.Resolve(single,Recipe(single)));
            var source=Source(866);var result=DslAssemblyParameters.Resolve(source,Recipe(source),new Dictionary<string,string>{{"Rise","15"}});
            using var doc=JsonDocument.Parse(result);Assert.Equal(866,doc.RootElement.GetProperty("structures").GetArrayLength());
            Assert.Equal(15,doc.RootElement.GetProperty("structures")[0].GetProperty("options").GetProperty("endPointOffsetZ").GetDouble());
            source=Source(1491);Assert.NotEmpty(DslAssemblyParameters.Resolve(source,Recipe(source)));
            source=Source(2000);Assert.NotEmpty(DslAssemblyParameters.Resolve(source,Recipe(source)));
            source=Source(2001);Assert.ThrowsAny<Exception>(()=>DslAssemblyParameters.Resolve(source,Recipe(source)));
            Assert.Equal(2000,DslAssemblyParameters.MemberLimit(1));
            Assert.Equal(500,DslAssemblyParameters.MemberLimit(2));
        }
        [Fact] public void RepeatedTopologyDoesNotInheritRaisedFixedBudget()
        {
            (string source,string recipe) Candidate(int total)
            {
                var members=Enumerable.Range(1,total-2).Select(i=>new{id="M"+i,tag="M"+i,structureType="LinearSteelMember",placement=new{mode="world",origin=new[]{10d*i,0d,0d}},options=new{endPointOffsetZ=10d}})
                  .Concat(Enumerable.Range(1,2).Select(i=>new{id="R"+i.ToString("D2"),tag="R"+i.ToString("D2"),structureType="LinearSteelMember",placement=new{mode="world",origin=new[]{0d,100d*(i-1),0d}},options=new{endPointOffsetZ=10d}}));
                string source=JsonSerializer.Serialize(new{dslVersion="1.0.0",structures=members});
                object Expr(int v)=>new{constant=v,terms=new[]{new{parameter="Count",coefficient=0}}};
                string recipe=JsonSerializer.Serialize(new {version=2,sourceSha256=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(source))).ToLowerInvariant(),
                    parameters=new[]{new{name="Rise",type="length",defaultValue="10",min=5,max=20},new{name="Count",type="integer",defaultValue="2",min=2,max=3}},
                    bindings=new[]{new{nodeId="M1",target="endPointOffsetZ",terms=new[]{new{parameter="Rise",coefficient=1}}}},
                    repeats=new[]{new{nodePrefix="R",idDigits=2,countParameter="Count",axis="Y",start=Expr(0),end=Expr(100),minimumSpacing=Expr(50),contactTargets=new[]{"M1"}}}});
                return (source,recipe);
            }
            var c=Candidate(500);using var doc=JsonDocument.Parse(DslAssemblyParameters.Resolve(c.source,c.recipe));
            Assert.Equal(500,doc.RootElement.GetProperty("structures").GetArrayLength());
            Assert.ThrowsAny<Exception>(()=>DslAssemblyParameters.Resolve(c.source,c.recipe,new Dictionary<string,string>{{"Count","3"}}));
            c=Candidate(501);Assert.ThrowsAny<Exception>(()=>DslAssemblyParameters.Resolve(c.source,c.recipe));
        }
        [Fact] public void ThinOverlapOnLargeFaceCannotBeDiscarded()
        {
            Assert.True(AssemblyGeometryComparison.PotentialOverlap(1000,1000,5e-7,.001));
            Assert.False(AssemblyGeometryComparison.PotentialOverlap(1000,1000,5e-10,.001));
            Assert.True(AssemblyGeometryComparison.PotentialOverlap(1000,1000,5e-10,0));
            Assert.True(AssemblyGeometryComparison.PotentialOverlap(1,1,.001,.001));
            Assert.False(AssemblyGeometryComparison.PotentialOverlap(1000,1000,0,0));
            Assert.ThrowsAny<Exception>(()=>AssemblyGeometryComparison.PotentialOverlap(double.NaN,1,1,.001));
        }
        [Fact] public void SlopeCannotBindWrongTypeOrMismatchDefault()
        {
            var source=Source(1,"SteelPlate");Assert.ThrowsAny<Exception>(()=>DslAssemblyParameters.Resolve(source,Recipe(source)));
            source=Source(1);Assert.ThrowsAny<Exception>(()=>DslAssemblyParameters.Resolve(source,Recipe(source,2)));
        }
    }
}

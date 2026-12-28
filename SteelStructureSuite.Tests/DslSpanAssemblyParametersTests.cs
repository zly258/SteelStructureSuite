using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json.Nodes;
using SteelStructureSuite.Domain.Dsl;
using SteelStructureSuite.Services.Dsl;
using Xunit;
namespace SteelStructureSuite.Tests
{
    public class DslSpanAssemblyParametersTests
    {
        private static (string source,string recipe) Fixture()
        {
            var dir=new DirectoryInfo(AppContext.BaseDirectory);
            while(dir!=null&&!Directory.Exists(Path.Combine(dir.FullName,"workbench","tests","fixtures","parametric_span_regression")))dir=dir.Parent;
            if(dir==null)throw new DirectoryNotFoundException("Synthetic span regression fixture");
            string path=Path.Combine(dir.FullName,"workbench","tests","fixtures","parametric_span_regression","span_regression.dsl.json");
            return(File.ReadAllText(path),File.ReadAllText(DslAssemblyParameters.SidecarPath(path)));
        }
        [Theory]
        [InlineData(300,5)]
        [InlineData(400,7)]
        [InlineData(500,9)]
        public void ActualNativeGeometryGateAndRealHoleCount(int span,int expected)
        {
            var (source,recipe)=Fixture();
            string resolved=DslAssemblyParameters.Resolve(source,recipe,new Dictionary<string,string>{{"S",span.ToString()}},out var contacts);
            var d=DslDocumentParser.Parse(resolved).Document;
            Assert.Equal(4,d.Structures.Count);Assert.Equal(4,contacts.Count);
            Assert.Equal(expected,d.Structures[3].ProfileExtrusion.Holes.Count);
            Assert.Equal(span,d.Structures[2].Geometry.Span.Value,7);
            Assert.Equal(span,double.Parse(d.Structures[2].Options.MemberMachining.Split(';')[1].Split(',')[5],System.Globalization.CultureInfo.InvariantCulture),7);
            var r=DslGeometryGate.DryRun(resolved,out var plan);
            Assert.True(r.CanExecuteGeometry);Assert.Equal(4,plan.Operations.Count);
        }
        [Fact]
        public void RejectsChangedDefaultHoleArrayRestationAndArbitrarySourceSlots()
        {
            var (source,recipe)=Fixture();
            void Reject(Action<JsonObject> edit)
            {
                var r=JsonNode.Parse(recipe).AsObject();edit(r);
                Assert.ThrowsAny<ArgumentException>(()=>DslAssemblyParameters.Resolve(source,r.ToJsonString(),new Dictionary<string,string>{{"S","300"}}));
            }
            Reject(r=>r["holeArrays"][0]["pitchUMm"]=90);
            Reject(r=>r["holeArrays"][0]["rowCount"]=128);
            Reject(r=>r["holeArrays"].AsArray().Add(r["holeArrays"][0].DeepClone()));
            Reject(r=>r["bindings"][2]["target"]="options.memberMachining[0].fishmouthEndStation");
            Reject(r=>r["bindings"][2]["target"]="options.memberMachining[01].fishmouthEndStation");
            Reject(r=>r["bindings"][2]["constant"]=1);
            Reject(r=>{r["bindings"][2]["constant"]=400;r["bindings"][2]["terms"][0]["coefficient"]=0;});
            Reject(r=>r["bindings"].AsArray().Add(JsonNode.Parse("{\"nodeId\":\"P\",\"target\":\"profileExtrusion.holes[0][0]\",\"constant\":-150,\"terms\":[{\"parameter\":\"S\",\"coefficient\":0}]}")));
        }
    }
}

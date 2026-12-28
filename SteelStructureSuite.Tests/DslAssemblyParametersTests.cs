using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SteelStructureSuite.Domain.Dsl;
using SteelStructureSuite.Services.Dsl;
using Xunit;

namespace SteelStructureSuite.Tests
{
    public class DslAssemblyParametersTests
    {
        private static string SourcePath()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while(dir!=null&&!Directory.Exists(Path.Combine(dir.FullName,"workbench","tests","fixtures","archived_cases","industrial_grids")))dir=dir.Parent;
            if(dir==null)throw new DirectoryNotFoundException("workbench/tests/fixtures/archived_cases/industrial_grids");
            return Directory.GetFiles(Path.Combine(dir.FullName,"workbench","tests","fixtures","archived_cases","industrial_grids"),"Welded_Steel_Grid_Dual_Units.dsl.json").Single();
        }
        [Fact] public void FhwaDefaultsAndEditedSizesGenerateRealMembers()
        {
            string path=SourcePath(), source=File.ReadAllText(path), recipe=File.ReadAllText(DslAssemblyParameters.SidecarPath(path));
            var baseline=DslDocumentParser.Parse(source).Document;
            var materialized=DslAssemblyParameters.Resolve(source,recipe);
            var result=DslDocumentParser.Parse(materialized).Document;
            var report=DslGeometryGate.DryRun(materialized,out var plan);
            Assert.True(report.CanExecuteGeometry,string.Join(";",report.Diagnostics.Select(x=>x.Message)));
            Assert.Equal(35,plan.Operations.Count);
            Assert.Equal(35,result.Structures.Count);
            foreach(var s in baseline.Structures.Zip(result.Structures,(a,b)=>(a,b)))
            {
                Assert.Equal(s.a.Id,s.b.Id);Assert.Equal(s.a.Tag,s.b.Tag);Assert.Equal(s.a.Sections.ColumnSection,s.b.Sections.ColumnSection);
                Assert.Equal(s.a.Geometry.Span.Value,s.b.Geometry.Span.Value,7);
                for(int i=0;i<3;i++)Assert.InRange(Math.Abs(s.a.Placement.Origin[i]-s.b.Placement.Origin[i]),0,0.01);
            }
            var edits=new Dictionary<string,string>{{"AWidth","2100"},{"BWidth","2700"},{"BeamLength","2200"},{"BeamSection","HN300x150x6.5x9"},{"RailSection","SHS80x80x5"}};
            string changed=DslAssemblyParameters.Resolve(source,recipe,edits);
            Assert.Equal(changed,DslAssemblyParameters.Resolve(source,recipe,edits));
            var r=DslGeometryGate.DryRun(changed,out var p);
            Assert.True(r.CanExecuteGeometry,string.Join(";",r.Diagnostics.Select(x=>x.Message)));
            Assert.All(p.Operations.OfType<CreateStructureOp>(),x=>Assert.Null(x.EngineeringInput));
            var d=DslDocumentParser.Parse(changed).Document;
            Assert.Equal(35,d.Structures.Count);
            Assert.Equal(2200,d.Structures[0].Geometry.Span.Value,7);
            Assert.Equal(150,d.Structures[0].Placement.Origin[2],7);
            Assert.Equal(340,d.Structures[4].Placement.Origin[2],7);
            Assert.Equal(2080.95,d.Structures[4].Geometry.Span.Value,7);
            Assert.Equal("SHS80x80x5",d.Structures[4].Sections.ColumnSection);
            Assert.Equal("HN300x150x6.5x9",d.Structures[0].Sections.ColumnSection);
            Assert.Contains("DerivedGeometryOnly",changed);
            Assert.Equal(source,File.ReadAllText(path));
        }
        [Fact] public void OptionalSchemaAcceptsMappedJsonKeyButRejectsUnknownOrDuplicateKeys()
        {
            string path=SourcePath(), source=File.ReadAllText(path), recipe=File.ReadAllText(DslAssemblyParameters.SidecarPath(path));
            var doc=System.Text.Json.Nodes.JsonNode.Parse(source);
            doc["$schema"]="https://steelstructuresuite.local/schemas/dsl-v1.0.schema.json";
            string WithFingerprint(string input)
            {
                var r=System.Text.Json.Nodes.JsonNode.Parse(recipe);
                r["sourceSha256"]=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(input))).ToLowerInvariant();
                return r.ToJsonString();
            }
            string valid=doc.ToJsonString();
            string compiled=DslAssemblyParameters.Resolve(valid,WithFingerprint(valid));
            Assert.Equal(doc["$schema"].GetValue<string>(),System.Text.Json.Nodes.JsonNode.Parse(compiled)["$schema"].GetValue<string>());
            Assert.True(DslGeometryGate.DryRun(compiled,out var plan).CanExecuteGeometry);
            Assert.Equal(35,plan.Operations.Count);
            foreach(string invalid in new[]{
                valid.Insert(1,"\"$schema\":\"other\","),
                valid.Insert(1,"\"$schemA\":\"other\","),
                valid.Insert(1,"\"item\":\"other\","),
                valid.Replace("\"https://steelstructuresuite.local/schemas/dsl-v1.0.schema.json\"","123")
            })
                Assert.Throws<ArgumentException>(()=>DslAssemblyParameters.Resolve(invalid,WithFingerprint(invalid)));
        }

        [Fact] public void FhwaRepeatCountChangesTopologyAndRetainsOrdinalIdentity()
        {
            string path=SourcePath(), source=File.ReadAllText(path), recipe=File.ReadAllText(DslAssemblyParameters.SidecarPath(path));
            var baseline=DslDocumentParser.Parse(source).Document.Structures.Select(s=>s.Id).ToList();
            foreach(var tuple in new[]{(10,1955.8,"W8x18","HSS3x3x3/16"),(13,1955.8,"W8x18","HSS3x3x3/16"),(14,2200d,"W8x18","SHS80x80x5"),(16,2400d,"HN300x150x6.5x9","SHS80x80x5")})
            {
                var values=new Dictionary<string,string>{{"RailCount",tuple.Item1.ToString(System.Globalization.CultureInfo.InvariantCulture)},{"BeamLength",tuple.Item2.ToString(System.Globalization.CultureInfo.InvariantCulture)},{"BeamSection",tuple.Item3},{"RailSection",tuple.Item4}};
                string json=DslAssemblyParameters.Resolve(source,recipe,values,out var contacts);
                Assert.Equal(json,DslAssemblyParameters.Resolve(source,recipe,values));
                var report=DslGeometryGate.DryRun(json,out var plan);
                Assert.True(report.CanExecuteGeometry,string.Join("; ",report.Diagnostics.Select(x=>x.Message)));
                int count=tuple.Item1;
                Assert.Equal(9+2*count,plan.Operations.Count);
                Assert.Equal(9*count,contacts.Count);
                Assert.All(plan.Operations.OfType<CreateStructureOp>(),op=>Assert.Null(op.EngineeringInput));
                var doc=DslDocumentParser.Parse(json).Document;
                var delta=AssemblyMembershipChange.Compare(baseline,doc.Structures.Select(s=>s.Id));
                Assert.Equal(Math.Max(0,(count-13)*2),delta.Added.Count);
                Assert.Equal(Math.Max(0,(13-count)*2),delta.Removed.Count);
                Assert.Equal(9+2*Math.Min(count,13),delta.Retained.Count);
                Assert.Equal(contacts.Count,contacts.Select(p=>string.Join("/",p.OrderBy(x=>x))).Distinct().Count());
                var rails=doc.Structures.Where(s=>s.Id.StartsWith("A_R_")).ToList();
                Assert.Equal(count,rails.Count);
                Assert.Equal("A_R_01",rails[0].Id);Assert.Equal("A_R_"+count.ToString("D2"),rails.Last().Id);
                Assert.All(rails,s=>Assert.Equal(tuple.Item4,s.Sections.ColumnSection));
                double size=SteelStructureSuite.Services.Catalog.SectionCatalogService.TryFindByName(tuple.Item4).B;
                Assert.InRange(Math.Abs(rails[0].Placement.Origin[1]-(25.4+size/2)),0,0.00001);
                Assert.InRange(Math.Abs(rails.Last().Placement.Origin[1]-(tuple.Item2-25.4-size/2)),0,0.00001);
                for(int i=1;i<count;i++)Assert.True(rails[i].Placement.Origin[1]-rails[i-1].Placement.Origin[1]-size>=50-0.00001);
            }
            foreach(string invalid in new[]{"1","17","12.5","16"})
                Assert.Throws<ArgumentException>(()=>DslAssemblyParameters.Resolve(source,recipe,new Dictionary<string,string>{{"RailCount",invalid}}));
            Assert.Throws<ArgumentException>(()=>DslAssemblyParameters.Resolve(source,recipe.Replace("\"version\": 2","\"version\": 1")));
            Assert.Throws<ArgumentException>(()=>DslAssemblyParameters.Resolve(source,recipe.Replace("\"nodePrefix\": \"A_R_\"","\"nodePrefix\": \"A_W_\"")));
            Assert.Throws<ArgumentException>(()=>DslAssemblyParameters.Resolve(source,recipe.Replace("\"A_R_\"","\"B_R_\"")));
            Assert.Equal(source,File.ReadAllText(path));
        }
        [Fact] public void RepeatMustMatchSourceAndCannotBindRemovedOrRepeatedContactTarget()
        {
            string path=SourcePath(), source=File.ReadAllText(path), recipe=File.ReadAllText(DslAssemblyParameters.SidecarPath(path));
            var doc=System.Text.Json.Nodes.JsonNode.Parse(source);
            var rail=doc["structures"].AsArray().Single(s=>s["id"].GetValue<string>()=="A_R_02");
            rail["geometry"]["span"]=rail["geometry"]["span"].GetValue<double>()+1;
            string tampered=doc.ToJsonString();
            var bad=System.Text.Json.Nodes.JsonNode.Parse(recipe);
            bad["sourceSha256"]=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(tampered))).ToLowerInvariant();
            Assert.Throws<ArgumentException>(()=>DslAssemblyParameters.Resolve(tampered,bad.ToJsonString()));
            bad=System.Text.Json.Nodes.JsonNode.Parse(recipe);
            bad["repeats"][0]["contactTargets"][0]="B_R_01";
            Assert.Throws<ArgumentException>(()=>DslAssemblyParameters.Resolve(source,bad.ToJsonString()));
            bad=System.Text.Json.Nodes.JsonNode.Parse(recipe);
            bad["bindings"].AsArray().Add(System.Text.Json.Nodes.JsonNode.Parse("{\"nodeId\":\"A_R_02\",\"target\":\"span\",\"terms\":[{\"parameter\":\"AWidth\",\"coefficient\":1}]}"));
            Assert.Throws<ArgumentException>(()=>DslAssemblyParameters.Resolve(source,bad.ToJsonString()));
            // Duplicate IDs must be rejected even when only casing changes.
            Assert.Throws<ArgumentException>(()=>AssemblyMembershipChange.Compare(new[]{"A_R_01","a_r_01"},new[]{"A_R_01"}));
        }

        [Fact] public void ShapeComparisonRejectsEqualEnvelopeEqualVolumeWithDifferentMaterialLocation()
        {
            // A/B: the same 10x10x10 cube, each minus a disjoint interior 2x2x2 cavity.
            // Both extents are [0,10]^3 and both volumes 992; their common volume
            // is 1000-8-8=984. Old extent+volume test would accept this counterfeit.
            Assert.True(AssemblyGeometryComparison.SameVolume(992,992));
            Assert.True(AssemblyGeometryComparison.SameOccupiedVolume(992,992,992));
            Assert.False(AssemblyGeometryComparison.SameOccupiedVolume(992,992,984));
            Assert.False(AssemblyGeometryComparison.SameOccupiedVolume(992,992,0));
            Assert.False(AssemblyGeometryComparison.SameOccupiedVolume(992,992,double.NaN));
            Assert.False(AssemblyGeometryComparison.SameOccupiedVolume(992,992,double.PositiveInfinity));
            Assert.False(AssemblyGeometryComparison.SameOccupiedVolume(992,992,993));
            Assert.False(AssemblyGeometryComparison.SameOccupiedVolume(double.NaN,992,992));
            Assert.False(AssemblyGeometryComparison.SameOccupiedVolume(992,0,992));
            Assert.True(AssemblyGeometryComparison.SameOccupiedVolume(992,992,991.9996));
            Assert.False(AssemblyGeometryComparison.SameOccupiedVolume(992,992,991.9993));
            // Enormous volume never permits a substantial missing solid on relative error alone.
            Assert.Equal(0.1,AssemblyGeometryComparison.Tolerance(1e12,1e12));
            Assert.False(AssemblyGeometryComparison.SameOccupiedVolume(1e12,1e12,1e12-1));
        }

        [Fact] public void InvalidAndUnboundOverridesNeverMaterialize()
        {
            string path=SourcePath(),source=File.ReadAllText(path),recipe=File.ReadAllText(DslAssemblyParameters.SidecarPath(path));
            foreach(var invalid in new[]{new Dictionary<string,string>{{"BeamLength","NaN"}},new Dictionary<string,string>{{"AWidth","0"}},new Dictionary<string,string>{{"BeamSection","MadeUp"}},new Dictionary<string,string>{{"eval","x"}}})
                Assert.Throws<ArgumentException>(()=>DslAssemblyParameters.Resolve(source,recipe,invalid));
            Assert.Throws<ArgumentException>(()=>DslAssemblyParameters.Resolve(source+" ",recipe));
            Assert.Throws<ArgumentException>(()=>DslAssemblyParameters.Resolve(source,recipe.Replace("\"target\": \"originX\"","\"target\": \"id\"")));
        }
    }
}

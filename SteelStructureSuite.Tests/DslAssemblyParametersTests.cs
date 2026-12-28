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
            while(dir!=null&&!Directory.Exists(Path.Combine(dir.FullName,"dsl","industrial_grids")))dir=dir.Parent;
            if(dir==null)throw new DirectoryNotFoundException("dsl/industrial_grids");
            return Directory.GetFiles(Path.Combine(dir.FullName,"dsl","industrial_grids"),"FHWA*.dsl.json").Single();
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

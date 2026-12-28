using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SteelStructureSuite.Domain.Dsl;
using SteelStructureSuite.Services.Dsl;
using Xunit;

namespace SteelStructureSuite.Tests
{
    public class LadderParametricAssemblyTests
    {
        private static string SourcePath()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !Directory.Exists(Path.Combine(dir.FullName,"dsl","industrial_access"))) dir=dir.Parent;
            if (dir==null) throw new DirectoryNotFoundException("dsl/industrial_access");
            return Path.Combine(dir.FullName,"dsl","industrial_access","Industrial_Access_Ladder_L2001.dsl.json");
        }
        [Fact]
        public void L2001DefaultAndEditedWidthRegenerateFixedTopology()
        {
            string path=SourcePath(), source=File.ReadAllText(path), recipe=File.ReadAllText(DslAssemblyParameters.SidecarPath(path));
            var baseline=DslDocumentParser.Parse(source).Document;
            var result=DslDocumentParser.Parse(DslAssemblyParameters.Resolve(source,recipe)).Document;
            Assert.Equal(16,baseline.Structures.Count);
            Assert.Equal(16,result.Structures.Count);
            Assert.Equal(22,DslAssemblyParameters.ReadRecipe(recipe).Contacts.Count);
            foreach(var s in baseline.Structures.Zip(result.Structures,(a,b)=>(a,b)))
            {
                Assert.Equal(s.a.Id,s.b.Id);Assert.Equal(s.a.Tag,s.b.Tag);
                Assert.Equal(s.a.Sections?.ColumnSection,s.b.Sections?.ColumnSection);
                Assert.Equal(s.a.Geometry.Span,s.b.Geometry.Span);
                Assert.Equal(s.a.Geometry.Height,s.b.Geometry.Height);
                Assert.Equal(s.a.Options.PlateContourSerialized,s.b.Options.PlateContourSerialized);
                for(int i=0;i<3;i++) Assert.Equal(s.a.Placement.Origin[i],s.b.Placement.Origin[i],8);
            }
            var variants=new[]{
                new Dictionary<string,string>{{"ClearWidth","560"},{"RungPitch","280"},{"RungSection","D32"},{"LowerMountCenter","250"},{"UpperMountCenter","1950"}},
                new Dictionary<string,string>{{"ClearWidth","420"},{"RungPitch","260"},{"RungSection","D25"}},
                new Dictionary<string,string>{{"ClearWidth","650"},{"RungPitch","300"},{"RungSection","D28"},{"LowerMountCenter","300"},{"UpperMountCenter","2050"}},
                new Dictionary<string,string>{{"RungSection","D32"}}
            };
            foreach(var v in variants)
            {
                string json=DslAssemblyParameters.Resolve(source,recipe,v);
                var report=DslGeometryGate.DryRun(json,out var plan);
                Assert.True(report.CanExecuteGeometry,string.Join("; ",report.Diagnostics.Select(x=>x.Message)));
                Assert.Equal(16,plan.Operations.Count);
                Assert.All(plan.Operations.OfType<CreateStructureOp>(),x=>Assert.Null(x.EngineeringInput));
                Assert.Equal(json,DslAssemblyParameters.Resolve(source,recipe,v));
            }
            var edited=DslDocumentParser.Parse(DslAssemblyParameters.Resolve(source,recipe,variants[0])).Document.Structures.ToDictionary(s=>s.Id);
            Assert.Equal(560,edited["lm2002_01"].Geometry.Span);
            Assert.Equal(-280,edited["lm2002_01"].Placement.Origin[0]);
            Assert.Equal(2010,edited["lm2002_08"].Placement.Origin[2]);
            Assert.Equal(35,edited["plm2028_R"].Placement.Origin[0]);
            Assert.Equal(-35,edited["plm2029_L"].Placement.Origin[0]);
            Assert.Equal(310,edited["plm2031_R_200"].Placement.Origin[0]);
            Assert.Equal(200,edited["plm2031_R_200"].Placement.Origin[2]);
            Assert.Equal(1900,edited["plm2031_L_2000"].Placement.Origin[2]);
            Assert.Equal(390,edited["plm2041_R"].Placement.Origin[0]);
            Assert.Equal("D32",edited["lm2002_08"].Sections.ColumnSection);
            Assert.Equal(source,File.ReadAllText(path));
            Assert.Throws<ArgumentException>(()=>DslAssemblyParameters.Resolve(source,recipe,new Dictionary<string,string>{{"ClearWidth","700"}}));
            Assert.Throws<ArgumentException>(()=>DslAssemblyParameters.Resolve(source,recipe,new Dictionary<string,string>{{"RungPitch","350"}}));
            Assert.Throws<ArgumentException>(()=>DslAssemblyParameters.Resolve(source,recipe,new Dictionary<string,string>{{"RungSection","SHS80x80x4"}}));
        }
    }
}

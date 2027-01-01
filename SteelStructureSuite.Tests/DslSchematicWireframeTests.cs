using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Services.Dsl;
using Xunit;

namespace SteelStructureSuite.Tests
{
    public sealed class DslSchematicWireframeTests
    {
        private static void TrySetProperty(object target, string propName, object value)
        {
            if (target == null || string.IsNullOrEmpty(propName)) return;
            var pi = target.GetType().GetProperty(propName, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.IgnoreCase);
            if (pi != null && pi.CanWrite)
            {
                pi.SetValue(target, value, null);
            }
        }

        [Fact]
        public void AllFourteenModelingIrOpKinds_ProduceNonEmptyFiniteWireframeSegments()
        {
            var coveredKinds = new HashSet<ModelingIrOpKind>();
            double[][] sampleBounds = new double[][]
            {
                new double[] { 0.0, 0.0, 0.0 },
                new double[] { 1200.0, 800.0, 600.0 }
            };

            // 1. CreateAxisGrid
            var gridOp = new CreateAxisGridOp { OpId = "OP-GRID", SourceNodeId = "grid_1", GridId = "G1" };
            AssertSingleOpValid(gridOp, ModelingIrOpKind.CreateAxisGrid, coveredKinds);

            // 2. GenerateGridMembers (paired with CreateAxisGrid)
            var gmPlan = new ModelingExecutionPlan();
            gmPlan.Operations.Add(gridOp);
            var gmOp = new GenerateGridMembersOp { OpId = "OP-GM", SourceNodeId = "gm_1", GridId = "G1", MemberKind = "All" };
            gmPlan.Operations.Add(gmOp);
            var gmWf = DslSchematicWireframe.Build(gmPlan);
            Assert.Equal(ModelingIrOpKind.GenerateGridMembers, gmOp.Kind);
            Assert.True(gmWf.Segments.Any(s => s.NodeId == "gm_1"), "GenerateGridMembers must emit segments.");
            AssertAllFinite(gmWf);
            coveredKinds.Add(ModelingIrOpKind.GenerateGridMembers);

            // 3. CreateStructure
            var structOp = new CreateStructureOp
            {
                OpId = "OP-ST",
                SourceNodeId = "st_1",
                IsZoneAssembly = false,
                StructureType = ParametricStructureType.SteelColumn,
                BuildSpec = new DslStructureBuildSpec
                {
                    StructureType = ParametricStructureType.SteelColumn,
                    Origin = new DslWorldPoint { X = 0, Y = 0, Z = 0 },
                    Height = 3600.0,
                    ColumnSection = "HW200x200x8x12"
                }
            };
            AssertSingleOpValid(structOp, ModelingIrOpKind.CreateStructure, coveredKinds);

            // 4. CreateZoneAssembly
            var zoneOp = new CreateStructureOp
            {
                OpId = "OP-ZONE",
                SourceNodeId = "zone_1",
                IsZoneAssembly = true,
                StructureType = ParametricStructureType.SteelColumn,
                BuildSpec = new DslStructureBuildSpec
                {
                    StructureType = ParametricStructureType.SteelColumn,
                    Origin = new DslWorldPoint { X = 0, Y = 0, Z = 0 },
                    ZoneBaysXText = "3000,3000",
                    ZoneBaysYText = "4000",
                    RackTierCount = 2,
                    Height = 6000.0
                }
            };
            AssertSingleOpValid(zoneOp, ModelingIrOpKind.CreateZoneAssembly, coveredKinds);

            // 5. CreateConnection
            var connOp = new CreateConnectionOp
            {
                OpId = "OP-CONN",
                SourceNodeId = "conn_1",
                Origin = new DslWorldPoint { X = 0, Y = 0, Z = 3000 },
                MainAxis = new double[] { 0, 0, 1 },
                SecondaryAxis = new double[] { 1, 0, 0 }
            };
            var connWf = AssertSingleOpValid(connOp, ModelingIrOpKind.CreateConnection, coveredKinds);
            Assert.True(connWf.Segments.Count > 12, "CreateConnection must render plate + bolts + axes, not a 12-edge cube.");

            // 6. AssignAssemblyGroup
            var grpPlan = new ModelingExecutionPlan();
            grpPlan.Operations.Add(structOp);
            var grpOp = new AssignAssemblyGroupOp
            {
                OpId = "OP-GRP",
                SourceNodeId = "grp_1",
                GroupName = "A-01",
                MemberNodeIds = new List<string> { "st_1" }
            };
            grpPlan.Operations.Add(grpOp);
            var grpWf = DslSchematicWireframe.Build(grpPlan);
            Assert.Equal(ModelingIrOpKind.AssignAssemblyGroup, grpOp.Kind);
            Assert.True(grpWf.Segments.Any(s => s.NodeId == "grp_1" && s.Kind == WireSegmentKind.GroupBounds));
            AssertAllFinite(grpWf);
            coveredKinds.Add(ModelingIrOpKind.AssignAssemblyGroup);

            // 7. CreateProfileExtrusion
            var extOp = new CreateProfileExtrusionOp { OpId = "OP-EXT", SourceNodeId = "ext_1" };
            TrySetProperty(extOp, "Bounds", sampleBounds);
            AssertSingleOpValid(extOp, ModelingIrOpKind.CreateProfileExtrusion, coveredKinds);

            // 8. CreateProfileRevolution
            var revOp = new CreateProfileRevolutionOp { OpId = "OP-REV", SourceNodeId = "rev_1" };
            TrySetProperty(revOp, "Bounds", sampleBounds);
            AssertSingleOpValid(revOp, ModelingIrOpKind.CreateProfileRevolution, coveredKinds);

            // 9. CreateSphericalJoint
            var sjOp = new CreateSphericalJointOp { OpId = "OP-SJ", SourceNodeId = "sj_1" };
            TrySetProperty(sjOp, "Bounds", sampleBounds);
            AssertSingleOpValid(sjOp, ModelingIrOpKind.CreateSphericalJoint, coveredKinds);

            // 10. CreateWeldedGrating
            var wgOp = new CreateWeldedGratingOp { OpId = "OP-WG", SourceNodeId = "wg_1" };
            TrySetProperty(wgOp, "Bounds", new double[][] { new double[] { 0, 0, 0 }, new double[] { 1000, 800, 32 } });
            var wgWf = AssertSingleOpValid(wgOp, ModelingIrOpKind.CreateWeldedGrating, coveredKinds);
            Assert.True(wgWf.Segments.Count > 12, "WeldedGrating must include grating bars beyond outer border.");

            // 11. CreateCircularTubePath
            var ctOp = new CreateCircularTubePathOp { OpId = "OP-CT", SourceNodeId = "ct_1" };
            TrySetProperty(ctOp, "Bounds", new double[][] { new double[] { 0, 0, 0 }, new double[] { 1500, 100, 100 } });
            AssertSingleOpValid(ctOp, ModelingIrOpKind.CreateCircularTubePath, coveredKinds);

            // 12. CreateClippedSteelStock
            var csOp = new CreateClippedSteelStockOp
            {
                OpId = "OP-CS",
                SourceNodeId = "cs_1",
                BeforeClipVolumeMm3 = 5000000.0
            };
            var csWf = AssertSingleOpValid(csOp, ModelingIrOpKind.CreateClippedSteelStock, coveredKinds);
            Assert.True(csWf.Segments.Count > 12);

            // 13. CreateSphericalCap
            var scOp = new CreateSphericalCapOp { OpId = "OP-SC", SourceNodeId = "sc_1" };
            TrySetProperty(scOp, "Bounds", sampleBounds);
            AssertSingleOpValid(scOp, ModelingIrOpKind.CreateSphericalCap, coveredKinds);

            // 14. CreateEllipsoidalHead
            var ehOp = new CreateEllipsoidalHeadOp { OpId = "OP-EH", SourceNodeId = "eh_1" };
            TrySetProperty(ehOp, "Bounds", sampleBounds);
            AssertSingleOpValid(ehOp, ModelingIrOpKind.CreateEllipsoidalHead, coveredKinds);

            // 15. CreateTankShell
            var tsOp = new CreateTankShellOp { OpId = "OP-TS", SourceNodeId = "ts_1" };
            TrySetProperty(tsOp, "Bounds", sampleBounds);
            AssertSingleOpValid(tsOp, ModelingIrOpKind.CreateTankShell, coveredKinds);

            // 16. CreateTankSpiralStair
            var stOp = new CreateTankSpiralStairOp { OpId = "OP-ST2", SourceNodeId = "st2_1" };
            TrySetProperty(stOp, "Bounds", sampleBounds);
            AssertSingleOpValid(stOp, ModelingIrOpKind.CreateTankSpiralStair, coveredKinds);

            // 17. CreateTankRoofPlatform
            var rpOp = new CreateTankRoofPlatformOp { OpId = "OP-RP", SourceNodeId = "rp_1" };
            TrySetProperty(rpOp, "Bounds", sampleBounds);
            AssertSingleOpValid(rpOp, ModelingIrOpKind.CreateTankRoofPlatform, coveredKinds);

            // 18. CreateSaddleSupport
            var sdOp = new CreateSaddleSupportOp { OpId = "OP-SD", SourceNodeId = "sd_1" };
            TrySetProperty(sdOp, "Bounds", sampleBounds);
            AssertSingleOpValid(sdOp, ModelingIrOpKind.CreateSaddleSupport, coveredKinds);

            // 确认全部 IR 枚举覆盖
            var allKinds = (ModelingIrOpKind[])Enum.GetValues(typeof(ModelingIrOpKind));
            Assert.Equal(18, allKinds.Length);
            foreach (var k in allKinds)
            {
                Assert.Contains(k, coveredKinds);
            }
        }

        [Fact]
        public void AtLeastTwentyStructureTypes_AreNotTwelveEdgeCubes_AndMatchSpecBounds()
        {
            var allTypes = ((ParametricStructureType[])Enum.GetValues(typeof(ParametricStructureType))).ToList();
            Assert.True(allTypes.Count >= 20, "Expected at least 20 ParametricStructureType values.");

            // 挑选至少 24 种覆盖不同构件族的典型类型
            string[] preferredKeywords = new string[]
            {
                "Portal", "Truss", "Platform", "Walkway", "PipeRack", "Equipment",
                "Tower", "Solar", "Rack", "ColdFormed", "StraightStair", "SpiralStair",
                "SafetyCagedLadder", "Handrail", "Brace", "Crane", "Trench", "Saddle",
                "Vessel", "PipeSupport", "SteelColumn", "LinearSteelMember", "SteelPlate", "ArcSteelMember"
            };

            var selected = new List<ParametricStructureType>();
            foreach (string kw in preferredKeywords)
            {
                foreach (var t in allTypes)
                {
                    if (!selected.Contains(t) && t.ToString().IndexOf(kw, StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        selected.Add(t);
                        break;
                    }
                }
            }
            foreach (var t in allTypes)
            {
                if (selected.Count >= 24) break;
                if (!selected.Contains(t)) selected.Add(t);
            }

            Assert.True(selected.Count >= 20);

            int strictBoundsChecked = 0;
            foreach (var st in selected)
            {
                var spec = new DslStructureBuildSpec
                {
                    StructureType = st,
                    Origin = new DslWorldPoint { X = 100.0, Y = 200.0, Z = 0.0 },
                    Span = 4000.0,
                    Length = 2000.0,
                    Height = 3000.0,
                    SubHeight = 2400.0,
                    BayCount = 2,
                    PlateThicknessMm = 12.0,
                    RackTierCount = 2
                };

                var plan = new ModelingExecutionPlan();
                plan.Operations.Add(new CreateStructureOp
                {
                    OpId = "OP-" + st.ToString(),
                    SourceNodeId = "node_" + st.ToString(),
                    StructureType = st,
                    BuildSpec = spec
                });

                var wf = DslSchematicWireframe.Build(plan);
                Assert.True(wf.Segments.Count > 12, "StructureType " + st + " produced <= 12 segments (must not be a fallback cube). Actual: " + wf.Segments.Count);
                AssertAllFinite(wf);
                Assert.True(wf.Bounds.IsValid);

                // 对按 Span × Length × Height 完整三维包络构建的构件族严格断言包围盒误差 < 1mm
                string lname = st.ToString().ToLowerInvariant();
                bool isPortalFamily = lname.IndexOf("portal", StringComparison.OrdinalIgnoreCase) >= 0;
                bool isFullBoxFamily =
                    lname.IndexOf("truss", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    lname.IndexOf("platform", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    lname.IndexOf("walkway", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    lname.IndexOf("piperack", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    lname.IndexOf("equipment", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    lname.IndexOf("tower", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    lname.IndexOf("solar", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    lname.IndexOf("storage", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    lname.IndexOf("coldformed", StringComparison.OrdinalIgnoreCase) >= 0;

                if (isPortalFamily)
                {
                    double expectedRidge = spec.Height + Math.Max(spec.SubHeight, spec.Span * 0.06);
                    Assert.True(Math.Abs(wf.Bounds.SizeX - spec.Span) < 1.0, st + " SizeX mismatch: " + wf.Bounds.SizeX);
                    Assert.True(Math.Abs(wf.Bounds.SizeY - spec.Length) < 1.0, st + " SizeY mismatch: " + wf.Bounds.SizeY);
                    Assert.True(wf.Bounds.SizeZ >= expectedRidge - 1.0 && wf.Bounds.SizeZ <= expectedRidge + 300.0,
                        st + " portal ridge SizeZ mismatch: " + wf.Bounds.SizeZ + " vs expected " + expectedRidge);
                    strictBoundsChecked++;
                }
                else if (isFullBoxFamily)
                {
                    Assert.True(Math.Abs(wf.Bounds.SizeX - spec.Span) < 1.0, st + " SizeX mismatch: " + wf.Bounds.SizeX);
                    Assert.True(Math.Abs(wf.Bounds.SizeY - spec.Length) < 1.0, st + " SizeY mismatch: " + wf.Bounds.SizeY);
                    Assert.True(Math.Abs(wf.Bounds.SizeZ - spec.Height) < 1.0, st + " SizeZ mismatch: " + wf.Bounds.SizeZ);
                    strictBoundsChecked++;
                }
            }

            Assert.True(strictBoundsChecked >= 1, "Expected at least one full-box structure family to be strictly bounds-checked.");
        }

        [Fact]
        public void SampleRecipe_ParameterToNodeIdMapping_MatchesExpectedExactSets()
        {
            var recipe = DslAssemblyParameters.ReadRecipe(SampleRecipeJson);
            var map = DslSchematicWireframe.BuildParameterBindingsMap(recipe);

            Assert.True(map.ContainsKey("LadderHeight"));
            Assert.True(map.ContainsKey("ClearWidth"));
            Assert.True(map.ContainsKey("StileSection"));
            Assert.True(map.ContainsKey("RungSection"));

            var expectedStiles = new HashSet<string>(new string[] { "stile_L", "stile_R" }, StringComparer.Ordinal);
            var expectedRungs = new HashSet<string>(new string[]
            {
                "rg_rung_01", "rg_rung_02", "rg_rung_03", "rg_rung_04", "rg_rung_05",
                "rg_rung_06", "rg_rung_07", "rg_rung_08", "rg_rung_09"
            }, StringComparer.Ordinal);
            var expectedClearWidthNodes = new HashSet<string>(expectedStiles, StringComparer.Ordinal);
            expectedClearWidthNodes.UnionWith(expectedRungs);

            Assert.True(map["LadderHeight"].AffectsGeometry);
            Assert.Equal(expectedStiles, new HashSet<string>(map["LadderHeight"].NodeIds, StringComparer.Ordinal));
            Assert.Contains("height", map["LadderHeight"].Targets);

            Assert.True(map["ClearWidth"].AffectsGeometry);
            Assert.Equal(expectedClearWidthNodes, new HashSet<string>(map["ClearWidth"].NodeIds, StringComparer.Ordinal));
            Assert.Contains("originX", map["ClearWidth"].Targets);
            Assert.Contains("span", map["ClearWidth"].Targets);

            Assert.True(map["StileSection"].AffectsGeometry);
            Assert.Equal(expectedStiles, new HashSet<string>(map["StileSection"].NodeIds, StringComparer.Ordinal));
            Assert.Contains("columnSection", map["StileSection"].Targets);

            Assert.True(map["RungSection"].AffectsGeometry);
            Assert.Equal(expectedRungs, new HashSet<string>(map["RungSection"].NodeIds, StringComparer.Ordinal));
            Assert.Contains("columnSection", map["RungSection"].Targets);

            // 验证零绑定参数被明确标记为不影响几何
            recipe.Parameters.Add(new AssemblyParameterDefinition { Name = "UnusedNote", Label = "备注参数", Type = "length", DefaultValue = "100" });
            var mapWithUnused = DslSchematicWireframe.BuildParameterBindingsMap(recipe);
            Assert.True(mapWithUnused.ContainsKey("UnusedNote"));
            Assert.False(mapWithUnused["UnusedNote"].AffectsGeometry);
            Assert.Empty(mapWithUnused["UnusedNote"].NodeIds);

            // 验证选中多节点参数 ClearWidth 时汇总标注包含 "11 处"
            var plan = BuildSampleLadderPlan();
            var values = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                { "LadderHeight", "2800" },
                { "ClearWidth", "500" },
                { "StileSection", "-50x6" },
                { "RungSection", "D20" }
            };
            var wf = DslSchematicWireframe.Build(plan, recipe, values, "ClearWidth", "01_无护笼钢直梯");
            Assert.NotEmpty(wf.Callouts);
            Assert.All(wf.Callouts, c =>
            {
                Assert.Equal("ClearWidth", c.ParameterName);
                Assert.Equal(11, c.AffectedCount);
                Assert.True(c.IsHighlighted);
                Assert.Contains("11 处", c.BuildDisplayText());
            });
        }

        [Fact]
        public void GenerateGridMembersOp_SupportsAllListEmptyAndMissingGridFallback()
        {
            string[] allModes = new string[] { "All", " allmembers ", "", null };
            foreach (string mode in allModes)
            {
                var plan = new ModelingExecutionPlan();
                plan.Operations.Add(new GenerateGridMembersOp
                {
                    OpId = "OP-GM-STANDALONE",
                    SourceNodeId = "gm_standalone",
                    GridId = "NON_EXISTENT_GRID",
                    MemberKind = mode
                });
                var wf = DslSchematicWireframe.Build(plan);
                Assert.NotEmpty(wf.Segments);
                Assert.True(wf.Segments.Any(s => s.Kind == WireSegmentKind.Primary), "Expected columns/beams for mode: " + (mode ?? "<null>"));
                Assert.True(wf.Segments.Any(s => s.Kind == WireSegmentKind.Grating), "Expected platform grating for mode: " + (mode ?? "<null>"));
                Assert.True(wf.Segments.Any(s => s.Kind == WireSegmentKind.Brace), "Expected braces for mode: " + (mode ?? "<null>"));
                AssertAllFinite(wf);
            }

            var partialPlan = new ModelingExecutionPlan();
            partialPlan.Operations.Add(new GenerateGridMembersOp
            {
                OpId = "OP-GM-PARTIAL",
                SourceNodeId = "gm_partial",
                GridId = "G_MISSING",
                MemberKind = "Columns, Beams"
            });
            var partialWf = DslSchematicWireframe.Build(partialPlan);
            Assert.NotEmpty(partialWf.Segments);
            Assert.True(partialWf.Segments.Any(s => s.Kind == WireSegmentKind.Primary));
            Assert.False(partialWf.Segments.Any(s => s.Kind == WireSegmentKind.Grating));
            Assert.False(partialWf.Segments.Any(s => s.Kind == WireSegmentKind.Brace));
        }

        [Fact]
        public void WireframeModel_JsonSerialization_RoundTripIsConsistent()
        {
            var recipe = DslAssemblyParameters.ReadRecipe(SampleRecipeJson);
            var plan = BuildSampleLadderPlan();
            var values = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                { "LadderHeight", "2800" },
                { "ClearWidth", "500" },
                { "StileSection", "-50x6" },
                { "RungSection", "D20" }
            };

            var original = DslSchematicWireframe.Build(plan, recipe, values, "LadderHeight", "直梯测试");
            string json = original.ToJson();
            Assert.False(string.IsNullOrWhiteSpace(json));

            var restored = WireframeModel.FromJson(json);
            Assert.Equal(original.Title, restored.Title);
            Assert.Equal(original.MemberCount, restored.MemberCount);
            Assert.Equal(original.Bounds.IsValid, restored.Bounds.IsValid);
            Assert.True(Math.Abs(original.Bounds.Min.X - restored.Bounds.Min.X) < 1e-6);
            Assert.True(Math.Abs(original.Bounds.Max.Z - restored.Bounds.Max.Z) < 1e-6);
            Assert.Equal(original.Segments.Count, restored.Segments.Count);
            Assert.Equal(original.Callouts.Count, restored.Callouts.Count);
            Assert.Equal(original.ParameterBindings.Count, restored.ParameterBindings.Count);

            for (int i = 0; i < original.Segments.Count; i++)
            {
                var a = original.Segments[i];
                var b = restored.Segments[i];
                Assert.Equal(a.Kind, b.Kind);
                Assert.Equal(a.NodeId, b.NodeId);
                Assert.Equal(a.Layer, b.Layer);
                Assert.Equal(a.Dashed, b.Dashed);
                Assert.True(Math.Abs(a.P0.X - b.P0.X) < 1e-6);
                Assert.True(Math.Abs(a.P1.Z - b.P1.Z) < 1e-6);
            }
        }

        [Fact]
        public void LinearSteelMember_Rotation90Deg_RunsAlongYAndKeepsSectionRollSeparate()
        {
            var plan = new ModelingExecutionPlan();
            plan.Operations.Add(new CreateStructureOp
            {
                OpId = "OP-ROT90",
                SourceNodeId = "end_w",
                StructureType = ParametricStructureType.LinearSteelMember,
                BuildSpec = new DslStructureBuildSpec
                {
                    StructureType = ParametricStructureType.LinearSteelMember,
                    Origin = new DslWorldPoint { X = 25.0, Y = -350.0, Z = 25.0, RotationRad = Math.PI * 0.5 },
                    Span = 700.0,
                    ColumnSection = "HW200x200x8x12",
                    SectionRollDeg = 90.0
                }
            });

            var wf = DslSchematicWireframe.Build(plan);
            AssertAllFinite(wf);
            Assert.True(wf.Bounds.IsValid);
            Assert.True(Math.Abs(wf.Bounds.SizeY - 700.0) < 1.5, "Expected SizeY ~= 700, actual=" + wf.Bounds.SizeY);
            Assert.True(Math.Abs(wf.Bounds.SizeX - 200.0) < 1.5, "Expected SizeX ~= 200, actual=" + wf.Bounds.SizeX);
            Assert.True(Math.Abs(wf.Bounds.SizeZ - 200.0) < 1.5, "Expected SizeZ ~= 200, actual=" + wf.Bounds.SizeZ);
            Assert.True(Math.Abs(wf.Bounds.Min.Y - (-350.0)) < 1.5, "Expected Min.Y ~= -350, actual=" + wf.Bounds.Min.Y);
            Assert.True(Math.Abs(wf.Bounds.Max.Y - 350.0) < 1.5, "Expected Max.Y ~= 350, actual=" + wf.Bounds.Max.Y);
        }

        [Fact]
        public void LinearSteelMember_Rotation180Deg_RunsAlongNegativeX()
        {
            var plan = new ModelingExecutionPlan();
            plan.Operations.Add(new CreateStructureOp
            {
                OpId = "OP-ROT180",
                SourceNodeId = "beam_neg_x",
                StructureType = ParametricStructureType.LinearSteelMember,
                BuildSpec = new DslStructureBuildSpec
                {
                    StructureType = ParametricStructureType.LinearSteelMember,
                    Origin = new DslWorldPoint { X = 1000.0, Y = 50.0, Z = 0.0, RotationRad = Math.PI },
                    Span = 700.0,
                    ColumnSection = "L50x50x5"
                }
            });

            var wf = DslSchematicWireframe.Build(plan);
            AssertAllFinite(wf);
            Assert.True(wf.Bounds.IsValid);
            Assert.True(Math.Abs(wf.Bounds.SizeX - 700.0) < 1.5, "Expected SizeX ~= 700, actual=" + wf.Bounds.SizeX);
            Assert.True(Math.Abs(wf.Bounds.Max.X - 1000.0) < 1.5, "Expected Max.X ~= 1000, actual=" + wf.Bounds.Max.X);
            Assert.True(Math.Abs(wf.Bounds.Min.X - 300.0) < 1.5, "Expected Min.X ~= 300, actual=" + wf.Bounds.Min.X);
            Assert.True(Math.Abs(wf.Bounds.SizeY - 50.0) < 1.5, "Expected SizeY ~= 50, actual=" + wf.Bounds.SizeY);
        }

        [Fact]
        public void SteelPlate_Rotation90Deg_SwapsPlanDimensionsAndRotatesCalloutAxis()
        {
            // Horizontal plate: Span=600, Length=200 rotated 90 deg -> SizeX=200, SizeY=600
            var hPlan = new ModelingExecutionPlan();
            hPlan.Operations.Add(new CreateStructureOp
            {
                OpId = "OP-PL-H90",
                SourceNodeId = "plate_h90",
                StructureType = ParametricStructureType.SteelPlate,
                BuildSpec = new DslStructureBuildSpec
                {
                    StructureType = ParametricStructureType.SteelPlate,
                    Origin = new DslWorldPoint { X = 0.0, Y = 0.0, Z = 0.0, RotationRad = Math.PI * 0.5 },
                    Span = 600.0,
                    Length = 200.0,
                    PlateThicknessMm = 12.0,
                    PlateOrientation = "Horizontal"
                }
            });
            var hWf = DslSchematicWireframe.Build(hPlan);
            AssertAllFinite(hWf);
            Assert.True(Math.Abs(hWf.Bounds.SizeX - 200.0) < 1.5, "Horizontal rotated plate SizeX=" + hWf.Bounds.SizeX);
            Assert.True(Math.Abs(hWf.Bounds.SizeY - 600.0) < 1.5, "Horizontal rotated plate SizeY=" + hWf.Bounds.SizeY);
            Assert.True(Math.Abs(hWf.Bounds.SizeZ - 12.0) < 1.5, "Horizontal rotated plate SizeZ=" + hWf.Bounds.SizeZ);

            // Vertical plate: Span=600, Height=35, Thickness=5 rotated 90 deg -> SizeX=5, SizeY=600, SizeZ=35
            var vPlan = new ModelingExecutionPlan();
            vPlan.Operations.Add(new CreateStructureOp
            {
                OpId = "OP-PL-V90",
                SourceNodeId = "tie_1",
                StructureType = ParametricStructureType.SteelPlate,
                BuildSpec = new DslStructureBuildSpec
                {
                    StructureType = ParametricStructureType.SteelPlate,
                    Origin = new DslWorldPoint { X = 333.333, Y = -300.0, Z = 5.0, RotationRad = Math.PI * 0.5 },
                    Span = 600.0,
                    Height = 35.0,
                    PlateThicknessMm = 5.0,
                    PlateOrientation = "Vertical"
                }
            });
            var recipe = new AssemblyParameterRecipe
            {
                Parameters = new List<AssemblyParameterDefinition>(),
                Bindings = new List<AssemblyParameterBinding>()
            };
            recipe.Parameters.Add(new AssemblyParameterDefinition { Name = "TieSpan", Label = "拉条长", Type = "length", Unit = "mm", DefaultValue = "600" });
            recipe.Bindings.Add(new AssemblyParameterBinding { NodeId = "tie_1", Target = "span", Parameter = "TieSpan" });
            var vWf = DslSchematicWireframe.Build(vPlan, recipe, new Dictionary<string, string>(StringComparer.Ordinal) { { "TieSpan", "600" } }, "TieSpan");
            AssertAllFinite(vWf);
            Assert.True(Math.Abs(vWf.Bounds.SizeX - 5.0) < 1.0, "Vertical rotated plate SizeX=" + vWf.Bounds.SizeX);
            Assert.True(Math.Abs(vWf.Bounds.SizeY - 600.0) < 1.5, "Vertical rotated plate SizeY=" + vWf.Bounds.SizeY);
            Assert.True(Math.Abs(vWf.Bounds.SizeZ - 35.0) < 1.0, "Vertical rotated plate SizeZ=" + vWf.Bounds.SizeZ);
            Assert.Single(vWf.Callouts);
            Assert.Equal("Y", vWf.Callouts[0].Axis);
            Assert.True(Math.Abs((vWf.Callouts[0].AnchorEndPoint.Y - vWf.Callouts[0].AnchorPoint.Y) - 600.0) < 1.5);
        }

        [Fact]
        public void SystemicFieldAudit_RepresentativeStructuresAndTrenchCurbSample_MatchDrivingBuildSpecFields()
        {
            // 1) Representative structures: StraightStair at 0 deg vs 90 deg must swap SizeX/SizeY
            var stair0 = new ModelingExecutionPlan();
            stair0.Operations.Add(new CreateStructureOp
            {
                OpId = "OP-ST0",
                SourceNodeId = "st0",
                StructureType = ParametricStructureType.StraightStair,
                BuildSpec = new DslStructureBuildSpec
                {
                    StructureType = ParametricStructureType.StraightStair,
                    Origin = new DslWorldPoint { X = 0.0, Y = 0.0, Z = 0.0, RotationRad = 0.0 },
                    Span = 3600.0,
                    Length = 1200.0,
                    Height = 3000.0
                }
            });
            var wfStair0 = DslSchematicWireframe.Build(stair0);
            Assert.True(Math.Abs(wfStair0.Bounds.SizeX - 3600.0) < 2.0);
            Assert.True(Math.Abs(wfStair0.Bounds.SizeY - 1200.0) < 2.0);
            Assert.True(Math.Abs(wfStair0.Bounds.SizeZ - 3000.0) < 2.0);

            var stair90 = new ModelingExecutionPlan();
            stair90.Operations.Add(new CreateStructureOp
            {
                OpId = "OP-ST90",
                SourceNodeId = "st90",
                StructureType = ParametricStructureType.StraightStair,
                BuildSpec = new DslStructureBuildSpec
                {
                    StructureType = ParametricStructureType.StraightStair,
                    Origin = new DslWorldPoint { X = 0.0, Y = 0.0, Z = 0.0, RotationRad = Math.PI * 0.5 },
                    Span = 3600.0,
                    Length = 1200.0,
                    Height = 3000.0
                }
            });
            var wfStair90 = DslSchematicWireframe.Build(stair90);
            Assert.True(Math.Abs(wfStair90.Bounds.SizeX - 1200.0) < 2.0);
            Assert.True(Math.Abs(wfStair90.Bounds.SizeY - 3600.0) < 2.0);
            Assert.True(Math.Abs(wfStair90.Bounds.SizeZ - 3000.0) < 2.0);

            // 2) HandrailGuardrail rotated 90 deg runs along Y and preserves Height
            var rail90 = new ModelingExecutionPlan();
            rail90.Operations.Add(new CreateStructureOp
            {
                OpId = "OP-HR90",
                SourceNodeId = "hr90",
                StructureType = ParametricStructureType.HandrailGuardrail,
                BuildSpec = new DslStructureBuildSpec
                {
                    StructureType = ParametricStructureType.HandrailGuardrail,
                    Origin = new DslWorldPoint { X = 100.0, Y = 200.0, Z = 0.0, RotationRad = Math.PI * 0.5 },
                    Span = 2400.0,
                    Height = 1100.0
                }
            });
            var wfRail90 = DslSchematicWireframe.Build(rail90);
            Assert.True(wfRail90.Bounds.SizeY >= 2400.0 && wfRail90.Bounds.SizeY <= 2500.0, "Handrail 90deg SizeY=" + wfRail90.Bounds.SizeY);
            Assert.True(wfRail90.Bounds.SizeX <= 100.0, "Handrail 90deg SizeX=" + wfRail90.Bounds.SizeX);
            Assert.True(Math.Abs(wfRail90.Bounds.SizeZ - 1100.0) < 2.0);

            // 3) SteelColumn with BaseType="None" does not add spurious baseplate below Origin.Z
            var colNoBase = new ModelingExecutionPlan();
            colNoBase.Operations.Add(new CreateStructureOp
            {
                OpId = "OP-COL-NB",
                SourceNodeId = "anc_sw",
                StructureType = ParametricStructureType.SteelColumn,
                BuildSpec = new DslStructureBuildSpec
                {
                    StructureType = ParametricStructureType.SteelColumn,
                    Origin = new DslWorldPoint { X = 150.0, Y = -325.0, Z = -120.0, RotationRad = 0.0 },
                    Height = 120.0,
                    ColumnSection = "-40x5",
                    BaseType = "None"
                }
            });
            var wfCol = DslSchematicWireframe.Build(colNoBase);
            Assert.True(Math.Abs(wfCol.Bounds.Min.Z - (-120.0)) < 1.0, "Column with BaseType=None Min.Z=" + wfCol.Bounds.Min.Z);
            Assert.True(Math.Abs(wfCol.Bounds.SizeZ - 120.0) < 1.0, "Column with BaseType=None SizeZ=" + wfCol.Bounds.SizeZ);

            // 4) Trench curb frame assembly (01_地沟护边角钢框_直段): CAD truth = 1000 x 700 x 170
            var trench = new ModelingExecutionPlan();
            trench.Operations.Add(new CreateStructureOp
            {
                OpId = "OP-CS", SourceNodeId = "curb_s", StructureType = ParametricStructureType.LinearSteelMember,
                BuildSpec = new DslStructureBuildSpec { StructureType = ParametricStructureType.LinearSteelMember, Origin = new DslWorldPoint { X = 50, Y = -325, Z = 25, RotationRad = 0.0 }, Span = 900, ColumnSection = "L50x50x5" }
            });
            trench.Operations.Add(new CreateStructureOp
            {
                OpId = "OP-CN", SourceNodeId = "curb_n", StructureType = ParametricStructureType.LinearSteelMember,
                BuildSpec = new DslStructureBuildSpec { StructureType = ParametricStructureType.LinearSteelMember, Origin = new DslWorldPoint { X = 50, Y = 325, Z = 25, RotationRad = 0.0 }, Span = 900, ColumnSection = "L50x50x5", SectionRollDeg = 90 }
            });
            trench.Operations.Add(new CreateStructureOp
            {
                OpId = "OP-EW", SourceNodeId = "end_w", StructureType = ParametricStructureType.LinearSteelMember,
                BuildSpec = new DslStructureBuildSpec { StructureType = ParametricStructureType.LinearSteelMember, Origin = new DslWorldPoint { X = 25, Y = -350, Z = 25, RotationRad = Math.PI * 0.5 }, Span = 700, ColumnSection = "L50x50x5" }
            });
            trench.Operations.Add(new CreateStructureOp
            {
                OpId = "OP-EE", SourceNodeId = "end_e", StructureType = ParametricStructureType.LinearSteelMember,
                BuildSpec = new DslStructureBuildSpec { StructureType = ParametricStructureType.LinearSteelMember, Origin = new DslWorldPoint { X = 975, Y = -350, Z = 25, RotationRad = Math.PI * 0.5 }, Span = 700, ColumnSection = "L50x50x5", SectionRollDeg = 270 }
            });
            trench.Operations.Add(new CreateStructureOp
            {
                OpId = "OP-T1", SourceNodeId = "tie_1", StructureType = ParametricStructureType.SteelPlate,
                BuildSpec = new DslStructureBuildSpec { StructureType = ParametricStructureType.SteelPlate, Origin = new DslWorldPoint { X = 333.333, Y = -300, Z = 5, RotationRad = Math.PI * 0.5 }, Span = 600, Height = 35, PlateThicknessMm = 5, PlateOrientation = "Vertical" }
            });
            trench.Operations.Add(new CreateStructureOp
            {
                OpId = "OP-T2", SourceNodeId = "tie_2", StructureType = ParametricStructureType.SteelPlate,
                BuildSpec = new DslStructureBuildSpec { StructureType = ParametricStructureType.SteelPlate, Origin = new DslWorldPoint { X = 666.667, Y = -300, Z = 5, RotationRad = Math.PI * 0.5 }, Span = 600, Height = 35, PlateThicknessMm = 5, PlateOrientation = "Vertical" }
            });
            trench.Operations.Add(new CreateStructureOp
            {
                OpId = "OP-ANC", SourceNodeId = "anc_sw", StructureType = ParametricStructureType.SteelColumn,
                BuildSpec = new DslStructureBuildSpec { StructureType = ParametricStructureType.SteelColumn, Origin = new DslWorldPoint { X = 150, Y = -325, Z = -120, RotationRad = 0.0 }, Height = 120, ColumnSection = "-40x5", BaseType = "None" }
            });
            var wfTrench = DslSchematicWireframe.Build(trench);
            AssertAllFinite(wfTrench);
            Assert.True(Math.Abs(wfTrench.Bounds.SizeX - 1000.0) < 2.0, "Trench SizeX=" + wfTrench.Bounds.SizeX);
            Assert.True(Math.Abs(wfTrench.Bounds.SizeY - 700.0) < 2.0, "Trench SizeY=" + wfTrench.Bounds.SizeY);
            Assert.True(Math.Abs(wfTrench.Bounds.SizeZ - 170.0) < 2.0, "Trench SizeZ=" + wfTrench.Bounds.SizeZ);
        }

        [Fact]
        public void PortalFrame_HeightIsEaveAndSubHeightIsRidgeRise_GableHigherThanEave()
        {
            var portalType = Enum.GetValues(typeof(ParametricStructureType))
                .Cast<ParametricStructureType>()
                .FirstOrDefault(t => t.ToString().IndexOf("Portal", StringComparison.OrdinalIgnoreCase) >= 0);

            var plan = new ModelingExecutionPlan();
            plan.Operations.Add(new CreateStructureOp
            {
                OpId = "OP-HALL-081",
                SourceNodeId = "HALL-081",
                StructureType = portalType,
                BuildSpec = new DslStructureBuildSpec
                {
                    StructureType = portalType,
                    Origin = new DslWorldPoint { X = 0.0, Y = 0.0, Z = 0.0, RotationRad = 0.0 },
                    Span = 15000.0,
                    Length = 24000.0,
                    Height = 7200.0,
                    SubHeight = 1500.0,
                    BayCount = 4,
                    ColumnSection = "HW300x300x10x15",
                    BeamSection = "HN400x200x8x13"
                }
            });

            var wf = DslSchematicWireframe.Build(plan);
            AssertAllFinite(wf);
            Assert.True(Math.Abs(wf.Bounds.SizeX - 15000.0) < 2.0, "Portal SizeX=" + wf.Bounds.SizeX);
            Assert.True(Math.Abs(wf.Bounds.SizeY - 24000.0) < 2.0, "Portal SizeY=" + wf.Bounds.SizeY);
            Assert.True(wf.Bounds.SizeZ >= 8700.0 - 1.0 && wf.Bounds.SizeZ <= 9060.0 + 1.0,
                "Portal ridge SizeZ expected in [8700, 9060], actual=" + wf.Bounds.SizeZ);

            double maxZAtRidge = wf.Segments
                .SelectMany(seg => new WirePoint3[] { seg.P0, seg.P1 })
                .Where(p => Math.Abs(p.X - 7500.0) < 5.0)
                .Max(p => p.Z);
            double maxZAtEave = wf.Segments
                .SelectMany(seg => new WirePoint3[] { seg.P0, seg.P1 })
                .Where(p => Math.Abs(p.X) < 5.0 || Math.Abs(p.X - 15000.0) < 5.0)
                .Max(p => p.Z);
            Assert.True(maxZAtRidge >= 8700.0 - 1.0, "Ridge point Z=" + maxZAtRidge);
            Assert.True(maxZAtRidge > maxZAtEave + 1400.0, "Ridge must be significantly higher than eave: ridge=" + maxZAtRidge + ", eave=" + maxZAtEave);
        }

        [Fact]
        public void SteelPlate_XzPrefixAndArcTokensAndPathExtruded_MatchesExactContourBounds()
        {
            // 1) XZ: prefix PathExtruded vertical cage bar (p132_1): must NOT fall back to 2897mm rectangle
            var xzPlan = new ModelingExecutionPlan();
            xzPlan.Operations.Add(new CreateStructureOp
            {
                OpId = "OP-P132",
                SourceNodeId = "p132_1",
                StructureType = ParametricStructureType.SteelPlate,
                BuildSpec = new DslStructureBuildSpec
                {
                    StructureType = ParametricStructureType.SteelPlate,
                    Origin = new DslWorldPoint { X = 0.0, Y = 349.25, Z = 2184.4, RotationRad = 0.0 },
                    Span = 2897.1875,
                    Length = 50.8,
                    Height = 50.8,
                    PlateThicknessMm = 6.35,
                    PlateShapeMode = "PathExtruded",
                    PlateOrientation = "Vertical",
                    PlateContourSerialized = "XZ:402.379574,0;351.465767,982.6625;351.465767,2895.869408"
                }
            });
            var xzWf = DslSchematicWireframe.Build(xzPlan);
            AssertAllFinite(xzWf);
            Assert.True(xzWf.Bounds.SizeX < 80.0, "XZ cage bar must not fall back to span=2897 rectangle; SizeX=" + xzWf.Bounds.SizeX);
            Assert.True(Math.Abs(xzWf.Bounds.SizeY - 50.8) < 1.5, "XZ cage bar SizeY=" + xzWf.Bounds.SizeY);
            Assert.True(Math.Abs(xzWf.Bounds.SizeZ - 2895.87) < 5.0, "XZ cage bar SizeZ=" + xzWf.Bounds.SizeZ);

            // 2) A: arc token PathExtruded horizontal hoop (p151_1): true curved cage hoop bbox
            var arcPlan = new ModelingExecutionPlan();
            arcPlan.Operations.Add(new CreateStructureOp
            {
                OpId = "OP-P151",
                SourceNodeId = "p151_1",
                StructureType = ParametricStructureType.SteelPlate,
                BuildSpec = new DslStructureBuildSpec
                {
                    StructureType = ParametricStructureType.SteelPlate,
                    Origin = new DslWorldPoint { X = 0.0, Y = 0.0, Z = 2184.4, RotationRad = 0.0 },
                    Span = 2147.8875,
                    Length = 50.8,
                    Height = 50.8,
                    PlateThicknessMm = 6.35,
                    PlateShapeMode = "PathExtruded",
                    PlateOrientation = "Vertical",
                    PlateContourSerialized = "241.3,-26.956582;A:0,349.25,409.575,-53.903479588254243,287.806959176508485;-241.3,-26.956582"
                }
            });
            var arcWf = DslSchematicWireframe.Build(arcPlan);
            AssertAllFinite(arcWf);
            Assert.True(arcWf.Segments.Count > 40, "Arc hoop should be sampled into smooth segments, count=" + arcWf.Segments.Count);
            Assert.True(Math.Abs(arcWf.Bounds.Min.X - (-412.75)) < 3.0, "Arc hoop Min.X=" + arcWf.Bounds.Min.X);
            Assert.True(Math.Abs(arcWf.Bounds.Max.X - 412.75) < 3.0, "Arc hoop Max.X=" + arcWf.Bounds.Max.X);
            Assert.True(Math.Abs(arcWf.Bounds.Max.Y - 762.0) < 3.0, "Arc hoop Max.Y=" + arcWf.Bounds.Max.Y);
            Assert.True(Math.Abs(arcWf.Bounds.SizeZ - 50.8) < 1.5, "Arc hoop SizeZ=" + arcWf.Bounds.SizeZ);

            // 3) 2-point open PathExtruded (p149 rotated 90 deg) + RE6_A706 rebar section (must not parse 706 as width)
            var comboPlan = new ModelingExecutionPlan();
            comboPlan.Operations.Add(new CreateStructureOp
            {
                OpId = "OP-P149",
                SourceNodeId = "p149",
                StructureType = ParametricStructureType.SteelPlate,
                BuildSpec = new DslStructureBuildSpec
                {
                    StructureType = ParametricStructureType.SteelPlate,
                    Origin = new DslWorldPoint { X = 203.2, Y = 0.0, Z = 5130.8, RotationRad = Math.PI * 0.5 },
                    Span = 1206.5,
                    Length = 50.8,
                    Height = 50.8,
                    PlateThicknessMm = 6.35,
                    PlateShapeMode = "PathExtruded",
                    PlateOrientation = "Vertical",
                    PlateContourSerialized = "XZ:701.675,0;701.675,1206.5"
                }
            });
            comboPlan.Operations.Add(new CreateStructureOp
            {
                OpId = "OP-REBAR",
                SourceNodeId = "re100_01",
                StructureType = ParametricStructureType.LinearSteelMember,
                BuildSpec = new DslStructureBuildSpec
                {
                    StructureType = ParametricStructureType.LinearSteelMember,
                    Origin = new DslWorldPoint { X = -233.3625, Y = 0.0, Z = 203.2, RotationRad = 0.0 },
                    Span = 466.725,
                    ColumnSection = "RE6_A706"
                }
            });
            var comboWf = DslSchematicWireframe.Build(comboPlan);
            AssertAllFinite(comboWf);
            Assert.True(comboWf.Bounds.Min.Y > -30.0, "RE6_A706 rebar must not parse 706 as section width; Min.Y=" + comboWf.Bounds.Min.Y);
            Assert.True(Math.Abs(comboWf.Bounds.Max.Y - 704.85) < 5.0, "p149 rotated 90 deg Max.Y=" + comboWf.Bounds.Max.Y);
        }

        [Fact]
        public void PortalHallAssembly_IsZoneAssemblyTrue_RoutesToPortalFrameWithGableRidge()
        {
            var allTypes = Enum.GetValues(typeof(ParametricStructureType)).Cast<ParametricStructureType>().ToList();
            var portalHallType = allTypes.FirstOrDefault(t => string.Equals(t.ToString(), "PortalHallAssembly", StringComparison.OrdinalIgnoreCase));
            if (portalHallType.Equals(default(ParametricStructureType)) && !string.Equals(portalHallType.ToString(), "PortalHallAssembly", StringComparison.OrdinalIgnoreCase))
            {
                portalHallType = allTypes.First(t => t.ToString().IndexOf("Portal", StringComparison.OrdinalIgnoreCase) >= 0);
            }

            const double span = 15000.0;
            const double length = 24000.0;
            const double eaveH = 7200.0;
            const double ridgeRise = 1500.0;

            var plan = new ModelingExecutionPlan();
            plan.Operations.Add(new CreateStructureOp
            {
                OpId = "OP-HALL-081-ZONE",
                SourceNodeId = "HALL-081",
                IsZoneAssembly = true,
                StructureType = portalHallType,
                BuildSpec = new DslStructureBuildSpec
                {
                    StructureType = portalHallType,
                    Origin = new DslWorldPoint { X = 0.0, Y = 0.0, Z = 0.0, RotationRad = 0.0 },
                    Span = span,
                    Length = length,
                    Height = eaveH,
                    SubHeight = ridgeRise,
                    BayCount = 4,
                    ColumnSection = "HW300x300x10x15",
                    BeamSection = "HN400x200x8x13"
                }
            });

            var wf = DslSchematicWireframe.Build(plan);
            AssertAllFinite(wf);
            Assert.True(wf.Bounds.IsValid);
            Assert.True(Math.Abs(wf.Bounds.SizeX - span) < 2.0, "Zone Portal SizeX=" + wf.Bounds.SizeX);
            Assert.True(Math.Abs(wf.Bounds.SizeY - length) < 2.0, "Zone Portal SizeY=" + wf.Bounds.SizeY);
            Assert.True(wf.Bounds.SizeZ >= 8700.0 && wf.Bounds.SizeZ <= 9100.0,
                "Zone Portal SizeZ must be in [8700, 9100] (not flat 7200), actual=" + wf.Bounds.SizeZ);

            double maxZAtRidge = wf.Segments
                .SelectMany(seg => new WirePoint3[] { seg.P0, seg.P1 })
                .Where(p => Math.Abs(p.X - span * 0.5) < 5.0)
                .Max(p => p.Z);
            Assert.True(maxZAtRidge > eaveH + 0.5 * ridgeRise,
                "Ridge at X=Span/2 must exceed eaveH + 0.5*ridgeRise: actual=" + maxZAtRidge);
        }

        private static WireframeModel AssertSingleOpValid(IModelingIrOp op, ModelingIrOpKind expectedKind, HashSet<ModelingIrOpKind> coveredKinds)
        {
            Assert.Equal(expectedKind, op.Kind);
            var plan = new ModelingExecutionPlan();
            plan.Operations.Add(op);
            var wf = DslSchematicWireframe.Build(plan);
            Assert.NotEmpty(wf.Segments);
            AssertAllFinite(wf);
            coveredKinds.Add(expectedKind);
            return wf;
        }

        private static void AssertAllFinite(WireframeModel wf)
        {
            Assert.All(wf.Segments, s =>
            {
                Assert.True(s.P0.IsFinite(), "Segment P0 must be finite.");
                Assert.True(s.P1.IsFinite(), "Segment P1 must be finite.");
            });
        }

        private static ModelingExecutionPlan BuildSampleLadderPlan()
        {
            var plan = new ModelingExecutionPlan();
            plan.Operations.Add(new CreateStructureOp
            {
                OpId = "OP-SL",
                SourceNodeId = "stile_L",
                StructureType = ParametricStructureType.SteelColumn,
                BuildSpec = new DslStructureBuildSpec
                {
                    StructureType = ParametricStructureType.SteelColumn,
                    Origin = new DslWorldPoint { X = -250, Y = 200, Z = 10 },
                    Height = 3840,
                    ColumnSection = "-50x6"
                }
            });
            plan.Operations.Add(new CreateStructureOp
            {
                OpId = "OP-SR",
                SourceNodeId = "stile_R",
                StructureType = ParametricStructureType.SteelColumn,
                BuildSpec = new DslStructureBuildSpec
                {
                    StructureType = ParametricStructureType.SteelColumn,
                    Origin = new DslWorldPoint { X = 250, Y = 200, Z = 10 },
                    Height = 3840,
                    ColumnSection = "-50x6"
                }
            });
            for (int i = 1; i <= 9; i++)
            {
                string nid = "rg_rung_0" + i;
                plan.Operations.Add(new CreateStructureOp
                {
                    OpId = "OP-" + nid,
                    SourceNodeId = nid,
                    StructureType = ParametricStructureType.LinearSteelMember,
                    BuildSpec = new DslStructureBuildSpec
                    {
                        StructureType = ParametricStructureType.LinearSteelMember,
                        Origin = new DslWorldPoint { X = -247, Y = 200, Z = 250 + (i - 1) * 300 },
                        Span = 494,
                        ColumnSection = "D20"
                    }
                });
            }
            return plan;
        }

        private const string SampleRecipeJson = @"{
  ""version"": 1,
  ""sourceSha256"": ""5f364fced7f95c33838e1238090dd1d2b886c2653f9ba5e8d7cfc0193e2280e2"",
  ""parameters"": [
    { ""name"": ""LadderHeight"", ""label"": ""爬梯高度"", ""group"": ""尺寸"", ""order"": 1, ""type"": ""length"", ""defaultValue"": ""2800"", ""min"": 1500, ""max"": 4500 },
    { ""name"": ""ClearWidth"", ""label"": ""净宽度"", ""group"": ""尺寸"", ""order"": 2, ""type"": ""length"", ""defaultValue"": ""500"", ""min"": 400, ""max"": 650 },
    { ""name"": ""StileSection"", ""label"": ""梯边梁截面"", ""group"": ""截面"", ""order"": 3, ""type"": ""section"", ""defaultValue"": ""-50x6"", ""choices"": [""-40x5"", ""-50x5"", ""-50x6"", ""-60x6""] },
    { ""name"": ""RungSection"", ""label"": ""踏棍截面"", ""group"": ""截面"", ""order"": 4, ""type"": ""section"", ""defaultValue"": ""D20"", ""choices"": [""D16"", ""D18"", ""D20"", ""D22"", ""D25""] }
  ],
  ""bindings"": [
    { ""nodeId"": ""stile_L"", ""target"": ""originX"", ""constant"": 0, ""terms"": [{ ""parameter"": ""ClearWidth"", ""coefficient"": -0.5 }] },
    { ""nodeId"": ""stile_L"", ""target"": ""columnSection"", ""parameter"": ""StileSection"" },
    { ""nodeId"": ""stile_R"", ""target"": ""originX"", ""constant"": 0, ""terms"": [{ ""parameter"": ""ClearWidth"", ""coefficient"": 0.5 }] },
    { ""nodeId"": ""stile_R"", ""target"": ""columnSection"", ""parameter"": ""StileSection"" },
    { ""nodeId"": ""stile_L"", ""target"": ""height"", ""constant"": 1040, ""terms"": [{ ""parameter"": ""LadderHeight"", ""coefficient"": 1 }] },
    { ""nodeId"": ""stile_R"", ""target"": ""height"", ""constant"": 1040, ""terms"": [{ ""parameter"": ""LadderHeight"", ""coefficient"": 1 }] },
    { ""nodeId"": ""rg_rung_01"", ""target"": ""originX"", ""constant"": 3.0, ""terms"": [{ ""parameter"": ""ClearWidth"", ""coefficient"": -0.5 }] },
    { ""nodeId"": ""rg_rung_01"", ""target"": ""span"", ""constant"": -6.0, ""terms"": [{ ""parameter"": ""ClearWidth"", ""coefficient"": 1 }] },
    { ""nodeId"": ""rg_rung_01"", ""target"": ""columnSection"", ""parameter"": ""RungSection"" },
    { ""nodeId"": ""rg_rung_02"", ""target"": ""originX"", ""constant"": 3.0, ""terms"": [{ ""parameter"": ""ClearWidth"", ""coefficient"": -0.5 }] },
    { ""nodeId"": ""rg_rung_02"", ""target"": ""span"", ""constant"": -6.0, ""terms"": [{ ""parameter"": ""ClearWidth"", ""coefficient"": 1 }] },
    { ""nodeId"": ""rg_rung_02"", ""target"": ""columnSection"", ""parameter"": ""RungSection"" },
    { ""nodeId"": ""rg_rung_03"", ""target"": ""originX"", ""constant"": 3.0, ""terms"": [{ ""parameter"": ""ClearWidth"", ""coefficient"": -0.5 }] },
    { ""nodeId"": ""rg_rung_03"", ""target"": ""span"", ""constant"": -6.0, ""terms"": [{ ""parameter"": ""ClearWidth"", ""coefficient"": 1 }] },
    { ""nodeId"": ""rg_rung_03"", ""target"": ""columnSection"", ""parameter"": ""RungSection"" },
    { ""nodeId"": ""rg_rung_04"", ""target"": ""originX"", ""constant"": 3.0, ""terms"": [{ ""parameter"": ""ClearWidth"", ""coefficient"": -0.5 }] },
    { ""nodeId"": ""rg_rung_04"", ""target"": ""span"", ""constant"": -6.0, ""terms"": [{ ""parameter"": ""ClearWidth"", ""coefficient"": 1 }] },
    { ""nodeId"": ""rg_rung_04"", ""target"": ""columnSection"", ""parameter"": ""RungSection"" },
    { ""nodeId"": ""rg_rung_05"", ""target"": ""originX"", ""constant"": 3.0, ""terms"": [{ ""parameter"": ""ClearWidth"", ""coefficient"": -0.5 }] },
    { ""nodeId"": ""rg_rung_05"", ""target"": ""span"", ""constant"": -6.0, ""terms"": [{ ""parameter"": ""ClearWidth"", ""coefficient"": 1 }] },
    { ""nodeId"": ""rg_rung_05"", ""target"": ""columnSection"", ""parameter"": ""RungSection"" },
    { ""nodeId"": ""rg_rung_06"", ""target"": ""originX"", ""constant"": 3.0, ""terms"": [{ ""parameter"": ""ClearWidth"", ""coefficient"": -0.5 }] },
    { ""nodeId"": ""rg_rung_06"", ""target"": ""span"", ""constant"": -6.0, ""terms"": [{ ""parameter"": ""ClearWidth"", ""coefficient"": 1 }] },
    { ""nodeId"": ""rg_rung_06"", ""target"": ""columnSection"", ""parameter"": ""RungSection"" },
    { ""nodeId"": ""rg_rung_07"", ""target"": ""originX"", ""constant"": 3.0, ""terms"": [{ ""parameter"": ""ClearWidth"", ""coefficient"": -0.5 }] },
    { ""nodeId"": ""rg_rung_07"", ""target"": ""span"", ""constant"": -6.0, ""terms"": [{ ""parameter"": ""ClearWidth"", ""coefficient"": 1 }] },
    { ""nodeId"": ""rg_rung_07"", ""target"": ""columnSection"", ""parameter"": ""RungSection"" },
    { ""nodeId"": ""rg_rung_08"", ""target"": ""originX"", ""constant"": 3.0, ""terms"": [{ ""parameter"": ""ClearWidth"", ""coefficient"": -0.5 }] },
    { ""nodeId"": ""rg_rung_08"", ""target"": ""span"", ""constant"": -6.0, ""terms"": [{ ""parameter"": ""ClearWidth"", ""coefficient"": 1 }] },
    { ""nodeId"": ""rg_rung_08"", ""target"": ""columnSection"", ""parameter"": ""RungSection"" },
    { ""nodeId"": ""rg_rung_09"", ""target"": ""originX"", ""constant"": 3.0, ""terms"": [{ ""parameter"": ""ClearWidth"", ""coefficient"": -0.5 }] },
    { ""nodeId"": ""rg_rung_09"", ""target"": ""span"", ""constant"": -6.0, ""terms"": [{ ""parameter"": ""ClearWidth"", ""coefficient"": 1 }] },
    { ""nodeId"": ""rg_rung_09"", ""target"": ""columnSection"", ""parameter"": ""RungSection"" }
  ]
}";

        [Fact]
        public void SteelStructureParamsAdapter_RepresentativeTypes_MapsAllKeyFieldsAccurately()
        {
            var types = new[]
            {
                ParametricStructureType.SteelColumn,
                ParametricStructureType.LinearSteelMember,
                ParametricStructureType.SteelPlate,
                ParametricStructureType.PortalFrame,
                ParametricStructureType.PortalHallAssembly,
                ParametricStructureType.StraightStair,
                ParametricStructureType.SafetyCagedLadder,
                ParametricStructureType.RoofTruss,
                ParametricStructureType.SpacePlatform,
                ParametricStructureType.PipeRackAssembly
            };

            foreach (var st in types)
            {
                var prm = new SteelStructureParams
                {
                    StructureType = st,
                    OriginX = 1200,
                    OriginY = -500,
                    OriginZ = 300,
                    RotationRad = 0.25,
                    Span = 12000,
                    Height = 6000,
                    Length = 8000,
                    SubHeight = 1500,
                    BayCount = 2,
                    PlateThickness = 16,
                    ColumnSection = "HW300x300x10x15",
                    BeamSection = "HN400x200x8x13",
                    BraceSection = "L75x6",
                    BasePlateThickness = 24
                };

                var spec = DslSchematicWireframe.ToBuildSpec(prm);
                Assert.NotNull(spec);
                Assert.Equal(st, spec.StructureType);
                Assert.NotNull(spec.Origin);
                Assert.Equal(1200, spec.Origin.X, 6);
                Assert.Equal(-500, spec.Origin.Y, 6);
                Assert.Equal(300, spec.Origin.Z, 6);
                Assert.Equal(0.25, spec.Origin.RotationRad, 6);
                Assert.Equal(12000, spec.Span, 6);
                Assert.Equal(6000, spec.Height, 6);
                Assert.Equal(8000, spec.Length, 6);
                Assert.Equal(1500, spec.SubHeight, 6);
                Assert.Equal(2, spec.BayCount);
                Assert.Equal(16, spec.PlateThicknessMm, 6);
                Assert.Equal("HW300x300x10x15", spec.ColumnSection);
                Assert.Equal("HN400x200x8x13", spec.BeamSection);
                Assert.Equal("L75x6", spec.BraceSection);
                Assert.Equal(24.0, spec.BasePlateThickness.GetValueOrDefault(), 6);

                var plan = DslSchematicWireframe.ToExecutionPlan(prm);
                Assert.NotNull(plan);
                Assert.NotNull(plan.Operations);
                Assert.Single(plan.Operations);
                var op = Assert.IsType<CreateStructureOp>(plan.Operations[0]);
                Assert.Equal(st, op.BuildSpec.StructureType);
            }
        }

        [Fact]
        public void UnifiedBuiltInBuild_RepresentativeTypes_ProducesValidFiniteWireframeAndMatchesBounds()
        {
            var types = new[]
            {
                ParametricStructureType.SteelColumn,
                ParametricStructureType.LinearSteelMember,
                ParametricStructureType.SteelPlate,
                ParametricStructureType.PortalFrame,
                ParametricStructureType.PortalHallAssembly,
                ParametricStructureType.StraightStair,
                ParametricStructureType.SafetyCagedLadder,
                ParametricStructureType.RoofTruss,
                ParametricStructureType.SpacePlatform,
                ParametricStructureType.PipeRackAssembly
            };

            foreach (var st in types)
            {
                var prm = new SteelStructureParams
                {
                    StructureType = st,
                    Span = 12000,
                    Height = 6000,
                    Length = 6000,
                    SubHeight = 1200,
                    BayCount = 2,
                    PlateThickness = 14,
                    ColumnSection = "HW300x300x10x15",
                    BeamSection = "HN400x200x8x13",
                    BraceSection = "L75x6"
                };

                var wf = DslSchematicWireframe.Build(prm, singleLine: true, applyHlr: true);
                Assert.NotNull(wf);
                Assert.True(wf.IsSingleLine);
                Assert.True(wf.HlrApplied);
                Assert.NotEmpty(wf.Segments);
                Assert.True(wf.Bounds.IsValid);
                foreach (var seg in wf.Segments)
                {
                    Assert.NotNull(seg);
                    Assert.True(seg.P0.IsFinite());
                    Assert.True(seg.P1.IsFinite());
                    Assert.Equal(!seg.IsHidden, seg.Visible);
                }
            }

            // 验证门式刚架驱动尺寸与包络一致
            var portal = new SteelStructureParams
            {
                StructureType = ParametricStructureType.PortalFrame,
                Span = 18000,
                Height = 6000,
                SubHeight = 1500,
                ColumnSection = "HW300x300x10x15",
                BeamSection = "HN450x200x9x14"
            };
            var portalWf = DslSchematicWireframe.Build(portal, singleLine: true, applyHlr: true);
            Assert.True(portalWf.Bounds.SizeX >= 17000.0, "PortalFrame X 包络应匹配 18000mm 跨度");
            Assert.True(portalWf.Bounds.SizeZ >= 5500.0, "PortalFrame Z 包络应匹配 6000mm 檐口高");

            // 验证柱脚聚焦模式正常生成有效有限线框
            var colBase = new SteelStructureParams
            {
                StructureType = ParametricStructureType.SteelColumn,
                Height = 6000,
                ColumnSection = "HW300x300x10x15",
                BasePlateThickness = 24
            };
            var colBaseWf = DslSchematicWireframe.Build(colBase, singleLine: true, applyHlr: true, focusOnColumnBase: true);
            Assert.NotNull(colBaseWf);
            Assert.NotEmpty(colBaseWf.Segments);
            Assert.True(colBaseWf.Bounds.IsValid);
        }

        [Fact]
        public void SingleLineSimplification_ReducesDetailedFlangeAndBoxSegments()
        {
            // 1) 单根型钢：详细模式为翼缘/腹板多线框，单线简化后收束为轴线并保留包络
            var memberParams = new SteelStructureParams
            {
                StructureType = ParametricStructureType.LinearSteelMember,
                Length = 6000,
                Span = 6000,
                BeamSection = "HN400x200x8x13"
            };
            var memberDetailed = DslSchematicWireframe.Build(memberParams, singleLine: false, applyHlr: false);
            var memberSimple = DslSchematicWireframe.SimplifyToSingleLine(memberDetailed);
            Assert.True(memberSimple.IsSingleLine);
            Assert.True(memberSimple.Segments.Count < memberDetailed.Segments.Count,
                "单线简化后型钢线段数必须严格少于详细翼缘框线");
            Assert.True(memberSimple.Segments.Count <= 2, "单根型钢应简化为轴线");
            Assert.Equal(memberDetailed.Bounds.Min.X, memberSimple.Bounds.Min.X, 6);
            Assert.Equal(memberDetailed.Bounds.Max.X, memberSimple.Bounds.Max.X, 6);

            // 2) 钢板：详细模式为 12 边立体盒子，单线简化后收束为 4 边外轮廓
            var plateParams = new SteelStructureParams
            {
                StructureType = ParametricStructureType.SteelPlate,
                Span = 1200,
                Length = 800,
                PlateThickness = 20
            };
            var plateDetailed = DslSchematicWireframe.Build(plateParams, singleLine: false, applyHlr: false);
            var plateSimple = DslSchematicWireframe.SimplifyToSingleLine(plateDetailed);
            Assert.True(plateDetailed.Segments.Count >= 12);
            Assert.True(plateSimple.Segments.Count < plateDetailed.Segments.Count);
            Assert.Equal(4, plateSimple.Segments.Count);

            // 3) 门式刚架：整体单线简化后线段数严格少于详细线框
            var portalParams = new SteelStructureParams
            {
                StructureType = ParametricStructureType.PortalFrame,
                Span = 18000,
                Height = 6000,
                ColumnSection = "HW300x300x10x15",
                BeamSection = "HN450x200x9x14"
            };
            var portalDetailed = DslSchematicWireframe.Build(portalParams, singleLine: false, applyHlr: false);
            var portalSimple = DslSchematicWireframe.SimplifyToSingleLine(portalDetailed);
            Assert.True(portalSimple.Segments.Count > 0);
            Assert.True(portalSimple.Segments.Count < portalDetailed.Segments.Count);
        }

        [Fact]
        public void PureCSharpHlr_MarksOccludedSegmentsHiddenAndIsDeterministic()
        {
            // 场景 1：顶层平台钢板在等轴测视角下直接遮挡下方立柱的多节点总成
            var plan = new ModelingExecutionPlan();
            plan.Operations.Add(new CreateStructureOp
            {
                SourceNodeId = "front_plate",
                BuildSpec = new DslStructureBuildSpec
                {
                    StructureType = ParametricStructureType.SteelPlate,
                    Origin = new DslWorldPoint { X = 0, Y = 0, Z = 2000 },
                    Span = 6000,
                    Length = 6000,
                    PlateThicknessMm = 20
                }
            });
            plan.Operations.Add(new CreateStructureOp
            {
                SourceNodeId = "rear_col",
                BuildSpec = new DslStructureBuildSpec
                {
                    StructureType = ParametricStructureType.SteelColumn,
                    Origin = new DslWorldPoint { X = 0, Y = 0, Z = 0 },
                    Height = 1500,
                    ColumnSection = "HW300x300x10x15"
                }
            });

            var wf = DslSchematicWireframe.SimplifyToSingleLine(DslSchematicWireframe.Build(plan));
            DslSchematicWireframe.ApplyHlr(wf, yawRad: Math.PI * 0.25, pitchRad: Math.PI * 0.196);

            Assert.True(wf.HlrApplied);
            int total = wf.Segments.Count;
            int hidden = wf.Segments.Count(s => s.IsHidden);
            int visible = wf.Segments.Count(s => s.Visible);
            Assert.True(total > 0);
            Assert.True(hidden > 0, "被前景板遮挡的后景线段必须被标记为 IsHidden=true");
            Assert.True(visible > 0 && visible < total);
            Assert.Equal(total, hidden + visible);

            // 确定性校验：同一模型与视角重复调用结果完全一致
            var mask1 = wf.Segments.Select(s => s.IsHidden).ToArray();
            DslSchematicWireframe.ApplyHlr(wf, yawRad: Math.PI * 0.25, pitchRad: Math.PI * 0.196);
            var mask2 = wf.Segments.Select(s => s.IsHidden).ToArray();
            Assert.Equal(mask1, mask2);

            // JSON 序列化往返保留 IsHidden 标记
            string json = WireframeJsonCodec.Serialize(wf);
            var roundTrip = WireframeJsonCodec.Deserialize(json);
            Assert.NotNull(roundTrip);
            Assert.Equal(wf.Segments.Count, roundTrip.Segments.Count);
            Assert.Equal(mask1, roundTrip.Segments.Select(s => s.IsHidden).ToArray());

            // 场景 2：多跨三维门钢厂房在默认等轴测视角下也产生确定性消隐
            var hall = new SteelStructureParams
            {
                StructureType = ParametricStructureType.PortalHallAssembly,
                Span = 18000,
                Height = 6000,
                Length = 18000,
                BayCount = 3,
                ColumnSection = "HW300x300x10x15",
                BeamSection = "HN450x200x9x14"
            };
            var hallWf = DslSchematicWireframe.Build(hall, singleLine: true, applyHlr: true);
            Assert.True(hallWf.HlrApplied);
            Assert.True(hallWf.Segments.Any(s => s.IsHidden), "多跨三维厂房后排构件应有确定性消隐标记");
            Assert.True(hallWf.Segments.Any(s => s.Visible));
        }
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Security.Cryptography;
using SteelStructureSuite.Domain.Connection;
using SteelStructureSuite.Domain.Dsl;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Domain.Standards;
using SteelStructureSuite.Services.Catalog;
using SteelStructureSuite.Services.Dsl;
using Xunit;

namespace SteelStructureSuite.Tests
{
    /// <summary>
    /// SteelStructureDSL Phase 3 无头单元测试：
    /// 覆盖字段级差分、增量更新计划路由（保留未变更 Handle）、Round-Trip 无损校验、
    /// 反向导出无头映射、AI 自修复建议引擎及 SS_DSL_EXPORT_SELECTION 菜单注册审计。
    /// </summary>
    public class DslPhase3Tests
    {
        private static DslDocument BuildBaselineDocument()
        {
            return new DslDocument
            {
                DslVersion = "1.0.0",
                Metadata = new DslMetadata
                {
                    ProjectName = "Phase3 增量与往返测试工程",
                    Designer = "SteelStructureSuite",
                    Units = new DslUnitsSpec()
                },
                ValidationPolicy = new DslValidationPolicy
                {
                    Mode = "strict"
                },
                AxisGrids = new List<DslAxisGridSpec>
                {
                    new DslAxisGridSpec
                    {
                        Id = "GRID-01",
                        Mode = "ThreeDimensional",
                        Origin = new List<double> { 0, 0, 0 },
                        XAxis = new DslAxisXSpec { StartNumber = 1, Step = 1, Digits = 1, Spacings = new List<double> { 6000, 6000 } },
                        YAxis = new DslAxisYSpec { LabelMode = "Alphabetic", StartLetter = "A", Step = 1, Spacings = new List<double> { 6000 } },
                        Levels = new List<double> { 0, 4500 }
                    }
                },
                Structures = new List<DslStructureSpec>
                {
                    new DslStructureSpec
                    {
                        Id = "COL-01",
                        Tag = "C1",
                        StructureType = "PortalFrame",
                        Placement = new DslPlacementSpec { Mode = "world", Origin = new List<double> { 0, 0, 0 }, RotationDeg = 0 },
                        Geometry = new DslStructureGeometrySpec { Span = 12000, Length = 6000, Height = 6000, SubHeight = 3000, BayCount = 2 },
                        Sections = new DslStructureSectionsSpec { ColumnSection = "HW250x250x9x14", BeamSection = "HN300x150x6.5x9", BraceSection = "L100x100x8" },
                        Material = "Q355B"
                    },
                    new DslStructureSpec
                    {
                        Id = "PLAT-01",
                        Tag = "P1",
                        StructureType = "SpacePlatform",
                        Placement = new DslPlacementSpec { Mode = "world", Origin = new List<double> { 15000, 0, 0 }, RotationDeg = 0 },
                        Geometry = new DslStructureGeometrySpec { Span = 6000, Length = 6000, Height = 3600, SubHeight = 1800, BayCount = 2 },
                        Sections = new DslStructureSectionsSpec { ColumnSection = "HW250x250x9x14", BeamSection = "HN300x150x6.5x9", BraceSection = "L100x100x8" },
                        Material = "Q355B"
                    }
                },
                Connections = new List<DslConnectionSpec>
                {
                    new DslConnectionSpec
                    {
                        Id = "CN-01",
                        ConnectionId = "J-01",
                        NodeLabel = "梁柱端板刚接",
                        ConnectionType = "BeamColumnEndPlateMoment",
                        Placement = new DslPlacementSpec { Mode = "world", Origin = new List<double> { 0, 0, 6000 } },
                        Frame = new DslConnectionFrameSpec
                        {
                            MainAxis = new List<double> { 0, 0, 1 },
                            SecondaryAxis = new List<double> { 1, 0, 0 }
                        },
                        Members = new DslConnectionMembersSpec
                        {
                            MainRef = "COL-01",
                            SecondaryRef = "PLAT-01",
                            MainSection = "HW250x250x9x14",
                            SecondarySection = "HN300x150x6.5x9",
                            MainSteelGrade = "Q355",
                            SecondarySteelGrade = "Q355",
                            PlateSteelGrade = "Q355"
                        },
                        Loads = new DslConnectionLoadsSpec { ShearKn = 120, MomentKnM = 65, AxialKn = 20 },
                        Detailing = new DslConnectionDetailingSpec
                        {
                            BoltDesignation = "M20",
                            BoltGrade = "Grade10_9S",
                            BoltRows = 4,
                            BoltColumns = 2,
                            PlateThicknessMm = 20
                        }
                    }
                }
            };
        }

        private static DslDocument CloneDoc(DslDocument src)
        {
            string json = DslJsonCodec.SerializeDocument(src);
            var parsed = DslDocumentParser.Parse(json);
            Assert.True(parsed.IsSuccess);
            return parsed.Document;
        }

        private static DslTraceRecord BuildTraceForBaseline()
        {
            var trace = new DslTraceRecord
            {
                PlanId = "PLAN-BASE-01",
                DslVersion = "1.0.0",
                ExecutedAtUtc = "2026-12-19T00:00:00Z"
            };
            trace.Mappings.Add(new DslTraceMappingItem { NodeId = "GRID-01", Kind = "AxisGrid", GridId = "GRID-01" });
            trace.Mappings.Add(new DslTraceMappingItem { NodeId = "COL-01", Kind = "Structure", PrimaryHandle = "A101", HandleCount = 1 });
            trace.Mappings.Add(new DslTraceMappingItem { NodeId = "PLAT-01", Kind = "Structure", PrimaryHandle = "A102", HandleCount = 1 });
            trace.Mappings.Add(new DslTraceMappingItem { NodeId = "CN-01", Kind = "Connection", PrimaryHandle = "B201", HandleCount = 6 });
            return trace;
        }

        [Fact]
        public void Differ_IdenticalDocuments_ProducesZeroChangesAndAllUnchanged()
        {
            DslDocument docA = BuildBaselineDocument();
            DslDocument docB = CloneDoc(docA);

            DslDiffResult diff = DslDocumentDiffer.Diff(docA, docB);

            Assert.False(diff.HasChanges);
            Assert.Empty(diff.Changes);
            Assert.Contains("GRID-01", diff.UnchangedNodeIds);
            Assert.Contains("COL-01", diff.UnchangedNodeIds);
            Assert.Contains("PLAT-01", diff.UnchangedNodeIds);
            Assert.Contains("CN-01", diff.UnchangedNodeIds);
        }

        [Fact]
        public void Differ_StructureParamChange_SameType_DoesNotRequireRecreate()
        {
            DslDocument oldDoc = BuildBaselineDocument();
            DslDocument newDoc = CloneDoc(oldDoc);
            newDoc.Structures[0].Geometry.Span = 15000;
            newDoc.Structures[0].Sections.ColumnSection = "HW300x300x10x15";

            DslDiffResult diff = DslDocumentDiffer.Diff(oldDoc, newDoc);

            Assert.True(diff.HasChanges);
            Assert.Equal(1, diff.ModifiedCount);
            Assert.Equal(0, diff.AddedCount);
            Assert.Equal(0, diff.RemovedCount);

            DslNodeChange ch = diff.Changes.Single();
            Assert.Equal("COL-01", ch.NodeId);
            Assert.Equal("Structure", ch.Category);
            Assert.Equal(DslChangeKind.Modified, ch.ChangeKind);
            Assert.False(ch.RequiresRecreate);
            Assert.Contains("geometry.span", ch.ChangedFields);
            Assert.Contains("sections.columnSection", ch.ChangedFields);
            Assert.Contains("PLAT-01", diff.UnchangedNodeIds);
            Assert.Contains("GRID-01", diff.UnchangedNodeIds);
        }

        [Fact]
        public void Differ_StructureTypeChange_RequiresRecreate()
        {
            DslDocument oldDoc = BuildBaselineDocument();
            DslDocument newDoc = CloneDoc(oldDoc);
            newDoc.Structures[0].StructureType = "SpacePlatform";

            DslDiffResult diff = DslDocumentDiffer.Diff(oldDoc, newDoc);
            DslNodeChange ch = diff.Changes.Single(c => c.NodeId == "COL-01");

            Assert.True(ch.RequiresRecreate);
            Assert.Contains("structureType", ch.ChangedFields);
        }

        [Fact]
        public void Differ_ConnectionParamChange_AlwaysRequiresRecreate()
        {
            DslDocument oldDoc = BuildBaselineDocument();
            DslDocument newDoc = CloneDoc(oldDoc);
            newDoc.Connections[0].Detailing.BoltRows = 6;

            DslDiffResult diff = DslDocumentDiffer.Diff(oldDoc, newDoc);
            DslNodeChange ch = diff.Changes.Single(c => c.NodeId == "CN-01");

            Assert.Equal(DslChangeKind.Modified, ch.ChangeKind);
            Assert.True(ch.RequiresRecreate);
            Assert.Contains("detailing.boltRows", ch.ChangedFields);
        }

        [Fact]
        public void IncrementalPlan_StructureModified_RoutesToUpdateInPlaceAndPreservesUnchanged()
        {
            DslDocument oldDoc = BuildBaselineDocument();
            DslDocument newDoc = CloneDoc(oldDoc);
            newDoc.Structures[0].Geometry.Height = 7200;

            string newJson = DslJsonCodec.SerializeDocument(newDoc);
            DslEngineeringGate.DryRun(newJson, out ModelingExecutionPlan targetPlan);
            Assert.NotNull(targetPlan);

            DslDiffResult diff = DslDocumentDiffer.Diff(oldDoc, newDoc);
            DslIncrementalPlan inc = DslDocumentDiffer.BuildIncrementalPlan(diff, targetPlan, BuildTraceForBaseline());

            Assert.Equal(1, inc.InPlaceUpdatedCount);
            Assert.Equal(3, inc.PreservedCount);
            Assert.Equal(0, inc.RecreatedCount);
            Assert.Equal(0, inc.AddedCount);
            Assert.Equal(0, inc.DeletedCount);

            DslIncrementalAction updateAct = inc.Actions.Single(a => a.NodeId == "COL-01");
            Assert.Equal(DslIncrementalActionKind.UpdateStructureInPlace, updateAct.ActionKind);
            Assert.Equal("A101", updateAct.TargetHandle);

            DslIncrementalAction platAct = inc.Actions.Single(a => a.NodeId == "PLAT-01");
            Assert.Equal(DslIncrementalActionKind.Preserve, platAct.ActionKind);
            Assert.Equal("A102", platAct.TargetHandle);
        }

        [Fact]
        public void IncrementalPlan_AxisGridModified_RoutesToSyncAxisGrid()
        {
            DslDocument oldDoc = BuildBaselineDocument();
            DslDocument newDoc = CloneDoc(oldDoc);
            newDoc.AxisGrids[0].XAxis.Spacings = new List<double> { 7500, 7500 };

            string newJson = DslJsonCodec.SerializeDocument(newDoc);
            DslEngineeringGate.DryRun(newJson, out ModelingExecutionPlan targetPlan);

            DslDiffResult diff = DslDocumentDiffer.Diff(oldDoc, newDoc);
            DslIncrementalPlan inc = DslDocumentDiffer.BuildIncrementalPlan(diff, targetPlan, BuildTraceForBaseline());

            DslIncrementalAction gridAct = inc.Actions.Single(a => a.NodeId == "GRID-01");
            Assert.Equal(DslIncrementalActionKind.SyncAxisGrid, gridAct.ActionKind);
            Assert.Equal("GRID-01", gridAct.TargetGridId);
            Assert.Equal(1, inc.SyncedGridCount);
            Assert.Equal(3, inc.PreservedCount);
        }

        [Fact]
        public void IncrementalPlan_ConnectionModified_RoutesToRecreateNode()
        {
            DslDocument oldDoc = BuildBaselineDocument();
            DslDocument newDoc = CloneDoc(oldDoc);
            newDoc.Connections[0].Detailing.PlateThicknessMm = 24;

            string newJson = DslJsonCodec.SerializeDocument(newDoc);
            DslEngineeringGate.DryRun(newJson, out ModelingExecutionPlan targetPlan);

            DslDiffResult diff = DslDocumentDiffer.Diff(oldDoc, newDoc);
            DslIncrementalPlan inc = DslDocumentDiffer.BuildIncrementalPlan(diff, targetPlan, BuildTraceForBaseline());

            DslIncrementalAction cnAct = inc.Actions.Single(a => a.NodeId == "CN-01");
            Assert.Equal(DslIncrementalActionKind.RecreateNode, cnAct.ActionKind);
            Assert.Equal("B201", cnAct.TargetHandle);
            Assert.Equal(1, inc.RecreatedCount);
            Assert.Equal(3, inc.PreservedCount);
        }

        [Fact]
        public void IncrementalPlan_AddedAndRemovedNodes_DeletesDownstreamBeforeAddingNew()
        {
            DslDocument oldDoc = BuildBaselineDocument();
            DslDocument newDoc = CloneDoc(oldDoc);
            newDoc.Connections.Clear();
            newDoc.Structures.RemoveAll(s => s.Id == "PLAT-01");
            newDoc.Structures.Add(new DslStructureSpec
            {
                Id = "RACK-02",
                Tag = "PR2",
                StructureType = "SpacePlatform",
                Placement = new DslPlacementSpec { Mode = "world", Origin = new List<double> { 20000, 0, 0 } },
                Geometry = new DslStructureGeometrySpec { Span = 6000, Length = 6000, Height = 5000, SubHeight = 2500, BayCount = 2 },
                Sections = new DslStructureSectionsSpec { ColumnSection = "HW250x250x9x14", BeamSection = "HN300x150x6.5x9", BraceSection = "L100x100x8" },
                Material = "Q355B"
            });

            string newJson = DslJsonCodec.SerializeDocument(newDoc);
            DslEngineeringGate.DryRun(newJson, out ModelingExecutionPlan targetPlan);

            DslDiffResult diff = DslDocumentDiffer.Diff(oldDoc, newDoc);
            DslIncrementalPlan inc = DslDocumentDiffer.BuildIncrementalPlan(diff, targetPlan, BuildTraceForBaseline());

            Assert.Equal(2, inc.DeletedCount);
            Assert.Equal(1, inc.AddedCount);
            Assert.Equal(2, inc.PreservedCount);

            Assert.Equal(DslIncrementalActionKind.DeleteNode, inc.Actions[0].ActionKind);
            Assert.Equal("CN-01", inc.Actions[0].NodeId);
            Assert.Equal(DslIncrementalActionKind.DeleteNode, inc.Actions[1].ActionKind);
            Assert.Equal("PLAT-01", inc.Actions[1].NodeId);

            DslIncrementalAction added = inc.Actions.Single(a => a.NodeId == "RACK-02");
            Assert.Equal(DslIncrementalActionKind.AddNode, added.ActionKind);
        }

        [Fact]
        public void RoundTripVerifier_ComplexDocument_IsLosslessWithDeterministicSha256()
        {
            DslDocument doc = BuildBaselineDocument();
            DslRoundTripReport rt = DslRoundTripVerifier.Verify(doc);

            Assert.True(rt.IsLossless, string.Join("; ", rt.Differences));
            Assert.Equal(0, rt.DifferenceCount);
            Assert.Equal(64, rt.OriginalJsonSha256.Length);
            Assert.Equal(rt.OriginalJsonSha256, rt.RoundTrippedJsonSha256);
        }

        [Fact]
        public void RoundTripVerifier_FromAxisGridParams_PreservesAllGeometryAndSurvivesRoundTrip()
        {
            var gp = new AxisGridParams
            {
                Mode = AxisGridMode.ThreeDimensional,
                OriginX = 1200,
                OriginY = 3400,
                OriginZ = 500,
                XStartNumber = 1,
                XNumberStep = 1,
                XNumberDigits = 2,
                XSpacings = new List<double> { 6000, 7500, 6000 },
                YLabelMode = AxisGridLabelMode.Alphabetic,
                YStartLetter = "A",
                YNumberStep = 1,
                YSkipIoZ = true,
                YSpacings = new List<double> { 8000, 8000 },
                Levels = new List<double> { 0, 4200, 8400 },
                LevelLabels = new List<string> { "±0.000", "+4.200", "+8.400" },
                SlopePercent = 3.5,
                SlopeDirection = AxisGridSlopeDirection.AlongX,
                DrawBubbles = true,
                BubbleRadius = 450,
                LabelTextHeight = 320,
                Extension = 1800
            };

            DslAxisGridSpec spec = DslRoundTripVerifier.FromAxisGridParams("GRID-EXP-01", gp);
            var doc = new DslDocument { DslVersion = "1.0.0", AxisGrids = new List<DslAxisGridSpec> { spec } };
            DslRoundTripReport rt = DslRoundTripVerifier.Verify(doc);

            Assert.True(rt.IsLossless, string.Join("; ", rt.Differences));
            Assert.Equal("GRID-EXP-01", spec.Id);
            Assert.Equal(3, spec.XAxis.Spacings.Count);
            Assert.Equal(3.5, spec.SlopePercent.GetValueOrDefault(), 6);
        }

        [Fact]
        public void RoundTripVerifier_FromConnectionInput_PreservesKkJointAndBoltsLosslessly()
        {
            var input = new ConnectionDesignInput
            {
                ConnectionId = "KK-01",
                NodeLabel = "空间KK型相贯节点",
                ConnectionType = ConnectionType.TubularKTJointWelded,
                MainSection = SectionCatalogService.TryFindByName("P273x10") ?? new SectionProfile { Name = "P273x10" },
                SecondarySection = SectionCatalogService.TryFindByName("P159x6") ?? new SectionProfile { Name = "P159x6" },
                MainSteelGrade = SteelGrade.Q355,
                SecondarySteelGrade = SteelGrade.Q355,
                PlateSteelGrade = SteelGrade.Q355,
                IntersectionAngleDeg = 45,
                ShearKn = 90,
                AxialKn = 180,
                BoltKind = BoltConnectionKind.HighStrengthFriction,
                BoltGrade = BoltGrade.Grade10_9S,
                BoltDiameterMm = 20,
                BoltRows = 4,
                BoltColumns = 2,
                KkOutOfPlaneAngleDeg = 60,
                KkLongitudinalGapMm = 40,
                KkTransverseGapMm = 35
            };

            DslConnectionSpec spec = DslRoundTripVerifier.FromConnectionInput(
                "CN-KK-01", input, 1000, 2000, 3000,
                new double[] { 1, 0, 0 }, new double[] { 0, 1, 0 },
                "CHORD-01", "BRACE-01");

            var doc = new DslDocument
            {
                DslVersion = "1.0.0",
                Structures = new List<DslStructureSpec>
                {
                    new DslStructureSpec { Id = "CHORD-01", StructureType = "PortalFrame", Placement = new DslPlacementSpec { Mode = "world", Origin = new List<double> { 0, 0, 0 } } },
                    new DslStructureSpec { Id = "BRACE-01", StructureType = "PortalFrame", Placement = new DslPlacementSpec { Mode = "world", Origin = new List<double> { 3000, 0, 0 } } }
                },
                Connections = new List<DslConnectionSpec> { spec }
            };
            DslRoundTripReport rt = DslRoundTripVerifier.Verify(doc);

            Assert.True(rt.IsLossless, string.Join("; ", rt.Differences));
            Assert.Equal("CHORD-01", spec.Members.MainRef);
            Assert.Equal("BRACE-01", spec.Members.SecondaryRef);
            Assert.Equal(60.0, spec.Detailing.KkOutOfPlaneAngleDeg.GetValueOrDefault(), 6);
            Assert.Equal("M20", spec.Detailing.BoltDesignation);
        }

        [Fact]
        public void AutoRepairAdvisor_IllegalSectionAndBolt_GeneratesStructuredRepairSuggestions()
        {
            DslDocument doc = BuildBaselineDocument();
            doc.Structures[0].Sections.ColumnSection = "HW250x250x999";
            doc.Connections[0].Detailing.BoltDesignation = "M999";

            string json = DslJsonCodec.SerializeDocument(doc);
            DslValidationReport report = DslEngineeringGate.DryRun(json, out _);

            Assert.False(report.CanExecute);
            List<DslRepairSuggestion> suggestions = DslAutoRepairAdvisor.SuggestRepairs(report, doc);

            Assert.Contains(suggestions, s => s.SourceCode == "DSL-SEC-001");
            Assert.Contains(suggestions, s => s.SourceCode == "DSL-BOLT-001");
            Assert.All(suggestions, s =>
            {
                Assert.False(string.IsNullOrWhiteSpace(s.SourceCode));
                Assert.False(string.IsNullOrWhiteSpace(s.Rationale));
            });
        }

        [Fact]
        public void AutoRepairAdvisor_KkBetaFailure_RecommendsValidStandardPipeSection()
        {
            var mainPipe = SectionCatalogService.GetAllSections()
                .FirstOrDefault(s => s.ShapeType == SectionShapeType.PipeTube && s.H >= 200);
            Assert.NotNull(mainPipe);

            var doc = new DslDocument
            {
                Connections = new List<DslConnectionSpec>
                {
                    new DslConnectionSpec
                    {
                        Id = "CN-KK-BAD",
                        ConnectionType = "TubularKTJointWelded",
                        Members = new DslConnectionMembersSpec { MainSection = mainPipe.Name, SecondarySection = mainPipe.Name }
                    }
                }
            };

            var report = new DslValidationReport { PolicyMode = "strict", CanExecute = false };
            var nodeRes = new DslGateNodeResult
            {
                NodeId = "CN-KK-BAD",
                Kind = "Connection",
                TypeName = "TubularKTJointWelded",
                Status = CheckSeverity.Fail
            };
            nodeRes.Findings.Add(new ReviewFinding
            {
                FindingId = "KK-3D-BETA",
                Severity = CheckSeverity.Fail,
                Title = "支管与主管外径比 β 超限",
                ActualValue = "0.95",
                RequiredValue = "≤ 0.78",
                CodeClause = "GB 50017-2017 第13.3节",
                Recommendation = "减小支管直径以满足 β ≤ 0.78"
            });
            report.NodeResults.Add(nodeRes);

            List<DslRepairSuggestion> suggestions = DslAutoRepairAdvisor.SuggestRepairs(report, doc);

            DslRepairSuggestion sug = Assert.Single(suggestions);
            Assert.Equal("CN-KK-BAD", sug.NodeId);
            Assert.Equal("KK-3D-BETA", sug.SourceCode);
            Assert.Equal("members.secondarySection", sug.TargetPath);
            Assert.False(string.IsNullOrWhiteSpace(sug.RecommendedValue));
            var recSec = SectionCatalogService.TryFindByName(sug.RecommendedValue);
            Assert.NotNull(recSec);
            Assert.True(recSec.H / mainPipe.H <= 0.78 + 1e-6);
        }

        [Fact]
        public void AutoRepairAdvisor_PassingReport_ReturnsEmptyList()
        {
            var report = new DslValidationReport { PolicyMode = "strict", CanExecute = true };
            var nodeRes = new DslGateNodeResult
            {
                NodeId = "COL-01",
                Kind = "Structure",
                TypeName = "PortalFrame",
                Status = CheckSeverity.Pass
            };
            nodeRes.Findings.Add(new ReviewFinding
            {
                FindingId = "OK-01",
                Severity = CheckSeverity.Pass,
                Title = "通过"
            });
            report.NodeResults.Add(nodeRes);

            List<DslRepairSuggestion> suggestions = DslAutoRepairAdvisor.SuggestRepairs(report);
            Assert.Empty(suggestions);
        }

        [Fact]
        public void ComponentStandardRegistry_RegistersExportSelectionAndPassesMenuAudit()
        {
            StandardCatalogEntry entry = ComponentStandardRegistry.GetByCommand("SS_DSL_EXPORT_SELECTION");
            Assert.NotNull(entry);
            Assert.Equal("CMD_DSL_EXPORT_SELECTION", entry.Key);
            Assert.Equal("tplsave", entry.Glyph);
            Assert.Contains("SteelStructureDSL", entry.PrimaryStandardCode);

            RibbonMenuAuditResult audit = ComponentStandardRegistry.AuditMenuArchitecture();
            Assert.True(audit.IsClean,
                $"Menu audit failed: duplicates={audit.DuplicateCommands.Count}, missing={audit.MissingStandardCitations.Count}");
            Assert.Equal(6, audit.TotalPanels);
            Assert.Empty(audit.DuplicateCommands);
            Assert.Empty(audit.MissingStandardCitations);
            Assert.Empty(audit.UncoveredStructureTypes);
            Assert.Empty(audit.UncoveredConnectionTypes);
        }

        [Fact]
        public void SemanticValidator_ExtendedOptions_ValidatesEnumsContourAndBounds()
        {
            var badDoc = new DslDocument
            {
                DslVersion = "1.0.0",
                Structures = new List<DslStructureSpec>
                {
                    new DslStructureSpec
                    {
                        Id = "PL-BAD",
                        StructureType = "SteelPlate",
                        Placement = new DslPlacementSpec { Mode = "world", Origin = new List<double> { 0, 0, 0 } },
                        Geometry = new DslStructureGeometrySpec { Span = 600, Length = 600, Height = 600, PlateThicknessMm = 12 },
                        Options = new DslStructureOptionsSpec
                        {
                            PlateShapeMode = "Hexagon",
                            PlateOrientation = "Diagonal",
                            PlateSurfaceType = "Corrugated",
                            PlateContourSerialized = "0,0;500,0",
                            PlateBoltRows = 0,
                            PlateBoltColumns = 25,
                            PlateBoltDiameter = 3,
                            AnchorBoltCount = 1,
                            AnchorBoltDia = 8,
                            BasePlateThickness = 2,
                            StairWellGap = -10
                        }
                    }
                }
            };

            string badJson = DslJsonCodec.SerializeDocument(badDoc);
            DslValidationReport badReport = DslEngineeringGate.DryRun(badJson, out _);
            var codes = badReport.NodeResults.SelectMany(r => r.Findings).Select(f => f.FindingId)
                .Concat(badReport.Diagnostics.Select(d => d.Code))
                .ToList();

            Assert.False(badReport.CanExecute);
            Assert.Contains("DSL-OPT-013", codes);
            Assert.Contains("DSL-OPT-014", codes);
            Assert.Contains("DSL-OPT-015", codes);
            Assert.Contains("DSL-OPT-016", codes);
            Assert.Contains("DSL-OPT-017", codes);
        }

        [Fact]
        public void RoundTripVerifier_ExtendedStructureOptions_IsLosslessAndDiffDetectsChanges()
        {
            var doc = new DslDocument
            {
                DslVersion = "1.0.0",
                Structures = new List<DslStructureSpec>
                {
                    new DslStructureSpec
                    {
                        Id = "PL-EXT-01",
                        StructureType = "SteelPlate",
                        Placement = new DslPlacementSpec { Mode = "world", Origin = new List<double> { 0, 0, 0 } },
                        Geometry = new DslStructureGeometrySpec { Span = 1200, Length = 800, Height = 600, PlateThicknessMm = 16 },
                        Options = new DslStructureOptionsSpec
                        {
                            EndPointOffsetZ = 250,
                            SupportInverted = true,
                            SkipStartPost = true,
                            StairTurnLeft = true,
                            StairWellGap = 150,
                            PlateShapeMode = "Polygon",
                            PlateOrientation = "Vertical",
                            PlateSurfaceType = "Checkered",
                            PlateContourSerialized = "0,0;500,0;500,300;0,300",
                            PlateBoltEnabled = true,
                            PlateBoltRows = 2,
                            PlateBoltColumns = 4,
                            PlateBoltDiameter = 20,
                            PlateBoltLength = 70,
                            PlateBoltDesignation = "M20",
                            PlateBoltGrade = "Grade10_9S",
                            PlateBoltEdgeMargin = 45,
                            BasePlateThickness = 24,
                            BasePlateMargin = 80,
                            BaseStiffenerHeight = 200,
                            AnchorBoltDia = 24,
                            AnchorBoltCount = 4,
                            PedestalWidth = 550,
                            PedestalLength = 550,
                            PedestalDepth = 400,
                            PlateBottomWidth = 300,
                            PlateBottomLength = 300,
                            PlateWeirNotchWidth = 120,
                            PlateWeirNotchDepth = 80,
                            PlateWeirNotchCount = 4
                        }
                    }
                }
            };

            DslRoundTripReport rt = DslRoundTripVerifier.Verify(doc);
            Assert.True(rt.IsLossless, string.Join("; ", rt.Differences));

            DslDocument changed = CloneDoc(doc);
            changed.Structures[0].Options.BasePlateThickness = 30;
            changed.Structures[0].Options.PlateContourSerialized = "0,0;600,0;600,300;0,300";
            changed.Structures[0].Options.SupportInverted = false;
            DslDiffResult diff = DslDocumentDiffer.Diff(doc, changed);
            var ch = diff.Changes.Single(c => c.NodeId == "PL-EXT-01");
            Assert.Contains("options.basePlateThickness", ch.ChangedFields);
            Assert.Contains("options.plateContourSerialized", ch.ChangedFields);
            Assert.Contains("options.supportInverted", ch.ChangedFields);
        }

        [Fact]
        public void DslLibraryService_ExternalDirectorySwitchAndReset_PreserveBuiltInLibrary()
        {
            string temp = Path.Combine(Path.GetTempPath(), "sss-dsl-dir-" + Guid.NewGuid().ToString("N"));
            try
            {
                string builtIn = Directory.CreateDirectory(Path.Combine(temp, "builtin")).FullName;
                string defaultRoot = Directory.CreateDirectory(Path.Combine(temp, "default")).FullName;
                string externalRoot = Directory.CreateDirectory(Path.Combine(temp, "custom", "dsl")).FullName;
                string child = Directory.CreateDirectory(Path.Combine(externalRoot, "钢板分类")).FullName;
                string images = Directory.CreateDirectory(Path.Combine(temp, "custom", "images", "钢板分类")).FullName;
                const string dsl = "{\"dslVersion\":\"1.0.0\",\"structures\":[{\"id\":\"P1\",\"structureType\":\"SteelPlate\"}]}";
                File.WriteAllText(Path.Combine(builtIn, "builtin.dsl.json"), dsl);
                File.WriteAllText(Path.Combine(defaultRoot, "default.dsl.json"), dsl);
                File.WriteAllText(Path.Combine(child, "custom.dsl.json"), dsl);
                File.WriteAllText(Path.Combine(child, "custom.parameters.json"), "{}"); // recipe sidecars are not model entries
                File.WriteAllText(Path.Combine(child, "no-image.dsl.json"), dsl);
                // Real path association tests (the decoder, not the scanner, checks PNG content).
                string thumbnail = Path.Combine(images, "custom.png");
                File.WriteAllBytes(thumbnail, new byte[] { 1, 2, 3 });
                File.WriteAllBytes(Path.Combine(temp, "custom", "images", "SteelPlate.png"), new byte[] { 4, 5, 6 });
                string chosen = DslLibraryService.ResolveUserLibraryRoot(externalRoot, defaultRoot, out bool fallback);
                Assert.False(fallback);
                Assert.Equal(Path.GetFullPath(externalRoot), chosen);
                var entries = DslLibraryService.LoadAll(builtIn, chosen);
                Assert.Equal(3, entries.Count);
                Assert.Single(entries, e => e.Source == "内置");
                Assert.Equal(2, entries.Count(e => e.Source == "用户"));
                var user = Assert.Single(entries, e => e.FilePath == Path.Combine(child, "custom.dsl.json"));
                var noImage = Assert.Single(entries, e => e.FilePath == Path.Combine(child, "no-image.dsl.json"));
                Assert.True(string.IsNullOrEmpty(noImage.ThumbnailPath));
                Assert.Equal(Path.Combine(child, "custom.dsl.json"), user.FilePath);
                Assert.Equal(thumbnail, user.ThumbnailPath);
                Assert.Empty(user.LoadError);
                string restored = DslLibraryService.ResolveUserLibraryRoot(null, defaultRoot, out fallback);
                Assert.False(fallback);
                Assert.Equal(defaultRoot, restored);
                var restoredEntries = DslLibraryService.LoadAll(builtIn, restored);
                Assert.Contains(restoredEntries, e => e.FilePath == Path.Combine(defaultRoot, "default.dsl.json"));
                Assert.DoesNotContain(restoredEntries, e => e.FilePath == user.FilePath);
                Assert.True(File.Exists(user.FilePath));
                Assert.True(File.Exists(thumbnail));

                // Choosing the same directory with a trailing separator must not duplicate entries.
                Assert.Single(DslLibraryService.LoadAll(builtIn, builtIn + Path.DirectorySeparatorChar));
            }
            finally { if (Directory.Exists(temp)) Directory.Delete(temp, true); }
        }

        [Fact]
        public void DslLibraryService_UnavailableDirectory_FallsBackWithoutCreatingOrDeleting()
        {
            string temp = Path.Combine(Path.GetTempPath(), "sss-dsl-dir-" + Guid.NewGuid().ToString("N"));
            try
            {
                string defaultRoot = Directory.CreateDirectory(Path.Combine(temp, "default")).FullName;
                string missing = Path.Combine(temp, "missing");
                Assert.False(DslLibraryService.TryGetExistingLibraryRoot(missing, out _));
                Assert.False(DslLibraryService.TryGetExistingLibraryRoot("relative-directory", out _));
                Assert.Equal(defaultRoot, DslLibraryService.ResolveUserLibraryRoot(missing, defaultRoot, out bool fallback));
                Assert.True(fallback);
                Assert.False(Directory.Exists(missing));
                Assert.Equal(defaultRoot, DslLibraryService.ResolveUserLibraryRoot(null, defaultRoot, out fallback));
                Assert.False(fallback);
            }
            finally { if (Directory.Exists(temp)) Directory.Delete(temp, true); }
        }

        [Fact]
        public void DslLibraryService_SourceRootWinsOverStaleLegacyFolder()
        {
            string temp = Path.Combine(Path.GetTempPath(), "sss-dsl-migration-" + Guid.NewGuid().ToString("N"));
            try
            {
                string project = Directory.CreateDirectory(Path.Combine(temp, "SteelStructureSuite")).FullName;
                string assembly = Directory.CreateDirectory(Path.Combine(project, "bin", "x64", "Release", "net8.0-windows")).FullName;
                string stale = Directory.CreateDirectory(Path.Combine(project, "Library", "Dsl")).FullName;
                string root = Directory.CreateDirectory(Path.Combine(temp, "dsl")).FullName;
                File.WriteAllText(Path.Combine(temp, "SteelStructureSuite.sln"), string.Empty);
                string child = Directory.CreateDirectory(Path.Combine(root, "钢板")).FullName;
                File.WriteAllText(Path.Combine(child, "Plate.dsl.json"),
                    "{\"dslVersion\":\"1.0.0\",\"structures\":[{\"id\":\"P1\",\"structureType\":\"SteelPlate\"}]}");
                Assert.Equal(root, DslLibraryService.ResolveBuiltInLibraryRoot(assembly, assembly));
                // An old index or thumbnails are not a usable library.
                File.WriteAllText(Path.Combine(stale, "index.json"), "{}");
                Directory.CreateDirectory(Path.Combine(stale, "Thumbnails"));
                Assert.Equal(root, DslLibraryService.ResolveBuiltInLibraryRoot(assembly, assembly));
                // Even a non-empty stale source copy must not override the canonical root.
                File.WriteAllText(Path.Combine(stale, "Legacy.dsl.json"), "{}");
                Assert.Equal(root, DslLibraryService.ResolveBuiltInLibraryRoot(assembly, assembly));
                var entries = DslLibraryService.LoadAll(root, Directory.CreateDirectory(Path.Combine(temp, "user")).FullName);
                Assert.Contains(entries, e => e.FilePath == Path.Combine(child, "Plate.dsl.json"));
                Assert.True(Directory.Exists(stale));
            }
            finally { if (Directory.Exists(temp)) Directory.Delete(temp, true); }
        }

        [Fact]
        public void DslLibraryService_InstallSkipsEmptyPathAndFindsPopulatedBundle()
        {
            string temp = Path.Combine(Path.GetTempPath(), "sss-dsl-install-" + Guid.NewGuid().ToString("N"));
            try
            {
                string host = Directory.CreateDirectory(Path.Combine(temp, "AutoCAD")).FullName;
                string parent = Directory.CreateDirectory(Path.Combine(temp, "Plugin.bundle", "Contents")).FullName;
                string assembly = Directory.CreateDirectory(Path.Combine(parent, "Win64")).FullName;
                string empty = Directory.CreateDirectory(Path.Combine(assembly, "Library", "Dsl")).FullName;
                File.WriteAllText(Path.Combine(empty, "index.json"), "{}");
                File.WriteAllText(Path.Combine(empty, "sample.schema.json"), "{}");
                string populated = Directory.CreateDirectory(Path.Combine(parent, "Library", "Dsl")).FullName;
                File.WriteAllText(Path.Combine(populated, "OldLibrary.dsl.json"), "{}");
                string hostLibrary = Directory.CreateDirectory(Path.Combine(host, "Library", "Dsl")).FullName;
                File.WriteAllText(Path.Combine(hostLibrary, "Other.dsl.json"), "{}");
                Assert.Equal(populated, DslLibraryService.ResolveBuiltInLibraryRoot(host, assembly));
                // The resolver never deletes or modifies any candidate directory.
                Assert.True(File.Exists(Path.Combine(empty, "index.json")));
            }
            finally { if (Directory.Exists(temp)) Directory.Delete(temp, true); }
        }

        [Fact]
        public void DslLibraryService_EmptySourceRootCanFallBackToOldLibrary()
        {
            string temp = Path.Combine(Path.GetTempPath(), "sss-dsl-old-" + Guid.NewGuid().ToString("N"));
            try
            {
                string root = Directory.CreateDirectory(Path.Combine(temp, "dsl")).FullName;
                string old = Directory.CreateDirectory(Path.Combine(temp, "SteelStructureSuite", "Library", "Dsl")).FullName;
                File.WriteAllText(Path.Combine(temp, "SteelStructureSuite.sln"), string.Empty);
                File.WriteAllText(Path.Combine(root, "index.json"), "{}");
                File.WriteAllText(Path.Combine(old, "legacy.json"), "{}");
                Assert.Equal(old, DslLibraryService.ResolveBuiltInLibraryRoot(temp, temp));
            }
            finally { if (Directory.Exists(temp)) Directory.Delete(temp, true); }
        }

        [Fact]
        public void DslLibraryService_ExplicitEmptyLibraryHidesLegacyButNotUserFiles()
        {
            string temp = Path.Combine(Path.GetTempPath(), "sss-dsl-curated-" + Guid.NewGuid().ToString("N"));
            try
            {
                string current = Directory.CreateDirectory(Path.Combine(temp, "dsl")).FullName;
                string legacy = Directory.CreateDirectory(Path.Combine(temp, "SteelStructureSuite", "Library", "Dsl")).FullName;
                string user = Directory.CreateDirectory(Path.Combine(temp, "user")).FullName;
                File.WriteAllText(Path.Combine(temp, "SteelStructureSuite.sln"), string.Empty);
                File.WriteAllText(Path.Combine(current, DslLibraryService.BuiltInManifestName), "# empty");
                const string json = "{\"dslVersion\":\"1.0.0\",\"structures\":[{\"id\":\"P1\",\"structureType\":\"SteelPlate\"}]}";
                File.WriteAllText(Path.Combine(current, "stale.dsl.json"), json);
                File.WriteAllText(Path.Combine(legacy, "legacy.dsl.json"), json);
                File.WriteAllText(Path.Combine(user, "user.dsl.json"), json);
                Assert.Equal(current, DslLibraryService.ResolveBuiltInLibraryRoot(temp, temp));
                var entries = DslLibraryService.LoadAll(current, user);
                Assert.Single(entries);
                Assert.Equal(Path.Combine(user, "user.dsl.json"), entries[0].FilePath);
                File.WriteAllText(Path.Combine(current, DslLibraryService.BuiltInManifestName), "stale.dsl.json\n../user/user.dsl.json\nstale.dsl.json");
                entries = DslLibraryService.LoadAll(current, user);
                Assert.Equal(2, entries.Count);
                Assert.Contains(entries, e => e.Source == "内置" && e.FilePath == Path.Combine(current, "stale.dsl.json"));
                Assert.True(File.Exists(Path.Combine(legacy, "legacy.dsl.json")));
            }
            finally { if (Directory.Exists(temp)) Directory.Delete(temp, true); }
        }

        private sealed class InlineLibraryProgress : IProgress<DslLibraryScanProgress>
        {
            private readonly Action<DslLibraryScanProgress> _report;
            public InlineLibraryProgress(Action<DslLibraryScanProgress> report) { _report = report; }
            public void Report(DslLibraryScanProgress value) => _report(value);
        }

        [Fact]
        public void DslLibraryService_LargeRecursiveScanReportsProgressAndCanCancel()
        {
            string root = Path.Combine(Path.GetTempPath(), "sss-library-loading-" + Guid.NewGuid().ToString("N"));
            string builtIn = Directory.CreateDirectory(Path.Combine(root, "builtIn")).FullName;
            string user = Directory.CreateDirectory(Path.Combine(root, "user")).FullName;
            try
            {
                File.WriteAllText(Path.Combine(builtIn, DslLibraryService.BuiltInManifestName), "# empty");
                const string json = "{\"dslVersion\":\"1.0.0\",\"structures\":[{\"id\":\"P1\",\"structureType\":\"SteelPlate\"}]}";
                for (int d = 0; d < 8; d++)
                {
                    string cat = Directory.CreateDirectory(Path.Combine(user, "Cat" + d)).FullName;
                    for (int n = 0; n < 80; n++) File.WriteAllText(Path.Combine(cat, "case_" + n + ".dsl.json"), json);
                }
                var ticks = new List<DslLibraryScanProgress>();
                var rows = DslLibraryService.LoadAllCancellable(builtIn, user, TestContext.Current.CancellationToken, new InlineLibraryProgress(ticks.Add));
                Assert.Equal(640, rows.Count);
                Assert.All(rows, r => Assert.Equal("用户", r.Source));
                Assert.Contains(ticks, p => p.Total == -1 && p.Source == "用户");
                Assert.Contains(ticks, p => p.Completed == 640 && p.Total == 640);
                Assert.True(ticks.Count < 40, "Progress must be throttled, not one event per file.");
                using var cts = System.Threading.CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
                Assert.Throws<OperationCanceledException>(() =>
                    DslLibraryService.LoadAllCancellable(builtIn, user, cts.Token,
                        new InlineLibraryProgress(p => { if (p.Source == "用户" && p.Completed >= 1) cts.Cancel(); })));
            }
            finally { Directory.Delete(root, true); }
        }

        [Fact]
        public void DslLibraryReferenceTagExplicitlyIdentifiesIndependentGeometryPlacement()
        {
            var e=new DslLibraryEntry();
            Assert.False(e.IsGeometryReference);
            Assert.Contains("几何放置",e.ReviewScopeText);
            e.Tags.Add("geometry-reference-other");
            Assert.False(e.IsGeometryReference);
            e.Tags.Add(" Geometry-Reference ");
            Assert.True(e.IsGeometryReference);
            Assert.Contains("未经工程校核",e.ReviewScopeText);
        }

        [Fact]
        public void DslLibraryService_BuiltInLibrary_ValidatesEachDeclaredReviewScope()
        {
            string dir = AppContext.BaseDirectory;
            string libRoot = null;
            for (int i = 0; i < 8 && !string.IsNullOrEmpty(dir); i++)
            {
                string candidate = Path.Combine(dir, "dsl");
                if (Directory.Exists(candidate))
                {
                    libRoot = candidate;
                    break;
                }
                dir = Directory.GetParent(dir)?.FullName;
            }
            Assert.False(string.IsNullOrEmpty(libRoot), "Failed to locate repository root dsl/");
            Assert.Equal(Path.GetFullPath(libRoot), Path.GetFullPath(DslLibraryService.GetBuiltInLibraryRoot()));

            string emptyUserDir = Path.Combine(Path.GetTempPath(), "sss-dsl-lib-empty-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(emptyUserDir);
            try
            {
                List<DslLibraryEntry> entries = DslLibraryService.LoadAll(libRoot, emptyUserDir);
                int expectedEntries = Directory.EnumerateFiles(libRoot, "*.dsl.json", SearchOption.AllDirectories).Count();
                Assert.True(File.Exists(Path.Combine(libRoot, DslLibraryService.BuiltInManifestName)));
                Assert.Equal(expectedEntries, entries.Count);
                Assert.All(entries, entry => Assert.True(File.Exists(entry.ThumbnailPath), entry.FilePath));
                Assert.All(entries, entry => Assert.False(string.IsNullOrWhiteSpace(entry.Category)));

                var loadErrors = entries.Where(e => !string.IsNullOrEmpty(e.LoadError))
                    .Select(e => $"{Path.GetFileName(e.FilePath)}: {e.LoadError}").ToList();
                Assert.True(loadErrors.Count == 0, "Load errors: " + string.Join(" | ", loadErrors));

                var gateFailures = new List<string>();
                foreach (DslLibraryEntry entry in entries)
                {
                    string json = File.ReadAllText(entry.FilePath);
                    if (entry.IsGeometryReference)
                    {
                        var geometry = DslGeometryGate.DryRun(json, out ModelingExecutionPlan geometryPlan);
                        Assert.True(geometry.CanExecuteGeometry && geometry.FailCount == 0 && geometryPlan != null,
                            "Geometry reference failed: " + entry.FilePath);
                        Assert.False(geometry.CanExecute);
                        Assert.Equal(DslGeometryGate.Status, geometry.EngineeringReviewStatus);
                        Assert.True(geometryPlan.GeometryOnlyUnreviewed);
                        Assert.All(geometryPlan.Operations.OfType<CreateStructureOp>(), o => Assert.Null(o.EngineeringInput));
                        // Independently run the strict gate as well. A geometry-library reference
                        // is not claimed to be approved by the engineering gate.
                        var strict = DslEngineeringGate.DryRun(json, out ModelingExecutionPlan strictPlan);
                        Assert.Equal("strict", strict.PolicyMode);
                        Assert.Null(strictPlan);
                        Assert.False(strict.CanExecute);
                        Assert.Equal("NotEvaluated",strict.EngineeringReviewStatus);
                        Assert.Contains(strict.Diagnostics,d=>d.Code=="DSL-ENGINEERING-INPUT-MISSING");
                        // 用户在案例库看到的是 ReviewScopeText（由标签计算出的“几何参考 · 未经工程校核”），
                        // Description 是构件描述文案，不能用来判断审核范围。
                        Assert.Contains("几何参考", entry.ReviewScopeText);
                        // A tag alone cannot admit an unverified file. Require matching,
                        // reproducible offline geometry evidence in the curated case docs.
                        // 仅限声明了真实来源图纸（real-drawing）的策展案例：它们的证据由
                        // workbench 从源图纸独立重建并回写 geometry_QA.json；
                        // 图集派生条目没有源图纸可比对，已由上方 DslGeometryGate 断言覆盖。
                        if (!entry.HasSourceEvidence) continue;
                        string sha = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(entry.FilePath))).ToLowerInvariant();
                        string reportsRoot = Path.Combine(Directory.GetParent(libRoot).FullName, "docs", "dsl-cases");
                        Assert.True(Directory.Exists(reportsRoot), "Missing curated case QA evidence.");
                        bool evidence = false;
                        foreach (string evidenceFile in Directory.GetFiles(reportsRoot, "geometry_QA.json", SearchOption.AllDirectories))
                        {
                            using var ev = JsonDocument.Parse(File.ReadAllText(evidenceFile));
                            var root = ev.RootElement;
                            if (!root.TryGetProperty("dsl_validation", out var validation) ||
                                !validation.TryGetProperty("source_sha256", out var fileSha) ||
                                fileSha.GetString() != sha) continue;
                            Assert.Equal(entry.StructureCount, root.GetProperty("part_count").GetInt32());
                            Assert.Equal(entry.StructureCount, root.GetProperty("valid_count").GetInt32());
                            Assert.Equal(0, root.GetProperty("interference_count").GetInt32());
                            Assert.Equal(0, root.GetProperty("unverified_pairs").GetInt32());
                            var pending=root.GetProperty("expected_connections").GetProperty("unconnected_pairs");
                            if(entry.HasNominalInterfaceReview)
                            {
                                // Source-specific fit-up issues are deliberately not reclassified
                                // as contact. Exactly the documented pending interfaces are visible
                                // to the user and there are no isolated or unverified members.
                                Assert.True(pending.GetArrayLength()>0);
                                var annotations=root.GetProperty("reviewInterfaces");
                                Assert.Equal(pending.GetArrayLength(),annotations.GetArrayLength());
                                foreach(var gap in pending.EnumerateArray())
                                {
                                    double measured=gap.GetProperty("gap_or_lower_bound_mm").GetDouble();
                                    Assert.True(measured>.05 && measured<gap.GetProperty("search_mm").GetDouble());
                                    Assert.False(gap.GetProperty("touching_within_tolerance").GetBoolean());
                                    var ann=Assert.Single(annotations.EnumerateArray(),x=>x.GetProperty("a").GetString()==gap.GetProperty("a").GetString()&&x.GetProperty("b").GetString()==gap.GetProperty("b").GetString());
                                    Assert.Equal(measured,ann.GetProperty("measuredGapMm").GetDouble(),8);
                                    Assert.False(string.IsNullOrWhiteSpace(ann.GetProperty("reason").GetString()));
                                }
                                Assert.Contains("接口间隙待",entry.Description);
                            }
                            else Assert.Equal(0,pending.GetArrayLength());
                            Assert.Equal(0, root.GetProperty("expected_connections").GetProperty("isolated_aabb_parts").GetArrayLength());
                            string nativeFile = Path.Combine(Path.GetDirectoryName(evidenceFile), "native_gate_report.json");
                            using var native = JsonDocument.Parse(File.ReadAllText(nativeFile));
                            Assert.Equal(sha, native.RootElement.GetProperty("sourceSha256").GetString());
                            Assert.True(native.RootElement.GetProperty("geometry").GetProperty("CanExecuteGeometry").GetBoolean());
                            evidence = true;
                            break;
                        }
                        Assert.True(evidence, "No matching verified geometry report for " + entry.FilePath);
                        continue;
                    }
                    DslValidationReport report = DslEngineeringGate.DryRun(json, out ModelingExecutionPlan plan);
                    bool strictApproved = report.CanExecute && report.FailCount == 0 && plan != null;
                    if (strictApproved) continue;

                    // 未通过 strict 工程门禁的条目：界面声明的审核范围不得声称已通过工程校核，
                    // 且该条目仍必须能通过几何入口创建（否则用户在案例库里拿到的就是死条目）。
                    Assert.DoesNotContain("已校核", entry.ReviewScopeText);
                    var geometryEntry = DslGeometryGate.DryRun(json, out ModelingExecutionPlan geometryEntryPlan);
                    if (!geometryEntry.CanExecuteGeometry || geometryEntry.FailCount > 0 || geometryEntryPlan == null)
                    {
                        var reasons = geometryEntry.Diagnostics
                            .Where(d => d.Severity == CheckSeverity.Fail)
                            .Select(d => $"{d.Code}:{d.Message}");
                        gateFailures.Add($"{entry.Category}/{Path.GetFileName(entry.FilePath)} => 工程门禁未通过且几何入口失败: {string.Join("; ", reasons)}");
                    }
                }
                Assert.True(gateFailures.Count == 0, "Engineering gate failures:\n" + string.Join("\n", gateFailures));
            }
            finally
            {
                try { Directory.Delete(emptyUserDir, true); } catch { }
            }
        }
    }
}

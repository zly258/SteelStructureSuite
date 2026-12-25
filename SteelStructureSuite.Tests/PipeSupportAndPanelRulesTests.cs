using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Serialization;
using SteelStructureSuite.Domain.Engineering;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Services.Settings;
using Xunit;

namespace SteelStructureSuite.Tests
{
    /// <summary>
    /// DEF-05 / DEF-11 / DEF-07 / DEF-10 回归测试（零 CAD 宿主依赖、零全局可变状态副作用）：
    /// 1. 管道支吊架横梁管卡唯一事实来源白名单与 8 类工业支吊架算量不重复计入虚构双螺栓管夹；
    /// 2. 多管 PipeSpecsText 异径夹点/Jig 预览半径与中心高按索引变化、空值回退单值、上限 12；
    /// 3. 属性面板 Y 向分段与管廊层数显隐规则（所见即所得）；
    /// 4. 放置记忆 v2.5.0 扩展参数与既有遗漏字段的保存/恢复往返、旧快照缺键回退与边界容错。
    /// </summary>
    public sealed class PipeSupportAndPanelRulesTests
    {
        private static readonly ParametricStructureType[] BeamClampPipeSupportTypes =
        {
            ParametricStructureType.PipeCantileverSupport,
            ParametricStructureType.PipeTriangularSupport,
            ParametricStructureType.PipeLFrameSupport,
            ParametricStructureType.PipeTFrameSupport,
            ParametricStructureType.PipePortalSupport,
            ParametricStructureType.PipeDoubleRodHanger
        };

        private static readonly ParametricStructureType[] SelfBoundLegacyPipeSupportTypes =
        {
            ParametricStructureType.PipeSingleRodHanger,
            ParametricStructureType.PipeTrunnionSupport,
            ParametricStructureType.PipeAdjustableSupport
        };

        private static readonly ParametricStructureType[] Industrial8PipeSupportTypes =
        {
            ParametricStructureType.PipeSpringHanger,
            ParametricStructureType.PipeConstantSpringHanger,
            ParametricStructureType.PipeGuideStopSupport,
            ParametricStructureType.PipeAnchorFixedSupport,
            ParametricStructureType.PipeSlidingPtfeShoe,
            ParametricStructureType.PipeCryogenicInsulatedSupport,
            ParametricStructureType.PipeRiserClampSupport,
            ParametricStructureType.PipeSwayBraceSnubber
        };


        private static string ResolveRepoRoot()
        {
            DirectoryInfo dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null)
            {
                if (Directory.Exists(Path.Combine(dir.FullName, "SteelStructureSuite")) &&
                    Directory.Exists(Path.Combine(dir.FullName, "SteelStructureSuite.Tests")))
                {
                    return dir.FullName;
                }
                dir = dir.Parent;
            }
            throw new DirectoryNotFoundException("无法定位 SteelStructureSuite 仓库根目录。");
        }

        // ==================== DEF-05 ====================

        [Fact]
        public void SupportsBeamClamp_OnlyTrueForExactSixBeamClampPipeSupports()
        {
            var expected = new HashSet<ParametricStructureType>(BeamClampPipeSupportTypes);

            foreach (ParametricStructureType type in Enum.GetValues(typeof(ParametricStructureType)))
            {
                bool actual = PipeSupportPanelRules.SupportsBeamClamp(type);
                Assert.Equal(expected.Contains(type), actual);
            }

            foreach (ParametricStructureType t in SelfBoundLegacyPipeSupportTypes)
                Assert.False(PipeSupportPanelRules.SupportsBeamClamp(t));

            foreach (ParametricStructureType t in Industrial8PipeSupportTypes)
                Assert.False(PipeSupportPanelRules.SupportsBeamClamp(t));
        }

        [Fact]
        public void SupportsBeamClamp_MatchesTryGetClampBeamRangeCasesInPipeSupportBuilder()
        {
            string root = ResolveRepoRoot();
            string psbSrc = File.ReadAllText(Path.Combine(root, "SteelStructureSuite", "Services", "Modeling", "PipeSupportBuilder.cs"));

            int start = psbSrc.IndexOf("public static bool TryGetClampBeamRange(", StringComparison.Ordinal);
            Assert.True(start >= 0, "未找到 TryGetClampBeamRange 方法定义。");
            int end = psbSrc.IndexOf("public static List<Point3d> GetPipeClampLocalMidpoints(", start, StringComparison.Ordinal);
            Assert.True(end > start, "未找到 GetPipeClampLocalMidpoints 方法边界。");

            string body = psbSrc.Substring(start, end - start);
            var matchedTypes = Regex.Matches(body, @"case\s+ParametricStructureType\.(\w+)\s*:")
                .Cast<Match>()
                .Select(m => (ParametricStructureType)Enum.Parse(typeof(ParametricStructureType), m.Groups[1].Value))
                .ToHashSet();

            Assert.Equal(BeamClampPipeSupportTypes.Length, matchedTypes.Count);
            foreach (ParametricStructureType type in Enum.GetValues(typeof(ParametricStructureType)))
            {
                Assert.Equal(matchedTypes.Contains(type), PipeSupportPanelRules.SupportsBeamClamp(type));
            }
        }

        [Fact]
        public void AppendBeamClampBillItems_Industrial8AndSelfBoundTypes_NeverEmitPhantomClamps()
        {
            var nonBeamTypes = Industrial8PipeSupportTypes.Concat(SelfBoundLegacyPipeSupportTypes).ToArray();
            foreach (ParametricStructureType type in nonBeamTypes)
            {
                var bill = new List<MemberPartBillItem>();
                int seq = 1;
                PipeSupportPanelRules.AppendBeamClampBillItems(
                    bill,
                    type,
                    PipeClampType.DoubleBoltClamp,
                    pipeCount: 3,
                    pipeSpecsText: "DN100,DN150,DN200",
                    pipeNominalDia: 200.0,
                    beamH: 126.0,
                    beamB: 53.0,
                    parentTag: "PS-1",
                    material: "Q235B",
                    ref seq);

                Assert.Empty(bill);
                Assert.Equal(1, seq);
            }
        }

        [Fact]
        public void AppendBeamClampBillItems_SixBeamClampTypes_EmitExpectedGroupedClampRows()
        {
            foreach (ParametricStructureType type in BeamClampPipeSupportTypes)
            {
                var bill = new List<MemberPartBillItem>();
                int seq = 1;
                PipeSupportPanelRules.AppendBeamClampBillItems(
                    bill,
                    type,
                    PipeClampType.DoubleBoltClamp,
                    pipeCount: 3,
                    pipeSpecsText: "DN100,DN150,DN150",
                    pipeNominalDia: 100.0,
                    beamH: 100.0,
                    beamB: 48.0,
                    parentTag: "PS-2",
                    material: "Q235B",
                    ref seq);

                Assert.Equal(2, bill.Count);
                Assert.Contains(bill, b => b.PartRole == "双螺栓管夹" && b.SectionName == "双螺栓管夹 DN100" && b.Count == 1);
                Assert.Contains(bill, b => b.PartRole == "双螺栓管夹" && b.SectionName == "双螺栓管夹 DN150" && b.Count == 2);
            }
        }

        [Fact]
        public void SourceContracts_Def05_DefaultParamsAndEditWindowUseUnifiedRule()
        {
            string root = ResolveRepoRoot();
            string mcSrc = File.ReadAllText(Path.Combine(root, "SteelStructureSuite", "Commands", "ModelingCommands.cs"));
            string uiSrc = File.ReadAllText(Path.Combine(root, "SteelStructureSuite", "Views", "StructureEditWindow.xaml.cs"));

            // 8 类工业支吊架与单杆吊架默认参数不得再设置 DoubleBoltClamp
            foreach (ParametricStructureType type in Industrial8PipeSupportTypes.Concat(new[] { ParametricStructureType.PipeSingleRodHanger }))
            {
                string caseHeader = "case ParametricStructureType." + type + ":";
                int idx = mcSrc.IndexOf(caseHeader, StringComparison.Ordinal);
                Assert.True(idx >= 0, $"ModelingCommands.cs 缺少 {caseHeader}");
                int breakIdx = mcSrc.IndexOf("break;", idx, StringComparison.Ordinal);
                Assert.True(breakIdx > idx);
                string block = mcSrc.Substring(idx, breakIdx - idx);
                Assert.Contains("p.PipeClamp = PipeClampType.None;", block);
                Assert.DoesNotContain("PipeClampType.DoubleBoltClamp", block);
            }

            // 编辑窗口改用唯一事实来源 PipeSupportPanelRules.SupportsBeamClamp
            Assert.Contains("PipeSupportPanelRules.SupportsBeamClamp(Data.StructureType)", uiSrc);
        }

        // ==================== DEF-11 ====================

        [Fact]
        public void ComputeClampCircleSpecs_MixedPipeSpecsText_VariesRadiusAndCenterZByIndex()
        {
            double beamTopZ = 650.0;
            var xs = new[] { 200.0, 500.0, 900.0 };

            List<PipeClampCircleSpec> circles = PipeSupportPanelRules.ComputeClampCircleSpecs(
                xs, beamTopZ, "DN100,DN200,DN300", defaultPipeNominalDia: 150.0);

            Assert.Equal(3, circles.Count);

            double r0 = PipeSupportPanelRules.ResolvePipeOuterDiameter(100.0) * 0.5;
            double r1 = PipeSupportPanelRules.ResolvePipeOuterDiameter(200.0) * 0.5;
            double r2 = PipeSupportPanelRules.ResolvePipeOuterDiameter(300.0) * 0.5;

            Assert.Equal(200.0, circles[0].CenterX, 6);
            Assert.Equal(r0, circles[0].Radius, 6);
            Assert.Equal(beamTopZ + r0, circles[0].CenterZ, 6);

            Assert.Equal(500.0, circles[1].CenterX, 6);
            Assert.Equal(r1, circles[1].Radius, 6);
            Assert.Equal(beamTopZ + r1, circles[1].CenterZ, 6);

            Assert.Equal(900.0, circles[2].CenterX, 6);
            Assert.Equal(r2, circles[2].Radius, 6);
            Assert.Equal(beamTopZ + r2, circles[2].CenterZ, 6);

            Assert.True(circles[0].Radius < circles[1].Radius && circles[1].Radius < circles[2].Radius);
            Assert.True(circles[0].CenterZ < circles[1].CenterZ && circles[1].CenterZ < circles[2].CenterZ);
        }

        [Fact]
        public void ComputeClampCircleSpecs_EmptySpecsText_FallsBackToSinglePipeNominalDia()
        {
            double beamTopZ = 500.0;
            var xs = new[] { 150.0, 450.0, 750.0 };

            List<PipeClampCircleSpec> circles = PipeSupportPanelRules.ComputeClampCircleSpecs(
                xs, beamTopZ, string.Empty, defaultPipeNominalDia: 150.0);

            Assert.Equal(3, circles.Count);
            double expectedR = PipeSupportPanelRules.ResolvePipeOuterDiameter(150.0) * 0.5;
            for (int i = 0; i < xs.Length; i++)
            {
                Assert.Equal(xs[i], circles[i].CenterX, 6);
                Assert.Equal(expectedR, circles[i].Radius, 6);
                Assert.Equal(beamTopZ + expectedR, circles[i].CenterZ, 6);
            }
        }

        [Fact]
        public void ComputeClampCircleSpecs_ExceedingTwelvePipes_CapsAtTwelve()
        {
            var xs = Enumerable.Range(1, 16).Select(i => i * 100.0).ToList();

            List<PipeClampCircleSpec> circles = PipeSupportPanelRules.ComputeClampCircleSpecs(
                xs, beamTopZ: 100.0, pipeSpecsText: "DN80,DN100,DN150", defaultPipeNominalDia: 100.0);

            Assert.Equal(PipeSupportPanelRules.MaxMultiPipeCount, circles.Count);
            Assert.Equal(12, circles.Count);
            Assert.Equal(80.0, circles[0].NominalDia, 6);
            Assert.Equal(100.0, circles[1].NominalDia, 6);
            // 超过文本长度后循环复用最后一个规格 DN150
            Assert.Equal(150.0, circles[11].NominalDia, 6);
        }

        [Fact]
        public void SourceContracts_Def11_MidpointsAndJigPreviewUseComputeClampCircleSpecs()
        {
            string root = ResolveRepoRoot();
            string psbSrc = File.ReadAllText(Path.Combine(root, "SteelStructureSuite", "Services", "Modeling", "PipeSupportBuilder.cs"));

            int midStart = psbSrc.IndexOf("public static List<Point3d> GetPipeClampLocalMidpoints(", StringComparison.Ordinal);
            int midEnd = psbSrc.IndexOf("private static double GetRootPlateThickness(", midStart, StringComparison.Ordinal);
            string midBody = psbSrc.Substring(midStart, midEnd - midStart);
            Assert.Contains("PipeSupportPanelRules.ComputeClampCircleSpecs(", midBody);

            int prevStart = psbSrc.IndexOf("void addClampPreview(", StringComparison.Ordinal);
            int prevEnd = psbSrc.IndexOf("switch (p.StructureType)", prevStart, StringComparison.Ordinal);
            string prevBody = psbSrc.Substring(prevStart, prevEnd - prevStart);
            Assert.Contains("PipeSupportPanelRules.ComputeClampCircleSpecs(", prevBody);
        }

        // ==================== DEF-07 ====================

        [Fact]
        public void PanelFieldVisibilityRules_MatchActual3DAndTakeoffConsumption()
        {
            // Y 向分段仅 PlatformAssembly 消费
            Assert.True(PipeSupportPanelRules.SupportsZoneBaysY(ParametricStructureType.PlatformAssembly));
            Assert.False(PipeSupportPanelRules.SupportsZoneBaysY(ParametricStructureType.PipeRackAssembly));
            Assert.False(PipeSupportPanelRules.SupportsZoneBaysY(ParametricStructureType.WalkwayBridgeAssembly));
            Assert.False(PipeSupportPanelRules.SupportsZoneBaysY(ParametricStructureType.IndustrialCorridorAssembly));

            // X 向分段：平台 / 管廊 / 走道桥
            Assert.True(PipeSupportPanelRules.SupportsZoneBaysX(ParametricStructureType.PlatformAssembly));
            Assert.True(PipeSupportPanelRules.SupportsZoneBaysX(ParametricStructureType.PipeRackAssembly));
            Assert.True(PipeSupportPanelRules.SupportsZoneBaysX(ParametricStructureType.WalkwayBridgeAssembly));
            Assert.True(PipeSupportPanelRules.SupportsZoneBaysX(ParametricStructureType.IndustrialCorridorAssembly));
            Assert.True(PipeSupportPanelRules.SupportsZoneBaysX(ParametricStructureType.EquipmentFrameAssembly));
            Assert.True(PipeSupportPanelRules.SupportsZoneBaysX(ParametricStructureType.MultiSpanPortalFrame));
            Assert.True(PipeSupportPanelRules.SupportsZoneBaysY(ParametricStructureType.EquipmentFrameAssembly));

            // 管廊层数仅 PipeRackAssembly 消费（IndustrialCorridorAssembly 不消费）
            Assert.True(PipeSupportPanelRules.SupportsRackTierCount(ParametricStructureType.PipeRackAssembly));
            Assert.False(PipeSupportPanelRules.SupportsRackTierCount(ParametricStructureType.IndustrialCorridorAssembly));
            Assert.False(PipeSupportPanelRules.SupportsRackTierCount(ParametricStructureType.PlatformAssembly));

            string root = ResolveRepoRoot();
            string uiSrc = File.ReadAllText(Path.Combine(root, "SteelStructureSuite", "Views", "StructureEditWindow.xaml.cs"));
            Assert.Contains("PipeSupportPanelRules.SupportsZoneBaysY(Data.StructureType)", uiSrc);
            Assert.Contains("PipeSupportPanelRules.SupportsRackTierCount(Data.StructureType)", uiSrc);
        }

        // ==================== DEF-10 ====================

        private static Dictionary<string, string> RoundTripThroughIsolatedXml(
            ParametricStructureType type,
            IDictionary<string, string> input)
        {
            var record = new PlacementTypeRecord { TypeName = type.ToString() };
            foreach (var kv in input)
            {
                if (PlacementMemoryStore.IsKeyAllowed(kv.Key))
                {
                    record.Parameters.Add(new PlacementParamEntry { Key = kv.Key, Value = kv.Value ?? string.Empty });
                }
            }

            var doc = new PlacementMemoryDocument
            {
                SchemaVersion = PlacementMemoryStore.CurrentSchemaVersion,
                Entries = new List<PlacementTypeRecord> { record }
            };

            var serializer = new XmlSerializer(typeof(PlacementMemoryDocument));
            string xml;
            using (var sw = new StringWriter())
            {
                serializer.Serialize(sw, doc);
                xml = sw.ToString();
            }

            PlacementMemoryDocument deserialized;
            using (var sr = new StringReader(xml))
            {
                deserialized = (PlacementMemoryDocument)serializer.Deserialize(sr);
            }

            var loaded = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            PlacementTypeRecord loadedRec = deserialized.Entries.First(r =>
                string.Equals(r.TypeName, type.ToString(), StringComparison.OrdinalIgnoreCase));
            foreach (PlacementParamEntry entry in loadedRec.Parameters)
            {
                if (PlacementMemoryStore.IsKeyAllowed(entry.Key))
                    loaded[entry.Key] = entry.Value ?? string.Empty;
            }
            return loaded;
        }

        [Fact]
        public void PlacementMemoryExtendedFields_RoundTripThroughIsolatedXml_AndAllowedKeys()
        {
            var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["Span"] = "6000",
                ["PipeSpecsText"] = "DN100,DN150,DN200",
                ["PipeSpacingsText"] = "450,550"
            };
            var source = new PlacementMemoryExtendedSnapshot
            {
                RackTierCount = 4,
                RackBaySpacingsText = "6000,4500,6000",
                RackBraceMode = RackBraceMode.OneSide,
                ZoneBaysXText = "6000,HW250x250x9x14,,,;4000,,,,",
                ZoneBaysYText = "3000,,,,;3000,,,,",
                StairLayout = StairLayoutMode.DoubleFlightParallel,
                StairTurnLeft = true,
                StairWellGap = 240.0,
                SkipStartPost = true
            };

            PlacementMemoryStore.WriteExtendedFields(dict, source);

            // 验证所有新增键均通过 PlacementMemoryStore 白名单校验（不触碰全局静态路径）
            foreach (string key in dict.Keys)
            {
                Assert.True(PlacementMemoryStore.IsKeyAllowed(key), $"PlacementMemoryStore.AllowedKeys 遗漏键: {key}");
            }

            Dictionary<string, string> loaded = RoundTripThroughIsolatedXml(ParametricStructureType.PipeRackAssembly, dict);
            Assert.Equal("DN100,DN150,DN200", loaded["PipeSpecsText"]);
            Assert.Equal("450,550", loaded["PipeSpacingsText"]);

            var restored = new PlacementMemoryExtendedSnapshot();
            PlacementMemoryStore.ApplyExtendedFields(loaded, restored);

            Assert.Equal(4, restored.RackTierCount);
            Assert.Equal("6000,4500,6000", restored.RackBaySpacingsText);
            Assert.Equal(RackBraceMode.OneSide, restored.RackBraceMode);
            Assert.Equal("6000,HW250x250x9x14,,,;4000,,,,", restored.ZoneBaysXText);
            Assert.Equal("3000,,,,;3000,,,,", restored.ZoneBaysYText);
            Assert.Equal(StairLayoutMode.DoubleFlightParallel, restored.StairLayout);
            Assert.True(restored.StairTurnLeft);
            Assert.Equal(240.0, restored.StairWellGap, 6);
            Assert.True(restored.SkipStartPost);
        }

        [Fact]
        public void PlacementMemoryExtendedFields_LegacySnapshotMissingKeys_FallsBackToDefaults()
        {
            var legacyDict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["Span"] = "5000",
                ["Height"] = "4200"
            };
            Dictionary<string, string> loaded = RoundTripThroughIsolatedXml(ParametricStructureType.StairAssembly, legacyDict);

            var target = new PlacementMemoryExtendedSnapshot
            {
                RackTierCount = 0,
                RackBaySpacingsText = "",
                RackBraceMode = RackBraceMode.Both,
                ZoneBaysXText = "",
                ZoneBaysYText = "",
                StairLayout = StairLayoutMode.SingleFlight,
                StairTurnLeft = false,
                StairWellGap = 0.0,
                SkipStartPost = false
            };

            PlacementMemoryStore.ApplyExtendedFields(loaded, target);

            Assert.Equal(0, target.RackTierCount);
            Assert.Equal(string.Empty, target.RackBaySpacingsText);
            Assert.Equal(RackBraceMode.Both, target.RackBraceMode);
            Assert.Equal(string.Empty, target.ZoneBaysXText);
            Assert.Equal(string.Empty, target.ZoneBaysYText);
            Assert.Equal(StairLayoutMode.SingleFlight, target.StairLayout);
            Assert.False(target.StairTurnLeft);
            Assert.Equal(0.0, target.StairWellGap, 6);
            Assert.False(target.SkipStartPost);
        }

        [Fact]
        public void PlacementMemoryExtendedFields_InvalidOrOutOfRangeValues_AreRejectedSafely()
        {
            var badDict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["RackTierCount"] = "1",          // 非法（仅允许 0 或 2..6）
                ["RackBraceMode"] = "UnknownMode",
                ["StairLayout"] = "InvalidLayout",
                ["StairTurnLeft"] = "maybe",
                ["StairWellGap"] = "2500",        // 超出上限 1200
                ["SkipStartPost"] = "not_a_bool"
            };

            var target = new PlacementMemoryExtendedSnapshot
            {
                RackTierCount = 3,
                RackBraceMode = RackBraceMode.EndBayOnly,
                StairLayout = StairLayoutMode.DoubleFlightLTurn,
                StairTurnLeft = true,
                StairWellGap = 180.0,
                SkipStartPost = true
            };

            PlacementMemoryStore.ApplyExtendedFields(badDict, target);

            // 全部保持原值不被非法值污染
            Assert.Equal(3, target.RackTierCount);
            Assert.Equal(RackBraceMode.EndBayOnly, target.RackBraceMode);
            Assert.Equal(StairLayoutMode.DoubleFlightLTurn, target.StairLayout);
            Assert.True(target.StairTurnLeft);
            Assert.Equal(180.0, target.StairWellGap, 6);
            Assert.True(target.SkipStartPost);

            // 合法边界值（0 / 6 / 0.0 / 1200.0）应正常通过
            var edgeDict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["RackTierCount"] = "0",
                ["StairWellGap"] = "1200"
            };
            PlacementMemoryStore.ApplyExtendedFields(edgeDict, target);
            Assert.Equal(0, target.RackTierCount);
            Assert.Equal(1200.0, target.StairWellGap, 6);
        }
    }
}

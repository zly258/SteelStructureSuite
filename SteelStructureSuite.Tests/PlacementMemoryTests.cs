using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Services.Settings;
using Xunit;

namespace SteelStructureSuite.Tests
{
    public sealed class PlacementMemoryTests : IDisposable
    {
        private readonly string _tempDir;
        private readonly string _storePath;

        public PlacementMemoryTests()
        {
            _tempDir = Path.Combine(
                Path.GetTempPath(),
                "SteelStructureSuite_PlacementMemoryTests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);
            _storePath = Path.Combine(_tempDir, "last_params_by_type.xml");
            PlacementMemoryStore.SetStoragePathForTesting(_storePath);
        }

        public void Dispose()
        {
            PlacementMemoryStore.SetStoragePathForTesting(null);
            try
            {
                if (Directory.Exists(_tempDir))
                    Directory.Delete(_tempDir, recursive: true);
            }
            catch
            {
                // 忽略临时目录清理异常
            }
        }

        [Fact]
        public void SaveAndTryLoad_RoundTripsXmlSnapshotFromDisk()
        {
            var input = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["Span"] = "6500",
                ["Length"] = "3200",
                ["Height"] = "4800",
                ["SubHeight"] = "1600",
                ["BayCount"] = "3",
                ["Material"] = "Q355B",
                ["ColumnSection"] = "HW250x250x9x14",
                ["BeamSection"] = "HN300x150x6.5x9",
                ["BraceSection"] = "L90x90x8",
                ["RotationDeg"] = "90",
                ["SectionOrientation"] = "Flat90",
                ["SectionAlign"] = "Top",
                ["PlanAlign"] = "Left",
                ["UseTwoPointLinearDraw"] = "true",
                ["PlaceZoneAsIndependentMembers"] = "false"
            };

            PlacementMemoryStore.Save(ParametricStructureType.PortalFrame, input);
            Assert.True(File.Exists(_storePath));

            string xmlText = File.ReadAllText(_storePath, Encoding.UTF8);
            Assert.Contains("<SchemaVersion>1</SchemaVersion>", xmlText);

            // 强制清空内存缓存后从磁盘重新反序列化，验证真实 XML 往返
            PlacementMemoryStore.SetStoragePathForTesting(_storePath);

            bool ok = PlacementMemoryStore.TryLoad(ParametricStructureType.PortalFrame, out Dictionary<string, string> loaded);
            Assert.True(ok);
            Assert.Equal("6500", loaded["Span"]);
            Assert.Equal("3200", loaded["Length"]);
            Assert.Equal("4800", loaded["Height"]);
            Assert.Equal("1600", loaded["SubHeight"]);
            Assert.Equal("3", loaded["BayCount"]);
            Assert.Equal("Q355B", loaded["Material"]);
            Assert.Equal("HW250x250x9x14", loaded["ColumnSection"]);
            Assert.Equal("HN300x150x6.5x9", loaded["BeamSection"]);
            Assert.Equal("L90x90x8", loaded["BraceSection"]);
            Assert.Equal("90", loaded["RotationDeg"]);
            Assert.Equal("Flat90", loaded["SectionOrientation"]);
            Assert.Equal("Top", loaded["SectionAlign"]);
            Assert.Equal("Left", loaded["PlanAlign"]);
            Assert.Equal("true", loaded["UseTwoPointLinearDraw"]);
            Assert.Equal("false", loaded["PlaceZoneAsIndependentMembers"]);
        }

        [Fact]
        public void DifferentStructureTypes_AreStrictlyIsolated()
        {
            PlacementMemoryStore.Save(ParametricStructureType.PortalFrame, new Dictionary<string, string>
            {
                ["Span"] = "12000",
                ["ColumnSection"] = "HW300x300x10x15"
            });

            PlacementMemoryStore.Save(ParametricStructureType.PipeCantileverSupport, new Dictionary<string, string>
            {
                ["Span"] = "800",
                ["PipeNominalDia"] = "150",
                ["PipeCount"] = "2",
                ["SupportRoot"] = "WallExpansionPlate",
                ["SupportInverted"] = "true",
                ["PipeClamp"] = "UBolt"
            });

            PlacementMemoryStore.Save(ParametricStructureType.SteelPlate, new Dictionary<string, string>
            {
                ["Span"] = "1500",
                ["PlateThickness"] = "16"
            });

            Assert.True(PlacementMemoryStore.TryLoad(ParametricStructureType.PortalFrame, out var portal));
            Assert.Equal("12000", portal["Span"]);
            Assert.Equal("HW300x300x10x15", portal["ColumnSection"]);
            Assert.False(portal.ContainsKey("PipeNominalDia"));
            Assert.False(portal.ContainsKey("PlateThickness"));

            Assert.True(PlacementMemoryStore.TryLoad(ParametricStructureType.PipeCantileverSupport, out var pipe));
            Assert.Equal("800", pipe["Span"]);
            Assert.Equal("150", pipe["PipeNominalDia"]);
            Assert.Equal("2", pipe["PipeCount"]);
            Assert.Equal("true", pipe["SupportInverted"]);
            Assert.False(pipe.ContainsKey("ColumnSection"));

            Assert.True(PlacementMemoryStore.TryLoad(ParametricStructureType.SteelPlate, out var plate));
            Assert.Equal("1500", plate["Span"]);
            Assert.Equal("16", plate["PlateThickness"]);
            Assert.False(plate.ContainsKey("PipeCount"));

            Assert.False(PlacementMemoryStore.TryLoad(ParametricStructureType.SpiralStair, out var missing));
            Assert.Empty(missing);
        }

        [Fact]
        public void TryParseBoundedValues_RejectsInvalidAndOutOfRangeValues()
        {
            var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["ValidDouble"] = "3600.5",
                ["TooSmallDouble"] = "-50",
                ["TooLargeDouble"] = "9999999",
                ["NanDouble"] = "NaN",
                ["InfDouble"] = "Infinity",
                ["BadDouble"] = "abc",
                ["ValidInt"] = "4",
                ["TooSmallInt"] = "0",
                ["TooLargeInt"] = "500",
                ["BadInt"] = "3.14"
            };

            Assert.True(PlacementMemoryStore.TryParseBoundedDouble(values, "ValidDouble", 10.0, 200000.0, out double dVal));
            Assert.Equal(3600.5, dVal, 6);

            Assert.False(PlacementMemoryStore.TryParseBoundedDouble(values, "TooSmallDouble", 10.0, 200000.0, out _));
            Assert.False(PlacementMemoryStore.TryParseBoundedDouble(values, "TooLargeDouble", 10.0, 200000.0, out _));
            Assert.False(PlacementMemoryStore.TryParseBoundedDouble(values, "NanDouble", 10.0, 200000.0, out _));
            Assert.False(PlacementMemoryStore.TryParseBoundedDouble(values, "InfDouble", 10.0, 200000.0, out _));
            Assert.False(PlacementMemoryStore.TryParseBoundedDouble(values, "BadDouble", 10.0, 200000.0, out _));
            Assert.False(PlacementMemoryStore.TryParseBoundedDouble(values, "MissingKey", 10.0, 200000.0, out _));

            Assert.True(PlacementMemoryStore.TryParseBoundedInt(values, "ValidInt", 1, 12, out int iVal));
            Assert.Equal(4, iVal);

            Assert.False(PlacementMemoryStore.TryParseBoundedInt(values, "TooSmallInt", 1, 12, out _));
            Assert.False(PlacementMemoryStore.TryParseBoundedInt(values, "TooLargeInt", 1, 12, out _));
            Assert.False(PlacementMemoryStore.TryParseBoundedInt(values, "BadInt", 1, 12, out _));
            Assert.False(PlacementMemoryStore.TryParseBoundedInt(values, "MissingKey", 1, 12, out _));
        }

        [Fact]
        public void CorruptedXmlFile_FallsBackSafelyWithoutCrashing()
        {
            File.WriteAllText(_storePath, "<PlacementMemory><BrokenTag<<<NOT_VALID_XML", Encoding.UTF8);
            PlacementMemoryStore.SetStoragePathForTesting(_storePath);

            bool ok = PlacementMemoryStore.TryLoad(ParametricStructureType.PortalFrame, out Dictionary<string, string> loaded);
            Assert.False(ok);
            Assert.NotNull(loaded);
            Assert.Empty(loaded);
            Assert.Equal(string.Empty, PlacementMemoryStore.LastTypeName);
            Assert.Empty(PlacementMemoryStore.RecentTypes);

            // 损坏后再次保存仍能恢复正常写入
            PlacementMemoryStore.Save(ParametricStructureType.PortalFrame, new Dictionary<string, string> { ["Span"] = "4200" });
            Assert.True(PlacementMemoryStore.TryLoad(ParametricStructureType.PortalFrame, out var recovered));
            Assert.Equal("4200", recovered["Span"]);
        }

        [Fact]
        public void Reset_ClearsOnlyTargetTypeAndPreservesOtherTypes()
        {
            PlacementMemoryStore.Save(ParametricStructureType.PortalFrame, new Dictionary<string, string> { ["Span"] = "6000" });
            PlacementMemoryStore.Save(ParametricStructureType.SteelColumn, new Dictionary<string, string> { ["Height"] = "5400" });

            PlacementMemoryStore.Reset(ParametricStructureType.PortalFrame);

            Assert.False(PlacementMemoryStore.TryLoad(ParametricStructureType.PortalFrame, out var cleared));
            Assert.Empty(cleared);

            Assert.True(PlacementMemoryStore.TryLoad(ParametricStructureType.SteelColumn, out var kept));
            Assert.Equal("5400", kept["Height"]);
        }

        [Fact]
        public void BlacklistedFields_AreNeverPersistedOrLoaded()
        {
            var input = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["Span"] = "5000",
                ["Tag"] = "PF-999",
                ["Origin"] = "100,200,300",
                ["OriginX"] = "100",
                ["OriginY"] = "200",
                ["OriginZ"] = "300",
                ["CurveObjectId"] = "123456",
                ["CurveHandle"] = "1A2B",
                ["CalcResult"] = "PASS",
                ["TempResult"] = "TMP",
                ["UnknownCustomField"] = "SHOULD_NOT_SAVE"
            };

            PlacementMemoryStore.Save(ParametricStructureType.LinearSteelMember, input);

            string xml = File.ReadAllText(_storePath, Encoding.UTF8);
            Assert.DoesNotContain("PF-999", xml);
            Assert.DoesNotContain("OriginX", xml);
            Assert.DoesNotContain("OriginY", xml);
            Assert.DoesNotContain("OriginZ", xml);
            Assert.DoesNotContain("CurveObjectId", xml);
            Assert.DoesNotContain("CurveHandle", xml);
            Assert.DoesNotContain("CalcResult", xml);
            Assert.DoesNotContain("TempResult", xml);
            Assert.DoesNotContain("UnknownCustomField", xml);

            Assert.True(PlacementMemoryStore.TryLoad(ParametricStructureType.LinearSteelMember, out var loaded));
            Assert.Equal("5000", loaded["Span"]);
            Assert.False(loaded.ContainsKey("Tag"));
            Assert.False(loaded.ContainsKey("Origin"));
            Assert.False(loaded.ContainsKey("OriginX"));
            Assert.False(loaded.ContainsKey("OriginY"));
            Assert.False(loaded.ContainsKey("OriginZ"));
            Assert.False(loaded.ContainsKey("CurveObjectId"));
            Assert.False(loaded.ContainsKey("CurveHandle"));
            Assert.False(loaded.ContainsKey("CalcResult"));
            Assert.False(loaded.ContainsKey("TempResult"));
            Assert.False(loaded.ContainsKey("UnknownCustomField"));
        }

        [Fact]
        public void SetLastType_DeduplicatesAndCapsRecentTypesAtEight()
        {
            var sequence = new[]
            {
                ParametricStructureType.PortalFrame,
                ParametricStructureType.SteelColumn,
                ParametricStructureType.LinearSteelMember,
                ParametricStructureType.SteelPlate,
                ParametricStructureType.RoofTruss,
                ParametricStructureType.SpacePlatform,
                ParametricStructureType.StraightStair,
                ParametricStructureType.HandrailGuardrail,
                ParametricStructureType.PipeCantileverSupport,
                ParametricStructureType.SteelColumn // 重复使用应置顶且去重
            };

            foreach (ParametricStructureType t in sequence)
            {
                PlacementMemoryStore.SetLastType(t);
            }

            // 重新从磁盘加载验证持久化
            PlacementMemoryStore.SetStoragePathForTesting(_storePath);

            Assert.Equal(ParametricStructureType.SteelColumn.ToString(), PlacementMemoryStore.LastTypeName);
            IReadOnlyList<string> recent = PlacementMemoryStore.RecentTypes;
            Assert.Equal(8, recent.Count);
            Assert.Equal(ParametricStructureType.SteelColumn.ToString(), recent[0]);
            Assert.Equal(ParametricStructureType.PipeCantileverSupport.ToString(), recent[1]);
            Assert.Equal(ParametricStructureType.HandrailGuardrail.ToString(), recent[2]);

            // 验证无重复项，且最早的 PortalFrame 已被截断淘汰
            var unique = new HashSet<string>(recent, StringComparer.OrdinalIgnoreCase);
            Assert.Equal(recent.Count, unique.Count);
            Assert.DoesNotContain(ParametricStructureType.PortalFrame.ToString(), recent);
        }
    }
}

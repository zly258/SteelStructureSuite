using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization.Json;
using System.Text;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Services.Templates;
using Xunit;
using Autodesk.AutoCAD.Geometry;

namespace Autodesk.AutoCAD.Geometry
{
    /// <summary>无 CAD 宿主单元测试用轻量几何桩类型。</summary>
    public readonly struct Point2d
    {
        public double X { get; }
        public double Y { get; }

        public Point2d(double x, double y)
        {
            X = x;
            Y = y;
        }
    }

    /// <summary>无 CAD 宿主单元测试用轻量几何桩类型。</summary>
    public readonly struct Point3d
    {
        public static readonly Point3d Origin = new Point3d(0.0, 0.0, 0.0);

        public double X { get; }
        public double Y { get; }
        public double Z { get; }

        public Point3d(double x, double y, double z)
        {
            X = x;
            Y = y;
            Z = z;
        }
    }

    /// <summary>无 CAD 宿主单元测试用轻量几何桩类型。</summary>
    public readonly struct Vector3d
    {
        public double X { get; }
        public double Y { get; }
        public double Z { get; }

        public Vector3d(double x, double y, double z)
        {
            X = x;
            Y = y;
            Z = z;
        }
    }
}

namespace SteelStructureSuite.Services.Modeling
{
    /// <summary>无 CAD 宿主单元测试用轻量建模线框桩。</summary>
    internal static class SteelStructureBuilder
    {
        public static List<Tuple<Point3d, Point3d>> BuildFastPreviewWireframeLines(SteelStructureParams p)
        {
            return null;
        }
    }
}

namespace SteelStructureSuite.Tests
{
    public sealed class TemplatePersistenceTests
    {
        private static readonly object StoreIoLock = new object();

        private static SteelStructureParams CreateFullyPopulatedParams()
        {
            var p = new SteelStructureParams
            {
                Tag = "SRC-999",
                StructureType = ParametricStructureType.PipeRackAssembly,
                Origin = new Point3d(1200.5, -3400.25, 500.0),
                RotationRad = Math.PI / 6.0,
                Span = 7200.0,
                Length = 18500.0,
                Height = 6400.0,
                SubHeight = 2800.0,
                BayCount = 5,
                ColumnSection = "HW300x300x10x15",
                BeamSection = "HN400x200x8x13",
                BraceSection = "L125x125x10",
                Material = "Q355D",
                EndPointOffsetZ = 320.5,
                TopRadius = 950.0,
                HelixCounterClockwise = false,
                LockBaseElevation = true,
                SectionAlign = SectionAlignment.Top,
                SectionOrientation = SectionPlacementOrientation.Flat90,
                SectionRollDeg = 37.625,
                MemberMachining = "H,LegH,100,0,10",
                MemberTaperEndDiameterMm = 60.0,
                PlanAlign = PlanBaselineAlignment.Right,
                SkipStartPost = true,
                StairLayout = StairLayoutMode.DoubleFlightParallel,
                StairTurnLeft = true,
                StairWellGap = 240.0,
                BaseType = ColumnBaseType.ConcretePedestalBase,
                BasePlateThickness = 28.0,
                BasePlateMargin = 150.0,
                BaseStiffenerHeight = 220.0,
                AnchorBoltDia = 30.0,
                AnchorBoltCount = 8,
                PedestalWidth = 750.0,
                PedestalLength = 800.0,
                PedestalDepth = 900.0,
                SupportRoot = SupportRootType.EmbeddedPlate,
                SupportInverted = true,
                PipeClamp = PipeClampType.DoubleBoltClamp,
                PipeNominalDia = 250.0,
                PipeCount = 3,
                PipeSpacing = 420.0,
                PipeSpecsText = "DN100,DN150,DN250",
                PipeSpacingsText = "400,450",
                PipeClampPositionsSerialized = "120.5,520.5,970.5",
                RackTierCount = 4,
                RackBaySpacingsText = "6000,4500,6000",
                RackBraceMode = RackBraceMode.EndBayOnly,
                ZoneBaysXText = "6000,HW300x300x10x15,HN400x200x8x13,HN250x125x6x9,L100x100x8;4500",
                ZoneBaysYText = "3000;3500",
                PlateShapeMode = SteelPlateShapeMode.ConicalSludgeHopper,
                PlateOrientation = SteelPlateOrientation.Vertical,
                PlateSurfaceType = SteelPlateSurfaceType.Checkered,
                PlateThickness = 18.0,
                PlateWaveHeight = 35.0,
                PlateWaveLength = 180.0,
                PlateWeirNotchWidth = 140.0,
                PlateWeirNotchDepth = 75.0,
                PlateWeirNotchCount = 6,
                PlateBottomWidth = 420.0,
                PlateBottomLength = 460.0,
                PlateContourSerialized = "0,0;500,0;500,300;0,300",
                PlateBoltEnabled = true,
                PlateBoltDiameter = 24.0,
                PlateBoltGrade = "8.8S",
                PlateBoltRows = 3,
                PlateBoltColumns = 4,
                PlateBoltEdgeMargin = 65.0,
                PlateBoltLength = 95.0
            };
            p.PlateBoltDesignation = "M24A";
            return p;
        }

        private static void AssertAllTemplateParamsEqual(SteelStructureParams expected, SteelStructureParams actual)
        {
            Assert.Equal(expected.StructureType, actual.StructureType);
            Assert.Equal(expected.Span, actual.Span, 6);
            Assert.Equal(expected.Length, actual.Length, 6);
            Assert.Equal(expected.Height, actual.Height, 6);
            Assert.Equal(expected.SubHeight, actual.SubHeight, 6);
            Assert.Equal(expected.BayCount, actual.BayCount);
            Assert.Equal(expected.ColumnSection, actual.ColumnSection);
            Assert.Equal(expected.BeamSection, actual.BeamSection);
            Assert.Equal(expected.BraceSection, actual.BraceSection);
            Assert.Equal(expected.Material, actual.Material);
            Assert.Equal(expected.EndPointOffsetZ, actual.EndPointOffsetZ, 6);
            Assert.Equal(expected.TopRadius, actual.TopRadius, 6);
            Assert.Equal(expected.HelixCounterClockwise, actual.HelixCounterClockwise);

            // 对齐与通用标志
            Assert.Equal(expected.LockBaseElevation, actual.LockBaseElevation);
            Assert.Equal(expected.SectionAlign, actual.SectionAlign);
            Assert.Equal(expected.SectionOrientation, actual.SectionOrientation);
            Assert.Equal(expected.SectionRollDeg,actual.SectionRollDeg);
            Assert.Equal(expected.MemberMachining,actual.MemberMachining);
            Assert.Equal(expected.MemberTaperEndDiameterMm,actual.MemberTaperEndDiameterMm);
            Assert.Equal(expected.PlanAlign, actual.PlanAlign);
            Assert.Equal(expected.SkipStartPost, actual.SkipStartPost);

            // 楼梯
            Assert.Equal(expected.StairLayout, actual.StairLayout);
            Assert.Equal(expected.StairTurnLeft, actual.StairTurnLeft);
            Assert.Equal(expected.StairWellGap, actual.StairWellGap, 6);

            // 柱脚
            Assert.Equal(expected.BaseType, actual.BaseType);
            Assert.Equal(expected.BasePlateThickness, actual.BasePlateThickness, 6);
            Assert.Equal(expected.BasePlateMargin, actual.BasePlateMargin, 6);
            Assert.Equal(expected.BaseStiffenerHeight, actual.BaseStiffenerHeight, 6);
            Assert.Equal(expected.AnchorBoltDia, actual.AnchorBoltDia, 6);
            Assert.Equal(expected.AnchorBoltCount, actual.AnchorBoltCount);
            Assert.Equal(expected.PedestalWidth, actual.PedestalWidth, 6);
            Assert.Equal(expected.PedestalLength, actual.PedestalLength, 6);
            Assert.Equal(expected.PedestalDepth, actual.PedestalDepth, 6);

            // 管道支吊架
            Assert.Equal(expected.SupportRoot, actual.SupportRoot);
            Assert.Equal(expected.SupportInverted, actual.SupportInverted);
            Assert.Equal(expected.PipeClamp, actual.PipeClamp);
            Assert.Equal(expected.PipeNominalDia, actual.PipeNominalDia, 6);
            Assert.Equal(expected.PipeCount, actual.PipeCount);
            Assert.Equal(expected.PipeSpacing, actual.PipeSpacing, 6);
            Assert.Equal(expected.PipeSpecsText, actual.PipeSpecsText);
            Assert.Equal(expected.PipeSpacingsText, actual.PipeSpacingsText);
            Assert.Equal(expected.PipeClampPositionsSerialized, actual.PipeClampPositionsSerialized);

            // v2.5.0 管廊与区域成套
            Assert.Equal(expected.RackTierCount, actual.RackTierCount);
            Assert.Equal(expected.RackBaySpacingsText, actual.RackBaySpacingsText);
            Assert.Equal(expected.RackBraceMode, actual.RackBraceMode);
            Assert.Equal(expected.ZoneBaysXText, actual.ZoneBaysXText);
            Assert.Equal(expected.ZoneBaysYText, actual.ZoneBaysYText);

            // 参数化钢板与附属螺栓
            Assert.Equal(expected.PlateShapeMode, actual.PlateShapeMode);
            Assert.Equal(expected.PlateOrientation, actual.PlateOrientation);
            Assert.Equal(expected.PlateSurfaceType, actual.PlateSurfaceType);
            Assert.Equal(expected.PlateThickness, actual.PlateThickness, 6);
            Assert.Equal(expected.PlateWaveHeight, actual.PlateWaveHeight, 6);
            Assert.Equal(expected.PlateWaveLength, actual.PlateWaveLength, 6);
            Assert.Equal(expected.PlateWeirNotchWidth, actual.PlateWeirNotchWidth, 6);
            Assert.Equal(expected.PlateWeirNotchDepth, actual.PlateWeirNotchDepth, 6);
            Assert.Equal(expected.PlateWeirNotchCount, actual.PlateWeirNotchCount);
            Assert.Equal(expected.PlateBottomWidth, actual.PlateBottomWidth, 6);
            Assert.Equal(expected.PlateBottomLength, actual.PlateBottomLength, 6);
            Assert.Equal(expected.PlateContourSerialized, actual.PlateContourSerialized);
            Assert.Equal(expected.PlateBoltEnabled, actual.PlateBoltEnabled);
            Assert.Equal(expected.PlateBoltDiameter, actual.PlateBoltDiameter, 6);
            Assert.Equal(expected.PlateBoltDesignation, actual.PlateBoltDesignation);
            Assert.Equal(expected.PlateBoltGrade, actual.PlateBoltGrade);
            Assert.Equal(expected.PlateBoltRows, actual.PlateBoltRows);
            Assert.Equal(expected.PlateBoltColumns, actual.PlateBoltColumns);
            Assert.Equal(expected.PlateBoltEdgeMargin, actual.PlateBoltEdgeMargin, 6);
            Assert.Equal(expected.PlateBoltLength, actual.PlateBoltLength, 6);
        }

        private static void WithIsolatedSingleTemplateStore(Action action)
        {
            lock (StoreIoLock)
            {
                string tempDir = Path.Combine(Path.GetTempPath(), $"sss_tpl_single_{Guid.NewGuid():N}");
                string tempPath = Path.Combine(tempDir, "Templates.json");
                Directory.CreateDirectory(tempDir);
                try
                {
                    StructureTemplateStore.SetStoragePathOverride(tempPath);
                    action();
                }
                finally
                {
                    StructureTemplateStore.SetStoragePathOverride(null);
                    if (Directory.Exists(tempDir))
                    {
                        try { Directory.Delete(tempDir, true); } catch { }
                    }
                }
            }
        }

        private static void WithIsolatedAssemblyTemplateStore(Action action)
        {
            lock (StoreIoLock)
            {
                string tempDir = Path.Combine(Path.GetTempPath(), $"sss_tpl_asm_{Guid.NewGuid():N}");
                string tempPath = Path.Combine(tempDir, "AssemblyTemplates.json");
                Directory.CreateDirectory(tempDir);
                try
                {
                    AssemblyTemplateStore.SetStoragePathOverride(tempPath);
                    action();
                }
                finally
                {
                    AssemblyTemplateStore.SetStoragePathOverride(null);
                    if (Directory.Exists(tempDir))
                    {
                        try { Directory.Delete(tempDir, true); } catch { }
                    }
                }
            }
        }

        [Fact]
        public void SingleTemplate_FullRoundTrip_SaveReloadExportImportAndApply_PreservesAllFields()
        {
            WithIsolatedSingleTemplateStore(() =>
            {
                SteelStructureParams src = CreateFullyPopulatedParams();
                StructureTemplate tpl = StructureTemplate.FromParams(src, "全字段测试模板-v250", "覆盖全部持久化字段");

                StructureTemplate saved = StructureTemplateStore.Save(tpl);
                StructureTemplateStore.Reload();

                StructureTemplate reloaded = StructureTemplateStore.GetById(saved.Id);
                Assert.NotNull(reloaded);
                AssertAllTemplateParamsEqual(src, reloaded.Parameters);

                // 测试导出再导入完整往返
                string tempFile = Path.Combine(Path.GetTempPath(), $"tpl_roundtrip_{Guid.NewGuid():N}.json");
                try
                {
                    StructureTemplateStore.ExportTo(tempFile);
                    Assert.True(StructureTemplateStore.Delete(saved.Id));
                    int imported = StructureTemplateStore.ImportFrom(tempFile);
                    Assert.Equal(1, imported);

                    StructureTemplate importedTpl = StructureTemplateStore.GetAll()
                        .FirstOrDefault(t => t.Name == "全字段测试模板-v250");
                    Assert.NotNull(importedTpl);
                    AssertAllTemplateParamsEqual(src, importedTpl.Parameters);

                    // 测试 ApplyTo 完整套用并保留目标实例位号与位置姿态
                    var target = new SteelStructureParams
                    {
                        Tag = "TARGET-001",
                        Origin = new Point3d(888.0, 999.0, 123.0),
                        RotationRad = 1.25
                    };
                    importedTpl.ApplyTo(target);
                    AssertAllTemplateParamsEqual(src, target);
                    Assert.Equal("TARGET-001", target.Tag);
                    Assert.Equal(888.0, target.Origin.X, 6);
                    Assert.Equal(999.0, target.Origin.Y, 6);
                    Assert.Equal(123.0, target.Origin.Z, 6);
                    Assert.Equal(1.25, target.RotationRad, 6);
                }
                finally
                {
                    if (File.Exists(tempFile)) File.Delete(tempFile);
                }
            });
        }

        [Fact]
        public void SingleTemplate_ExplicitZeroEnumAndFalseValues_DoNotRevertToNonZeroDefaults()
        {
            WithIsolatedSingleTemplateStore(() =>
            {
                var src = new SteelStructureParams
                {
                    StructureType = ParametricStructureType.PipeCantileverSupport,
                    SupportRoot = SupportRootType.WeldedToSteel, // enum=0，默认值是 WallExpansionPlate(1)
                    PipeClamp = PipeClampType.None,              // enum=0，默认值是 UBolt(1)
                    RackBraceMode = RackBraceMode.None,          // enum=1，默认值是 Both(0)
                    HelixCounterClockwise = false,               // 默认值是 true
                    SupportInverted = false,
                    LockBaseElevation = false,
                    PlateWaveHeight = 0.0,
                    PlateWaveLength = 0.0
                };

                StructureTemplate saved = StructureTemplateStore.Save(
                    StructureTemplate.FromParams(src, "显式零值枚举模板", ""));
                StructureTemplateStore.Reload();

                StructureTemplate loaded = StructureTemplateStore.GetById(saved.Id);
                Assert.NotNull(loaded);
                Assert.Equal(SupportRootType.WeldedToSteel, loaded.Parameters.SupportRoot);
                Assert.Equal(PipeClampType.None, loaded.Parameters.PipeClamp);
                Assert.Equal(RackBraceMode.None, loaded.Parameters.RackBraceMode);
                Assert.False(loaded.Parameters.HelixCounterClockwise);
                Assert.False(loaded.Parameters.SupportInverted);
                Assert.False(loaded.Parameters.LockBaseElevation);
                Assert.Equal(0.0, loaded.Parameters.PlateWaveHeight, 6);
                Assert.Equal(0.0, loaded.Parameters.PlateWaveLength, 6);
            });
        }

        [Fact]
        public void SingleTemplate_LegacyJsonMissingNewFields_LoadsSafelyWithDefaults()
        {
            WithIsolatedSingleTemplateStore(() =>
            {
                string legacyJson = @"{
  ""version"": 1,
  ""savedAt"": ""\/Date(1700000000000+0800)\/"",
  ""templates"": [
    {
      ""id"": ""legacy-001"",
      ""name"": ""旧版门架模板"",
      ""note"": ""仅含原始15个字段"",
      ""structureType"": 0,
      ""isGeneric"": false,
      ""span"": 6000,
      ""length"": 1800,
      ""height"": 4800,
      ""subHeight"": 2400,
      ""bayCount"": 3,
      ""columnSection"": ""HW250x250x9x14"",
      ""beamSection"": ""HN300x150x6.5x9"",
      ""braceSection"": ""L100x100x8"",
      ""material"": ""Q355B"",
      ""endPointOffsetZ"": 0,
      ""topRadius"": 0,
      ""helixCounterClockwise"": true
    }
  ]
}";
                string tempFile = Path.Combine(Path.GetTempPath(), $"legacy_tpl_{Guid.NewGuid():N}.json");
                try
                {
                    File.WriteAllText(tempFile, legacyJson, new UTF8Encoding(true));
                    int added = StructureTemplateStore.ImportFrom(tempFile);
                    Assert.Equal(1, added);

                    StructureTemplate loaded = StructureTemplateStore.GetAll()
                        .FirstOrDefault(t => t.Name == "旧版门架模板");
                    Assert.NotNull(loaded);

                    SteelStructureParams p = loaded.Parameters;
                    Assert.Equal(6000.0, p.Span, 6);
                    Assert.Equal(3, p.BayCount);
                    Assert.Equal("HW250x250x9x14", p.ColumnSection);

                    // 缺字段应回退到 SteelStructureParams 安全默认值
                    Assert.False(p.LockBaseElevation);
                    Assert.Equal(SectionAlignment.Center, p.SectionAlign);
                    Assert.Equal(SectionPlacementOrientation.Vertical, p.SectionOrientation);
                    Assert.Equal(PlanBaselineAlignment.Center, p.PlanAlign);
                    Assert.False(p.SkipStartPost);
                    Assert.Equal(StairLayoutMode.SingleFlight, p.StairLayout);
                    Assert.False(p.StairTurnLeft);
                    Assert.Equal(0.0, p.StairWellGap, 6);
                    Assert.Equal(ColumnBaseType.None, p.BaseType);
                    Assert.Equal(20.0, p.BasePlateThickness, 6);
                    Assert.Equal(120.0, p.BasePlateMargin, 6);
                    Assert.Equal(180.0, p.BaseStiffenerHeight, 6);
                    Assert.Equal(24.0, p.AnchorBoltDia, 6);
                    Assert.Equal(4, p.AnchorBoltCount);
                    Assert.Equal(600.0, p.PedestalWidth, 6);
                    Assert.Equal(600.0, p.PedestalLength, 6);
                    Assert.Equal(600.0, p.PedestalDepth, 6);
                    Assert.Equal(SupportRootType.WallExpansionPlate, p.SupportRoot);
                    Assert.False(p.SupportInverted);
                    // 非横梁管卡构件缺省/非法 PipeClamp 回退为 None（避免虚构管卡）
                    Assert.Equal(PipeClampType.None, p.PipeClamp);
                    Assert.Equal(100.0, p.PipeNominalDia, 6);
                    Assert.Equal(1, p.PipeCount);
                    Assert.Equal(0.0, p.PipeSpacing, 6);
                    Assert.Equal(string.Empty, p.PipeSpecsText);
                    Assert.Equal(string.Empty, p.PipeSpacingsText);
                    Assert.Equal(string.Empty, p.PipeClampPositionsSerialized);
                    Assert.Equal(0, p.RackTierCount);
                    Assert.Equal(string.Empty, p.RackBaySpacingsText);
                    Assert.Equal(RackBraceMode.Both, p.RackBraceMode);
                    Assert.Equal(string.Empty, p.ZoneBaysXText);
                    Assert.Equal(string.Empty, p.ZoneBaysYText);
                    Assert.Equal(SteelPlateShapeMode.Rectangle, p.PlateShapeMode);
                    Assert.Equal(SteelPlateOrientation.Horizontal, p.PlateOrientation);
                    Assert.Equal(SteelPlateSurfaceType.Plain, p.PlateSurfaceType);
                    Assert.Equal(12.0, p.PlateThickness, 6);
                    Assert.Equal(120.0, p.PlateWeirNotchWidth, 6);
                    Assert.Equal(60.0, p.PlateWeirNotchDepth, 6);
                    Assert.Equal(4, p.PlateWeirNotchCount);
                    Assert.Equal(300.0, p.PlateBottomWidth, 6);
                    Assert.Equal(300.0, p.PlateBottomLength, 6);
                    Assert.False(p.PlateBoltEnabled);
                    Assert.Equal(20.0, p.PlateBoltDiameter, 6);
                    Assert.Equal("M20", p.PlateBoltDesignation);
                    Assert.Equal("10.9S", p.PlateBoltGrade);
                    Assert.Equal(2, p.PlateBoltRows);
                    Assert.Equal(2, p.PlateBoltColumns);
                    Assert.Equal(50.0, p.PlateBoltEdgeMargin, 6);

                    // 旧模板（未配柱脚）套用到已有柱脚的目标时，应保留目标柱脚
                    var targetWithBase = new SteelStructureParams
                    {
                        Tag = "COL-01",
                        BaseType = ColumnBaseType.RigidStiffenedBase,
                        BasePlateThickness = 32.0,
                        AnchorBoltCount = 6
                    };
                    loaded.ApplyTo(targetWithBase);
                    Assert.Equal(ColumnBaseType.RigidStiffenedBase, targetWithBase.BaseType);
                    Assert.Equal(32.0, targetWithBase.BasePlateThickness, 6);
                    Assert.Equal(6, targetWithBase.AnchorBoltCount);
                }
                finally
                {
                    if (File.Exists(tempFile)) File.Delete(tempFile);
                }
            });
        }

        [Fact]
        public void SingleTemplate_InvalidEnumValuesInJson_FallbackToDefaultsWithoutThrowing()
        {
            WithIsolatedSingleTemplateStore(() =>
            {
                string badEnumJson = @"{
  ""version"": 1,
  ""savedAt"": ""\/Date(1700000000000+0800)\/"",
  ""templates"": [
    {
      ""id"": ""bad-enum-001"",
      ""name"": ""非法枚举容错模板"",
      ""note"": ""非法枚举字符串与越界整数"",
      ""structureType"": 0,
      ""isGeneric"": false,
      ""span"": 4000,
      ""length"": 2000,
      ""height"": 3500,
      ""subHeight"": 1500,
      ""bayCount"": 2,
      ""columnSection"": ""HW200x200x8x12"",
      ""beamSection"": ""HW200x200x8x12"",
      ""braceSection"": ""L100x100x8"",
      ""material"": ""Q355B"",
      ""columnSectionType"": ""NotAShape"",
      ""sectionAlign"": ""Sideways"",
      ""sectionOrientation"": ""999"",
      ""planAlign"": ""Outer"",
      ""stairLayout"": ""Spiral99"",
      ""baseType"": ""-5"",
      ""supportRoot"": ""FloatingAir"",
      ""pipeClamp"": ""777"",
      ""rackBraceMode"": ""InvalidBrace"",
      ""plateShapeMode"": ""Hexagon"",
      ""plateOrientation"": ""Diagonal"",
      ""plateSurfaceType"": ""888""
    }
  ]
}";
                string tempFile = Path.Combine(Path.GetTempPath(), $"bad_enum_{Guid.NewGuid():N}.json");
                try
                {
                    File.WriteAllText(tempFile, badEnumJson, new UTF8Encoding(true));
                    int added = StructureTemplateStore.ImportFrom(tempFile);
                    Assert.Equal(1, added);

                    StructureTemplate loaded = StructureTemplateStore.GetAll()
                        .FirstOrDefault(t => t.Name == "非法枚举容错模板");
                    Assert.NotNull(loaded);

                    SteelStructureParams p = loaded.Parameters;
                    Assert.Equal(SectionAlignment.Center, p.SectionAlign);
                    Assert.Equal(SectionPlacementOrientation.Vertical, p.SectionOrientation);
                    Assert.Equal(PlanBaselineAlignment.Center, p.PlanAlign);
                    Assert.Equal(StairLayoutMode.SingleFlight, p.StairLayout);
                    Assert.Equal(ColumnBaseType.None, p.BaseType);
                    Assert.Equal(SupportRootType.WallExpansionPlate, p.SupportRoot);
                    // 非横梁管卡构件缺省/非法 PipeClamp 回退为 None（避免虚构管卡）
                    Assert.Equal(PipeClampType.None, p.PipeClamp);
                    Assert.Equal(RackBraceMode.Both, p.RackBraceMode);
                    Assert.Equal(SteelPlateShapeMode.Rectangle, p.PlateShapeMode);
                    Assert.Equal(SteelPlateOrientation.Horizontal, p.PlateOrientation);
                    Assert.Equal(SteelPlateSurfaceType.Plain, p.PlateSurfaceType);
                }
                finally
                {
                    if (File.Exists(tempFile)) File.Delete(tempFile);
                }
            });
        }

        [Fact]
        public void SingleTemplate_NullAndDefaultFields_SerializeAndDeserializeWithoutException()
        {
            WithIsolatedSingleTemplateStore(() =>
            {
                var p = new SteelStructureParams
                {
                    StructureType = ParametricStructureType.SpacePlatform,
                    ColumnSection = null,
                    BeamSection = null,
                    BraceSection = null,
                    Material = null,
                    PipeSpecsText = null,
                    PipeSpacingsText = null,
                    PipeClampPositionsSerialized = null,
                    RackBaySpacingsText = null,
                    ZoneBaysXText = null,
                    ZoneBaysYText = null,
                    PlateContourSerialized = null,
                    PlateBoltGrade = null
                };

                var tpl = new StructureTemplate
                {
                    Name = "空值默认测试模板",
                    Note = null,
                    StructureType = ParametricStructureType.SpacePlatform,
                    Parameters = p
                };

                StructureTemplate saved = StructureTemplateStore.Save(tpl);
                StructureTemplateStore.Reload();
                StructureTemplate loaded = StructureTemplateStore.GetById(saved.Id);

                Assert.NotNull(loaded);
                Assert.Equal(string.Empty, loaded.Note);
                Assert.Equal("HW200x200x8x12", loaded.Parameters.ColumnSection);
                Assert.Equal("Q355B", loaded.Parameters.Material);
                Assert.Equal(string.Empty, loaded.Parameters.PipeSpecsText);
                Assert.Equal(string.Empty, loaded.Parameters.ZoneBaysXText);
                Assert.Equal("10.9S", loaded.Parameters.PlateBoltGrade);
            });
        }

        [Fact]
        public void AssemblyTemplate_FullRoundTrip_AllFieldsPreservedThroughSerializationAndStore()
        {
            WithIsolatedAssemblyTemplateStore(() =>
            {
                SteelStructureParams src = CreateFullyPopulatedParams();
                var baseOrigin = new Point3d(1000.0, -3000.0, 200.0);
                AssemblyTemplateMember member = AssemblyTemplateMember.FromParams(src, baseOrigin);

                var tpl = new AssemblyTemplate
                {
                    Name = "组合体全字段测试-v250",
                    Note = "覆盖 Order 1..68",
                    ApproxSpan = 7200.0,
                    ApproxHeight = 6400.0,
                    MainSectionSummary = "HW300x300x10x15",
                    Members = new List<AssemblyTemplateMember> { member }
                };

                AssemblyTemplateStore.SaveOrUpdate(tpl);
                AssemblyTemplateStore.Reload();

                AssemblyTemplate loaded = AssemblyTemplateStore.GetAll()
                    .FirstOrDefault(x => x.Name == "组合体全字段测试-v250");
                Assert.NotNull(loaded);
                Assert.Single(loaded.Members);

                var targetOrigin = new Point3d(5000.0, 2000.0, 100.0);
                SteelStructureParams restored = loaded.Members[0].ToParams(targetOrigin, 0.0);

                AssertAllTemplateParamsEqual(src, restored);
                Assert.Equal(targetOrigin.X + Math.Round(src.Origin.X - baseOrigin.X, 3), restored.Origin.X, 3);
                Assert.Equal(targetOrigin.Y + Math.Round(src.Origin.Y - baseOrigin.Y, 3), restored.Origin.Y, 3);
                Assert.Equal(targetOrigin.Z + Math.Round(src.Origin.Z - baseOrigin.Z, 3), restored.Origin.Z, 3);
                Assert.Equal(src.RotationRad, restored.RotationRad, 6);
            });
        }

        [Fact]
        public void AssemblyTemplate_LegacyJsonMissingOrder54To68_LoadsSafelyWithDefaults()
        {
            string legacyAssemblyJson = @"{
  ""Id"": ""asm-legacy-01"",
  ""Name"": ""旧版组合体模板"",
  ""Note"": ""仅含 Order 1..53"",
  ""ApproxSpan"": 6000,
  ""ApproxHeight"": 4000,
  ""MainSectionSummary"": ""HW200x200x8x12"",
  ""Members"": [
    {
      ""StructureType"": 0,
      ""RelX"": 100,
      ""RelY"": 200,
      ""RelZ"": 300,
      ""RotationRad"": 0,
      ""Span"": 6000,
      ""Length"": 3000,
      ""Height"": 4000,
      ""SubHeight"": 2000,
      ""EndPointOffsetZ"": 0,
      ""BayCount"": 3,
      ""ColumnSection"": ""HW200x200x8x12"",
      ""BeamSection"": ""HN300x150x6.5x9"",
      ""BraceSection"": ""L100x100x8"",
      ""Material"": ""Q355B"",
      ""SectionAlign"": 1,
      ""BaseType"": 2,
      ""BasePlateThickness"": 22,
      ""BasePlateMargin"": 130,
      ""BaseStiffenerHeight"": 190,
      ""AnchorBoltDia"": 24,
      ""AnchorBoltCount"": 4,
      ""PedestalWidth"": 600,
      ""PedestalLength"": 600,
      ""PedestalDepth"": 600,
      ""TopRadius"": 0,
      ""HelixCounterClockwise"": true,
      ""SupportRoot"": 1,
      ""SupportInverted"": false,
      ""PipeClamp"": 1,
      ""PipeNominalDia"": 150,
      ""PipeCount"": 2,
      ""PipeSpacing"": 350,
      ""SectionOrientation"": 0,
      ""PlanAlign"": 0,
      ""PlateThickness"": 16,
      ""PlateBoltDiameter"": 24,
      ""PipeClampPositionsSerialized"": ""100,450""
    }
  ]
}";
            var ser = new DataContractJsonSerializer(typeof(AssemblyTemplate));
            AssemblyTemplate loaded;
            using (var ms = new MemoryStream(Encoding.UTF8.GetBytes(legacyAssemblyJson)))
            {
                loaded = ser.ReadObject(ms) as AssemblyTemplate;
            }

            Assert.NotNull(loaded);
            Assert.Single(loaded.Members);

            SteelStructureParams p = loaded.Members[0].ToParams(Point3d.Origin, 0.0);
            Assert.Equal(6000.0, p.Span, 6);
            Assert.Equal("100,450", p.PipeClampPositionsSerialized);
            Assert.Equal(24.0, p.PlateBoltDiameter, 6);
            Assert.Equal("M24", p.PlateBoltDesignation);

            // Order 54..68 缺失字段应安全回退默认值
            Assert.Equal(string.Empty, p.PipeSpecsText);
            Assert.Equal(string.Empty, p.PipeSpacingsText);
            Assert.Equal(0, p.RackTierCount);
            Assert.Equal(string.Empty, p.RackBaySpacingsText);
            Assert.Equal(RackBraceMode.Both, p.RackBraceMode);
            Assert.Equal(string.Empty, p.ZoneBaysXText);
            Assert.Equal(string.Empty, p.ZoneBaysYText);
            Assert.False(p.SkipStartPost);
            Assert.Equal(StairLayoutMode.SingleFlight, p.StairLayout);
            Assert.False(p.StairTurnLeft);
            Assert.Equal(0.0, p.StairWellGap, 6);
            Assert.Equal("10.9S", p.PlateBoltGrade);
            Assert.Equal(50.0, p.PlateBoltEdgeMargin, 6);
            Assert.False(p.LockBaseElevation);
        }

        [Fact]
        public void AssemblyTemplate_InvalidEnumValuesAndNullDefaults_DoNotThrow()
        {
            string badAssemblyJson = @"{
  ""Id"": ""asm-bad-enum-01"",
  ""Name"": ""组合体非法枚举容错"",
  ""Members"": [
    {
      ""StructureType"": 99999,
      ""SectionAlign"": 555,
      ""BaseType"": 888,
      ""SupportRoot"": 777,
      ""PipeClamp"": 666,
      ""SectionOrientation"": 444,
      ""PlanAlign"": 333,
      ""PlateShapeMode"": 222,
      ""PlateOrientation"": 111,
      ""PlateSurfaceType"": 100,
      ""RackBraceMode"": 999,
      ""StairLayout"": -5
    }
  ]
}";
            var ser = new DataContractJsonSerializer(typeof(AssemblyTemplate));
            AssemblyTemplate loaded;
            using (var ms = new MemoryStream(Encoding.UTF8.GetBytes(badAssemblyJson)))
            {
                loaded = ser.ReadObject(ms) as AssemblyTemplate;
            }

            Assert.NotNull(loaded);
            Assert.Single(loaded.Members);

            SteelStructureParams p = loaded.Members[0].ToParams(Point3d.Origin, 0.0);
            Assert.Equal(ParametricStructureType.PortalFrame, p.StructureType);
            Assert.Equal(SectionAlignment.Center, p.SectionAlign);
            Assert.Equal(ColumnBaseType.None, p.BaseType);
            Assert.Equal(SupportRootType.WallExpansionPlate, p.SupportRoot);
            // 非横梁管卡构件非法 PipeClamp 回退为 None（避免虚构管卡）
            Assert.Equal(PipeClampType.None, p.PipeClamp);
            Assert.Equal(SectionPlacementOrientation.Vertical, p.SectionOrientation);
            Assert.Equal(PlanBaselineAlignment.Center, p.PlanAlign);
            Assert.Equal(SteelPlateShapeMode.Rectangle, p.PlateShapeMode);
            Assert.Equal(SteelPlateOrientation.Horizontal, p.PlateOrientation);
            Assert.Equal(SteelPlateSurfaceType.Plain, p.PlateSurfaceType);
            Assert.Equal(RackBraceMode.Both, p.RackBraceMode);
            Assert.Equal(StairLayoutMode.SingleFlight, p.StairLayout);
            Assert.Equal("10.9S", p.PlateBoltGrade);
            Assert.Equal(50.0, p.PlateBoltEdgeMargin, 6);
            Assert.Equal("M20", p.PlateBoltDesignation);
            Assert.Equal(string.Empty, p.ZoneBaysXText);
        }
    }
}

// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace SteelStructureSuite.Domain.Dsl
{
    /// <summary>
    /// 12 类显式几何原语的声明式元数据单一真源（Single Source of Truth）。
    /// 同时驱动 DslStrictFieldValidator 字段白名单/嵌套校验 与 DslCapabilityCatalogExporter JSON Schema 导出，
    /// 彻底消除两端重复维护。
    /// </summary>
    public static class DslExplicitPrimitiveRegistry
    {
        public sealed class NestedArrayRule
        {
            public string ArrayField { get; }
            public string ScopeName { get; }
            public NestedArrayRule(string arrayField, string scopeName)
            {
                ArrayField = arrayField;
                ScopeName = scopeName;
            }
        }

        public sealed class PrimitiveField
        {
            public string Name { get; }
            public string RawSchemaJson { get; }
            public string JsonType { get; }
            public string Description { get; }
            public double? Minimum { get; }
            public double? ExclusiveMinimum { get; }
            public double? Maximum { get; }
            public int? MinLength { get; }
            public string Pattern { get; }
            public string[] EnumValues { get; }
            public object DefaultValue { get; }
            public bool IsVec3 { get; }

            public PrimitiveField(string name, string jsonType = null, string description = null,
                double? min = null, double? exclMin = null, double? max = null,
                int? minLen = null, string pattern = null, string[] enums = null,
                object def = null, bool isVec3 = false, string rawSchemaJson = null)
            {
                Name = name;
                JsonType = jsonType;
                Description = description;
                Minimum = min;
                ExclusiveMinimum = exclMin;
                Maximum = max;
                MinLength = minLen;
                Pattern = pattern;
                EnumValues = enums;
                DefaultValue = def;
                IsVec3 = isVec3;
                RawSchemaJson = rawSchemaJson;
            }
        }

        private static class F
        {
            public static PrimitiveField Num(string name, double? min = null, double? exclMin = null, double? max = null, double? def = null, string desc = null)
                => new PrimitiveField(name, "number", desc, min, exclMin, max, def: def);
            public static PrimitiveField Int(string name, int? min = null, int? max = null, int? def = null, string desc = null)
                => new PrimitiveField(name, "integer", desc, min, null, max, def: def);
            public static PrimitiveField Str(string name, int? minLen = null, string pattern = null, string[] enums = null, string def = null, string desc = null)
                => new PrimitiveField(name, "string", desc, minLen: minLen, pattern: pattern, enums: enums, def: def);
            public static PrimitiveField Bool(string name, bool? def = null, string desc = null)
                => new PrimitiveField(name, "boolean", desc, def: def);
            public static PrimitiveField Vec3(string name)
                => new PrimitiveField(name, isVec3: true);
            public static PrimitiveField Raw(string name, string rawJson)
                => new PrimitiveField(name, rawSchemaJson: rawJson);
        }

        public sealed class ExplicitPrimitiveDescriptor
        {
            public string StructureType { get; }
            public string PropertyName { get; }
            public string Description { get; }
            public IReadOnlyList<string> Required { get; }
            public IReadOnlyList<PrimitiveField> Fields { get; }
            public IReadOnlyList<NestedArrayRule> NestedArrays { get; }
            public string ExtraKeywordsJson { get; }
            public HashSet<string> FieldNameSet { get; }

            public ExplicitPrimitiveDescriptor(
                string structureType,
                string propertyName,
                string description,
                string[] required,
                PrimitiveField[] fields,
                NestedArrayRule[] nestedArrays,
                string extraKeywordsJson)
            {
                StructureType = structureType;
                PropertyName = propertyName;
                Description = description;
                Required = required ?? new string[0];
                Fields = fields ?? new PrimitiveField[0];
                NestedArrays = nestedArrays ?? new NestedArrayRule[0];
                ExtraKeywordsJson = extraKeywordsJson;
                FieldNameSet = new HashSet<string>(Fields.Select(f => f.Name), StringComparer.Ordinal);
            }
        }

        public static readonly IReadOnlyList<ExplicitPrimitiveDescriptor> All = new[]
        {
            new ExplicitPrimitiveDescriptor(
                "ProfileExtrusion", "profileExtrusion", null,
                new[] { "profile", "axisX", "axisY", "direction", "lengthMm", "role" },
                new[]
                {
                    F.Raw("profile", "{\"type\":\"array\",\"minItems\":3,\"maxItems\":128,\"items\":{\"type\":\"array\",\"minItems\":2,\"maxItems\":2,\"items\":{\"type\":\"number\"}}}"),
                    F.Vec3("axisX"),
                    F.Vec3("axisY"),
                    F.Vec3("direction"),
                    F.Num("lengthMm", exclMin: 0, max: 1000000.0),
                    F.Str("role", minLen: 1),
                    F.Str("sourceId"),
                    F.Raw("profileBulges", "{\"type\":\"array\",\"minItems\":3,\"maxItems\":128,\"items\":{\"type\":\"number\",\"minimum\":-1,\"maximum\":1}}"),
                    F.Raw("holes", "{\"type\":\"array\",\"maxItems\":128,\"items\":{\"type\":\"array\",\"minItems\":3,\"maxItems\":3,\"items\":{\"type\":\"number\"}}}"),
                    F.Raw("clipPlanes", "{\"type\":\"array\",\"maxItems\":8,\"items\":{\"type\":\"object\",\"additionalProperties\":false,\"required\":[\"point\",\"normal\"],\"properties\":{\"point\":{\"type\":\"array\",\"minItems\":3,\"maxItems\":3,\"items\":{\"type\":\"number\"}},\"normal\":{\"type\":\"array\",\"minItems\":3,\"maxItems\":3,\"items\":{\"type\":\"number\"}}}}}"),
                    F.Raw("transverseBores", "{\"type\":\"array\",\"maxItems\":128,\"items\":{\"type\":\"object\",\"additionalProperties\":false,\"required\":[\"center\",\"axis\",\"diameterMm\",\"depthMm\",\"expectedRemovedVolumeMm3\"],\"properties\":{\"center\":{\"type\":\"array\",\"minItems\":3,\"maxItems\":3,\"items\":{\"type\":\"number\"}},\"axis\":{\"type\":\"array\",\"minItems\":3,\"maxItems\":3,\"items\":{\"type\":\"number\"}},\"diameterMm\":{\"type\":\"number\",\"minimum\":0.1,\"maximum\":200},\"depthMm\":{\"type\":\"number\",\"minimum\":0.5,\"maximum\":100},\"expectedRemovedVolumeMm3\":{\"type\":\"number\",\"exclusiveMinimum\":0}}}}"),
                    F.Raw("trimAgainst", "{\"type\":\"array\",\"maxItems\":64,\"uniqueItems\":true,\"items\":{\"type\":\"string\",\"minLength\":1}}"),
                    F.Raw("trimTubeOuterEnvelopeAgainst", "{\"type\":\"array\",\"maxItems\":64,\"uniqueItems\":true,\"items\":{\"type\":\"string\",\"minLength\":1}}"),
                    F.Raw("sphereFitAgainst", "{\"type\":\"array\",\"maxItems\":2,\"uniqueItems\":true,\"items\":{\"type\":\"string\",\"minLength\":1}}"),
                },
                new[] { new NestedArrayRule("clipPlanes", "clipPlane"), new NestedArrayRule("transverseBores", "transverseBore") },
                null),
            new ExplicitPrimitiveDescriptor(
                "ProfileRevolution", "profileRevolution", null,
                new[] { "axis", "radialDirection", "radiusMm", "sweepDeg", "role" },
                new[]
                {
                    F.Vec3("axis"),
                    F.Vec3("radialDirection"),
                    F.Num("radiusMm", exclMin: 0, max: 10000000),
                    F.Num("sweepDeg", min: -1080, max: 1080),
                    F.Bool("allowAxisTouch"),
                    F.Num("helixRiseMm", min: -1000000, max: 1000000),
                    F.Raw("curveSegments", "{\"type\":\"array\",\"minItems\":1,\"items\":{\"type\":\"object\",\"additionalProperties\":false,\"required\":[\"type\"],\"properties\":{\"type\":{\"type\":\"string\",\"enum\":[\"line\",\"arc\",\"ellipseArc\",\"spline\"]},\"start\":{\"type\":\"array\",\"minItems\":2,\"maxItems\":2,\"items\":{\"type\":\"number\"}},\"end\":{\"type\":\"array\",\"minItems\":2,\"maxItems\":2,\"items\":{\"type\":\"number\"}},\"mid\":{\"type\":\"array\",\"minItems\":2,\"maxItems\":2,\"items\":{\"type\":\"number\"}},\"center\":{\"type\":\"array\",\"minItems\":2,\"maxItems\":2,\"items\":{\"type\":\"number\"}},\"semiAxisR\":{\"type\":\"number\",\"exclusiveMinimum\":0},\"semiAxisZ\":{\"type\":\"number\",\"exclusiveMinimum\":0},\"startAngleDeg\":{\"type\":\"number\"},\"endAngleDeg\":{\"type\":\"number\"},\"points\":{\"type\":\"array\",\"minItems\":3,\"items\":{\"type\":\"array\",\"minItems\":2,\"maxItems\":2,\"items\":{\"type\":\"number\"}}}}}}"),
                    F.Str("role"),
                    F.Str("sourceId"),
                    F.Raw("profile", "{\"type\":\"array\",\"minItems\":3,\"maxItems\":128,\"items\":{\"type\":\"array\",\"minItems\":2,\"maxItems\":2,\"items\":{\"type\":\"number\"}}}"),
                    F.Raw("circularTube", "{\"type\":\"object\",\"additionalProperties\":false,\"required\":[\"outerDiameterMm\",\"wallThicknessMm\"],\"properties\":{\"outerDiameterMm\":{\"type\":\"number\",\"exclusiveMinimum\":0},\"wallThicknessMm\":{\"type\":\"number\",\"exclusiveMinimum\":0}}}"),
                },
                new[] { new NestedArrayRule("curveSegments", "curveSegment") },
                "{\"oneOf\":[{\"required\":[\"profile\"],\"not\":{\"anyOf\":[{\"required\":[\"circularTube\"]},{\"required\":[\"curveSegments\"]}]}},{\"required\":[\"circularTube\"],\"not\":{\"anyOf\":[{\"required\":[\"profile\"]},{\"required\":[\"curveSegments\"]}]}},{\"required\":[\"curveSegments\"],\"not\":{\"anyOf\":[{\"required\":[\"profile\"]},{\"required\":[\"circularTube\"]}]}}]}"),
            new ExplicitPrimitiveDescriptor(
                "SphericalCap", "sphericalCap", null,
                new[] { "baseDiameterMm", "riseMm", "wallThicknessMm", "axis", "role" },
                new[]
                {
                    F.Num("baseDiameterMm", min: 4, max: 100000),
                    F.Num("riseMm", min: 0.5),
                    F.Num("wallThicknessMm", min: 0.2),
                    F.Vec3("axis"),
                    F.Str("role", minLen: 1),
                },
                new NestedArrayRule[0],
                null),
            new ExplicitPrimitiveDescriptor(
                "EllipsoidalHead", "ellipsoidalHead", null,
                new[] { "outerDiameterMm", "riseMm", "wallThicknessMm", "axis", "role" },
                new[]
                {
                    F.Num("outerDiameterMm", min: 10, max: 20000),
                    F.Num("riseMm", min: 1, max: 10000),
                    F.Num("wallThicknessMm", min: 0.2),
                    F.Num("straightFlangeMm", min: 0, max: 5000),
                    F.Vec3("axis"),
                    F.Str("role", minLen: 1),
                    F.Str("sourceId"),
                },
                new NestedArrayRule[0],
                null),
            new ExplicitPrimitiveDescriptor(
                "SphericalJoint", "sphericalJoint", null,
                new[] { "outerDiameterMm", "wallThicknessMm", "boreDiameterMm", "boreAxis", "role" },
                new[]
                {
                    F.Num("outerDiameterMm", min: 10, max: 2000),
                    F.Num("wallThicknessMm", min: 0),
                    F.Num("boreDiameterMm", exclMin: 0),
                    F.Vec3("boreAxis"),
                    F.Str("role", minLen: 1),
                    F.Str("sourceId"),
                },
                new NestedArrayRule[0],
                null),
            new ExplicitPrimitiveDescriptor(
                "WeldedGratingPanel", "weldedGratingPanel", null,
                new[] { "role", "lengthMm", "widthMm", "bearingDepthMm", "bearingThicknessMm", "bearingPitchMm", "crossbarShape", "crossbarPitchMm", "bandThicknessMm" },
                new[]
                {
                    F.Num("lengthMm", exclMin: 0),
                    F.Num("widthMm", exclMin: 0),
                    F.Num("bearingDepthMm", exclMin: 0),
                    F.Num("bearingThicknessMm", exclMin: 0),
                    F.Num("noseProjectionMm", exclMin: 0),
                    F.Num("noseThicknessMm", exclMin: 0),
                    F.Int("bearingCount", min: 1, max: 512),
                    F.Int("crossbarCount", min: 1, max: 512),
                    F.Num("bearingPitchMm", exclMin: 0),
                    F.Num("crossbarDiameterMm", exclMin: 0),
                    F.Num("crossbarDepthMm", exclMin: 0),
                    F.Num("crossbarThicknessMm", exclMin: 0),
                    F.Num("crossbarPitchMm", exclMin: 0),
                    F.Num("bandThicknessMm", exclMin: 0),
                    F.Str("role", minLen: 1),
                    F.Raw("crossbarShape", "{\"enum\":[\"Round\",\"Flat\"]}"),
                },
                new NestedArrayRule[0],
                "{\"oneOf\":[{\"properties\":{\"crossbarShape\":{\"const\":\"Round\"}},\"required\":[\"crossbarDiameterMm\"],\"not\":{\"anyOf\":[{\"required\":[\"crossbarDepthMm\"]},{\"required\":[\"crossbarThicknessMm\"]}]}},{\"properties\":{\"crossbarShape\":{\"const\":\"Flat\"}},\"required\":[\"crossbarDepthMm\",\"crossbarThicknessMm\"],\"not\":{\"required\":[\"crossbarDiameterMm\"]}}]}"),
            new ExplicitPrimitiveDescriptor(
                "CircularTubePath", "circularTubePath", null,
                new[] { "axisX", "axisY", "outerDiameterMm", "wallThicknessMm", "startCapMm", "endCapMm", "role" },
                new[]
                {
                    F.Num("helixRadiusMm", exclMin: 0),
                    F.Num("helixRiseMm", min: 1),
                    F.Num("helixSweepDeg", min: -1080, max: 1080),
                    F.Vec3("axisX"),
                    F.Vec3("axisY"),
                    F.Raw("points", "{\"type\":\"array\",\"minItems\":2,\"maxItems\":64,\"items\":{\"type\":\"array\",\"minItems\":2,\"maxItems\":2,\"items\":{\"type\":\"number\"}}}"),
                    F.Raw("cornerRadiiMm", "{\"type\":\"array\",\"minItems\":0,\"maxItems\":62,\"items\":{\"type\":\"number\",\"exclusiveMinimum\":0}}"),
                    F.Num("outerDiameterMm", min: 2, max: 2000),
                    F.Num("wallThicknessMm", min: 0.1),
                    F.Num("startCapMm", min: 0),
                    F.Num("endCapMm", min: 0),
                    F.Str("role", minLen: 1),
                },
                new NestedArrayRule[0],
                "{\"oneOf\":[{\"required\":[\"points\",\"cornerRadiiMm\"],\"not\":{\"anyOf\":[{\"required\":[\"helixRadiusMm\"]},{\"required\":[\"helixRiseMm\"]},{\"required\":[\"helixSweepDeg\"]}]}},{\"required\":[\"helixRadiusMm\",\"helixRiseMm\",\"helixSweepDeg\"],\"not\":{\"anyOf\":[{\"required\":[\"points\"]},{\"required\":[\"cornerRadiiMm\"]}]}}]}"),
            new ExplicitPrimitiveDescriptor(
                "ClippedSteelStock", "clippedSteelStock", null,
                new[] { "section", "spanMm", "deltaZMm", "sectionRollDeg", "memberMachining", "clipPlanes", "role" },
                new[]
                {
                    F.Str("section", minLen: 1),
                    F.Num("spanMm", min: 50, max: 1000000.0),
                    F.Num("deltaZMm", min: -1000000.0, max: 1000000.0),
                    F.Num("sectionRollDeg", min: -360, max: 360),
                    F.Raw("memberMachining", "{\"type\":\"string\",\"maxLength\":16384}"),
                    F.Raw("clipPlanes", "{\"type\":\"array\",\"maxItems\":8,\"items\":{\"type\":\"object\",\"additionalProperties\":false,\"required\":[\"point\",\"normal\"],\"properties\":{\"point\":{\"type\":\"array\",\"minItems\":3,\"maxItems\":3,\"items\":{\"type\":\"number\"}},\"normal\":{\"type\":\"array\",\"minItems\":3,\"maxItems\":3,\"items\":{\"type\":\"number\"}}}},\"minItems\":1}"),
                    F.Str("role", minLen: 1),
                },
                new[] { new NestedArrayRule("clipPlanes", "clipPlane") },
                null),
            new ExplicitPrimitiveDescriptor(
                "TankShell", "tankShell", "多圈变壁厚立式储罐罐壁（参考 GB 50341 自下而上分圈减薄，单位：mm）",
                new[] { "diameterMm", "courseThicknessesMm", "role" },
                new[]
                {
                    F.Num("diameterMm", min: 500, max: 120000),
                    F.Str("diameterReference", enums: new[] { "inner", "outer" }, def: "inner"),
                    F.Num("totalHeightMm", min: 600, max: 50000),
                    F.Raw("courseThicknessesMm", "{\"type\":\"array\",\"minItems\":2,\"maxItems\":32,\"items\":{\"type\":\"number\",\"minimum\":3,\"maximum\":120}}"),
                    F.Raw("courseHeightsMm", "{\"type\":\"array\",\"minItems\":2,\"maxItems\":32,\"items\":{\"type\":\"number\",\"minimum\":300,\"maximum\":4000}}"),
                    F.Str("role", minLen: 1),
                    F.Str("sourceId"),
                },
                new NestedArrayRule[0],
                null),
            new ExplicitPrimitiveDescriptor(
                "TankSpiralStair", "tankSpiralStair", "连续 45° 螺旋盘梯（含内外螺旋梯梁、逐级踏步、双侧扶手及贴壁三角架；slopeDeg 为沿盘梯中线半径展开的爬升角）",
                new[] { "tankDiameterMm", "totalHeightMm", "role" },
                new[]
                {
                    F.Num("tankDiameterMm", min: 2000, max: 120000),
                    F.Num("totalHeightMm", min: 1000, max: 40000),
                    F.Num("startAngleDeg", min: -360, max: 360, def: 0),
                    F.Bool("clockwise", def: false),
                    F.Num("slopeDeg", min: 30, max: 55, def: 45),
                    F.Num("stairWidthMm", min: 600, max: 1500, def: 800),
                    F.Num("innerClearanceMm", min: 0, max: 300, def: 50),
                    F.Num("stepRiseMm", min: 150, max: 260, def: 200),
                    F.Num("treadThicknessMm", min: 4, max: 25, def: 6),
                    F.Num("stringerHeightMm", min: 120, max: 350, def: 200),
                    F.Num("stringerThicknessMm", min: 6, max: 25, def: 10),
                    F.Num("handrailHeightMm", min: 900, max: 1300, def: 1050),
                    F.Num("railDiameterMm", min: 25, max: 60, def: 38),
                    F.Num("postSpacingMm", min: 600, max: 2000, def: 1200),
                    F.Num("bracketSpacingMm", min: 1200, max: 4500, def: 2400),
                    F.Num("bracketThicknessMm", min: 6, max: 25, def: 10),
                    F.Num("bracketDepthMm", min: 250, max: 900, def: 450),
                    F.Str("role", minLen: 1),
                    F.Str("sourceId"),
                },
                new NestedArrayRule[0],
                null),
            new ExplicitPrimitiveDescriptor(
                "TankRoofPlatform", "tankRoofPlatform", "罐顶扇形/扇环平台（含扇形铺板、内外环向梁、径向支撑梁、支柱与周边栏杆；elevationMm 相对节点 origin.Z 罐顶基准）",
                new[] { "tankDiameterMm", "innerRadiusMm", "outerRadiusMm", "sweepAngleDeg", "role" },
                new[]
                {
                    F.Num("tankDiameterMm", min: 2000, max: 120000),
                    F.Num("elevationMm", min: -5000, max: 50000, def: 0),
                    F.Num("innerRadiusMm", min: 200, max: 59500),
                    F.Num("outerRadiusMm", min: 500, max: 60000),
                    F.Num("startAngleDeg", min: -360, max: 360, def: 0),
                    F.Num("sweepAngleDeg", min: 15, max: 360),
                    F.Num("deckThicknessMm", min: 4, max: 30, def: 8),
                    F.Num("radialBeamHeightMm", min: 100, max: 500, def: 200),
                    F.Num("radialBeamWidthMm", min: 50, max: 250, def: 100),
                    F.Int("radialBeamCount", min: 2, max: 36, def: 3),
                    F.Num("ringBeamHeightMm", min: 100, max: 500, def: 200),
                    F.Num("ringBeamWidthMm", min: 50, max: 250, def: 100),
                    F.Num("supportHeightMm", min: 0, max: 5000, def: 400),
                    F.Num("supportSizeMm", min: 60, max: 250, def: 100),
                    F.Num("handrailHeightMm", min: 900, max: 1300, def: 1050),
                    F.Num("postSpacingMm", min: 600, max: 2000, def: 1200),
                    F.Num("railDiameterMm", min: 25, max: 60, def: 38),
                    F.Str("role", minLen: 1),
                    F.Str("sourceId"),
                },
                new NestedArrayRule[0],
                null),
            new ExplicitPrimitiveDescriptor(
                "SaddleSupport", "saddleSupport", "JB/T 4712.1 标准弧顶鞍座（含真实圆柱弧顶垫板、弧顶腹板、竖向加劲肋与底板真实布尔锚栓通孔）",
                new[] { "role" },
                new[]
                {
                    F.Num("vesselOuterDiameterMm", min: 300, max: 12000),
                    F.Num("wrapAngleDeg", min: 120, max: 150, def: 120),
                    F.Num("centerHeightMm", min: 300, max: 8000),
                    F.Num("saddleWidthMm", min: 100, max: 1000),
                    F.Num("webThicknessMm", min: 6, max: 50, def: 12),
                    F.Num("wearPlateThicknessMm", min: 6, max: 40, def: 12),
                    F.Num("basePlateLengthMm", min: 250, max: 11000),
                    F.Num("basePlateWidthMm", min: 100, max: 1200),
                    F.Num("basePlateThicknessMm", min: 10, max: 60, def: 20),
                    F.Int("ribCount", min: 2, max: 16, def: 4),
                    F.Num("ribThicknessMm", min: 6, max: 40, def: 10),
                    F.Num("anchorBoltDiameterMm", min: 14, max: 64, def: 24),
                    F.Int("anchorBoltCount", min: 2, max: 16, def: 4),
                    F.Num("anchorBoltSpacingYmm", min: 100, max: 10000),
                    F.Num("anchorBoltEdgeDistanceMm", min: 30, max: 300, def: 60),
                    F.Str("standardModel", pattern: "^\\s*(?:[Jj][Bb]/?[Tt]\\s*4712\\.1\\s*[-_\\s]*)?[ABab]\\s*[-_]?\\s*(?:300|400|500|600|800|1000|1200|1400|1600|1800|2000|2400|2600|2800|3000|3200|3600|4000)\\s*$", desc: "JB/T 4712.1 标准鞍座型号（A 轻型 / B 重型，DN 300~4000，例如 JB/T 4712.1-A1200 或 B1200）"),
                    F.Str("role", minLen: 1),
                    F.Str("sourceId"),
                },
                new NestedArrayRule[0],
                "{\"anyOf\":[{\"required\":[\"standardModel\"]},{\"required\":[\"vesselOuterDiameterMm\",\"centerHeightMm\",\"saddleWidthMm\"]}]}"),
        };

        private static readonly Dictionary<string, ExplicitPrimitiveDescriptor> ByTypeMap =
            All.ToDictionary(d => d.StructureType, StringComparer.Ordinal);

        private static readonly Dictionary<string, ExplicitPrimitiveDescriptor> ByPropertyMap =
            All.ToDictionary(d => d.PropertyName, StringComparer.Ordinal);

        public static bool TryGetByStructureType(string structureType, out ExplicitPrimitiveDescriptor descriptor)
        {
            if (string.IsNullOrEmpty(structureType)) { descriptor = null; return false; }
            return ByTypeMap.TryGetValue(structureType, out descriptor);
        }

        public static bool TryGetByPropertyName(string propertyName, out ExplicitPrimitiveDescriptor descriptor)
        {
            if (string.IsNullOrEmpty(propertyName)) { descriptor = null; return false; }
            return ByPropertyMap.TryGetValue(propertyName, out descriptor);
        }

        public static Dictionary<string, string> BuildExplicitTypePropertyMap()
            => All.ToDictionary(d => d.StructureType, d => d.PropertyName, StringComparer.Ordinal);

        public static IEnumerable<string> GetAllPropertyNames()
            => All.Select(d => d.PropertyName);

        /// <summary>向 ExportDslSchemaJson() 的 StringBuilder 追加全部 12 类显式原语的 JSON Schema 属性段（10 空格基缩进）。</summary>
        public static readonly string[] SchemaPropertyOrder =
        {
            "tankShell", "tankSpiralStair", "tankRoofPlatform", "saddleSupport",
            "ellipsoidalHead", "sphericalCap", "sphericalJoint", "clippedSteelStock",
            "circularTubePath", "profileExtrusion", "weldedGratingPanel", "profileRevolution"
        };

        public static void AppendExplicitPrimitiveSchemas(StringBuilder sb)
        {
            for (int i = 0; i < SchemaPropertyOrder.Length; i++)
            {
                AppendPrimitive(sb, ByPropertyMap[SchemaPropertyOrder[i]], true);
            }
        }

        private static void AppendPrimitive(StringBuilder sb, ExplicitPrimitiveDescriptor d, bool trailingComma)
        {
            sb.Append("          \"").Append(d.PropertyName).Append("\": {\n");
            sb.Append("            \"type\": \"object\",\n");
            if (d.Description != null)
                sb.Append("            \"description\": ").Append(QuoteJson(d.Description)).Append(",\n");
            sb.Append("            \"additionalProperties\": false,\n");
            if (d.Required.Count > 0)
            {
                sb.Append("            \"required\": [\n");
                for (int i = 0; i < d.Required.Count; i++)
                {
                    sb.Append("              ").Append(QuoteJson(d.Required[i]));
                    sb.Append(i < d.Required.Count - 1 ? ",\n" : "\n");
                }
                sb.Append("            ],\n");
            }
            sb.Append("            \"properties\": {\n");
            for (int i = 0; i < d.Fields.Count; i++)
            {
                AppendField(sb, d.Fields[i], i < d.Fields.Count - 1);
            }
            bool hasExtra = !string.IsNullOrEmpty(d.ExtraKeywordsJson);
            sb.Append(hasExtra ? "            },\n" : "            }\n");
            if (hasExtra)
            {
                AppendExtraObjectEntries(sb, d.ExtraKeywordsJson, 12);
                sb.Append("\n");
            }
            sb.Append(trailingComma ? "          },\n" : "          }\n");
        }

        private static void AppendField(StringBuilder sb, PrimitiveField f, bool trailingComma)
        {
            sb.Append("              \"").Append(f.Name).Append("\": ");
            if (f.RawSchemaJson != null)
            {
                AppendPrettyJsonValue(sb, f.RawSchemaJson, 14);
                sb.Append(trailingComma ? ",\n" : "\n");
                return;
            }
            if (f.IsVec3)
            {
                sb.Append("{\n");
                sb.Append("                \"type\": \"array\",\n");
                sb.Append("                \"minItems\": 3,\n");
                sb.Append("                \"maxItems\": 3,\n");
                sb.Append("                \"items\": {\n");
                sb.Append("                  \"type\": \"number\"\n");
                sb.Append("                }\n");
                sb.Append(trailingComma ? "              },\n" : "              }\n");
                return;
            }
            var entries = new List<string>();
            entries.Add("\"type\": " + QuoteJson(f.JsonType));
            if (f.JsonType == "string")
            {
                if (f.MinLength.HasValue) entries.Add("\"minLength\": " + f.MinLength.Value.ToString(CultureInfo.InvariantCulture));
                if (f.Pattern != null) entries.Add("\"pattern\": " + QuoteJson(f.Pattern));
                if (f.EnumValues != null)
                {
                    var eb = new StringBuilder();
                    eb.Append("\"enum\": [\n");
                    for (int k = 0; k < f.EnumValues.Length; k++)
                    {
                        eb.Append("                  ").Append(QuoteJson(f.EnumValues[k]));
                        eb.Append(k < f.EnumValues.Length - 1 ? ",\n" : "\n");
                    }
                    eb.Append("                ]");
                    entries.Add(eb.ToString());
                }
                if (f.DefaultValue != null) entries.Add("\"default\": " + QuoteJson((string)f.DefaultValue));
                if (f.Description != null) entries.Add("\"description\": " + QuoteJson(f.Description));
            }
            else if (f.JsonType == "boolean")
            {
                if (f.DefaultValue != null) entries.Add("\"default\": " + ((bool)f.DefaultValue ? "true" : "false"));
                if (f.Description != null) entries.Add("\"description\": " + QuoteJson(f.Description));
            }
            else
            {
                if (f.Description != null) entries.Add("\"description\": " + QuoteJson(f.Description));
                if (f.Minimum.HasValue) entries.Add("\"minimum\": " + FormatNum(f.Minimum.Value));
                if (f.ExclusiveMinimum.HasValue) entries.Add("\"exclusiveMinimum\": " + FormatNum(f.ExclusiveMinimum.Value));
                if (f.Maximum.HasValue) entries.Add("\"maximum\": " + FormatNum(f.Maximum.Value));
                if (f.DefaultValue != null) entries.Add("\"default\": " + FormatNum(Convert.ToDouble(f.DefaultValue, CultureInfo.InvariantCulture)));
            }
            sb.Append("{\n");
            for (int k = 0; k < entries.Count; k++)
            {
                sb.Append("                ").Append(entries[k]);
                sb.Append(k < entries.Count - 1 ? ",\n" : "\n");
            }
            sb.Append(trailingComma ? "              },\n" : "              }\n");
        }

        private static string FormatNum(double v)
        {
            if (Math.Floor(v) == v && Math.Abs(v) < 1e15)
                return ((long)v).ToString(CultureInfo.InvariantCulture);
            return v.ToString("G15", CultureInfo.InvariantCulture);
        }

        private static string QuoteJson(string s)
        {
            var sb = new StringBuilder(s.Length + 2);
            sb.Append('"');
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '\\') sb.Append("\\\\");
                else if (c == '"') sb.Append("\\\"");
                else if (c == '\n') sb.Append("\\n");
                else if (c == '\r') sb.Append("\\r");
                else if (c == '\t') sb.Append("\\t");
                else sb.Append(c);
            }
            sb.Append('"');
            return sb.ToString();
        }

        private static void AppendExtraObjectEntries(StringBuilder sb, string compactJsonObject, int baseIndent)
        {
            // Strip outer { and } and pretty-print inner key:value pairs at baseIndent
            var pretty = PrettyFormatJson(compactJsonObject, baseIndent - 2);
            int firstNl = pretty.IndexOf('\n');
            int lastNl = pretty.LastIndexOf('\n');
            if (firstNl >= 0 && lastNl > firstNl)
                sb.Append(pretty, firstNl + 1, lastNl - firstNl - 1);
        }

        private static void AppendPrettyJsonValue(StringBuilder sb, string compactJson, int baseIndent)
        {
            sb.Append(PrettyFormatJson(compactJson, baseIndent));
        }

        private static string PrettyFormatJson(string compactJson, int baseIndent)
        {
            var sb = new StringBuilder(compactJson.Length * 2);
            int indent = baseIndent;
            bool inString = false;
            for (int i = 0; i < compactJson.Length; i++)
            {
                char c = compactJson[i];
                if (inString)
                {
                    sb.Append(c);
                    if (c == '\\' && i + 1 < compactJson.Length) { sb.Append(compactJson[++i]); }
                    else if (c == '"') inString = false;
                    continue;
                }
                if (c == '"') { inString = true; sb.Append(c); }
                else if (c == '{' || c == '[')
                {
                    sb.Append(c);
                    if (i + 1 < compactJson.Length && (compactJson[i + 1] == '}' || compactJson[i + 1] == ']'))
                        continue;
                    indent += 2;
                    sb.Append('\n').Append(' ', indent);
                }
                else if (c == '}' || c == ']')
                {
                    if (i > 0 && (compactJson[i - 1] == '{' || compactJson[i - 1] == '['))
                    {
                        sb.Append(c);
                        continue;
                    }
                    indent -= 2;
                    sb.Append('\n').Append(' ', indent).Append(c);
                }
                else if (c == ',')
                {
                    sb.Append(",\n").Append(' ', indent);
                }
                else if (c == ':')
                {
                    sb.Append(": ");
                }
                else if (!char.IsWhiteSpace(c))
                {
                    sb.Append(c);
                }
            }
            return sb.ToString();
        }
    }
}

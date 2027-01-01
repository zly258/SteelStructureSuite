using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using System.Text;
#if NET8_0_OR_GREATER
using System.Text.Json.Serialization;
#endif
using SteelStructureSuite.Domain.Connection;
using SteelStructureSuite.Domain.Dsl;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Domain.Standards;
using SteelStructureSuite.Services.Catalog;

namespace SteelStructureSuite.Services.Dsl
{
    [DataContract]
    public sealed class DslCapabilityBoundDto
    {
        [DataMember(Name = "parameter")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("parameter")]
#endif
        public string Parameter { get; set; }

        [DataMember(Name = "min")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("min")]
#endif
        public double Min { get; set; }

        [DataMember(Name = "max")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("max")]
#endif
        public double Max { get; set; }

        [DataMember(Name = "unit")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("unit")]
#endif
        public string Unit { get; set; }

        [DataMember(Name = "basis")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("basis")]
#endif
        public string Basis { get; set; }
    }

    [DataContract]
    public sealed class DslCapabilityEntryDto
    {
        [DataMember(Name = "key")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("key")]
#endif
        public string Key { get; set; }

        [DataMember(Name = "kind")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("kind")]
#endif
        public string Kind { get; set; }

        [DataMember(Name = "enumName")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("enumName")]
#endif
        public string EnumName { get; set; }

        [DataMember(Name = "enumId")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("enumId")]
#endif
        public int EnumId { get; set; }

        [DataMember(Name = "displayName")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("displayName")]
#endif
        public string DisplayName { get; set; }

        [DataMember(Name = "category")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("category")]
#endif
        public string Category { get; set; }

        [DataMember(Name = "subGroup")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("subGroup")]
#endif
        public string SubGroup { get; set; }

        [DataMember(Name = "primaryStandard")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("primaryStandard")]
#endif
        public string PrimaryStandard { get; set; }

        [DataMember(Name = "hasCalculationEngine")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("hasCalculationEngine")]
#endif
        public bool HasCalculationEngine { get; set; }

        [DataMember(Name = "paramGroups")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("paramGroups")]
#endif
        public List<string> ParamGroups { get; set; } = new List<string>();

        [DataMember(Name = "bounds")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("bounds")]
#endif
        public List<DslCapabilityBoundDto> Bounds { get; set; } = new List<DslCapabilityBoundDto>();
    }

    [DataContract]
    public sealed class DslCapabilityIndexDto
    {
        [DataMember(Name = "dslVersion")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("dslVersion")]
#endif
        public string DslVersion { get; set; } = "1.0.0";

        [DataMember(Name = "suiteVersion")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("suiteVersion")]
#endif
        public string SuiteVersion { get; set; } = DslCapabilityCatalogExporter.ResolveSuiteVersion();

        [DataMember(Name = "structureCount")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("structureCount")]
#endif
        public int StructureCount { get; set; }

        [DataMember(Name = "connectionCount")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("connectionCount")]
#endif
        public int ConnectionCount { get; set; }

        [DataMember(Name = "sectionCount")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("sectionCount")]
#endif
        public int SectionCount { get; set; }

        [DataMember(Name = "boltCount")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("boltCount")]
#endif
        public int BoltCount { get; set; }

        // Explicit modeling primitives are not ParametricStructureType/ConnectionType entries.
        [DataMember(Name = "geometryOnlyStructureTypes")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("geometryOnlyStructureTypes")]
#endif
        public List<string> GeometryOnlyStructureTypes { get; set; } = new List<string>
            { DslProfileExtrusion.Type, DslProfileRevolution.Type, DslSphericalJoint.Type, DslSphericalCap.Type, DslEllipsoidalHead.Type, DslWeldedGrating.Type, DslCircularTubePath.Type, DslClippedSteelStock.Type };

        [DataMember(Name = "geometryOnlyConnectionTypes")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("geometryOnlyConnectionTypes")]
#endif
        public List<string> GeometryOnlyConnectionTypes { get; set; } = new List<string> { DslThroughBolt.Type };

        [DataMember(Name = "entries")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("entries")]
#endif
        public List<DslCapabilityEntryDto> Entries { get; set; } = new List<DslCapabilityEntryDto>();
    }

    [DataContract]
    public sealed class DslSectionCompactGroupDto
    {
        [DataMember(Name = "shapeType")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("shapeType")]
#endif
        public string ShapeType { get; set; }

        [DataMember(Name = "count")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("count")]
#endif
        public int Count { get; set; }

        [DataMember(Name = "designations")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("designations")]
#endif
        public List<string> Designations { get; set; } = new List<string>();
    }

    [DataContract]
    public sealed class DslSectionCatalogCompactDto
    {
        [DataMember(Name = "totalCount")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("totalCount")]
#endif
        public int TotalCount { get; set; }

        [DataMember(Name = "groups")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("groups")]
#endif
        public List<DslSectionCompactGroupDto> Groups { get; set; } = new List<DslSectionCompactGroupDto>();
    }

    [DataContract]
    public sealed class DslBoltCompactItemDto
    {
        [DataMember(Name = "designation")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("designation")]
#endif
        public string Designation { get; set; }

        [DataMember(Name = "standard")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("standard")]
#endif
        public string Standard { get; set; }

        [DataMember(Name = "boltKind")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("boltKind")]
#endif
        public string BoltKind { get; set; }

        [DataMember(Name = "diameterMm")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("diameterMm")]
#endif
        public int DiameterMm { get; set; }

        [DataMember(Name = "holeDiameterMm")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("holeDiameterMm")]
#endif
        public double HoleDiameterMm { get; set; }
    }

    [DataContract]
    public sealed class DslBoltCatalogCompactDto
    {
        [DataMember(Name = "totalCount")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("totalCount")]
#endif
        public int TotalCount { get; set; }

        [DataMember(Name = "bolts")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("bolts")]
#endif
        public List<DslBoltCompactItemDto> Bolts { get; set; } = new List<DslBoltCompactItemDto>();
    }

    public sealed class DslCatalogExportSummary
    {
        public string OutputDirectory { get; set; } = string.Empty;
        public string CapabilityIndexPath { get; set; } = string.Empty;
        public string SectionsCompactPath { get; set; } = string.Empty;
        public string BoltsCompactPath { get; set; } = string.Empty;
        public string DslSchemaPath { get; set; } = string.Empty;
        public string DslValidationContractPath { get; set; } = string.Empty;
        public int StructureCount { get; set; }
        public int ConnectionCount { get; set; }
        public int SectionCount { get; set; }
        public int BoltCount { get; set; }
    }

    /// <summary>
    /// AI 能力清单自动导出器：以 ComponentStandardRegistry、SectionCatalogService 与 BoltCatalogService 为单一事实来源（SSOT），
    /// 自动导出 capability-index.json、catalog-sections.compact.json、catalog-bolts.compact.json 与 dsl-v1.0.schema.json。
    /// </summary>
    public static class DslCapabilityCatalogExporter
    {
        public static DslCapabilityIndexDto BuildCapabilityIndex()
        {
            var sections = SectionCatalogService.GetAllSections();
            var bolts = BoltCatalogService.GetAll();
            var index = new DslCapabilityIndexDto
            {
                SectionCount = sections.Count,
                BoltCount = bolts.Count
            };

            foreach (var entry in ComponentStandardRegistry.AllEntries)
            {
                if (entry == null) continue;
                if (entry.StructureType.HasValue)
                {
                    var st = entry.StructureType.Value;
                    var dto = new DslCapabilityEntryDto
                    {
                        Key = entry.Key,
                        Kind = "structure",
                        EnumName = st.ToString(),
                        EnumId = (int)st,
                        DisplayName = entry.DisplayName,
                        Category = entry.Category,
                        SubGroup = entry.SubGroup,
                        PrimaryStandard = entry.PrimaryStandardCode ?? string.Empty,
                        HasCalculationEngine = entry.HasCalculationEngine,
                        ParamGroups = ResolveStructureParamGroups(st)
                    };
                    AppendBounds(entry, dto.Bounds);
                    index.Entries.Add(dto);
                    index.StructureCount++;
                }
                else if (entry.ConnectionType.HasValue)
                {
                    var ct = entry.ConnectionType.Value;
                    var dto = new DslCapabilityEntryDto
                    {
                        Key = entry.Key,
                        Kind = "connection",
                        EnumName = ct.ToString(),
                        EnumId = (int)ct,
                        DisplayName = entry.DisplayName,
                        Category = entry.Category,
                        SubGroup = entry.SubGroup,
                        PrimaryStandard = entry.PrimaryStandardCode ?? string.Empty,
                        HasCalculationEngine = entry.HasCalculationEngine,
                        ParamGroups = ResolveConnectionParamGroups(ct)
                    };
                    AppendBounds(entry, dto.Bounds);
                    index.Entries.Add(dto);
                    index.ConnectionCount++;
                }
            }

            return index;
        }

        public static DslSectionCatalogCompactDto BuildSectionsCompact()
        {
            var all = SectionCatalogService.GetAllSections();
            var dto = new DslSectionCatalogCompactDto { TotalCount = all.Count };
            foreach (var grp in all.GroupBy(s => s.Shape).OrderBy(g => g.Key.ToString(), StringComparer.Ordinal))
            {
                var names = grp.Select(s => s.Name).ToList();
                dto.Groups.Add(new DslSectionCompactGroupDto
                {
                    ShapeType = grp.Key.ToString(),
                    Count = names.Count,
                    Designations = names
                });
            }
            return dto;
        }

        public static DslBoltCatalogCompactDto BuildBoltsCompact()
        {
            var all = BoltCatalogService.GetAll();
            var dto = new DslBoltCatalogCompactDto { TotalCount = all.Count };
            for (int i = 0; i < all.Count; i++)
            {
                var b = all[i];
                dto.Bolts.Add(new DslBoltCompactItemDto
                {
                    Designation = b.Designation,
                    Standard = b.Standard,
                    BoltKind = b.BoltKind,
                    DiameterMm = b.DiameterMm,
                    HoleDiameterMm = b.HoleDiameterMm
                });
            }
            return dto;
        }

        public static string ExportIndexJson() => DslJsonCodec.SerializeObject(BuildCapabilityIndex());

        public static string ExportSectionsCompactJson() => DslJsonCodec.SerializeObject(BuildSectionsCompact());

        public static string ExportBoltsCompactJson() => DslJsonCodec.SerializeObject(BuildBoltsCompact());

        /// <summary>导出 C#/Python 共用的严格校验契约（字段白名单、禁用值、截面键绑定、几何阈值）。</summary>
        public static string ExportValidationContractJson()
            => DslJsonCodec.SerializeObject(DslValidationContract.Build());

        /// <summary>
        /// 动态生成 JSON Schema Draft 2020-12，其中 structureType 与 connectionType 的 enum 列表直接由源码枚举自动派生。
        /// </summary>
        public static string ExportDslSchemaJson()
        {
            var structNames = Enum.GetNames(typeof(ParametricStructureType));
            var connNames = Enum.GetNames(typeof(ConnectionType));

            var sb = new StringBuilder(8192);
            sb.AppendLine("{");
            sb.AppendLine("  \"$schema\": \"https://json-schema.org/draft/2020-12/schema\",");
            sb.AppendLine("  \"$id\": \"https://steelstructuresuite.local/schemas/dsl-v1.0.schema.json\",");
            sb.AppendLine("  \"title\": \"SteelStructureDSL v1.0\",");
            sb.AppendLine("  \"type\": \"object\",");
            sb.AppendLine("  \"required\": [\"dslVersion\"],");
            sb.AppendLine("  \"properties\": {");
            sb.AppendLine("    \"$schema\": { \"type\": \"string\" },");
            sb.AppendLine("    \"dslVersion\": { \"type\": \"string\", \"pattern\": \"^1\\\\.[0-9]+\\\\.[0-9]+$\" },");
            sb.AppendLine("    \"minSuiteVersion\": { \"type\": \"string\" },");
            sb.AppendLine("    \"metadata\": { \"type\": \"object\" },");
            sb.AppendLine("    \"validationPolicy\": {");
            sb.AppendLine("      \"type\": \"object\",");
            sb.AppendLine("      \"properties\": {");
            sb.AppendLine("        \"mode\": { \"type\": \"string\", \"enum\": [\"strict\", \"warn\"] },");
            sb.AppendLine("        \"enforceConstructionBounds\": { \"type\": \"boolean\" },");
            sb.AppendLine("        \"enforceEngineeringReview\": { \"type\": \"boolean\" },");
            sb.AppendLine("        \"allowSectionFallback\": { \"type\": \"boolean\" }");
            sb.AppendLine("      }");
            sb.AppendLine("    },");
            sb.AppendLine("    \"axisGrids\": { \"type\": \"array\", \"items\": { \"type\": \"object\", \"required\": [\"id\"] } },");
            sb.AppendLine("    \"gridModelings\": { \"type\": \"array\", \"items\": { \"type\": \"object\", \"required\": [\"id\", \"gridId\", \"kind\"] } },");
            sb.AppendLine("    \"structures\": {");
            sb.AppendLine("      \"type\": \"array\",");
            sb.AppendLine("      \"items\": {");
            sb.AppendLine("        \"type\": \"object\",");
            sb.AppendLine("        \"required\": [\"id\", \"structureType\"],");
            sb.AppendLine("        \"properties\": {");
            sb.AppendLine("          \"id\": { \"type\": \"string\", \"minLength\": 1 },");
            sb.Append("          \"structureType\": { \"type\": \"string\", \"enum\": [");
            AppendJsonStringArray(sb, structNames.Concat(new[] { DslProfileExtrusion.Type, DslProfileRevolution.Type, DslSphericalJoint.Type, DslSphericalCap.Type, DslEllipsoidalHead.Type, DslWeldedGrating.Type, DslCircularTubePath.Type, DslClippedSteelStock.Type }).ToArray());
            sb.AppendLine("] },");
            sb.AppendLine("          \"trimToHost\": {\"type\":\"array\",\"maxItems\":64,\"uniqueItems\":true,\"items\":{\"type\":\"string\",\"minLength\":1}},");
            sb.AppendLine("          \"hostConstraint\": {\"type\":\"object\",\"additionalProperties\":false,\"required\":[\"hostId\",\"side\"],\"properties\":{\"hostId\":{\"type\":\"string\",\"minLength\":1},\"side\":{\"type\":\"string\",\"enum\":[\"inner\",\"outer\"]},\"clearanceMm\":{\"type\":\"number\",\"minimum\":0,\"maximum\":1000}}},");
            sb.AppendLine("          \"pattern\": {\"type\":\"object\",\"additionalProperties\":false,\"required\":[\"type\"],\"properties\":{\"type\":{\"type\":\"string\",\"enum\":[\"polarArray\",\"linearArray\",\"mirror\"]},\"axisOrigin\":{\"type\":\"array\",\"items\":{\"type\":\"number\"},\"minItems\":3,\"maxItems\":3},\"axis\":{\"type\":\"array\",\"items\":{\"type\":\"number\"},\"minItems\":3,\"maxItems\":3},\"count\":{\"type\":\"integer\",\"minimum\":2,\"maximum\":512},\"totalAngleDeg\":{\"type\":\"number\"},\"stepAngleDeg\":{\"type\":\"number\"},\"direction\":{\"type\":\"array\",\"items\":{\"type\":\"number\"},\"minItems\":3,\"maxItems\":3},\"spacingMm\":{\"type\":\"number\",\"exclusiveMinimum\":0},\"planePoint\":{\"type\":\"array\",\"items\":{\"type\":\"number\"},\"minItems\":3,\"maxItems\":3},\"planeNormal\":{\"type\":\"array\",\"items\":{\"type\":\"number\"},\"minItems\":3,\"maxItems\":3},\"keepSource\":{\"type\":\"boolean\"}}},");
            sb.AppendLine("          \"ellipsoidalHead\": {\"type\":\"object\",\"additionalProperties\":false,\"required\":[\"outerDiameterMm\",\"riseMm\",\"wallThicknessMm\",\"axis\",\"role\"],\"properties\":{\"outerDiameterMm\":{\"type\":\"number\",\"minimum\":10,\"maximum\":20000},\"riseMm\":{\"type\":\"number\",\"minimum\":1,\"maximum\":10000},\"wallThicknessMm\":{\"type\":\"number\",\"minimum\":0.2},\"straightFlangeMm\":{\"type\":\"number\",\"minimum\":0,\"maximum\":5000},\"axis\":{\"type\":\"array\",\"items\":{\"type\":\"number\"},\"minItems\":3,\"maxItems\":3},\"role\":{\"type\":\"string\",\"minLength\":1},\"sourceId\":{\"type\":\"string\"}}},");
            sb.AppendLine("          \"sphericalCap\": {\"type\":\"object\",\"additionalProperties\":false,\"required\":[\"baseDiameterMm\",\"riseMm\",\"wallThicknessMm\",\"axis\",\"role\"],\"properties\":{\"baseDiameterMm\":{\"type\":\"number\",\"minimum\":4,\"maximum\":100000},\"riseMm\":{\"type\":\"number\",\"minimum\":0.5},\"wallThicknessMm\":{\"type\":\"number\",\"minimum\":0.2},\"axis\":{\"type\":\"array\",\"items\":{\"type\":\"number\"},\"minItems\":3,\"maxItems\":3},\"role\":{\"type\":\"string\",\"minLength\":1}}},");
            sb.AppendLine("          \"sphericalJoint\": {\"type\":\"object\",\"additionalProperties\":false,\"required\":[\"outerDiameterMm\",\"wallThicknessMm\",\"boreDiameterMm\",\"boreAxis\",\"role\"],\"properties\":{\"outerDiameterMm\":{\"type\":\"number\",\"minimum\":10,\"maximum\":2000},\"wallThicknessMm\":{\"type\":\"number\",\"minimum\":0},\"boreDiameterMm\":{\"type\":\"number\",\"exclusiveMinimum\":0},\"boreAxis\":{\"type\":\"array\",\"items\":{\"type\":\"number\"},\"minItems\":3,\"maxItems\":3},\"role\":{\"type\":\"string\",\"minLength\":1},\"sourceId\":{\"type\":\"string\"}}},");
            sb.AppendLine("          \"clippedSteelStock\": {\"type\":\"object\",\"additionalProperties\":false,\"required\":[\"section\",\"spanMm\",\"deltaZMm\",\"sectionRollDeg\",\"memberMachining\",\"clipPlanes\",\"role\"],\"properties\":{\"section\":{\"type\":\"string\",\"minLength\":1},\"spanMm\":{\"type\":\"number\",\"minimum\":50,\"maximum\":1000000.0},\"deltaZMm\":{\"type\":\"number\",\"minimum\":-1000000.0,\"maximum\":1000000.0},\"sectionRollDeg\":{\"type\":\"number\",\"minimum\":-360,\"maximum\":360},\"memberMachining\":{\"type\":\"string\",\"maxLength\":16384},\"clipPlanes\":{\"type\":\"array\",\"maxItems\":8,\"items\":{\"type\":\"object\",\"additionalProperties\":false,\"required\":[\"point\",\"normal\"],\"properties\":{\"point\":{\"type\":\"array\",\"minItems\":3,\"maxItems\":3,\"items\":{\"type\":\"number\"}},\"normal\":{\"type\":\"array\",\"minItems\":3,\"maxItems\":3,\"items\":{\"type\":\"number\"}}}},\"minItems\":1},\"role\":{\"type\":\"string\",\"minLength\":1}}},");
            sb.AppendLine("          \"circularTubePath\": {\"type\":\"object\",\"additionalProperties\":false,\"required\":[\"axisX\",\"axisY\",\"outerDiameterMm\",\"wallThicknessMm\",\"startCapMm\",\"endCapMm\",\"role\"],\"oneOf\":[{\"required\":[\"points\",\"cornerRadiiMm\"],\"not\":{\"anyOf\":[{\"required\":[\"helixRadiusMm\"]},{\"required\":[\"helixRiseMm\"]},{\"required\":[\"helixSweepDeg\"]}]}},{\"required\":[\"helixRadiusMm\",\"helixRiseMm\",\"helixSweepDeg\"],\"not\":{\"anyOf\":[{\"required\":[\"points\"]},{\"required\":[\"cornerRadiiMm\"]}]}}],\"properties\":{\"helixRadiusMm\":{\"type\":\"number\",\"exclusiveMinimum\":0},\"helixRiseMm\":{\"type\":\"number\",\"minimum\":1},\"helixSweepDeg\":{\"type\":\"number\",\"minimum\":-1080,\"maximum\":1080},\"axisX\":{\"type\":\"array\",\"minItems\":3,\"maxItems\":3,\"items\":{\"type\":\"number\"}},\"axisY\":{\"type\":\"array\",\"minItems\":3,\"maxItems\":3,\"items\":{\"type\":\"number\"}},\"points\":{\"type\":\"array\",\"minItems\":2,\"maxItems\":64,\"items\":{\"type\":\"array\",\"minItems\":2,\"maxItems\":2,\"items\":{\"type\":\"number\"}}},\"cornerRadiiMm\":{\"type\":\"array\",\"minItems\":0,\"maxItems\":62,\"items\":{\"type\":\"number\",\"exclusiveMinimum\":0}},\"outerDiameterMm\":{\"type\":\"number\",\"minimum\":2,\"maximum\":2000},\"wallThicknessMm\":{\"type\":\"number\",\"minimum\":0.1},\"startCapMm\":{\"type\":\"number\",\"minimum\":0},\"endCapMm\":{\"type\":\"number\",\"minimum\":0},\"role\":{\"type\":\"string\",\"minLength\":1}}},");
            sb.AppendLine("          \"profileExtrusion\": {\"type\":\"object\",\"additionalProperties\":false,\"required\":[\"profile\",\"axisX\",\"axisY\",\"direction\",\"lengthMm\",\"role\"],\"properties\":{\"profile\":{\"type\":\"array\",\"minItems\":3,\"maxItems\":128,\"items\":{\"type\":\"array\",\"minItems\":2,\"maxItems\":2,\"items\":{\"type\":\"number\"}}},\"axisX\":{\"type\":\"array\",\"minItems\":3,\"maxItems\":3,\"items\":{\"type\":\"number\"}},\"axisY\":{\"type\":\"array\",\"minItems\":3,\"maxItems\":3,\"items\":{\"type\":\"number\"}},\"direction\":{\"type\":\"array\",\"minItems\":3,\"maxItems\":3,\"items\":{\"type\":\"number\"}},\"lengthMm\":{\"type\":\"number\",\"exclusiveMinimum\":0,\"maximum\":1000000.0},\"role\":{\"type\":\"string\",\"minLength\":1},\"sourceId\":{\"type\":\"string\"},\"profileBulges\":{\"type\":\"array\",\"minItems\":3,\"maxItems\":128,\"items\":{\"type\":\"number\",\"minimum\":-1,\"maximum\":1}},\"holes\":{\"type\":\"array\",\"maxItems\":128,\"items\":{\"type\":\"array\",\"minItems\":3,\"maxItems\":3,\"items\":{\"type\":\"number\"}}},\"clipPlanes\":{\"type\":\"array\",\"maxItems\":8,\"items\":{\"type\":\"object\",\"additionalProperties\":false,\"required\":[\"point\",\"normal\"],\"properties\":{\"point\":{\"type\":\"array\",\"minItems\":3,\"maxItems\":3,\"items\":{\"type\":\"number\"}},\"normal\":{\"type\":\"array\",\"minItems\":3,\"maxItems\":3,\"items\":{\"type\":\"number\"}}}}},\"transverseBores\":{\"type\":\"array\",\"maxItems\":128,\"items\":{\"type\":\"object\",\"additionalProperties\":false,\"required\":[\"center\",\"axis\",\"diameterMm\",\"depthMm\",\"expectedRemovedVolumeMm3\"],\"properties\":{\"center\":{\"type\":\"array\",\"minItems\":3,\"maxItems\":3,\"items\":{\"type\":\"number\"}},\"axis\":{\"type\":\"array\",\"minItems\":3,\"maxItems\":3,\"items\":{\"type\":\"number\"}},\"diameterMm\":{\"type\":\"number\",\"minimum\":0.1,\"maximum\":200},\"depthMm\":{\"type\":\"number\",\"minimum\":0.5,\"maximum\":100},\"expectedRemovedVolumeMm3\":{\"type\":\"number\",\"exclusiveMinimum\":0}}}},\"trimAgainst\":{\"type\":\"array\",\"maxItems\":64,\"uniqueItems\":true,\"items\":{\"type\":\"string\",\"minLength\":1}},\"trimTubeOuterEnvelopeAgainst\":{\"type\":\"array\",\"maxItems\":64,\"uniqueItems\":true,\"items\":{\"type\":\"string\",\"minLength\":1}},\"sphereFitAgainst\":{\"type\":\"array\",\"maxItems\":2,\"uniqueItems\":true,\"items\":{\"type\":\"string\",\"minLength\":1}}}},");
            sb.AppendLine("          \"weldedGratingPanel\": {\"type\":\"object\",\"additionalProperties\":false,\"required\":[\"role\",\"lengthMm\",\"widthMm\",\"bearingDepthMm\",\"bearingThicknessMm\",\"bearingPitchMm\",\"crossbarShape\",\"crossbarPitchMm\",\"bandThicknessMm\"],\"properties\":{\"lengthMm\":{\"type\":\"number\",\"exclusiveMinimum\":0},\"widthMm\":{\"type\":\"number\",\"exclusiveMinimum\":0},\"bearingDepthMm\":{\"type\":\"number\",\"exclusiveMinimum\":0},\"bearingThicknessMm\":{\"type\":\"number\",\"exclusiveMinimum\":0},\"noseProjectionMm\":{\"type\":\"number\",\"exclusiveMinimum\":0},\"noseThicknessMm\":{\"type\":\"number\",\"exclusiveMinimum\":0},\"bearingCount\":{\"type\":\"integer\",\"minimum\":1,\"maximum\":512},\"crossbarCount\":{\"type\":\"integer\",\"minimum\":1,\"maximum\":512},\"bearingPitchMm\":{\"type\":\"number\",\"exclusiveMinimum\":0},\"crossbarDiameterMm\":{\"type\":\"number\",\"exclusiveMinimum\":0},\"crossbarDepthMm\":{\"type\":\"number\",\"exclusiveMinimum\":0},\"crossbarThicknessMm\":{\"type\":\"number\",\"exclusiveMinimum\":0},\"crossbarPitchMm\":{\"type\":\"number\",\"exclusiveMinimum\":0},\"bandThicknessMm\":{\"type\":\"number\",\"exclusiveMinimum\":0},\"role\":{\"type\":\"string\",\"minLength\":1},\"crossbarShape\":{\"enum\":[\"Round\",\"Flat\"]}},\"oneOf\":[{\"properties\":{\"crossbarShape\":{\"const\":\"Round\"}},\"required\":[\"crossbarDiameterMm\"],\"not\":{\"anyOf\":[{\"required\":[\"crossbarDepthMm\"]},{\"required\":[\"crossbarThicknessMm\"]}]}},{\"properties\":{\"crossbarShape\":{\"const\":\"Flat\"}},\"required\":[\"crossbarDepthMm\",\"crossbarThicknessMm\"],\"not\":{\"required\":[\"crossbarDiameterMm\"]}}]},");
            sb.AppendLine("          \"profileRevolution\": {\"type\":\"object\",\"additionalProperties\":false,\"required\":[\"axis\",\"radialDirection\",\"radiusMm\",\"sweepDeg\",\"role\"],\"properties\":{\"axis\":{\"type\":\"array\",\"minItems\":3,\"maxItems\":3,\"items\":{\"type\":\"number\"}},\"radialDirection\":{\"type\":\"array\",\"minItems\":3,\"maxItems\":3,\"items\":{\"type\":\"number\"}},\"radiusMm\":{\"type\":\"number\",\"exclusiveMinimum\":0,\"maximum\":10000000},\"sweepDeg\":{\"type\":\"number\",\"minimum\":-1080,\"maximum\":1080},\"allowAxisTouch\":{\"type\":\"boolean\"},\"helixRiseMm\":{\"type\":\"number\",\"minimum\":-1000000,\"maximum\":1000000},\"curveSegments\":{\"type\":\"array\",\"items\":{\"type\":\"object\"}},\"role\":{\"type\":\"string\"},\"sourceId\":{\"type\":\"string\"},\"profile\":{\"type\":\"array\",\"minItems\":3,\"maxItems\":128,\"items\":{\"type\":\"array\",\"minItems\":2,\"maxItems\":2,\"items\":{\"type\":\"number\"}}},\"circularTube\":{\"type\":\"object\",\"additionalProperties\":false,\"required\":[\"outerDiameterMm\",\"wallThicknessMm\"],\"properties\":{\"outerDiameterMm\":{\"type\":\"number\",\"exclusiveMinimum\":0},\"wallThicknessMm\":{\"type\":\"number\",\"exclusiveMinimum\":0}}}},\"oneOf\":[{\"required\":[\"profile\"],\"not\":{\"required\":[\"circularTube\"]}},{\"required\":[\"circularTube\"],\"not\":{\"required\":[\"profile\"]}}]},");
            sb.AppendLine("          \"sections\": {\"type\":\"object\",\"description\":\"Exact catalogue designations, including explicit tapered channels ISMC125 and ISMC150.\",\"additionalProperties\":{\"type\":\"string\"}},");
            sb.AppendLine("          \"options\": {");
            sb.AppendLine("            \"type\": \"object\",");
            sb.AppendLine("            \"properties\": {");
            sb.AppendLine("              \"sectionAlign\": { \"type\": \"string\" },");
            sb.AppendLine("              \"sectionOrientation\": { \"type\": \"string\" },");
            sb.AppendLine("              \"sectionRollDeg\": { \"type\": \"number\", \"minimum\": -360, \"maximum\": 360 },");
            sb.AppendLine("              \"memberTaperEndDiameterMm\": { \"type\": \"number\", \"exclusiveMinimum\": 0, \"maximum\": 100000 },");
            sb.AppendLine("              \"memberMachining\": { \"type\": \"string\", \"maxLength\": 16384, \"description\": \"Explicit H/S/R/N stock-leaf records or F,Start/End,hostOD,cx,cy,cz,dx,dy,dz circular branch fishmouth records in branch-local H/B/Z frame; max one per end, no mixed machining families. A verified single centered F may coexist with an ordinary cut at the opposite end.\" },");
            sb.AppendLine("              \"planAlign\": { \"type\": \"string\" },");
            sb.Append("              \"baseType\": { \"type\": \"string\", \"enum\": [");
            AppendJsonStringArray(sb, Enum.GetNames(typeof(ColumnBaseType)));
            sb.AppendLine("] },");
            sb.Append("              \"stairLayout\": { \"type\": \"string\", \"enum\": [");
            AppendJsonStringArray(sb, Enum.GetNames(typeof(StairLayoutMode)));
            sb.AppendLine("] },");
            sb.Append("              \"supportRoot\": { \"type\": \"string\", \"enum\": [");
            AppendJsonStringArray(sb, Enum.GetNames(typeof(SupportRootType)));
            sb.AppendLine("] },");
            sb.Append("              \"pipeClamp\": { \"type\": \"string\", \"enum\": [");
            AppendJsonStringArray(sb, Enum.GetNames(typeof(PipeClampType)));
            sb.AppendLine("] },");
            sb.AppendLine("              \"pipeNominalDia\": { \"type\": \"number\", \"minimum\": 15, \"maximum\": 2000 },");
            sb.AppendLine("              \"pipeCount\": { \"type\": \"integer\", \"minimum\": 1, \"maximum\": 12 },");
            sb.AppendLine("              \"zoneBaysXText\": { \"type\": \"string\" },");
            sb.AppendLine("              \"zoneBaysYText\": { \"type\": \"string\" },");
            sb.AppendLine("              \"rackTierCount\": { \"type\": \"integer\", \"minimum\": 0, \"maximum\": 6 },");
            sb.AppendLine("              \"rackBaySpacingsText\": { \"type\": \"string\" },");
            sb.Append("              \"rackBraceMode\": { \"type\": \"string\", \"enum\": [");
            AppendJsonStringArray(sb, Enum.GetNames(typeof(RackBraceMode)));
            sb.AppendLine("] },");
            sb.AppendLine("              \"pipeSpecsText\": { \"type\": \"string\" },");
            sb.AppendLine("              \"pipeSpacingsText\": { \"type\": \"string\" },");
            sb.AppendLine("              \"endPointOffsetZ\": { \"type\": \"number\" },");
            sb.AppendLine("              \"startCutYawDeg\": { \"type\": \"number\", \"minimum\": -60, \"maximum\": 60 },");
            sb.AppendLine("              \"startCutPitchDeg\": { \"type\": \"number\", \"minimum\": -60, \"maximum\": 60 },");
            sb.AppendLine("              \"endCutYawDeg\": { \"type\": \"number\", \"minimum\": -60, \"maximum\": 60 },");
            sb.AppendLine("              \"endCutPitchDeg\": { \"type\": \"number\", \"minimum\": -60, \"maximum\": 60 },");
            sb.AppendLine("              \"supportInverted\": { \"type\": \"boolean\" },");
            sb.AppendLine("              \"skipStartPost\": { \"type\": \"boolean\" },");
            sb.AppendLine("              \"stairTurnLeft\": { \"type\": \"boolean\" },");
            sb.AppendLine("              \"spiralStepCount\": {\"type\": \"integer\", \"minimum\": 0, \"maximum\": 2000},");
            sb.AppendLine("              \"spiralTreadMode\": {\"type\": \"string\", \"enum\": [\"FoldedPlate\", \"WeldedAngle\"]},");
            sb.AppendLine("              \"spiralTreadDepth\": {\"type\": \"number\", \"exclusiveMinimum\": 0},");
            sb.AppendLine("              \"spiralTreadThickness\": {\"type\": \"number\", \"exclusiveMinimum\": 0},");
            sb.AppendLine("              \"spiralTreadLipHeight\": {\"type\": \"number\", \"exclusiveMinimum\": 0},");
            sb.AppendLine("              \"spiralAngleLeg\": {\"type\": \"number\", \"exclusiveMinimum\": 0},");
            sb.AppendLine("              \"spiralAngleThickness\": {\"type\": \"number\", \"exclusiveMinimum\": 0},");
            sb.AppendLine("              \"stairWellGap\": { \"type\": \"number\", \"minimum\": 0, \"maximum\": 2000 },");
            sb.Append("              \"plateShapeMode\": { \"type\": \"string\", \"enum\": [");
            AppendJsonStringArray(sb, Enum.GetNames(typeof(SteelPlateShapeMode)));
            sb.AppendLine("] },");
            sb.Append("              \"plateOrientation\": { \"type\": \"string\", \"enum\": [");
            AppendJsonStringArray(sb, Enum.GetNames(typeof(SteelPlateOrientation)));
            sb.AppendLine("] },");
            sb.Append("              \"plateSurfaceType\": { \"type\": \"string\", \"enum\": [");
            AppendJsonStringArray(sb, Enum.GetNames(typeof(SteelPlateSurfaceType)));
            sb.AppendLine("] },");
            sb.AppendLine("              \"plateContourSerialized\": { \"type\": \"string\", \"description\": \"Exact compact contour; Polygon supports line/circular A:cx,cy,r,startDeg,sweepDeg edges and C/R/S/M or G/J hole groups (bounded expanded holes). B90 is a strict single 90-degree bend with radius, three rotation angles, two wings and optional holes (max 250 characters).\" },");
            sb.AppendLine("              \"plateBoltEnabled\": { \"type\": \"boolean\" },");
            sb.AppendLine("              \"plateBoltRows\": { \"type\": \"integer\", \"minimum\": 1, \"maximum\": 20 },");
            sb.AppendLine("              \"plateBoltColumns\": { \"type\": \"integer\", \"minimum\": 1, \"maximum\": 20 },");
            sb.AppendLine("              \"plateBoltDiameter\": { \"type\": \"number\", \"minimum\": 6, \"maximum\": 64 },");
            sb.AppendLine("              \"plateBoltLength\": { \"type\": \"number\" },");
            sb.AppendLine("              \"plateBoltDesignation\": { \"type\": \"string\" },");
            sb.AppendLine("              \"plateBoltGrade\": { \"type\": \"string\" },");
            sb.AppendLine("              \"plateBoltEdgeMargin\": { \"type\": \"number\" },");
            sb.AppendLine("              \"basePlateThickness\": { \"type\": \"number\", \"minimum\": 6, \"maximum\": 100 },");
            sb.AppendLine("              \"basePlateMargin\": { \"type\": \"number\" },");
            sb.AppendLine("              \"baseStiffenerHeight\": { \"type\": \"number\" },");
            sb.AppendLine("              \"anchorBoltDia\": { \"type\": \"number\", \"minimum\": 12, \"maximum\": 64 },");
            sb.AppendLine("              \"anchorBoltCount\": { \"type\": \"integer\", \"minimum\": 2, \"maximum\": 16 },");
            sb.AppendLine("              \"pedestalWidth\": { \"type\": \"number\" },");
            sb.AppendLine("              \"pedestalLength\": { \"type\": \"number\" },");
            sb.AppendLine("              \"pedestalDepth\": { \"type\": \"number\" },");
            sb.AppendLine("              \"plateBottomWidth\": { \"type\": \"number\" },");
            sb.AppendLine("              \"plateBottomLength\": { \"type\": \"number\" },");
            sb.AppendLine("              \"plateWeirNotchWidth\": { \"type\": \"number\" },");
            sb.AppendLine("              \"plateWeirNotchDepth\": { \"type\": \"number\" },");
            sb.AppendLine("              \"plateWeirNotchCount\": { \"type\": \"integer\", \"minimum\": 1 }");
            sb.AppendLine("            }");
            sb.AppendLine("          }");
            sb.AppendLine("        }");
            sb.AppendLine("      }");
            sb.AppendLine("    },");
            sb.AppendLine("    \"connections\": {");
            sb.AppendLine("      \"type\": \"array\",");
            sb.AppendLine("      \"items\": {");
            sb.AppendLine("        \"type\": \"object\",");
            sb.AppendLine("        \"required\": [\"id\", \"connectionType\"],");
            sb.AppendLine("        \"allOf\": [{");
            sb.AppendLine("          \"if\": { \"properties\": { \"connectionType\": { \"const\": \"ThroughBolt\" } } },");
            sb.AppendLine("          \"then\": {");
            sb.AppendLine("            \"required\": [\"placement\", \"members\", \"detailing\"],");
            sb.AppendLine("            \"properties\": {");
            sb.AppendLine("              \"placement\": { \"type\": \"object\", \"additionalProperties\": false, \"required\": [\"mode\", \"origin\"], \"properties\": { \"mode\": { \"const\": \"world\" }, \"origin\": { \"type\": \"array\", \"minItems\": 3, \"maxItems\": 3, \"items\": { \"type\": \"number\" } }, \"rotationDeg\": { \"const\": 0 } } },");
            sb.AppendLine("              \"members\": { \"type\": \"object\", \"additionalProperties\": false, \"required\": [\"mainRef\", \"secondaryRef\"], \"properties\": { \"mainRef\": { \"type\": \"string\", \"minLength\": 1 }, \"secondaryRef\": { \"type\": \"string\", \"minLength\": 1 } } },");
            sb.AppendLine("              \"detailing\": { \"type\": \"object\", \"additionalProperties\": false, \"required\": [\"boltDesignation\", \"boltLengthMm\", \"washerBoreMm\", \"nutAcrossFlatsMm\"], \"properties\": { \"boltDesignation\": { \"type\": \"string\", \"minLength\": 1 }, \"boltLengthMm\": { \"type\": \"number\", \"exclusiveMinimum\": 0, \"maximum\": 1000 }, \"washerBoreMm\": { \"type\": \"number\", \"exclusiveMinimum\": 0 }, \"nutAcrossFlatsMm\": { \"type\": \"number\", \"exclusiveMinimum\": 0 } } }");
            sb.AppendLine("            },");
            sb.AppendLine("            \"not\": { \"anyOf\": [{ \"required\": [\"loads\"] }, { \"required\": [\"frame\"] }] }");
            sb.AppendLine("          }");
            sb.AppendLine("        }],");
            sb.AppendLine("        \"properties\": {");
            sb.AppendLine("          \"id\": { \"type\": \"string\", \"minLength\": 1 },");
            sb.Append("          \"connectionType\": { \"type\": \"string\", \"enum\": [");
            AppendJsonStringArray(sb, connNames.Concat(new[]{DslThroughBolt.Type}).ToArray());
            sb.AppendLine("] }");
            sb.AppendLine("        }");
            sb.AppendLine("      }");
            sb.AppendLine("    },");
            sb.AppendLine("    \"assemblyGroups\": { \"type\": \"array\", \"items\": { \"type\": \"object\", \"required\": [\"groupName\", \"memberRefs\"] } }");
            sb.AppendLine("  }");
            sb.AppendLine("}");
            return sb.ToString();
        }

        /// <summary>从当前程序集读取套件版本号（去掉 +commitHash 元数据），作为唯一版本号来源。</summary>
        public static string ResolveSuiteVersion()
        {
            var asm = typeof(DslCapabilityCatalogExporter).Assembly;
            var infoAttr = asm.GetCustomAttribute<AssemblyInformationalVersionAttribute>();
            if (infoAttr != null && !string.IsNullOrWhiteSpace(infoAttr.InformationalVersion))
            {
                string raw = infoAttr.InformationalVersion.Trim();
                int plusIdx = raw.IndexOf('+');
                if (plusIdx > 0) raw = raw.Substring(0, plusIdx).Trim();
                if (!string.IsNullOrWhiteSpace(raw)) return raw;
            }

            Version ver = asm.GetName().Version;
            if (ver != null)
            {
                return ver.Build >= 0
                    ? $"{ver.Major}.{ver.Minor}.{ver.Build}"
                    : $"{ver.Major}.{ver.Minor}.0";
            }

            return "2.6.3";
        }

        public static DslCatalogExportSummary ExportAllToDirectory(string outputDir)
        {
            if (string.IsNullOrWhiteSpace(outputDir))
                throw new ArgumentException("导出目录不能为空。", nameof(outputDir));

            if (!Directory.Exists(outputDir))
                Directory.CreateDirectory(outputDir);

            var index = BuildCapabilityIndex();
            var sections = BuildSectionsCompact();
            var bolts = BuildBoltsCompact();

            string indexPath = Path.Combine(outputDir, "capability-index.json");
            string sectionsPath = Path.Combine(outputDir, "catalog-sections.compact.json");
            string boltsPath = Path.Combine(outputDir, "catalog-bolts.compact.json");
            string schemaPath = Path.Combine(outputDir, "dsl-v1.0.schema.json");
            string contractPath = Path.Combine(outputDir, "dsl-validation-contract.json");

            var utf8NoBom = new UTF8Encoding(false);
            File.WriteAllText(indexPath, DslJsonCodec.SerializeObject(index), utf8NoBom);
            File.WriteAllText(sectionsPath, DslJsonCodec.SerializeObject(sections), utf8NoBom);
            File.WriteAllText(boltsPath, DslJsonCodec.SerializeObject(bolts), utf8NoBom);
            File.WriteAllText(schemaPath, ExportDslSchemaJson(), utf8NoBom);
            File.WriteAllText(contractPath, ExportValidationContractJson(), utf8NoBom);

            return new DslCatalogExportSummary
            {
                OutputDirectory = outputDir,
                CapabilityIndexPath = indexPath,
                SectionsCompactPath = sectionsPath,
                BoltsCompactPath = boltsPath,
                DslSchemaPath = schemaPath,
                DslValidationContractPath = contractPath,
                StructureCount = index.StructureCount,
                ConnectionCount = index.ConnectionCount,
                SectionCount = sections.TotalCount,
                BoltCount = bolts.TotalCount
            };
        }

        private static void AppendBounds(StandardCatalogEntry entry, List<DslCapabilityBoundDto> target)
        {
            if (entry.ConstructionBounds == null) return;
            for (int i = 0; i < entry.ConstructionBounds.Count; i++)
            {
                var b = entry.ConstructionBounds[i];
                if (b == null) continue;
                target.Add(new DslCapabilityBoundDto
                {
                    Parameter = b.Parameter,
                    Min = b.Min,
                    Max = b.Max,
                    Unit = b.Unit ?? string.Empty,
                    Basis = b.Basis ?? string.Empty
                });
            }
        }

        private static List<string> ResolveStructureParamGroups(ParametricStructureType type)
        {
            var groups = new List<string> { "Core" };
            if (DslIrCompiler.IsZoneAssemblyType(type)) groups.Add("ZoneAssembly");
            if (type == ParametricStructureType.SteelPlate) groups.Add("SteelPlate");
            if (type == ParametricStructureType.StairAssembly || type == ParametricStructureType.StraightStair || type == ParametricStructureType.SpiralStair)
                groups.Add("Stair");
            if ((int)type >= (int)ParametricStructureType.PipeCantileverSupport && (int)type <= (int)ParametricStructureType.PipeSwayBraceSnubber)
                groups.Add("PipeSupport");
            if ((int)type >= (int)ParametricStructureType.SpaceGridTruss)
                groups.Add("EngineeringLoad");
            return groups;
        }

        private static List<string> ResolveConnectionParamGroups(ConnectionType type)
        {
            var groups = new List<string> { "ConnectionCore", "Loads" };
            switch (type)
            {
                case ConnectionType.TubularKKJointWelded:
                    groups.Add("TubularKK");
                    break;
                case ConnectionType.TubularKTJointWelded:
                case ConnectionType.TubularYXJointWelded:
                case ConnectionType.RhsDirectWeldedJoint:
                    groups.Add("TubularJoint");
                    break;
                case ConnectionType.CastSteelMultiLegJoint:
                    groups.Add("CastSteelHub");
                    break;
                case ConnectionType.ViscousDamperDoubleEarPlate:
                    groups.Add("DamperEar");
                    break;
                case ConnectionType.OrthotropicDeckURibDiaphragmCutout:
                    groups.Add("URibCutout");
                    break;
                case ConnectionType.XBraceCrossingGussetNode:
                    groups.Add("XBraceCrossing");
                    break;
                default:
                    groups.Add("BoltedWeldedPlate");
                    break;
            }
            return groups;
        }

        private static void AppendJsonStringArray(StringBuilder sb, string[] items)
        {
            for (int i = 0; i < items.Length; i++)
            {
                if (i > 0) sb.Append(", ");
                sb.Append('"').Append(items[i]).Append('"');
            }
        }
    }
}

using System;
using System.Collections.Generic;
using System.Runtime.Serialization;
#if NET8_0_OR_GREATER
using System.Text.Json.Serialization;
#endif

namespace SteelStructureSuite.Domain.Dsl
{
    /// <summary>
    /// C# 与 Python（Skills selfcheck / workbench）共用的 DSL 严格校验契约。
    /// 由 DslCapabilityCatalogExporter 导出为 dsl-validation-contract.json，Python 侧只读契约不再手写第二份规则。
    /// </summary>
    [DataContract]
    public sealed class DslValidationContractDto
    {
        [DataMember(Name = "contractVersion")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("contractVersion")]
#endif
        public string ContractVersion { get; set; } = "1.0.0";

        [DataMember(Name = "schemaFile")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("schemaFile")]
#endif
        public string SchemaFile { get; set; } = "dsl-v1.0.schema.json";

        [DataMember(Name = "allowedKeys")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("allowedKeys")]
#endif
        public Dictionary<string, List<string>> AllowedKeys { get; set; } = new Dictionary<string, List<string>>();

        [DataMember(Name = "explicitStructureTypes")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("explicitStructureTypes")]
#endif
        public Dictionary<string, string> ExplicitStructureTypes { get; set; } = new Dictionary<string, string>();

        [DataMember(Name = "forbiddenExplicitMixFields")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("forbiddenExplicitMixFields")]
#endif
        public List<string> ForbiddenExplicitMixFields { get; set; } = new List<string>();

        [DataMember(Name = "sectionKeyBindings")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("sectionKeyBindings")]
#endif
        public Dictionary<string, string> SectionKeyBindings { get; set; } = new Dictionary<string, string>();

        [DataMember(Name = "forbiddenStructureValues")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("forbiddenStructureValues")]
#endif
        public List<DslForbiddenValueDto> ForbiddenStructureValues { get; set; } = new List<DslForbiddenValueDto>();

        [DataMember(Name = "geometryRules")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("geometryRules")]
#endif
        public DslGeometryRulesDto GeometryRules { get; set; } = new DslGeometryRulesDto();
    }

    [DataContract]
    public sealed class DslForbiddenValueDto
    {
        [DataMember(Name = "field")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("field")]
#endif
        public string Field { get; set; } = string.Empty;

        [DataMember(Name = "value")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("value")]
#endif
        public bool Value { get; set; }

        [DataMember(Name = "reason")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("reason")]
#endif
        public string Reason { get; set; } = string.Empty;
    }

    [DataContract]
    public sealed class DslGeometryRulesDto
    {
        [DataMember(Name = "linearMemberMinSpan")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("linearMemberMinSpan")]
#endif
        public double LinearMemberMinSpan { get; set; } = 50.0;

        [DataMember(Name = "memberMaxLength")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("memberMaxLength")]
#endif
        public double MemberMaxLength { get; set; } = 1000000.0;

        [DataMember(Name = "columnMinHeight")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("columnMinHeight")]
#endif
        public double ColumnMinHeight { get; set; } = 1.0;

        [DataMember(Name = "plateMinThickness")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("plateMinThickness")]
#endif
        public double PlateMinThickness { get; set; } = 2.0;

        [DataMember(Name = "plateMinPlanarDimension")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("plateMinPlanarDimension")]
#endif
        public double PlateMinPlanarDimension { get; set; } = 10.0;

        [DataMember(Name = "vectorMinNorm")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("vectorMinNorm")]
#endif
        public double VectorMinNorm { get; set; } = 1e-6;

        [DataMember(Name = "vectorUnitTolerance")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("vectorUnitTolerance")]
#endif
        public double VectorUnitTolerance { get; set; } = 1e-2;

        [DataMember(Name = "vectorCollinearDot")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("vectorCollinearDot")]
#endif
        public double VectorCollinearDot { get; set; } = 0.99;

        [DataMember(Name = "polygonRequireCounterClockwise")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("polygonRequireCounterClockwise")]
#endif
        public bool PolygonRequireCounterClockwise { get; set; } = true;

        [DataMember(Name = "metadataAdditionalProperties")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("metadataAdditionalProperties")]
#endif
        public bool MetadataAdditionalProperties { get; set; } = true;
    }

    public static class DslValidationContract
    {
        public static DslValidationContractDto Build()
        {
            var bindings = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                { "LinearSteelMember", "columnSection" },
                { "SteelColumn", "columnSection" }
            };
            return new DslValidationContractDto
            {
                ContractVersion = "1.0.0",
                SchemaFile = "dsl-v1.0.schema.json",
                AllowedKeys = DslStrictFieldValidator.BuildAllowedKeyMap(),
                ExplicitStructureTypes = DslStrictFieldValidator.BuildExplicitTypePropertyMap(),
                ForbiddenExplicitMixFields = new List<string> { "geometry", "sections", "options", "engineering" },
                SectionKeyBindings = bindings,
                ForbiddenStructureValues = new List<DslForbiddenValueDto>
                {
                    new DslForbiddenValueDto
                    {
                        Field = "decomposeToMembers",
                        Value = true,
                        Reason = "几何/工作台入口不执行自动拆分或自动节点生成，请改为显式独立构件节点。"
                    }
                },
                GeometryRules = new DslGeometryRulesDto()
            };
        }
    }
}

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
            { DslProfileExtrusion.Type, DslProfileRevolution.Type, DslSphericalJoint.Type, DslSphericalCap.Type, DslEllipsoidalHead.Type, DslWeldedGrating.Type, DslCircularTubePath.Type, DslClippedSteelStock.Type, DslTankShell.Type, DslTankSpiralStair.Type, DslTankRoofPlatform.Type, DslSaddleSupport.Type };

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
        public string AssemblyParametersSchemaPath { get; set; } = string.Empty;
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
        /// 动态生成 JSON Schema Draft 2020-12（单一权威真源），其中 structureType、connectionType 与选项枚举均直接由源码枚举自动派生。
        /// 修改 DSL Schema 必须仅在此处修改并通过同步脚本/导出器同步到 skills 与 workbench 两份资源副本，禁止手工修改副本。
        /// </summary>
        public static string ExportDslSchemaJson()
        {
            var structNames = Enum.GetNames(typeof(ParametricStructureType));
            var connNames = Enum.GetNames(typeof(ConnectionType));
            var sb = new StringBuilder(65536);
            sb.Append(@"{
  ""$schema"": ""https://json-schema.org/draft/2020-12/schema"",
  ""$id"": ""https://steelstructuresuite.local/schemas/dsl-v1.0.schema.json"",
  ""title"": ""SteelStructureDSL v1.0"",
  ""type"": ""object"",
  ""required"": [
    ""dslVersion""
  ],
  ""properties"": {
    ""$schema"": {
      ""type"": ""string""
    },
    ""dslVersion"": {
      ""type"": ""string"",
      ""pattern"": ""^1\\.[0-9]+\\.[0-9]+$""
    },
    ""minSuiteVersion"": {
      ""type"": ""string""
    },
    ""metadata"": {
      ""type"": ""object"",
      ""properties"": {
        ""projectName"": {
          ""type"": ""string""
        },
        ""designer"": {
          ""type"": ""string""
        },
        ""units"": {
          ""type"": ""object"",
          ""additionalProperties"": false,
          ""properties"": {
            ""length"": {
              ""type"": ""string"",
              ""enum"": [
                ""mm""
              ]
            },
            ""angle"": {
              ""type"": ""string"",
              ""enum"": [
                ""deg""
              ]
            },
            ""force"": {
              ""type"": ""string"",
              ""enum"": [
                ""kN""
              ]
            },
            ""moment"": {
              ""type"": ""string"",
              ""enum"": [
                ""kN*m""
              ]
            }
          }
        },
        ""category"": {
          ""type"": ""string""
        },
        ""displayName"": {
          ""type"": ""string""
        },
        ""description"": {
          ""type"": ""string""
        },
        ""complexity"": {
          ""type"": ""string""
        },
        ""tags"": {
          ""type"": ""array"",
          ""items"": {
            ""type"": ""string""
          }
        }
      },
      ""additionalProperties"": true
    },
    ""validationPolicy"": {
      ""type"": ""object"",
      ""properties"": {
        ""mode"": {
          ""type"": ""string"",
          ""enum"": [
            ""strict"",
            ""warn""
          ]
        },
        ""enforceConstructionBounds"": {
          ""type"": ""boolean""
        },
        ""enforceEngineeringReview"": {
          ""type"": ""boolean""
        },
        ""allowSectionFallback"": {
          ""type"": ""boolean""
        }
      },
      ""additionalProperties"": false
    },
    ""axisGrids"": {
      ""type"": ""array"",
      ""items"": {
        ""type"": ""object"",
        ""additionalProperties"": false,
        ""required"": [
          ""id""
        ],
        ""properties"": {
          ""id"": {
            ""type"": ""string"",
            ""minLength"": 1
          },
          ""mode"": {
            ""type"": ""string"",
            ""enum"": [
              ""TwoDimensional"",
              ""ThreeDimensional""
            ]
          },
          ""origin"": {
            ""type"": ""array"",
            ""minItems"": 3,
            ""maxItems"": 3,
            ""items"": {
              ""type"": ""number""
            }
          },
          ""xAxis"": {
            ""type"": ""object"",
            ""additionalProperties"": false,
            ""properties"": {
              ""labelMode"": {
                ""type"": ""string"",
                ""enum"": [
                  ""Numeric"",
                  ""Alphabetic""
                ]
              },
              ""startNumber"": {
                ""type"": ""integer""
              },
              ""step"": {
                ""type"": ""integer""
              },
              ""digits"": {
                ""type"": ""integer""
              },
              ""spacings"": {
                ""type"": ""array"",
                ""items"": {
                  ""type"": ""number""
                }
              }
            }
          },
          ""yAxis"": {
            ""type"": ""object"",
            ""additionalProperties"": false,
            ""properties"": {
              ""labelMode"": {
                ""type"": ""string"",
                ""enum"": [
                  ""Numeric"",
                  ""Alphabetic""
                ]
              },
              ""startNumber"": {
                ""type"": ""integer""
              },
              ""digits"": {
                ""type"": ""integer""
              },
              ""startLetter"": {
                ""type"": ""string""
              },
              ""step"": {
                ""type"": ""integer""
              },
              ""skipIoZ"": {
                ""type"": ""boolean""
              },
              ""spacings"": {
                ""type"": ""array"",
                ""items"": {
                  ""type"": ""number""
                }
              }
            }
          },
          ""levels"": {
            ""type"": ""array"",
            ""items"": {
              ""type"": ""number""
            }
          },
          ""levelLabels"": {
            ""type"": ""array"",
            ""items"": {
              ""type"": ""string""
            }
          },
          ""slopePercent"": {
            ""type"": ""number""
          },
          ""slopeDirection"": {
            ""type"": ""string"",
            ""enum"": [
              ""AlongX"",
              ""AlongY""
            ]
          },
          ""drawBubbles"": {
            ""type"": ""boolean""
          },
          ""bubbleRadius"": {
            ""type"": ""number"",
            ""exclusiveMinimum"": 0
          },
          ""labelTextHeight"": {
            ""type"": ""number"",
            ""exclusiveMinimum"": 0
          },
          ""extension"": {
            ""type"": ""number"",
            ""minimum"": 0
          },
          ""name"": {
            ""type"": ""string""
          }
        }
      }
    },
    ""gridModelings"": {
      ""type"": ""array"",
      ""items"": {
        ""type"": ""object"",
        ""additionalProperties"": false,
        ""required"": [
          ""id"",
          ""gridId"",
          ""kind""
        ],
        ""properties"": {
          ""id"": {
            ""type"": ""string"",
            ""minLength"": 1
          },
          ""gridId"": {
            ""type"": ""string"",
            ""minLength"": 1
          },
          ""kind"": {
            ""type"": ""string"",
            ""enum"": [
              ""Columns"",
              ""Beams"",
              ""Platform"",
              ""Braces""
            ]
          },
          ""options"": {
            ""type"": ""object"",
            ""additionalProperties"": false,
            ""properties"": {
              ""defaultHeightMm"": {
                ""type"": ""number""
              },
              ""segmentedByStory"": {
                ""type"": ""boolean""
              },
              ""sectionName"": {
                ""type"": ""string""
              },
              ""cornerSectionName"": {
                ""type"": ""string""
              },
              ""edgeSectionName"": {
                ""type"": ""string""
              },
              ""primarySectionName"": {
                ""type"": ""string""
              },
              ""secondarySectionName"": {
                ""type"": ""string""
              },
              ""handrailSectionName"": {
                ""type"": ""string""
              },
              ""material"": {
                ""type"": ""string""
              },
              ""tagPrefix"": {
                ""type"": ""string""
              },
              ""direction"": {
                ""type"": ""string""
              },
              ""pattern"": {
                ""type"": ""integer""
              },
              ""xIndices"": {
                ""type"": ""array"",
                ""items"": {
                  ""type"": ""integer""
                }
              },
              ""yIndices"": {
                ""type"": ""array"",
                ""items"": {
                  ""type"": ""integer""
                }
              },
              ""levelIndices"": {
                ""type"": ""array"",
                ""items"": {
                  ""type"": ""integer""
                }
              },
              ""includeSecondaryBeams"": {
                ""type"": ""boolean""
              },
              ""secondarySubdivisions"": {
                ""type"": ""integer""
              },
              ""thicknessMm"": {
                ""type"": ""number""
              },
              ""includeHandrails"": {
                ""type"": ""boolean""
              }
            }
          }
        }
      }
    },
    ""structures"": {
      ""type"": ""array"",
      ""items"": {
        ""type"": ""object"",
        ""required"": [
          ""id"",
          ""structureType""
        ],
        ""properties"": {
          ""id"": {
            ""type"": ""string"",
            ""minLength"": 1
          },
          ""structureType"": {
            ""type"": ""string"",
            ""enum"": [
".Replace("\r\n", "\n"));
            AppendIndentedJsonStringArray(sb, structNames.Concat(new[] { DslProfileExtrusion.Type, DslProfileRevolution.Type, DslSphericalJoint.Type, DslSphericalCap.Type, DslEllipsoidalHead.Type, DslWeldedGrating.Type, DslCircularTubePath.Type, DslClippedSteelStock.Type, DslTankShell.Type, DslTankSpiralStair.Type, DslTankRoofPlatform.Type, DslSaddleSupport.Type }).ToArray(), 14);
            sb.Append(@"
            ]
          },
          ""trimToHost"": {
            ""type"": ""array"",
            ""maxItems"": 64,
            ""uniqueItems"": true,
            ""items"": {
              ""type"": ""string"",
              ""minLength"": 1
            }
          },
          ""hostConstraint"": {
            ""type"": ""object"",
            ""additionalProperties"": false,
            ""required"": [
              ""hostId"",
              ""side""
            ],
            ""properties"": {
              ""hostId"": {
                ""type"": ""string"",
                ""minLength"": 1
              },
              ""side"": {
                ""type"": ""string"",
                ""enum"": [
                  ""inner"",
                  ""outer""
                ]
              },
              ""clearanceMm"": {
                ""type"": ""number"",
                ""minimum"": 0,
                ""maximum"": 1000
              }
            }
          },
          ""pattern"": {
            ""type"": ""object"",
            ""additionalProperties"": false,
            ""required"": [
              ""type""
            ],
            ""properties"": {
              ""type"": {
                ""type"": ""string"",
                ""enum"": [
                  ""polarArray"",
                  ""linearArray"",
                  ""mirror""
                ]
              },
              ""axisOrigin"": {
                ""type"": ""array"",
                ""items"": {
                  ""type"": ""number""
                },
                ""minItems"": 3,
                ""maxItems"": 3
              },
              ""axis"": {
                ""type"": ""array"",
                ""items"": {
                  ""type"": ""number""
                },
                ""minItems"": 3,
                ""maxItems"": 3
              },
              ""count"": {
                ""type"": ""integer"",
                ""minimum"": 2,
                ""maximum"": 512
              },
              ""totalAngleDeg"": {
                ""type"": ""number""
              },
              ""stepAngleDeg"": {
                ""type"": ""number""
              },
              ""direction"": {
                ""type"": ""array"",
                ""items"": {
                  ""type"": ""number""
                },
                ""minItems"": 3,
                ""maxItems"": 3
              },
              ""spacingMm"": {
                ""type"": ""number"",
                ""exclusiveMinimum"": 0
              },
              ""planePoint"": {
                ""type"": ""array"",
                ""items"": {
                  ""type"": ""number""
                },
                ""minItems"": 3,
                ""maxItems"": 3
              },
              ""planeNormal"": {
                ""type"": ""array"",
                ""items"": {
                  ""type"": ""number""
                },
                ""minItems"": 3,
                ""maxItems"": 3
              },
              ""keepSource"": {
                ""type"": ""boolean""
              }
            }
          },
          ""tankShell"": {
            ""type"": ""object"",
            ""description"": ""多圈变壁厚立式储罐罐壁（参考 GB 50341 自下而上分圈减薄，单位：mm）"",
            ""additionalProperties"": false,
            ""required"": [
              ""diameterMm"",
              ""courseThicknessesMm"",
              ""role""
            ],
            ""properties"": {
              ""diameterMm"": {
                ""type"": ""number"",
                ""minimum"": 500,
                ""maximum"": 120000
              },
              ""diameterReference"": {
                ""type"": ""string"",
                ""enum"": [
                  ""inner"",
                  ""outer""
                ],
                ""default"": ""inner""
              },
              ""totalHeightMm"": {
                ""type"": ""number"",
                ""minimum"": 600,
                ""maximum"": 50000
              },
              ""courseThicknessesMm"": {
                ""type"": ""array"",
                ""minItems"": 2,
                ""maxItems"": 32,
                ""items"": {
                  ""type"": ""number"",
                  ""minimum"": 3,
                  ""maximum"": 120
                }
              },
              ""courseHeightsMm"": {
                ""type"": ""array"",
                ""minItems"": 2,
                ""maxItems"": 32,
                ""items"": {
                  ""type"": ""number"",
                  ""minimum"": 300,
                  ""maximum"": 4000
                }
              },
              ""role"": {
                ""type"": ""string"",
                ""minLength"": 1
              },
              ""sourceId"": {
                ""type"": ""string""
              }
            }
          },
          ""tankSpiralStair"": {
            ""type"": ""object"",
            ""description"": ""连续 45° 螺旋盘梯（含内外螺旋梯梁、逐级踏步、双侧扶手及贴壁三角架；slopeDeg 为沿盘梯中线半径展开的爬升角）"",
            ""additionalProperties"": false,
            ""required"": [
              ""tankDiameterMm"",
              ""totalHeightMm"",
              ""role""
            ],
            ""properties"": {
              ""tankDiameterMm"": {
                ""type"": ""number"",
                ""minimum"": 2000,
                ""maximum"": 120000
              },
              ""totalHeightMm"": {
                ""type"": ""number"",
                ""minimum"": 1000,
                ""maximum"": 40000
              },
              ""startAngleDeg"": {
                ""type"": ""number"",
                ""minimum"": -360,
                ""maximum"": 360,
                ""default"": 0
              },
              ""clockwise"": {
                ""type"": ""boolean"",
                ""default"": false
              },
              ""slopeDeg"": {
                ""type"": ""number"",
                ""minimum"": 30,
                ""maximum"": 55,
                ""default"": 45
              },
              ""stairWidthMm"": {
                ""type"": ""number"",
                ""minimum"": 600,
                ""maximum"": 1500,
                ""default"": 800
              },
              ""innerClearanceMm"": {
                ""type"": ""number"",
                ""minimum"": 0,
                ""maximum"": 300,
                ""default"": 50
              },
              ""stepRiseMm"": {
                ""type"": ""number"",
                ""minimum"": 150,
                ""maximum"": 260,
                ""default"": 200
              },
              ""treadThicknessMm"": {
                ""type"": ""number"",
                ""minimum"": 4,
                ""maximum"": 25,
                ""default"": 6
              },
              ""stringerHeightMm"": {
                ""type"": ""number"",
                ""minimum"": 120,
                ""maximum"": 350,
                ""default"": 200
              },
              ""stringerThicknessMm"": {
                ""type"": ""number"",
                ""minimum"": 6,
                ""maximum"": 25,
                ""default"": 10
              },
              ""handrailHeightMm"": {
                ""type"": ""number"",
                ""minimum"": 900,
                ""maximum"": 1300,
                ""default"": 1050
              },
              ""railDiameterMm"": {
                ""type"": ""number"",
                ""minimum"": 25,
                ""maximum"": 60,
                ""default"": 38
              },
              ""postSpacingMm"": {
                ""type"": ""number"",
                ""minimum"": 600,
                ""maximum"": 2000,
                ""default"": 1200
              },
              ""bracketSpacingMm"": {
                ""type"": ""number"",
                ""minimum"": 1200,
                ""maximum"": 4500,
                ""default"": 2400
              },
              ""bracketThicknessMm"": {
                ""type"": ""number"",
                ""minimum"": 6,
                ""maximum"": 25,
                ""default"": 10
              },
              ""bracketDepthMm"": {
                ""type"": ""number"",
                ""minimum"": 250,
                ""maximum"": 900,
                ""default"": 450
              },
              ""role"": {
                ""type"": ""string"",
                ""minLength"": 1
              },
              ""sourceId"": {
                ""type"": ""string""
              }
            }
          },
          ""tankRoofPlatform"": {
            ""type"": ""object"",
            ""description"": ""罐顶扇形/扇环平台（含扇形铺板、内外环向梁、径向支撑梁、支柱与周边栏杆；elevationMm 相对节点 origin.Z 罐顶基准）"",
            ""additionalProperties"": false,
            ""required"": [
              ""tankDiameterMm"",
              ""innerRadiusMm"",
              ""outerRadiusMm"",
              ""sweepAngleDeg"",
              ""role""
            ],
            ""properties"": {
              ""tankDiameterMm"": {
                ""type"": ""number"",
                ""minimum"": 2000,
                ""maximum"": 120000
              },
              ""elevationMm"": {
                ""type"": ""number"",
                ""minimum"": -5000,
                ""maximum"": 50000,
                ""default"": 0
              },
              ""innerRadiusMm"": {
                ""type"": ""number"",
                ""minimum"": 200,
                ""maximum"": 59500
              },
              ""outerRadiusMm"": {
                ""type"": ""number"",
                ""minimum"": 500,
                ""maximum"": 60000
              },
              ""startAngleDeg"": {
                ""type"": ""number"",
                ""minimum"": -360,
                ""maximum"": 360,
                ""default"": 0
              },
              ""sweepAngleDeg"": {
                ""type"": ""number"",
                ""minimum"": 15,
                ""maximum"": 360
              },
              ""deckThicknessMm"": {
                ""type"": ""number"",
                ""minimum"": 4,
                ""maximum"": 30,
                ""default"": 8
              },
              ""radialBeamHeightMm"": {
                ""type"": ""number"",
                ""minimum"": 100,
                ""maximum"": 500,
                ""default"": 200
              },
              ""radialBeamWidthMm"": {
                ""type"": ""number"",
                ""minimum"": 50,
                ""maximum"": 250,
                ""default"": 100
              },
              ""radialBeamCount"": {
                ""type"": ""integer"",
                ""minimum"": 2,
                ""maximum"": 36,
                ""default"": 3
              },
              ""ringBeamHeightMm"": {
                ""type"": ""number"",
                ""minimum"": 100,
                ""maximum"": 500,
                ""default"": 200
              },
              ""ringBeamWidthMm"": {
                ""type"": ""number"",
                ""minimum"": 50,
                ""maximum"": 250,
                ""default"": 100
              },
              ""supportHeightMm"": {
                ""type"": ""number"",
                ""minimum"": 0,
                ""maximum"": 5000,
                ""default"": 400
              },
              ""supportSizeMm"": {
                ""type"": ""number"",
                ""minimum"": 60,
                ""maximum"": 250,
                ""default"": 100
              },
              ""handrailHeightMm"": {
                ""type"": ""number"",
                ""minimum"": 900,
                ""maximum"": 1300,
                ""default"": 1050
              },
              ""postSpacingMm"": {
                ""type"": ""number"",
                ""minimum"": 600,
                ""maximum"": 2000,
                ""default"": 1200
              },
              ""railDiameterMm"": {
                ""type"": ""number"",
                ""minimum"": 25,
                ""maximum"": 60,
                ""default"": 38
              },
              ""role"": {
                ""type"": ""string"",
                ""minLength"": 1
              },
              ""sourceId"": {
                ""type"": ""string""
              }
            }
          },
          ""saddleSupport"": {
            ""type"": ""object"",
            ""description"": ""JB/T 4712.1 标准弧顶鞍座（含真实圆柱弧顶垫板、弧顶腹板、竖向加劲肋与底板真实布尔锚栓通孔）"",
            ""additionalProperties"": false,
            ""required"": [
              ""vesselOuterDiameterMm"",
              ""centerHeightMm"",
              ""saddleWidthMm"",
              ""role""
            ],
            ""properties"": {
              ""vesselOuterDiameterMm"": {
                ""type"": ""number"",
                ""minimum"": 400,
                ""maximum"": 12000
              },
              ""wrapAngleDeg"": {
                ""type"": ""number"",
                ""minimum"": 120,
                ""maximum"": 150,
                ""default"": 120
              },
              ""centerHeightMm"": {
                ""type"": ""number"",
                ""minimum"": 300,
                ""maximum"": 8000
              },
              ""saddleWidthMm"": {
                ""type"": ""number"",
                ""minimum"": 100,
                ""maximum"": 1000
              },
              ""webThicknessMm"": {
                ""type"": ""number"",
                ""minimum"": 6,
                ""maximum"": 50,
                ""default"": 12
              },
              ""wearPlateThicknessMm"": {
                ""type"": ""number"",
                ""minimum"": 6,
                ""maximum"": 40,
                ""default"": 12
              },
              ""basePlateLengthMm"": {
                ""type"": ""number"",
                ""minimum"": 300,
                ""maximum"": 11000
              },
              ""basePlateWidthMm"": {
                ""type"": ""number"",
                ""minimum"": 100,
                ""maximum"": 1200
              },
              ""basePlateThicknessMm"": {
                ""type"": ""number"",
                ""minimum"": 10,
                ""maximum"": 60,
                ""default"": 20
              },
              ""ribCount"": {
                ""type"": ""integer"",
                ""minimum"": 2,
                ""maximum"": 16,
                ""default"": 4
              },
              ""ribThicknessMm"": {
                ""type"": ""number"",
                ""minimum"": 6,
                ""maximum"": 40,
                ""default"": 10
              },
              ""anchorBoltDiameterMm"": {
                ""type"": ""number"",
                ""minimum"": 14,
                ""maximum"": 64,
                ""default"": 24
              },
              ""anchorBoltCount"": {
                ""type"": ""integer"",
                ""minimum"": 2,
                ""maximum"": 16,
                ""default"": 4
              },
              ""anchorBoltSpacingYmm"": {
                ""type"": ""number"",
                ""minimum"": 100,
                ""maximum"": 10000
              },
              ""anchorBoltEdgeDistanceMm"": {
                ""type"": ""number"",
                ""minimum"": 30,
                ""maximum"": 300,
                ""default"": 60
              },
              ""standardModel"": {
                ""type"": ""string""
              },
              ""role"": {
                ""type"": ""string"",
                ""minLength"": 1
              },
              ""sourceId"": {
                ""type"": ""string""
              }
            }
          },
          ""ellipsoidalHead"": {
            ""type"": ""object"",
            ""additionalProperties"": false,
            ""required"": [
              ""outerDiameterMm"",
              ""riseMm"",
              ""wallThicknessMm"",
              ""axis"",
              ""role""
            ],
            ""properties"": {
              ""outerDiameterMm"": {
                ""type"": ""number"",
                ""minimum"": 10,
                ""maximum"": 20000
              },
              ""riseMm"": {
                ""type"": ""number"",
                ""minimum"": 1,
                ""maximum"": 10000
              },
              ""wallThicknessMm"": {
                ""type"": ""number"",
                ""minimum"": 0.2
              },
              ""straightFlangeMm"": {
                ""type"": ""number"",
                ""minimum"": 0,
                ""maximum"": 5000
              },
              ""axis"": {
                ""type"": ""array"",
                ""items"": {
                  ""type"": ""number""
                },
                ""minItems"": 3,
                ""maxItems"": 3
              },
              ""role"": {
                ""type"": ""string"",
                ""minLength"": 1
              },
              ""sourceId"": {
                ""type"": ""string""
              }
            }
          },
          ""sphericalCap"": {
            ""type"": ""object"",
            ""additionalProperties"": false,
            ""required"": [
              ""baseDiameterMm"",
              ""riseMm"",
              ""wallThicknessMm"",
              ""axis"",
              ""role""
            ],
            ""properties"": {
              ""baseDiameterMm"": {
                ""type"": ""number"",
                ""minimum"": 4,
                ""maximum"": 100000
              },
              ""riseMm"": {
                ""type"": ""number"",
                ""minimum"": 0.5
              },
              ""wallThicknessMm"": {
                ""type"": ""number"",
                ""minimum"": 0.2
              },
              ""axis"": {
                ""type"": ""array"",
                ""items"": {
                  ""type"": ""number""
                },
                ""minItems"": 3,
                ""maxItems"": 3
              },
              ""role"": {
                ""type"": ""string"",
                ""minLength"": 1
              }
            }
          },
          ""sphericalJoint"": {
            ""type"": ""object"",
            ""additionalProperties"": false,
            ""required"": [
              ""outerDiameterMm"",
              ""wallThicknessMm"",
              ""boreDiameterMm"",
              ""boreAxis"",
              ""role""
            ],
            ""properties"": {
              ""outerDiameterMm"": {
                ""type"": ""number"",
                ""minimum"": 10,
                ""maximum"": 2000
              },
              ""wallThicknessMm"": {
                ""type"": ""number"",
                ""minimum"": 0
              },
              ""boreDiameterMm"": {
                ""type"": ""number"",
                ""exclusiveMinimum"": 0
              },
              ""boreAxis"": {
                ""type"": ""array"",
                ""items"": {
                  ""type"": ""number""
                },
                ""minItems"": 3,
                ""maxItems"": 3
              },
              ""role"": {
                ""type"": ""string"",
                ""minLength"": 1
              },
              ""sourceId"": {
                ""type"": ""string""
              }
            }
          },
          ""clippedSteelStock"": {
            ""type"": ""object"",
            ""additionalProperties"": false,
            ""required"": [
              ""section"",
              ""spanMm"",
              ""deltaZMm"",
              ""sectionRollDeg"",
              ""memberMachining"",
              ""clipPlanes"",
              ""role""
            ],
            ""properties"": {
              ""section"": {
                ""type"": ""string"",
                ""minLength"": 1
              },
              ""spanMm"": {
                ""type"": ""number"",
                ""minimum"": 50,
                ""maximum"": 1000000.0
              },
              ""deltaZMm"": {
                ""type"": ""number"",
                ""minimum"": -1000000.0,
                ""maximum"": 1000000.0
              },
              ""sectionRollDeg"": {
                ""type"": ""number"",
                ""minimum"": -360,
                ""maximum"": 360
              },
              ""memberMachining"": {
                ""type"": ""string"",
                ""maxLength"": 16384
              },
              ""clipPlanes"": {
                ""type"": ""array"",
                ""maxItems"": 8,
                ""items"": {
                  ""type"": ""object"",
                  ""additionalProperties"": false,
                  ""required"": [
                    ""point"",
                    ""normal""
                  ],
                  ""properties"": {
                    ""point"": {
                      ""type"": ""array"",
                      ""minItems"": 3,
                      ""maxItems"": 3,
                      ""items"": {
                        ""type"": ""number""
                      }
                    },
                    ""normal"": {
                      ""type"": ""array"",
                      ""minItems"": 3,
                      ""maxItems"": 3,
                      ""items"": {
                        ""type"": ""number""
                      }
                    }
                  }
                },
                ""minItems"": 1
              },
              ""role"": {
                ""type"": ""string"",
                ""minLength"": 1
              }
            }
          },
          ""circularTubePath"": {
            ""type"": ""object"",
            ""additionalProperties"": false,
            ""required"": [
              ""axisX"",
              ""axisY"",
              ""outerDiameterMm"",
              ""wallThicknessMm"",
              ""startCapMm"",
              ""endCapMm"",
              ""role""
            ],
            ""oneOf"": [
              {
                ""required"": [
                  ""points"",
                  ""cornerRadiiMm""
                ],
                ""not"": {
                  ""anyOf"": [
                    {
                      ""required"": [
                        ""helixRadiusMm""
                      ]
                    },
                    {
                      ""required"": [
                        ""helixRiseMm""
                      ]
                    },
                    {
                      ""required"": [
                        ""helixSweepDeg""
                      ]
                    }
                  ]
                }
              },
              {
                ""required"": [
                  ""helixRadiusMm"",
                  ""helixRiseMm"",
                  ""helixSweepDeg""
                ],
                ""not"": {
                  ""anyOf"": [
                    {
                      ""required"": [
                        ""points""
                      ]
                    },
                    {
                      ""required"": [
                        ""cornerRadiiMm""
                      ]
                    }
                  ]
                }
              }
            ],
            ""properties"": {
              ""helixRadiusMm"": {
                ""type"": ""number"",
                ""exclusiveMinimum"": 0
              },
              ""helixRiseMm"": {
                ""type"": ""number"",
                ""minimum"": 1
              },
              ""helixSweepDeg"": {
                ""type"": ""number"",
                ""minimum"": -1080,
                ""maximum"": 1080
              },
              ""axisX"": {
                ""type"": ""array"",
                ""minItems"": 3,
                ""maxItems"": 3,
                ""items"": {
                  ""type"": ""number""
                }
              },
              ""axisY"": {
                ""type"": ""array"",
                ""minItems"": 3,
                ""maxItems"": 3,
                ""items"": {
                  ""type"": ""number""
                }
              },
              ""points"": {
                ""type"": ""array"",
                ""minItems"": 2,
                ""maxItems"": 64,
                ""items"": {
                  ""type"": ""array"",
                  ""minItems"": 2,
                  ""maxItems"": 2,
                  ""items"": {
                    ""type"": ""number""
                  }
                }
              },
              ""cornerRadiiMm"": {
                ""type"": ""array"",
                ""minItems"": 0,
                ""maxItems"": 62,
                ""items"": {
                  ""type"": ""number"",
                  ""exclusiveMinimum"": 0
                }
              },
              ""outerDiameterMm"": {
                ""type"": ""number"",
                ""minimum"": 2,
                ""maximum"": 2000
              },
              ""wallThicknessMm"": {
                ""type"": ""number"",
                ""minimum"": 0.1
              },
              ""startCapMm"": {
                ""type"": ""number"",
                ""minimum"": 0
              },
              ""endCapMm"": {
                ""type"": ""number"",
                ""minimum"": 0
              },
              ""role"": {
                ""type"": ""string"",
                ""minLength"": 1
              }
            }
          },
          ""profileExtrusion"": {
            ""type"": ""object"",
            ""additionalProperties"": false,
            ""required"": [
              ""profile"",
              ""axisX"",
              ""axisY"",
              ""direction"",
              ""lengthMm"",
              ""role""
            ],
            ""properties"": {
              ""profile"": {
                ""type"": ""array"",
                ""minItems"": 3,
                ""maxItems"": 128,
                ""items"": {
                  ""type"": ""array"",
                  ""minItems"": 2,
                  ""maxItems"": 2,
                  ""items"": {
                    ""type"": ""number""
                  }
                }
              },
              ""axisX"": {
                ""type"": ""array"",
                ""minItems"": 3,
                ""maxItems"": 3,
                ""items"": {
                  ""type"": ""number""
                }
              },
              ""axisY"": {
                ""type"": ""array"",
                ""minItems"": 3,
                ""maxItems"": 3,
                ""items"": {
                  ""type"": ""number""
                }
              },
              ""direction"": {
                ""type"": ""array"",
                ""minItems"": 3,
                ""maxItems"": 3,
                ""items"": {
                  ""type"": ""number""
                }
              },
              ""lengthMm"": {
                ""type"": ""number"",
                ""exclusiveMinimum"": 0,
                ""maximum"": 1000000.0
              },
              ""role"": {
                ""type"": ""string"",
                ""minLength"": 1
              },
              ""sourceId"": {
                ""type"": ""string""
              },
              ""profileBulges"": {
                ""type"": ""array"",
                ""minItems"": 3,
                ""maxItems"": 128,
                ""items"": {
                  ""type"": ""number"",
                  ""minimum"": -1,
                  ""maximum"": 1
                }
              },
              ""holes"": {
                ""type"": ""array"",
                ""maxItems"": 128,
                ""items"": {
                  ""type"": ""array"",
                  ""minItems"": 3,
                  ""maxItems"": 3,
                  ""items"": {
                    ""type"": ""number""
                  }
                }
              },
              ""clipPlanes"": {
                ""type"": ""array"",
                ""maxItems"": 8,
                ""items"": {
                  ""type"": ""object"",
                  ""additionalProperties"": false,
                  ""required"": [
                    ""point"",
                    ""normal""
                  ],
                  ""properties"": {
                    ""point"": {
                      ""type"": ""array"",
                      ""minItems"": 3,
                      ""maxItems"": 3,
                      ""items"": {
                        ""type"": ""number""
                      }
                    },
                    ""normal"": {
                      ""type"": ""array"",
                      ""minItems"": 3,
                      ""maxItems"": 3,
                      ""items"": {
                        ""type"": ""number""
                      }
                    }
                  }
                }
              },
              ""transverseBores"": {
                ""type"": ""array"",
                ""maxItems"": 128,
                ""items"": {
                  ""type"": ""object"",
                  ""additionalProperties"": false,
                  ""required"": [
                    ""center"",
                    ""axis"",
                    ""diameterMm"",
                    ""depthMm"",
                    ""expectedRemovedVolumeMm3""
                  ],
                  ""properties"": {
                    ""center"": {
                      ""type"": ""array"",
                      ""minItems"": 3,
                      ""maxItems"": 3,
                      ""items"": {
                        ""type"": ""number""
                      }
                    },
                    ""axis"": {
                      ""type"": ""array"",
                      ""minItems"": 3,
                      ""maxItems"": 3,
                      ""items"": {
                        ""type"": ""number""
                      }
                    },
                    ""diameterMm"": {
                      ""type"": ""number"",
                      ""minimum"": 0.1,
                      ""maximum"": 200
                    },
                    ""depthMm"": {
                      ""type"": ""number"",
                      ""minimum"": 0.5,
                      ""maximum"": 100
                    },
                    ""expectedRemovedVolumeMm3"": {
                      ""type"": ""number"",
                      ""exclusiveMinimum"": 0
                    }
                  }
                }
              },
              ""trimAgainst"": {
                ""type"": ""array"",
                ""maxItems"": 64,
                ""uniqueItems"": true,
                ""items"": {
                  ""type"": ""string"",
                  ""minLength"": 1
                }
              },
              ""trimTubeOuterEnvelopeAgainst"": {
                ""type"": ""array"",
                ""maxItems"": 64,
                ""uniqueItems"": true,
                ""items"": {
                  ""type"": ""string"",
                  ""minLength"": 1
                }
              },
              ""sphereFitAgainst"": {
                ""type"": ""array"",
                ""maxItems"": 2,
                ""uniqueItems"": true,
                ""items"": {
                  ""type"": ""string"",
                  ""minLength"": 1
                }
              }
            }
          },
          ""weldedGratingPanel"": {
            ""type"": ""object"",
            ""additionalProperties"": false,
            ""required"": [
              ""role"",
              ""lengthMm"",
              ""widthMm"",
              ""bearingDepthMm"",
              ""bearingThicknessMm"",
              ""bearingPitchMm"",
              ""crossbarShape"",
              ""crossbarPitchMm"",
              ""bandThicknessMm""
            ],
            ""properties"": {
              ""lengthMm"": {
                ""type"": ""number"",
                ""exclusiveMinimum"": 0
              },
              ""widthMm"": {
                ""type"": ""number"",
                ""exclusiveMinimum"": 0
              },
              ""bearingDepthMm"": {
                ""type"": ""number"",
                ""exclusiveMinimum"": 0
              },
              ""bearingThicknessMm"": {
                ""type"": ""number"",
                ""exclusiveMinimum"": 0
              },
              ""noseProjectionMm"": {
                ""type"": ""number"",
                ""exclusiveMinimum"": 0
              },
              ""noseThicknessMm"": {
                ""type"": ""number"",
                ""exclusiveMinimum"": 0
              },
              ""bearingCount"": {
                ""type"": ""integer"",
                ""minimum"": 1,
                ""maximum"": 512
              },
              ""crossbarCount"": {
                ""type"": ""integer"",
                ""minimum"": 1,
                ""maximum"": 512
              },
              ""bearingPitchMm"": {
                ""type"": ""number"",
                ""exclusiveMinimum"": 0
              },
              ""crossbarDiameterMm"": {
                ""type"": ""number"",
                ""exclusiveMinimum"": 0
              },
              ""crossbarDepthMm"": {
                ""type"": ""number"",
                ""exclusiveMinimum"": 0
              },
              ""crossbarThicknessMm"": {
                ""type"": ""number"",
                ""exclusiveMinimum"": 0
              },
              ""crossbarPitchMm"": {
                ""type"": ""number"",
                ""exclusiveMinimum"": 0
              },
              ""bandThicknessMm"": {
                ""type"": ""number"",
                ""exclusiveMinimum"": 0
              },
              ""role"": {
                ""type"": ""string"",
                ""minLength"": 1
              },
              ""crossbarShape"": {
                ""enum"": [
                  ""Round"",
                  ""Flat""
                ]
              }
            },
            ""oneOf"": [
              {
                ""properties"": {
                  ""crossbarShape"": {
                    ""const"": ""Round""
                  }
                },
                ""required"": [
                  ""crossbarDiameterMm""
                ],
                ""not"": {
                  ""anyOf"": [
                    {
                      ""required"": [
                        ""crossbarDepthMm""
                      ]
                    },
                    {
                      ""required"": [
                        ""crossbarThicknessMm""
                      ]
                    }
                  ]
                }
              },
              {
                ""properties"": {
                  ""crossbarShape"": {
                    ""const"": ""Flat""
                  }
                },
                ""required"": [
                  ""crossbarDepthMm"",
                  ""crossbarThicknessMm""
                ],
                ""not"": {
                  ""required"": [
                    ""crossbarDiameterMm""
                  ]
                }
              }
            ]
          },
          ""profileRevolution"": {
            ""type"": ""object"",
            ""additionalProperties"": false,
            ""required"": [
              ""axis"",
              ""radialDirection"",
              ""radiusMm"",
              ""sweepDeg"",
              ""role""
            ],
            ""properties"": {
              ""axis"": {
                ""type"": ""array"",
                ""minItems"": 3,
                ""maxItems"": 3,
                ""items"": {
                  ""type"": ""number""
                }
              },
              ""radialDirection"": {
                ""type"": ""array"",
                ""minItems"": 3,
                ""maxItems"": 3,
                ""items"": {
                  ""type"": ""number""
                }
              },
              ""radiusMm"": {
                ""type"": ""number"",
                ""exclusiveMinimum"": 0,
                ""maximum"": 10000000
              },
              ""sweepDeg"": {
                ""type"": ""number"",
                ""minimum"": -1080,
                ""maximum"": 1080
              },
              ""allowAxisTouch"": {
                ""type"": ""boolean""
              },
              ""helixRiseMm"": {
                ""type"": ""number"",
                ""minimum"": -1000000,
                ""maximum"": 1000000
              },
              ""curveSegments"": {
                ""type"": ""array"",
                ""minItems"": 1,
                ""items"": {
                  ""type"": ""object"",
                  ""additionalProperties"": false,
                  ""required"": [
                    ""type""
                  ],
                  ""properties"": {
                    ""type"": {
                      ""type"": ""string"",
                      ""enum"": [
                        ""line"",
                        ""arc"",
                        ""ellipseArc"",
                        ""spline""
                      ]
                    },
                    ""start"": {
                      ""type"": ""array"",
                      ""minItems"": 2,
                      ""maxItems"": 2,
                      ""items"": {
                        ""type"": ""number""
                      }
                    },
                    ""end"": {
                      ""type"": ""array"",
                      ""minItems"": 2,
                      ""maxItems"": 2,
                      ""items"": {
                        ""type"": ""number""
                      }
                    },
                    ""mid"": {
                      ""type"": ""array"",
                      ""minItems"": 2,
                      ""maxItems"": 2,
                      ""items"": {
                        ""type"": ""number""
                      }
                    },
                    ""center"": {
                      ""type"": ""array"",
                      ""minItems"": 2,
                      ""maxItems"": 2,
                      ""items"": {
                        ""type"": ""number""
                      }
                    },
                    ""semiAxisR"": {
                      ""type"": ""number"",
                      ""exclusiveMinimum"": 0
                    },
                    ""semiAxisZ"": {
                      ""type"": ""number"",
                      ""exclusiveMinimum"": 0
                    },
                    ""startAngleDeg"": {
                      ""type"": ""number""
                    },
                    ""endAngleDeg"": {
                      ""type"": ""number""
                    },
                    ""points"": {
                      ""type"": ""array"",
                      ""minItems"": 3,
                      ""items"": {
                        ""type"": ""array"",
                        ""minItems"": 2,
                        ""maxItems"": 2,
                        ""items"": {
                          ""type"": ""number""
                        }
                      }
                    }
                  }
                }
              },
              ""role"": {
                ""type"": ""string""
              },
              ""sourceId"": {
                ""type"": ""string""
              },
              ""profile"": {
                ""type"": ""array"",
                ""minItems"": 3,
                ""maxItems"": 128,
                ""items"": {
                  ""type"": ""array"",
                  ""minItems"": 2,
                  ""maxItems"": 2,
                  ""items"": {
                    ""type"": ""number""
                  }
                }
              },
              ""circularTube"": {
                ""type"": ""object"",
                ""additionalProperties"": false,
                ""required"": [
                  ""outerDiameterMm"",
                  ""wallThicknessMm""
                ],
                ""properties"": {
                  ""outerDiameterMm"": {
                    ""type"": ""number"",
                    ""exclusiveMinimum"": 0
                  },
                  ""wallThicknessMm"": {
                    ""type"": ""number"",
                    ""exclusiveMinimum"": 0
                  }
                }
              }
            },
            ""oneOf"": [
              {
                ""required"": [
                  ""profile""
                ],
                ""not"": {
                  ""anyOf"": [
                    {
                      ""required"": [
                        ""circularTube""
                      ]
                    },
                    {
                      ""required"": [
                        ""curveSegments""
                      ]
                    }
                  ]
                }
              },
              {
                ""required"": [
                  ""circularTube""
                ],
                ""not"": {
                  ""anyOf"": [
                    {
                      ""required"": [
                        ""profile""
                      ]
                    },
                    {
                      ""required"": [
                        ""curveSegments""
                      ]
                    }
                  ]
                }
              },
              {
                ""required"": [
                  ""curveSegments""
                ],
                ""not"": {
                  ""anyOf"": [
                    {
                      ""required"": [
                        ""profile""
                      ]
                    },
                    {
                      ""required"": [
                        ""circularTube""
                      ]
                    }
                  ]
                }
              }
            ]
          },
          ""sections"": {
            ""type"": ""object"",
            ""additionalProperties"": false,
            ""properties"": {
              ""columnSection"": {
                ""type"": ""string""
              },
              ""beamSection"": {
                ""type"": ""string""
              },
              ""braceSection"": {
                ""type"": ""string""
              },
              ""customSection"": {
                ""type"": ""object"",
                ""additionalProperties"": false,
                ""required"": [
                  ""shapeType"",
                  ""H"",
                  ""B"",
                  ""Tw"",
                  ""Tf""
                ],
                ""properties"": {
                  ""name"": {
                    ""type"": ""string""
                  },
                  ""shapeType"": {
                    ""type"": ""string"",
                    ""minLength"": 1
                  },
                  ""H"": {
                    ""type"": ""number"",
                    ""exclusiveMinimum"": 0
                  },
                  ""B"": {
                    ""type"": ""number"",
                    ""exclusiveMinimum"": 0
                  },
                  ""Tw"": {
                    ""type"": ""number"",
                    ""exclusiveMinimum"": 0
                  },
                  ""Tf"": {
                    ""type"": ""number"",
                    ""exclusiveMinimum"": 0
                  },
                  ""rootRadiusMm"": {
                    ""type"": ""number"",
                    ""minimum"": 0
                  },
                  ""outerCornerRadiusMm"": {
                    ""type"": ""number"",
                    ""minimum"": 0
                  },
                  ""innerCornerRadiusMm"": {
                    ""type"": ""number"",
                    ""minimum"": 0
                  }
                }
              }
            }
          },
          ""options"": {
            ""type"": ""object"",
            ""properties"": {
              ""sectionAlign"": {
                ""type"": ""string""
              },
              ""sectionOrientation"": {
                ""type"": ""string""
              },
              ""sectionRollDeg"": {
                ""type"": ""number"",
                ""minimum"": -360,
                ""maximum"": 360
              },
              ""memberTaperEndDiameterMm"": {
                ""type"": ""number"",
                ""exclusiveMinimum"": 0,
                ""maximum"": 100000
              },
              ""memberMachining"": {
                ""type"": ""string"",
                ""maxLength"": 16384,
                ""description"": ""Explicit H/S/R/N stock-leaf records or F,Start/End,hostOD,cx,cy,cz,dx,dy,dz circular branch fishmouth records in branch-local H/B/Z frame; max one per end, no mixed machining families. A verified single centered F may coexist with an ordinary cut at the opposite end.""
              },
              ""planAlign"": {
                ""type"": ""string""
              },
              ""baseType"": {
                ""type"": ""string"",
                ""enum"": [
".Replace("\r\n", "\n"));
            AppendIndentedJsonStringArray(sb, Enum.GetNames(typeof(ColumnBaseType)), 18);
            sb.Append(@"
                ]
              },
              ""stairLayout"": {
                ""type"": ""string"",
                ""enum"": [
".Replace("\r\n", "\n"));
            AppendIndentedJsonStringArray(sb, Enum.GetNames(typeof(StairLayoutMode)), 18);
            sb.Append(@"
                ]
              },
              ""supportRoot"": {
                ""type"": ""string"",
                ""enum"": [
".Replace("\r\n", "\n"));
            AppendIndentedJsonStringArray(sb, Enum.GetNames(typeof(SupportRootType)), 18);
            sb.Append(@"
                ]
              },
              ""pipeClamp"": {
                ""type"": ""string"",
                ""enum"": [
".Replace("\r\n", "\n"));
            AppendIndentedJsonStringArray(sb, Enum.GetNames(typeof(PipeClampType)), 18);
            sb.Append(@"
                ]
              },
              ""pipeNominalDia"": {
                ""type"": ""number"",
                ""minimum"": 15,
                ""maximum"": 2000
              },
              ""pipeCount"": {
                ""type"": ""integer"",
                ""minimum"": 1,
                ""maximum"": 12
              },
              ""zoneBaysXText"": {
                ""type"": ""string""
              },
              ""zoneBaysYText"": {
                ""type"": ""string""
              },
              ""rackTierCount"": {
                ""type"": ""integer"",
                ""minimum"": 0,
                ""maximum"": 6
              },
              ""rackBaySpacingsText"": {
                ""type"": ""string""
              },
              ""rackBraceMode"": {
                ""type"": ""string"",
                ""enum"": [
".Replace("\r\n", "\n"));
            AppendIndentedJsonStringArray(sb, Enum.GetNames(typeof(RackBraceMode)), 18);
            sb.Append(@"
                ]
              },
              ""pipeSpecsText"": {
                ""type"": ""string""
              },
              ""pipeSpacingsText"": {
                ""type"": ""string""
              },
              ""endPointOffsetZ"": {
                ""type"": ""number""
              },
              ""startCutYawDeg"": {
                ""type"": ""number"",
                ""minimum"": -60,
                ""maximum"": 60
              },
              ""startCutPitchDeg"": {
                ""type"": ""number"",
                ""minimum"": -60,
                ""maximum"": 60
              },
              ""endCutYawDeg"": {
                ""type"": ""number"",
                ""minimum"": -60,
                ""maximum"": 60
              },
              ""endCutPitchDeg"": {
                ""type"": ""number"",
                ""minimum"": -60,
                ""maximum"": 60
              },
              ""supportInverted"": {
                ""type"": ""boolean""
              },
              ""skipStartPost"": {
                ""type"": ""boolean""
              },
              ""stairTurnLeft"": {
                ""type"": ""boolean""
              },
              ""spiralStepCount"": {
                ""type"": ""integer"",
                ""minimum"": 0,
                ""maximum"": 2000
              },
              ""spiralTreadMode"": {
                ""type"": ""string"",
                ""enum"": [
                  ""FoldedPlate"",
                  ""WeldedAngle""
                ]
              },
              ""spiralTreadDepth"": {
                ""type"": ""number"",
                ""exclusiveMinimum"": 0
              },
              ""spiralTreadThickness"": {
                ""type"": ""number"",
                ""exclusiveMinimum"": 0
              },
              ""spiralTreadLipHeight"": {
                ""type"": ""number"",
                ""exclusiveMinimum"": 0
              },
              ""spiralAngleLeg"": {
                ""type"": ""number"",
                ""exclusiveMinimum"": 0
              },
              ""spiralAngleThickness"": {
                ""type"": ""number"",
                ""exclusiveMinimum"": 0
              },
              ""stairWellGap"": {
                ""type"": ""number"",
                ""minimum"": 0,
                ""maximum"": 2000
              },
              ""plateShapeMode"": {
                ""type"": ""string"",
                ""enum"": [
".Replace("\r\n", "\n"));
            AppendIndentedJsonStringArray(sb, Enum.GetNames(typeof(SteelPlateShapeMode)), 18);
            sb.Append(@"
                ]
              },
              ""plateOrientation"": {
                ""type"": ""string"",
                ""enum"": [
".Replace("\r\n", "\n"));
            AppendIndentedJsonStringArray(sb, Enum.GetNames(typeof(SteelPlateOrientation)), 18);
            sb.Append(@"
                ]
              },
              ""plateSurfaceType"": {
                ""type"": ""string"",
                ""enum"": [
".Replace("\r\n", "\n"));
            AppendIndentedJsonStringArray(sb, Enum.GetNames(typeof(SteelPlateSurfaceType)), 18);
            sb.Append(@"
                ]
              },
              ""plateContourSerialized"": {
                ""type"": ""string"",
                ""description"": ""Exact compact contour; Polygon supports line/circular A:cx,cy,r,startDeg,sweepDeg edges and C/R/S/M or G/J hole groups (bounded expanded holes). B90 is a strict single 90-degree bend with radius, three rotation angles, two wings and optional holes (max 250 characters).""
              },
              ""plateBoltEnabled"": {
                ""type"": ""boolean""
              },
              ""plateBoltRows"": {
                ""type"": ""integer"",
                ""minimum"": 1,
                ""maximum"": 20
              },
              ""plateBoltColumns"": {
                ""type"": ""integer"",
                ""minimum"": 1,
                ""maximum"": 20
              },
              ""plateBoltDiameter"": {
                ""type"": ""number"",
                ""minimum"": 6,
                ""maximum"": 64
              },
              ""plateBoltLength"": {
                ""type"": ""number""
              },
              ""plateBoltDesignation"": {
                ""type"": ""string""
              },
              ""plateBoltGrade"": {
                ""type"": ""string""
              },
              ""plateBoltEdgeMargin"": {
                ""type"": ""number""
              },
              ""basePlateThickness"": {
                ""type"": ""number"",
                ""minimum"": 6,
                ""maximum"": 100
              },
              ""basePlateMargin"": {
                ""type"": ""number""
              },
              ""baseStiffenerHeight"": {
                ""type"": ""number""
              },
              ""anchorBoltDia"": {
                ""type"": ""number"",
                ""minimum"": 12,
                ""maximum"": 64
              },
              ""anchorBoltCount"": {
                ""type"": ""integer"",
                ""minimum"": 2,
                ""maximum"": 16
              },
              ""pedestalWidth"": {
                ""type"": ""number""
              },
              ""pedestalLength"": {
                ""type"": ""number""
              },
              ""pedestalDepth"": {
                ""type"": ""number""
              },
              ""plateBottomWidth"": {
                ""type"": ""number""
              },
              ""plateBottomLength"": {
                ""type"": ""number""
              },
              ""plateWeirNotchWidth"": {
                ""type"": ""number""
              },
              ""plateWeirNotchDepth"": {
                ""type"": ""number""
              },
              ""plateWeirNotchCount"": {
                ""type"": ""integer"",
                ""minimum"": 1
              }
            },
            ""additionalProperties"": false
          },
          ""tag"": {
            ""type"": ""string""
          },
          ""placement"": {
            ""type"": ""object"",
            ""additionalProperties"": false,
            ""properties"": {
              ""mode"": {
                ""type"": ""string"",
                ""enum"": [
                  ""world"",
                  ""gridIntersection""
                ]
              },
              ""origin"": {
                ""type"": ""array"",
                ""minItems"": 3,
                ""maxItems"": 3,
                ""items"": {
                  ""type"": ""number""
                }
              },
              ""gridId"": {
                ""type"": ""string"",
                ""minLength"": 1
              },
              ""xAxis"": {
                ""type"": ""string""
              },
              ""yAxis"": {
                ""type"": ""string""
              },
              ""level"": {
                ""type"": ""number""
              },
              ""levelLabel"": {
                ""type"": ""string""
              },
              ""offset"": {
                ""type"": ""array"",
                ""minItems"": 3,
                ""maxItems"": 3,
                ""items"": {
                  ""type"": ""number""
                }
              },
              ""rotationDeg"": {
                ""type"": ""number""
              }
            }
          },
          ""geometry"": {
            ""type"": ""object"",
            ""additionalProperties"": false,
            ""properties"": {
              ""span"": {
                ""type"": ""number""
              },
              ""length"": {
                ""type"": ""number""
              },
              ""height"": {
                ""type"": ""number""
              },
              ""subHeight"": {
                ""type"": ""number""
              },
              ""bayCount"": {
                ""type"": ""integer""
              },
              ""wallThicknessMm"": {
                ""type"": ""number""
              },
              ""diameterMm"": {
                ""type"": ""number""
              },
              ""plateThicknessMm"": {
                ""type"": ""number""
              }
            }
          },
          ""material"": {
            ""type"": ""string""
          },
          ""decomposeToMembers"": {
            ""type"": ""boolean""
          },
          ""engineering"": {
            ""type"": ""object"",
            ""additionalProperties"": false,
            ""properties"": {
              ""steelGrade"": {
                ""type"": ""string""
              },
              ""importanceFactorGamma0"": {
                ""type"": ""number""
              },
              ""uniformLoadKnPerM"": {
                ""type"": ""number""
              },
              ""areaLoadKnPerM2"": {
                ""type"": ""number""
              },
              ""concentratedLoadKn"": {
                ""type"": ""number""
              },
              ""windPressureKnPerM2"": {
                ""type"": ""number""
              }
            }
          }
        },
        ""additionalProperties"": false
      }
    },
    ""connections"": {
      ""type"": ""array"",
      ""items"": {
        ""type"": ""object"",
        ""required"": [
          ""id"",
          ""connectionType""
        ],
        ""allOf"": [
          {
            ""if"": {
              ""properties"": {
                ""connectionType"": {
                  ""const"": ""ThroughBolt""
                }
              }
            },
            ""then"": {
              ""required"": [
                ""placement"",
                ""members"",
                ""detailing""
              ],
              ""properties"": {
                ""placement"": {
                  ""type"": ""object"",
                  ""additionalProperties"": false,
                  ""required"": [
                    ""mode"",
                    ""origin""
                  ],
                  ""properties"": {
                    ""mode"": {
                      ""const"": ""world""
                    },
                    ""origin"": {
                      ""type"": ""array"",
                      ""minItems"": 3,
                      ""maxItems"": 3,
                      ""items"": {
                        ""type"": ""number""
                      }
                    },
                    ""rotationDeg"": {
                      ""const"": 0
                    }
                  }
                },
                ""members"": {
                  ""type"": ""object"",
                  ""additionalProperties"": false,
                  ""required"": [
                    ""mainRef"",
                    ""secondaryRef""
                  ],
                  ""properties"": {
                    ""mainRef"": {
                      ""type"": ""string"",
                      ""minLength"": 1
                    },
                    ""secondaryRef"": {
                      ""type"": ""string"",
                      ""minLength"": 1
                    }
                  }
                },
                ""detailing"": {
                  ""type"": ""object"",
                  ""additionalProperties"": false,
                  ""required"": [
                    ""boltDesignation"",
                    ""boltLengthMm"",
                    ""washerBoreMm"",
                    ""nutAcrossFlatsMm""
                  ],
                  ""properties"": {
                    ""boltDesignation"": {
                      ""type"": ""string"",
                      ""minLength"": 1
                    },
                    ""boltLengthMm"": {
                      ""type"": ""number"",
                      ""exclusiveMinimum"": 0,
                      ""maximum"": 1000
                    },
                    ""washerBoreMm"": {
                      ""type"": ""number"",
                      ""exclusiveMinimum"": 0
                    },
                    ""nutAcrossFlatsMm"": {
                      ""type"": ""number"",
                      ""exclusiveMinimum"": 0
                    }
                  }
                }
              },
              ""not"": {
                ""anyOf"": [
                  {
                    ""required"": [
                      ""loads""
                    ]
                  },
                  {
                    ""required"": [
                      ""frame""
                    ]
                  }
                ]
              }
            }
          }
        ],
        ""properties"": {
          ""id"": {
            ""type"": ""string"",
            ""minLength"": 1
          },
          ""connectionType"": {
            ""type"": ""string"",
            ""enum"": [
".Replace("\r\n", "\n"));
            AppendIndentedJsonStringArray(sb, connNames.Concat(new[] { DslThroughBolt.Type }).ToArray(), 14);
            sb.Append(@"
            ]
          },
          ""placement"": {
            ""type"": ""object"",
            ""additionalProperties"": false,
            ""properties"": {
              ""mode"": {
                ""type"": ""string"",
                ""enum"": [
                  ""world"",
                  ""gridIntersection""
                ]
              },
              ""origin"": {
                ""type"": ""array"",
                ""minItems"": 3,
                ""maxItems"": 3,
                ""items"": {
                  ""type"": ""number""
                }
              },
              ""gridId"": {
                ""type"": ""string"",
                ""minLength"": 1
              },
              ""xAxis"": {
                ""type"": ""string""
              },
              ""yAxis"": {
                ""type"": ""string""
              },
              ""level"": {
                ""type"": ""number""
              },
              ""levelLabel"": {
                ""type"": ""string""
              },
              ""offset"": {
                ""type"": ""array"",
                ""minItems"": 3,
                ""maxItems"": 3,
                ""items"": {
                  ""type"": ""number""
                }
              },
              ""rotationDeg"": {
                ""type"": ""number""
              }
            }
          },
          ""frame"": {
            ""type"": ""object"",
            ""additionalProperties"": false,
            ""properties"": {
              ""mainAxis"": {
                ""type"": ""array"",
                ""minItems"": 3,
                ""maxItems"": 3,
                ""items"": {
                  ""type"": ""number""
                }
              },
              ""secondaryAxis"": {
                ""type"": ""array"",
                ""minItems"": 3,
                ""maxItems"": 3,
                ""items"": {
                  ""type"": ""number""
                }
              }
            }
          },
          ""members"": {
            ""type"": ""object"",
            ""additionalProperties"": false,
            ""properties"": {
              ""mainRef"": {
                ""type"": ""string""
              },
              ""secondaryRef"": {
                ""type"": ""string""
              },
              ""mainSection"": {
                ""type"": ""string""
              },
              ""secondarySection"": {
                ""type"": ""string""
              },
              ""mainSteelGrade"": {
                ""type"": ""string""
              },
              ""secondarySteelGrade"": {
                ""type"": ""string""
              },
              ""plateSteelGrade"": {
                ""type"": ""string""
              },
              ""intersectionAngleDeg"": {
                ""type"": ""number""
              }
            }
          },
          ""loads"": {
            ""type"": ""object"",
            ""additionalProperties"": false,
            ""properties"": {
              ""shearKn"": {
                ""type"": ""number""
              },
              ""momentKnM"": {
                ""type"": ""number""
              },
              ""axialKn"": {
                ""type"": ""number""
              },
              ""seismicIntensity"": {
                ""type"": ""integer""
              },
              ""importanceFactorGamma0"": {
                ""type"": ""number""
              },
              ""seismicFactorGammaRE"": {
                ""type"": ""number""
              }
            }
          },
          ""detailing"": {
            ""type"": ""object"",
            ""additionalProperties"": false,
            ""properties"": {
              ""plateThicknessMm"": {
                ""type"": ""number""
              },
              ""plateWidthMm"": {
                ""type"": ""number""
              },
              ""plateHeightMm"": {
                ""type"": ""number""
              },
              ""isExtendedEndPlate"": {
                ""type"": ""boolean""
              },
              ""endPlateTopExtensionMm"": {
                ""type"": ""number""
              },
              ""endPlateBottomExtensionMm"": {
                ""type"": ""number""
              },
              ""hasColumnWebStiffener"": {
                ""type"": ""boolean""
              },
              ""columnStiffenerThicknessMm"": {
                ""type"": ""number""
              },
              ""hasEndPlateStiffener"": {
                ""type"": ""boolean""
              },
              ""endPlateStiffenerThicknessMm"": {
                ""type"": ""number""
              },
              ""boltKind"": {
                ""type"": ""string""
              },
              ""boltGrade"": {
                ""type"": ""string""
              },
              ""boltDesignation"": {
                ""type"": ""string""
              },
              ""boltDiameterMm"": {
                ""type"": ""number""
              },
              ""boltLengthMm"": {
                ""type"": ""number""
              },
              ""washerBoreMm"": {
                ""type"": ""number""
              },
              ""nutAcrossFlatsMm"": {
                ""type"": ""number""
              },
              ""boltRows"": {
                ""type"": ""integer""
              },
              ""boltColumns"": {
                ""type"": ""integer""
              },
              ""boltPitchMm"": {
                ""type"": ""number""
              },
              ""boltGaugeMm"": {
                ""type"": ""number""
              },
              ""edgeDistanceMm"": {
                ""type"": ""number""
              },
              ""endDistanceMm"": {
                ""type"": ""number""
              },
              ""weldElectrode"": {
                ""type"": ""string""
              },
              ""weldQualityGrade"": {
                ""type"": ""string""
              },
              ""isFlangeFullPenetrationWeld"": {
                ""type"": ""boolean""
              },
              ""webFilletLegMm"": {
                ""type"": ""number""
              },
              ""flangeFilletLegMm"": {
                ""type"": ""number""
              },
              ""isRectangularTubularJoint"": {
                ""type"": ""boolean""
              },
              ""tubularGapMm"": {
                ""type"": ""number""
              },
              ""kkOutOfPlaneAngleDeg"": {
                ""type"": ""number""
              },
              ""kkLongitudinalGapMm"": {
                ""type"": ""number""
              },
              ""kkTransverseGapMm"": {
                ""type"": ""number""
              },
              ""castLegCount"": {
                ""type"": ""integer""
              },
              ""castTransitionRadiusMm"": {
                ""type"": ""number""
              },
              ""damperPinDiameterMm"": {
                ""type"": ""number""
              },
              ""damperPinHoleDiameterMm"": {
                ""type"": ""number""
              },
              ""damperEarEndDistMm"": {
                ""type"": ""number""
              },
              ""uRibCutoutKind"": {
                ""type"": ""string""
              },
              ""deckPlateThicknessMm"": {
                ""type"": ""number""
              },
              ""uRibCutoutRadiusMm"": {
                ""type"": ""number""
              },
              ""xBraceCrossingClearanceMm"": {
                ""type"": ""number""
              },
              ""xBraceCrossingAngleDeg"": {
                ""type"": ""number""
              }
            }
          },
          ""connectionId"": {
            ""type"": ""string""
          },
          ""nodeLabel"": {
            ""type"": ""string""
          }
        },
        ""additionalProperties"": false
      }
    },
    ""assemblyGroups"": {
      ""type"": ""array"",
      ""items"": {
        ""type"": ""object"",
        ""additionalProperties"": false,
        ""required"": [
          ""groupName"",
          ""memberRefs""
        ],
        ""properties"": {
          ""groupName"": {
            ""type"": ""string"",
            ""minLength"": 1
          },
          ""memberRefs"": {
            ""type"": ""array"",
            ""minItems"": 1,
            ""items"": {
              ""type"": ""string"",
              ""minLength"": 1
            }
          }
        }
      }
    },
    ""customSections"": {
      ""type"": ""array"",
      ""items"": {
        ""type"": ""object"",
        ""additionalProperties"": false,
        ""required"": [
          ""name"",
          ""shapeType"",
          ""H"",
          ""B"",
          ""Tw"",
          ""Tf""
        ],
        ""properties"": {
          ""name"": {
            ""type"": ""string"",
            ""minLength"": 1
          },
          ""shapeType"": {
            ""type"": ""string"",
            ""minLength"": 1
          },
          ""H"": {
            ""type"": ""number"",
            ""exclusiveMinimum"": 0
          },
          ""B"": {
            ""type"": ""number"",
            ""exclusiveMinimum"": 0
          },
          ""Tw"": {
            ""type"": ""number"",
            ""exclusiveMinimum"": 0
          },
          ""Tf"": {
            ""type"": ""number"",
            ""exclusiveMinimum"": 0
          },
          ""rootRadiusMm"": {
            ""type"": ""number"",
            ""minimum"": 0
          },
          ""outerCornerRadiusMm"": {
            ""type"": ""number"",
            ""minimum"": 0
          },
          ""innerCornerRadiusMm"": {
            ""type"": ""number"",
            ""minimum"": 0
          }
        }
      }
    }
  },
  ""additionalProperties"": false
}
".Replace("\r\n", "\n"));
            return sb.ToString();
        }

        /// <summary>
        /// 导出参数化装配配方 assembly-parameters-v2.schema.json（单一权威真源）。
        /// 修改参数化配方 Schema 必须仅在此处修改并同步到 skills 与 workbench 两份资源副本，禁止手工修改副本。
        /// </summary>
        public static string ExportAssemblyParametersSchemaJson()
        {
            return @"{
  ""$schema"": ""https://json-schema.org/draft/2020-12/schema"",
  ""title"": ""SteelStructureSuite assembly parameter recipe v1/v2"",
  ""description"": ""Shape contract only. Runtime also validates source hash, bounds, catalogue entries, original repeat identity and exact contacts."",
  ""type"": ""object"",
  ""additionalProperties"": false,
  ""properties"": {
    ""version"": {
      ""enum"": [
        1,
        2
      ]
    },
    ""sourceSha256"": {
      ""type"": ""string"",
      ""pattern"": ""^[a-f0-9]{64}$""
    },
    ""parameters"": {
      ""type"": ""array"",
      ""items"": {
        ""$ref"": ""#/$defs/parameter""
      },
      ""minItems"": 1,
      ""maxItems"": 64
    },
    ""bindings"": {
      ""type"": ""array"",
      ""items"": {
        ""$ref"": ""#/$defs/binding""
      },
      ""minItems"": 1,
      ""maxItems"": 20000
    },
    ""constraints"": {
      ""type"": ""array"",
      ""items"": {
        ""$ref"": ""#/$defs/constraint""
      },
      ""minItems"": 0,
      ""maxItems"": 20000
    },
    ""contacts"": {
      ""type"": ""array"",
      ""items"": {
        ""type"": ""array"",
        ""items"": {
          ""type"": ""string"",
          ""minLength"": 1
        },
        ""minItems"": 2,
        ""maxItems"": 2,
        ""uniqueItems"": true
      },
      ""minItems"": 0,
      ""maxItems"": 20000
    },
    ""repeats"": {
      ""type"": ""array"",
      ""items"": {
        ""$ref"": ""#/$defs/repeat""
      },
      ""minItems"": 1,
      ""maxItems"": 32
    },
    ""holeArrays"": {
      ""type"": ""array"",
      ""items"": {
        ""$ref"": ""#/$defs/centeredHoleArray""
      },
      ""minItems"": 1,
      ""maxItems"": 64
    },
    ""presets"": {
      ""type"": ""array"",
      ""items"": {
        ""$ref"": ""#/$defs/preset""
      },
      ""minItems"": 1,
      ""maxItems"": 64
    },
    ""visibilityRules"": {
      ""type"": ""array"",
      ""items"": {
        ""$ref"": ""#/$defs/visibilityRule""
      },
      ""minItems"": 0,
      ""maxItems"": 256
    }
  },
  ""required"": [
    ""version"",
    ""sourceSha256"",
    ""parameters"",
    ""bindings""
  ],
  ""allOf"": [
    {
      ""if"": {
        ""properties"": {
          ""version"": {
            ""const"": 2
          }
        }
      },
      ""then"": {
        ""required"": [
          ""repeats""
        ],
        ""not"": {
          ""required"": [
            ""holeArrays""
          ]
        }
      },
      ""else"": {
        ""not"": {
          ""required"": [
            ""repeats""
          ]
        }
      }
    }
  ],
  ""$defs"": {
    ""visibilityRule"": {
      ""type"": ""object"",
      ""additionalProperties"": false,
      ""properties"": {
        ""nodeId"": {
          ""type"": ""string"",
          ""minLength"": 1
        },
        ""nodePrefix"": {
          ""type"": ""string"",
          ""minLength"": 1
        },
        ""visibleWhen"": {
          ""type"": ""string"",
          ""minLength"": 1
        },
        ""description"": {
          ""type"": ""string""
        }
      },
      ""required"": [
        ""visibleWhen""
      ]
    },
    ""preset"": {
      ""type"": ""object"",
      ""additionalProperties"": false,
      ""properties"": {
        ""name"": {
          ""type"": ""string"",
          ""minLength"": 1
        },
        ""label"": {
          ""type"": ""string""
        },
        ""displayName"": {
          ""type"": ""string""
        },
        ""description"": {
          ""type"": ""string""
        },
        ""values"": {
          ""type"": ""object"",
          ""additionalProperties"": {
            ""type"": ""string""
          }
        }
      },
      ""required"": [
        ""name"",
        ""values""
      ]
    },
    ""term"": {
      ""type"": ""object"",
      ""additionalProperties"": false,
      ""properties"": {
        ""parameter"": {
          ""type"": ""string"",
          ""pattern"": ""^[A-Za-z][A-Za-z0-9_]{0,63}$""
        },
        ""coefficient"": {
          ""type"": ""number"",
          ""minimum"": -1000000.0,
          ""maximum"": 1000000.0
        },
        ""dimension"": {
          ""enum"": [
            ""H"",
            ""B"",
            ""Tw"",
            ""Tf""
          ]
        }
      },
      ""required"": [
        ""parameter"",
        ""coefficient""
      ]
    },
    ""parameter"": {
      ""type"": ""object"",
      ""additionalProperties"": false,
      ""properties"": {
        ""name"": {
          ""type"": ""string"",
          ""pattern"": ""^[A-Za-z][A-Za-z0-9_]{0,63}$""
        },
        ""type"": {
          ""enum"": [
            ""length"",
            ""integer"",
            ""section"",
            ""angle""
          ]
        },
        ""defaultValue"": {
          ""type"": ""string"",
          ""minLength"": 1
        },
        ""min"": {
          ""type"": ""number"",
          ""minimum"": -359.999,
          ""maximum"": 1000000.0
        },
        ""max"": {
          ""type"": ""number"",
          ""minimum"": -359.999,
          ""maximum"": 1000000.0
        },
        ""choices"": {
          ""type"": ""array"",
          ""items"": {
            ""type"": ""string"",
            ""minLength"": 1
          },
          ""minItems"": 1,
          ""maxItems"": 128
        },
        ""label"": {
          ""type"": ""string""
        },
        ""displayName"": {
          ""type"": ""string""
        },
        ""description"": {
          ""type"": ""string""
        },
        ""group"": {
          ""type"": ""string""
        },
        ""order"": {
          ""type"": ""integer""
        },
        ""unit"": {
          ""type"": ""string""
        },
        ""visibleWhen"": {
          ""type"": ""string""
        },
        ""enabledWhen"": {
          ""type"": ""string""
        }
      },
      ""required"": [
        ""name"",
        ""type"",
        ""defaultValue""
      ],
      ""allOf"": [
        {
          ""if"": {
            ""properties"": {
              ""type"": {
                ""const"": ""section""
              }
            }
          },
          ""then"": {
            ""required"": [
              ""choices""
            ]
          },
          ""else"": {
            ""required"": [
              ""min"",
              ""max""
            ]
          }
        },
        {
          ""if"": {
            ""properties"": {
              ""type"": {
                ""const"": ""angle""
              }
            }
          },
          ""then"": {
            ""properties"": {
              ""min"": {
                ""maximum"": 359.999
              },
              ""max"": {
                ""maximum"": 359.999
              }
            }
          },
          ""else"": {
            ""properties"": {
              ""min"": {
                ""minimum"": 0
              },
              ""max"": {
                ""minimum"": 0
              }
            }
          }
        }
      ]
    },
    ""expression"": {
      ""type"": ""object"",
      ""additionalProperties"": false,
      ""properties"": {
        ""constant"": {
          ""type"": ""number"",
          ""minimum"": -100000000.0,
          ""maximum"": 100000000.0
        },
        ""terms"": {
          ""type"": ""array"",
          ""items"": {
            ""$ref"": ""#/$defs/term""
          },
          ""minItems"": 1,
          ""maxItems"": 32
        },
        ""op"": {
          ""type"": ""string"",
          ""enum"": [
            ""hypot"",
            ""atan2"",
            ""min"",
            ""max"",
            ""floor""
          ]
        },
        ""args"": {
          ""type"": ""array"",
          ""items"": {
            ""$ref"": ""#/$defs/expression""
          },
          ""minItems"": 1,
          ""maxItems"": 4
        }
      },
      ""oneOf"": [
        {
          ""required"": [
            ""terms""
          ],
          ""not"": {
            ""anyOf"": [
              {
                ""required"": [
                  ""op""
                ]
              },
              {
                ""required"": [
                  ""args""
                ]
              }
            ]
          }
        },
        {
          ""required"": [
            ""op"",
            ""args""
          ],
          ""not"": {
            ""required"": [
              ""terms""
            ]
          }
        }
      ]
    },
    ""constraint"": {
      ""type"": ""object"",
      ""additionalProperties"": false,
      ""properties"": {
        ""description"": {
          ""type"": ""string"",
          ""minLength"": 1
        },
        ""minimum"": {
          ""type"": ""number""
        },
        ""constant"": {
          ""type"": ""number"",
          ""minimum"": -100000000.0,
          ""maximum"": 100000000.0
        },
        ""terms"": {
          ""type"": ""array"",
          ""items"": {
            ""$ref"": ""#/$defs/term""
          },
          ""minItems"": 1,
          ""maxItems"": 32
        }
      },
      ""required"": [
        ""description"",
        ""minimum"",
        ""terms""
      ]
    },
    ""binding"": {
      ""type"": ""object"",
      ""additionalProperties"": false,
      ""properties"": {
        ""nodeId"": {
          ""type"": ""string"",
          ""minLength"": 1
        },
        ""target"": {
          ""anyOf"": [
            {
              ""enum"": [
                ""originX"",
                ""originY"",
                ""originZ"",
                ""span"",
                ""length"",
                ""height"",
                ""plateThicknessMm"",
                ""bayCount"",
                ""endPointOffsetZ"",
                ""columnSection"",
                ""beamSection"",
                ""braceSection"",
                ""gratingLengthMm"",
                ""gratingWidthMm"",
                ""gratingBearingDepthMm"",
                ""gratingBearingThicknessMm"",
                ""gratingBearingPitchMm"",
                ""gratingCrossbarDiameterMm"",
                ""gratingCrossbarDepthMm"",
                ""gratingCrossbarThicknessMm"",
                ""gratingCrossbarPitchMm"",
                ""gratingBandThicknessMm"",
                ""sphericalCap.baseDiameterMm"",
                ""sphericalCap.riseMm"",
                ""sphericalCap.wallThicknessMm"",
                ""ellipsoidalHead.outerDiameterMm"",
                ""ellipsoidalHead.riseMm"",
                ""ellipsoidalHead.straightFlangeMm"",
                ""ellipsoidalHead.wallThicknessMm"",
                ""tankShell.diameterMm"",
                ""tankShell.totalHeightMm"",
                ""tankSpiralStair.tankDiameterMm"",
                ""tankSpiralStair.totalHeightMm"",
                ""tankSpiralStair.startAngleDeg"",
                ""tankSpiralStair.slopeDeg"",
                ""tankSpiralStair.stairWidthMm"",
                ""tankSpiralStair.innerClearanceMm"",
                ""tankSpiralStair.stepRiseMm"",
                ""tankSpiralStair.handrailHeightMm"",
                ""tankRoofPlatform.tankDiameterMm"",
                ""tankRoofPlatform.elevationMm"",
                ""tankRoofPlatform.innerRadiusMm"",
                ""tankRoofPlatform.outerRadiusMm"",
                ""tankRoofPlatform.startAngleDeg"",
                ""tankRoofPlatform.sweepAngleDeg"",
                ""tankRoofPlatform.deckThicknessMm"",
                ""tankRoofPlatform.supportHeightMm"",
                ""tankRoofPlatform.handrailHeightMm"",
                ""saddleSupport.vesselOuterDiameterMm"",
                ""saddleSupport.wrapAngleDeg"",
                ""saddleSupport.centerHeightMm"",
                ""saddleSupport.saddleWidthMm"",
                ""saddleSupport.webThicknessMm"",
                ""saddleSupport.wearPlateThicknessMm"",
                ""saddleSupport.basePlateLengthMm"",
                ""saddleSupport.basePlateWidthMm"",
                ""saddleSupport.basePlateThicknessMm"",
                ""saddleSupport.anchorBoltDiameterMm"",
                ""saddleSupport.anchorBoltSpacingYmm"",
                ""clippedStockSection"",
                ""gratingNoseProjectionMm"",
                ""gratingNoseThicknessMm""
              ]
            },
            {
              ""type"": ""string"",
              ""pattern"": ""^profileExtrusion\\.(?:lengthMm|profile\\[(?:0|[1-9][0-9]{0,2})\\]\\[[01]\\]|holes\\[(?:0|[1-9][0-9]{0,2})\\]\\[[012]\\])$""
            },
            {
              ""type"": ""string"",
              ""pattern"": ""^profileRevolution\\.(?:radiusMm|sweepDeg|circularTube\\.(?:outerDiameterMm|wallThicknessMm)|profile\\[(?:0|[1-9][0-9]{0,2})\\]\\[[01]\\])$""
            },
            {
              ""pattern"": ""^options\\.memberMachining\\[(0|[1-9][0-9]{0,2})\\]\\.(?:station|fishmouthEndStation)$"",
              ""type"": ""string""
            },
            {
              ""type"": ""string"",
              ""pattern"": ""^circularTubePath\\.(?:outerDiameterMm|wallThicknessMm|startCapMm|endCapMm|helixRadiusMm|helixRiseMm|helixSweepDeg|points\\[(?:0|[1-9][0-9]?)\\]\\[[01]\\]|cornerRadiiMm\\[(?:0|[1-9][0-9]?)\\])$""
            },
            {
              ""type"": ""string"",
              ""pattern"": ""^clippedSteelStock\\.(?:spanMm|deltaZMm|sectionRollDeg|clipPlanes\\[[0-7]\\]\\.point\\[[012]\\])$""
            },
            {
              ""type"": ""string"",
              ""pattern"": ""^clippedSteelStock\\.memberMachining\\[(?:0|[1-9][0-9]{0,2})\\]\\.(?:station|offset)$""
            },
            {
              ""type"": ""string"",
              ""pattern"": ""^profileExtrusion\\.(?:clipPlanes\\[[0-7]\\]\\.point|transverseBores\\[(?:0|[1-9][0-9]{0,2})\\]\\.center)\\[[012]\\]$""
            }
          ]
        },
        ""parameter"": {
          ""type"": ""string"",
          ""pattern"": ""^[A-Za-z][A-Za-z0-9_]{0,63}$""
        },
        ""constant"": {
          ""type"": ""number"",
          ""minimum"": -100000000.0,
          ""maximum"": 100000000.0
        },
        ""terms"": {
          ""type"": ""array"",
          ""items"": {
            ""$ref"": ""#/$defs/term""
          },
          ""minItems"": 1,
          ""maxItems"": 32
        },
        ""op"": {
          ""type"": ""string"",
          ""enum"": [
            ""hypot"",
            ""atan2"",
            ""min"",
            ""max"",
            ""floor""
          ]
        },
        ""args"": {
          ""type"": ""array"",
          ""items"": {
            ""$ref"": ""#/$defs/expression""
          },
          ""minItems"": 1,
          ""maxItems"": 4
        }
      },
      ""required"": [
        ""nodeId"",
        ""target""
      ],
      ""allOf"": [
        {
          ""if"": {
            ""properties"": {
              ""target"": {
                ""enum"": [
                  ""columnSection"",
                  ""beamSection"",
                  ""braceSection"",
                  ""clippedStockSection""
                ]
              }
            }
          },
          ""then"": {
            ""required"": [
              ""parameter""
            ],
            ""not"": {
              ""anyOf"": [
                {
                  ""required"": [
                    ""terms""
                  ]
                },
                {
                  ""required"": [
                    ""op""
                  ]
                },
                {
                  ""required"": [
                    ""args""
                  ]
                }
              ]
            }
          },
          ""else"": {
            ""not"": {
              ""required"": [
                ""parameter""
              ]
            },
            ""oneOf"": [
              {
                ""required"": [
                  ""terms""
                ],
                ""not"": {
                  ""anyOf"": [
                    {
                      ""required"": [
                        ""op""
                      ]
                    },
                    {
                      ""required"": [
                        ""args""
                      ]
                    }
                  ]
                }
              },
              {
                ""required"": [
                  ""op"",
                  ""args""
                ],
                ""not"": {
                  ""required"": [
                    ""terms""
                  ]
                }
              }
            ]
          }
        }
      ]
    },
    ""repeat"": {
      ""type"": ""object"",
      ""additionalProperties"": false,
      ""properties"": {
        ""nodePrefix"": {
          ""type"": ""string"",
          ""pattern"": ""^[A-Za-z][A-Za-z0-9_]{0,63}$""
        },
        ""idDigits"": {
          ""type"": ""integer"",
          ""minimum"": 1,
          ""maximum"": 3
        },
        ""countParameter"": {
          ""type"": ""string"",
          ""pattern"": ""^[A-Za-z][A-Za-z0-9_]{0,63}$""
        },
        ""axis"": {
          ""enum"": [
            ""X"",
            ""Y"",
            ""Z""
          ]
        },
        ""start"": {
          ""$ref"": ""#/$defs/expression""
        },
        ""end"": {
          ""$ref"": ""#/$defs/expression""
        },
        ""minimumSpacing"": {
          ""$ref"": ""#/$defs/expression""
        },
        ""contactTargets"": {
          ""type"": ""array"",
          ""items"": {
            ""type"": ""string"",
            ""minLength"": 1
          },
          ""minItems"": 1,
          ""maxItems"": 500,
          ""uniqueItems"": true
        }
      },
      ""required"": [
        ""nodePrefix"",
        ""idDigits"",
        ""countParameter"",
        ""axis"",
        ""start"",
        ""end"",
        ""minimumSpacing"",
        ""contactTargets""
      ]
    },
    ""centeredHoleArray"": {
      ""type"": ""object"",
      ""additionalProperties"": false,
      ""required"": [
        ""nodeId"",
        ""diameterMm"",
        ""pitchUMm"",
        ""pitchVMm"",
        ""rowCount"",
        ""columnLengthMm""
      ],
      ""properties"": {
        ""nodeId"": {
          ""type"": ""string"",
          ""minLength"": 1
        },
        ""diameterMm"": {
          ""type"": ""number"",
          ""minimum"": 0.1,
          ""maximum"": 200
        },
        ""pitchUMm"": {
          ""type"": ""number"",
          ""exclusiveMinimum"": 0.1,
          ""maximum"": 1000000
        },
        ""pitchVMm"": {
          ""type"": ""number"",
          ""exclusiveMinimum"": 0.1,
          ""maximum"": 1000000
        },
        ""rowCount"": {
          ""type"": ""integer"",
          ""minimum"": 1,
          ""maximum"": 128
        },
        ""columnLengthMm"": {
          ""$ref"": ""#/$defs/expression""
        },
        ""exclusions"": {
          ""type"": ""array"",
          ""maxItems"": 8,
          ""items"": {
            ""$ref"": ""#/$defs/holeExclusion""
          }
        }
      }
    },
    ""holeExclusion"": {
      ""type"": ""object"",
      ""additionalProperties"": false,
      ""required"": [
        ""minU"",
        ""maxU"",
        ""minV"",
        ""maxV""
      ],
      ""properties"": {
        ""minU"": {
          ""$ref"": ""#/$defs/expression""
        },
        ""maxU"": {
          ""$ref"": ""#/$defs/expression""
        },
        ""minV"": {
          ""$ref"": ""#/$defs/expression""
        },
        ""maxV"": {
          ""$ref"": ""#/$defs/expression""
        }
      }
    }
  }
}
".Replace("\r\n", "\n");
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
            string assemblyParamsSchemaPath = Path.Combine(outputDir, "assembly-parameters-v2.schema.json");

            var utf8NoBom = new UTF8Encoding(false);
            File.WriteAllText(indexPath, DslJsonCodec.SerializeObject(index), utf8NoBom);
            File.WriteAllText(sectionsPath, DslJsonCodec.SerializeObject(sections), utf8NoBom);
            File.WriteAllText(boltsPath, DslJsonCodec.SerializeObject(bolts), utf8NoBom);
            File.WriteAllText(schemaPath, ExportDslSchemaJson(), utf8NoBom);
            File.WriteAllText(contractPath, ExportValidationContractJson(), utf8NoBom);
            File.WriteAllText(assemblyParamsSchemaPath, ExportAssemblyParametersSchemaJson(), utf8NoBom);

            return new DslCatalogExportSummary
            {
                OutputDirectory = outputDir,
                CapabilityIndexPath = indexPath,
                SectionsCompactPath = sectionsPath,
                BoltsCompactPath = boltsPath,
                DslSchemaPath = schemaPath,
                DslValidationContractPath = contractPath,
                AssemblyParametersSchemaPath = assemblyParamsSchemaPath,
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

        private static void AppendIndentedJsonStringArray(StringBuilder sb, string[] items, int indentSpaces)
        {
            string indent = new string(' ', indentSpaces);
            for (int i = 0; i < items.Length; i++)
            {
                sb.Append(indent).Append('"').Append(items[i]).Append('"');
                if (i < items.Length - 1) sb.Append(",\n");
            }
        }
    }
}

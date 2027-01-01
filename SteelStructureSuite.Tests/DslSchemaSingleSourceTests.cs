// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using SteelStructureSuite.Domain.Dsl;
using SteelStructureSuite.Services.Dsl;
using Xunit;

namespace SteelStructureSuite.Tests
{
    /// <summary>
    /// Schema 单一真源门禁测试：
    /// 验证 C# DslCapabilityCatalogExporter 导出的 dsl-v1.0.schema.json 与
    /// assembly-parameters-v2.schema.json 与 skills / workbench 两份静态资源副本逐字节与结构一致。
    /// 修改 Schema 必须从 C# 导出器修改后通过 tools/sync_dsl_schemas.py 同步到两处副本，禁止手工修改副本。
    /// </summary>
    public class DslSchemaSingleSourceTests
    {
        private static string TryLocateRepoRoot()
        {
            string dir = AppContext.BaseDirectory;
            for (int i = 0; i < 8 && !string.IsNullOrEmpty(dir); i++)
            {
                if (File.Exists(Path.Combine(dir, "SteelStructureSuite.sln")) &&
                    Directory.Exists(Path.Combine(dir, "skills")) &&
                    Directory.Exists(Path.Combine(dir, "workbench")))
                {
                    return dir;
                }
                DirectoryInfo parent = Directory.GetParent(dir);
                dir = parent == null ? null : parent.FullName;
            }
            return null;
        }

        private static string NormalizeLf(string text)
            => (text ?? string.Empty).Replace("\r\n", "\n").TrimEnd('\n') + "\n";

        private static bool JsonElementsEqual(JsonElement a, JsonElement b)
        {
            if (a.ValueKind != b.ValueKind) return false;
            switch (a.ValueKind)
            {
                case JsonValueKind.Object:
                {
                    var mapA = a.EnumerateObject().ToDictionary(p => p.Name, p => p.Value, StringComparer.Ordinal);
                    var mapB = b.EnumerateObject().ToDictionary(p => p.Name, p => p.Value, StringComparer.Ordinal);
                    if (mapA.Count != mapB.Count) return false;
                    foreach (var kv in mapA)
                    {
                        if (!mapB.TryGetValue(kv.Key, out var bv)) return false;
                        if (!JsonElementsEqual(kv.Value, bv)) return false;
                    }
                    return true;
                }
                case JsonValueKind.Array:
                {
                    var arrA = a.EnumerateArray().ToList();
                    var arrB = b.EnumerateArray().ToList();
                    if (arrA.Count != arrB.Count) return false;
                    for (int i = 0; i < arrA.Count; i++)
                        if (!JsonElementsEqual(arrA[i], arrB[i])) return false;
                    return true;
                }
                case JsonValueKind.String:
                    return string.Equals(a.GetString(), b.GetString(), StringComparison.Ordinal);
                case JsonValueKind.Number:
                    return Math.Abs(a.GetDouble() - b.GetDouble()) <= 1e-12;
                case JsonValueKind.True:
                case JsonValueKind.False:
                case JsonValueKind.Null:
                    return true;
                default:
                    return string.Equals(a.GetRawText(), b.GetRawText(), StringComparison.Ordinal);
            }
        }

        [Fact]
        public void ExportedDslSchema_MatchesSkillsAndWorkbenchResourceCopies()
        {
            string root = TryLocateRepoRoot();
            if (string.IsNullOrEmpty(root))
                Assert.Skip("未定位到仓库根目录，跳过 Schema 静态副本一致性校验。");

            string exported = NormalizeLf(DslCapabilityCatalogExporter.ExportDslSchemaJson());
            using var exportedDoc = JsonDocument.Parse(exported);

            string[] copies =
            {
                Path.Combine(root, "skills", "steelstructure-dsl", "resources", "dsl-v1.0.schema.json"),
                Path.Combine(root, "workbench", "workbench", "resources", "dsl-v1.0.schema.json")
            };

            foreach (string copyPath in copies)
            {
                Assert.True(File.Exists(copyPath), $"缺少静态 Schema 副本：{copyPath}");
                string diskText = NormalizeLf(File.ReadAllText(copyPath));
                using var diskDoc = JsonDocument.Parse(diskText);
                Assert.True(JsonElementsEqual(exportedDoc.RootElement, diskDoc.RootElement),
                    $"DSL Schema 副本与 C# 导出器结构不一致（请从 DslCapabilityCatalogExporter 同步）：{copyPath}");
                Assert.Equal(exported, diskText);
            }
        }

        [Fact]
        public void ExportedAssemblyParametersSchema_MatchesSkillsAndWorkbenchResourceCopies()
        {
            string root = TryLocateRepoRoot();
            if (string.IsNullOrEmpty(root))
                Assert.Skip("未定位到仓库根目录，跳过参数化配方 Schema 副本一致性校验。");

            string exported = NormalizeLf(DslCapabilityCatalogExporter.ExportAssemblyParametersSchemaJson());
            using var exportedDoc = JsonDocument.Parse(exported);

            string[] copies =
            {
                Path.Combine(root, "skills", "steelstructure-dsl", "resources", "assembly-parameters-v2.schema.json"),
                Path.Combine(root, "workbench", "workbench", "resources", "assembly-parameters-v2.schema.json")
            };

            foreach (string copyPath in copies)
            {
                Assert.True(File.Exists(copyPath), $"缺少静态参数化配方 Schema 副本：{copyPath}");
                string diskText = NormalizeLf(File.ReadAllText(copyPath));
                using var diskDoc = JsonDocument.Parse(diskText);
                Assert.True(JsonElementsEqual(exportedDoc.RootElement, diskDoc.RootElement),
                    $"参数化配方 Schema 副本与 C# 导出器结构不一致（请从 DslCapabilityCatalogExporter 同步）：{copyPath}");
                Assert.Equal(exported, diskText);
            }
        }

        [Fact]
        public void ExportedValidationContract_MatchesSkillsAndWorkbenchResourceCopies()
        {
            string root = TryLocateRepoRoot();
            if (string.IsNullOrEmpty(root))
                Assert.Skip("未定位到仓库根目录，跳过校验契约静态副本一致性校验。");

            string exported = NormalizeLf(DslCapabilityCatalogExporter.ExportValidationContractJson());
            using var exportedDoc = JsonDocument.Parse(exported);

            string[] copies =
            {
                Path.Combine(root, "skills", "steelstructure-dsl", "resources", "dsl-validation-contract.json"),
                Path.Combine(root, "workbench", "workbench", "resources", "dsl-validation-contract.json")
            };

            foreach (string copyPath in copies)
            {
                Assert.True(File.Exists(copyPath), $"缺少静态校验契约副本：{copyPath}");
                string diskText = NormalizeLf(File.ReadAllText(copyPath));
                using var diskDoc = JsonDocument.Parse(diskText);
                Assert.True(JsonElementsEqual(exportedDoc.RootElement, diskDoc.RootElement),
                    $"校验契约副本与 C# 导出器结构不一致（请从 DslCapabilityCatalogExporter 重新导出）：{copyPath}");
                Assert.Equal(exported, diskText);
            }
        }

        [Fact]
        public void ExportedSchemas_EnforceCanonicalFieldContracts()
        {
            using var dslDoc = JsonDocument.Parse(DslCapabilityCatalogExporter.ExportDslSchemaJson());
            var rootProps = dslDoc.RootElement.GetProperty("properties");

            // 1. 顶层版本字段唯一使用 dslVersion，禁止 schemaVersion
            Assert.True(rootProps.TryGetProperty("dslVersion", out _));
            Assert.False(rootProps.TryGetProperty("schemaVersion", out _));

            var structProps = rootProps.GetProperty("structures").GetProperty("items").GetProperty("properties");

            // 2. 封头/球缺抬高字段统一为 riseMm，禁止 crownHeightMm
            var headProps = structProps.GetProperty("ellipsoidalHead").GetProperty("properties");
            Assert.True(headProps.TryGetProperty("riseMm", out _));
            Assert.False(headProps.TryGetProperty("crownHeightMm", out _));

            var capProps = structProps.GetProperty("sphericalCap").GetProperty("properties");
            Assert.True(capProps.TryGetProperty("riseMm", out _));
            Assert.False(capProps.TryGetProperty("crownHeightMm", out _));
            Assert.Equal(100000, capProps.GetProperty("baseDiameterMm").GetProperty("maximum").GetDouble());

            // 3. ProfileRevolution 允许字段与 DslStrictFieldValidator 严格对齐
            var allowedMap = DslStrictFieldValidator.BuildAllowedKeyMap();
            var validatorRevKeys = new HashSet<string>(allowedMap["profileRevolution"], StringComparer.Ordinal);
            var schemaRevProps = structProps.GetProperty("profileRevolution").GetProperty("properties")
                .EnumerateObject().Select(p => p.Name).ToHashSet(StringComparer.Ordinal);
            Assert.Equal(validatorRevKeys, schemaRevProps);
            Assert.Contains("curveSegments", schemaRevProps);
            Assert.Contains("allowAxisTouch", schemaRevProps);
            Assert.Contains("helixRiseMm", schemaRevProps);

            // 4. assembly-parameters-v2 顶层字段白名单包含 presets 与 visibilityRules
            using var apDoc = JsonDocument.Parse(DslCapabilityCatalogExporter.ExportAssemblyParametersSchemaJson());
            var apProps = apDoc.RootElement.GetProperty("properties")
                .EnumerateObject().Select(p => p.Name).ToHashSet(StringComparer.Ordinal);
            var expectedApTopKeys = new HashSet<string>(StringComparer.Ordinal)
            {
                "version", "sourceSha256", "parameters", "bindings", "constraints",
                "contacts", "repeats", "holeArrays", "presets", "visibilityRules"
            };
            Assert.Equal(expectedApTopKeys, apProps);
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using SteelStructureSuite.Domain.Connection;
using SteelStructureSuite.Domain.Dsl;
using SteelStructureSuite.Domain.Engineering;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Services.Dsl;
using Xunit;

namespace SteelStructureSuite.Tests
{
    /// <summary>
    /// v2.5.0 新增 7 个持久化字段（zoneBaysXText / zoneBaysYText / rackTierCount / rackBaySpacingsText /
    /// rackBraceMode / pipeSpecsText / pipeSpacingsText）与 ZoneBaySpec/ZoneBayChain 的 DSL 双向映射闭环单元测试。
    /// </summary>
    public class ZoneBayAndPipeSpecTests
    {
        private static readonly string[] AllNewJsonKeys =
        {
            "zoneBaysXText",
            "zoneBaysYText",
            "rackTierCount",
            "rackBaySpacingsText",
            "rackBraceMode",
            "pipeSpecsText",
            "pipeSpacingsText"
        };

        private static DslDocument CreateRackDocument(Action<DslStructureOptionsSpec> configureOptions = null)
        {
            var opts = new DslStructureOptionsSpec();
            configureOptions?.Invoke(opts);

            return new DslDocument
            {
                DslVersion = "1.0.0",
                Metadata = new DslMetadata
                {
                    ProjectName = "v2.5.0 逐段规格与管廊测试",
                    Designer = "SteelStructureSuite",
                    Units = new DslUnitsSpec()
                },
                ValidationPolicy = new DslValidationPolicy
                {
                    Mode = "strict"
                },
                Structures = new List<DslStructureSpec>
                {
                    new DslStructureSpec
                    {
                        Id = "RACK-01",
                        Tag = "GL-01",
                        StructureType = "PipeRackAssembly",
                        Placement = new DslPlacementSpec
                        {
                            Mode = "world",
                            Origin = new List<double> { 1000, 2000, 0 },
                            RotationDeg = 0
                        },
                        Geometry = new DslStructureGeometrySpec
                        {
                            Span = 4000,
                            Length = 10000,
                            Height = 6000,
                            SubHeight = 2000,
                            BayCount = 2
                        },
                        Sections = new DslStructureSectionsSpec
                        {
                            ColumnSection = "HW250x250x9x14",
                            BeamSection = "HN350x175x7x11",
                            BraceSection = "L75x75x6"
                        },
                        Material = "Q355B",
                        Options = opts
                    }
                }
            };
        }

        private static DslDocument CreatePipeSupportDocument(Action<DslStructureOptionsSpec> configureOptions = null)
        {
            var opts = new DslStructureOptionsSpec();
            configureOptions?.Invoke(opts);

            return new DslDocument
            {
                DslVersion = "1.0.0",
                Metadata = new DslMetadata { ProjectName = "管道支架测试" },
                ValidationPolicy = new DslValidationPolicy { Mode = "strict" },
                Structures = new List<DslStructureSpec>
                {
                    new DslStructureSpec
                    {
                        Id = "PS-01",
                        Tag = "GJ-01",
                        StructureType = "PipePortalSupport",
                        Placement = new DslPlacementSpec { Mode = "world", Origin = new List<double> { 0, 0, 0 } },
                        Geometry = new DslStructureGeometrySpec { Span = 2400, Length = 600, Height = 1800, BayCount = 1 },
                        Sections = new DslStructureSectionsSpec
                        {
                            ColumnSection = "HW200x200x8x12",
                            BeamSection = "HN300x150x6.5x9",
                            BraceSection = "L75x75x6"
                        },
                        Material = "Q235B",
                        Options = opts
                    }
                }
            };
        }

        private static void PopulateAllSevenOptions(DslStructureOptionsSpec o)
        {
            o.ZoneBaysXText = "6000,HW250x250x9x14,HN350x175x7x11,,L75x75x6;4000,,,,";
            o.ZoneBaysYText = "4000,HW250x250x9x14,,,";
            o.RackTierCount = 3;
            o.RackBaySpacingsText = "6000,4000";
            o.RackBraceMode = "OneSide";
            o.PipeSpecsText = "DN100,DN150,DN200";
            o.PipeSpacingsText = "500,350";
        }

        // ---- 1. JSON 编解码（System.Text.Json 与 DataContractJsonSerializer 双路径）----

        [Fact]
        public void JsonCodec_SystemTextJson_RoundTripsAllSevenFields()
        {
            DslDocument doc = CreateRackDocument(PopulateAllSevenOptions);

            string json = DslJsonCodec.SerializeDocument(doc);
            foreach (string key in AllNewJsonKeys)
                Assert.Contains($"\"{key}\"", json);

            DslDocument parsed = DslJsonCodec.DeserializeDocument(json);
            DslStructureOptionsSpec opt = parsed.Structures[0].Options;

            Assert.Equal("6000,HW250x250x9x14,HN350x175x7x11,,L75x75x6;4000,,,,", opt.ZoneBaysXText);
            Assert.Equal("4000,HW250x250x9x14,,,", opt.ZoneBaysYText);
            Assert.Equal(3, opt.RackTierCount);
            Assert.Equal("6000,4000", opt.RackBaySpacingsText);
            Assert.Equal("OneSide", opt.RackBraceMode);
            Assert.Equal("DN100,DN150,DN200", opt.PipeSpecsText);
            Assert.Equal("500,350", opt.PipeSpacingsText);
        }

        [Fact]
        public void JsonCodec_DataContract_RoundTripsAllSevenFields()
        {
            DslDocument doc = CreateRackDocument(PopulateAllSevenOptions);

            string json = DslJsonCodec.SerializeWithDataContract(doc);
            foreach (string key in AllNewJsonKeys)
                Assert.Contains($"\"{key}\"", json);

            DslDocument parsed = DslJsonCodec.DeserializeWithDataContract<DslDocument>(json);
            DslStructureOptionsSpec opt = parsed.Structures[0].Options;

            Assert.Equal("6000,HW250x250x9x14,HN350x175x7x11,,L75x75x6;4000,,,,", opt.ZoneBaysXText);
            Assert.Equal("4000,HW250x250x9x14,,,", opt.ZoneBaysYText);
            Assert.Equal(3, opt.RackTierCount);
            Assert.Equal("6000,4000", opt.RackBaySpacingsText);
            Assert.Equal("OneSide", opt.RackBraceMode);
            Assert.Equal("DN100,DN150,DN200", opt.PipeSpecsText);
            Assert.Equal("500,350", opt.PipeSpacingsText);
        }

        [Fact]
        public void JsonCodec_SystemTextJson_OmitsUnsetSevenFields()
        {
            DslDocument doc = CreateRackDocument();
            string json = DslJsonCodec.SerializeDocument(doc);

            foreach (string key in AllNewJsonKeys)
                Assert.DoesNotContain(key, json);
        }

        [Fact]
        public void JsonCodec_DataContract_OmitsUnsetSevenFields()
        {
            DslDocument doc = CreateRackDocument();
            string json = DslJsonCodec.SerializeWithDataContract(doc);

            foreach (string key in AllNewJsonKeys)
                Assert.DoesNotContain(key, json);
        }

        [Fact]
        public void JsonCodec_SystemTextJson_And_DataContract_ProduceEquivalentDeserialization()
        {
            DslDocument doc = CreateRackDocument(PopulateAllSevenOptions);
            string stjJson = DslJsonCodec.SerializeDocument(doc);
            string dcJson = DslJsonCodec.SerializeWithDataContract(doc);

            DslDocument fromStj = DslJsonCodec.DeserializeDocument(dcJson);
            DslDocument fromDc = DslJsonCodec.DeserializeWithDataContract<DslDocument>(stjJson);

            DslDiffResult diff = DslDocumentDiffer.Diff(fromStj, fromDc);
            Assert.False(diff.HasChanges);
        }

        // ---- 2. 旧 v1.0 向后兼容与默认值水合 ----

        [Fact]
        public void LegacyV1DslJson_WithoutNewFields_ParsesHydratesAndEmitsZeroNewKeys()
        {
            const string legacyJson = @"{
              ""dslVersion"": ""1.0.0"",
              ""structures"": [
                {
                  ""id"": ""PF-01"",
                  ""tag"": ""GJ-01"",
                  ""structureType"": ""PortalFrame"",
                  ""placement"": { ""mode"": ""world"", ""origin"": [0, 0, 0] },
                  ""geometry"": { ""span"": 12000, ""length"": 6000, ""height"": 6000, ""bayCount"": 2 },
                  ""sections"": { ""columnSection"": ""HW250x250x9x14"", ""beamSection"": ""HN300x150x6.5x9"", ""braceSection"": ""L100x100x8"" },
                  ""material"": ""Q355B""
                }
              ]
            }";

            var parse = DslDocumentParser.Parse(legacyJson);
            Assert.True(parse.IsSuccess);

            DslSemanticResult sem = DslSemanticValidator.ValidateAndHydrate(parse.Document);
            Assert.True(sem.IsValid);
            Assert.Empty(sem.Diagnostics);

            string outStj = DslJsonCodec.SerializeDocument(sem.HydratedDocument);
            string outDc = DslJsonCodec.SerializeWithDataContract(sem.HydratedDocument);
            foreach (string key in AllNewJsonKeys)
            {
                Assert.DoesNotContain(key, outStj);
                Assert.DoesNotContain(key, outDc);
            }

            ModelingExecutionPlan plan = DslIrCompiler.Compile(sem);
            var op = Assert.IsType<CreateStructureOp>(plan.Operations.Single());
            Assert.Equal(string.Empty, op.BuildSpec.ZoneBaysXText);
            Assert.Equal(string.Empty, op.BuildSpec.ZoneBaysYText);
            Assert.Equal(0, op.BuildSpec.RackTierCount);
            Assert.Equal(string.Empty, op.BuildSpec.RackBaySpacingsText);
            Assert.Equal("Both", op.BuildSpec.RackBraceMode);
            Assert.Equal(string.Empty, op.BuildSpec.PipeSpecsText);
            Assert.Equal(string.Empty, op.BuildSpec.PipeSpacingsText);
        }

        [Fact]
        public void Hydrator_NormalizesWhitespaceNewFieldsToNull_AndTrimsNonEmptyValues()
        {
            DslDocument doc = CreateRackDocument(o =>
            {
                o.ZoneBaysXText = "  6000,,,,;4000,,,,  ";
                o.ZoneBaysYText = "   ";
                o.RackBaySpacingsText = "\t";
                o.RackBraceMode = "   ";
                o.PipeSpecsText = "  DN100,DN150  ";
                o.PipeSpacingsText = "";
            });

            DslDocument hydrated = DslDefaultHydrator.Hydrate(doc);
            DslStructureOptionsSpec opt = hydrated.Structures[0].Options;

            Assert.Equal("6000,,,,;4000,,,,", opt.ZoneBaysXText);
            Assert.Null(opt.ZoneBaysYText);
            Assert.Null(opt.RackBaySpacingsText);
            Assert.Null(opt.RackBraceMode);
            Assert.Equal("DN100,DN150", opt.PipeSpecsText);
            Assert.Null(opt.PipeSpacingsText);

            string json = DslJsonCodec.SerializeDocument(hydrated);
            Assert.Contains("\"zoneBaysXText\"", json);
            Assert.Contains("\"pipeSpecsText\"", json);
            Assert.DoesNotContain("zoneBaysYText", json);
            Assert.DoesNotContain("rackBaySpacingsText", json);
            Assert.DoesNotContain("rackBraceMode", json);
            Assert.DoesNotContain("pipeSpacingsText", json);
        }

        [Fact]
        public void Hydrator_CanonicalizesRackBraceModeCase_AndPreservesInvalidValueForValidator()
        {
            DslDocument validLower = CreateRackDocument(o => o.RackBraceMode = "  endbayonly ");
            DslDocument hydratedValid = DslDefaultHydrator.Hydrate(validLower);
            Assert.Equal("EndBayOnly", hydratedValid.Structures[0].Options.RackBraceMode);

            DslDocument invalidDoc = CreateRackDocument(o => o.RackBraceMode = "  DiagonalOnly ");
            DslDocument hydratedInvalid = DslDefaultHydrator.Hydrate(invalidDoc);
            Assert.Equal("DiagonalOnly", hydratedInvalid.Structures[0].Options.RackBraceMode);
        }

        [Fact]
        public void Compiler_UnsetOrEmptyOptions_FallBackToCanonicalDefaults()
        {
            DslDocument doc = CreateRackDocument(o =>
            {
                o.ZoneBaysXText = "";
                o.ZoneBaysYText = null;
                o.RackTierCount = null;
                o.RackBaySpacingsText = "  ";
                o.RackBraceMode = "";
                o.PipeSpecsText = null;
                o.PipeSpacingsText = " ";
            });

            DslSemanticResult sem = DslSemanticValidator.ValidateAndHydrate(doc);
            Assert.True(sem.IsValid);

            ModelingExecutionPlan plan = DslIrCompiler.Compile(sem);
            var buildSpec = Assert.IsType<CreateStructureOp>(plan.Operations[0]).BuildSpec;

            Assert.Equal(string.Empty, buildSpec.ZoneBaysXText);
            Assert.Equal(string.Empty, buildSpec.ZoneBaysYText);
            Assert.Equal(0, buildSpec.RackTierCount);
            Assert.Equal(string.Empty, buildSpec.RackBaySpacingsText);
            Assert.Equal("Both", buildSpec.RackBraceMode);
            Assert.Equal(string.Empty, buildSpec.PipeSpecsText);
            Assert.Equal(string.Empty, buildSpec.PipeSpacingsText);
        }

        [Fact]
        public void Compiler_ExplicitZeroRackTierCount_AndDefaultBothBraceMode_CompileCleanly()
        {
            DslDocument doc = CreateRackDocument(o =>
            {
                o.RackTierCount = 0;
                o.RackBraceMode = "Both";
            });

            DslSemanticResult sem = DslSemanticValidator.ValidateAndHydrate(doc);
            Assert.True(sem.IsValid);
            Assert.Empty(sem.Diagnostics);

            ModelingExecutionPlan plan = DslIrCompiler.Compile(sem);
            var buildSpec = Assert.IsType<CreateStructureOp>(plan.Operations[0]).BuildSpec;
            Assert.Equal(0, buildSpec.RackTierCount);
            Assert.Equal("Both", buildSpec.RackBraceMode);
        }

        // ---- 3. IR 编译输出（DslIrCompiler）----

        [Fact]
        public void IrCompiler_PopulatesAllSevenFields_IntoDslStructureBuildSpec()
        {
            DslDocument doc = CreateRackDocument(PopulateAllSevenOptions);

            DslSemanticResult sem = DslSemanticValidator.ValidateAndHydrate(doc);
            Assert.True(sem.IsValid);

            ModelingExecutionPlan plan = DslIrCompiler.Compile(sem);
            var stOp = Assert.IsType<CreateStructureOp>(plan.Operations.Single());

            Assert.True(stOp.IsZoneAssembly);
            Assert.Equal("6000,HW250x250x9x14,HN350x175x7x11,,L75x75x6;4000,,,,", stOp.BuildSpec.ZoneBaysXText);
            Assert.Equal("4000,HW250x250x9x14,,,", stOp.BuildSpec.ZoneBaysYText);
            Assert.Equal(3, stOp.BuildSpec.RackTierCount);
            Assert.Equal("6000,4000", stOp.BuildSpec.RackBaySpacingsText);
            Assert.Equal("OneSide", stOp.BuildSpec.RackBraceMode);
            Assert.Equal("DN100,DN150,DN200", stOp.BuildSpec.PipeSpecsText);
            Assert.Equal("500,350", stOp.BuildSpec.PipeSpacingsText);
        }

        [Fact]
        public void IrCompiler_PopulatesPipeSupportSpecsAndSpacings_IntoBuildSpec()
        {
            DslDocument doc = CreatePipeSupportDocument(o =>
            {
                o.PipeSpecsText = "DN80,DN100,DN150";
                o.PipeSpacingsText = "400,450";
            });

            DslSemanticResult sem = DslSemanticValidator.ValidateAndHydrate(doc);
            Assert.True(sem.IsValid);

            ModelingExecutionPlan plan = DslIrCompiler.Compile(sem);
            var stOp = Assert.IsType<CreateStructureOp>(plan.Operations.Single());

            Assert.Equal("DN80,DN100,DN150", stOp.BuildSpec.PipeSpecsText);
            Assert.Equal("400,450", stOp.BuildSpec.PipeSpacingsText);
        }

        // ---- 4. 语义校验（DslSemanticValidator）----

        [Fact]
        public void Validator_RackTierCount_ZeroAndTwoThroughSix_PassWithoutErrors()
        {
            int[] validTiers = { 0, 2, 3, 4, 5, 6 };
            foreach (int tier in validTiers)
            {
                DslDocument doc = CreateRackDocument(o => o.RackTierCount = tier);
                DslSemanticResult sem = DslSemanticValidator.ValidateAndHydrate(doc);
                Assert.True(sem.IsValid, $"rackTierCount={tier} should be valid");
                Assert.Empty(sem.Diagnostics);
            }
        }

        [Fact]
        public void Validator_RackTierCount_NegativeOrAboveSix_FailsWithDslOpt001()
        {
            int[] invalidTiers = { -1, 7, 12 };
            foreach (int tier in invalidTiers)
            {
                DslDocument doc = CreateRackDocument(o => o.RackTierCount = tier);
                DslSemanticResult sem = DslSemanticValidator.ValidateAndHydrate(doc);
                Assert.False(sem.IsValid, $"rackTierCount={tier} should fail");
                Assert.Contains(sem.Diagnostics, d => d.Code == "DSL-OPT-001" && d.Severity == CheckSeverity.Fail);
            }
        }

        [Fact]
        public void Validator_RackTierCount_One_EmitsWarningWithoutFailing()
        {
            DslDocument doc = CreateRackDocument(o => o.RackTierCount = 1);
            DslSemanticResult sem = DslSemanticValidator.ValidateAndHydrate(doc);

            Assert.True(sem.IsValid);
            Assert.Contains(sem.Diagnostics, d => d.Code == "DSL-OPT-001" && d.Severity == CheckSeverity.Warning);
        }

        [Fact]
        public void Validator_RackBraceMode_AllFourValidEnumNames_PassCaseInsensitively()
        {
            string[] modes = { "Both", "none", "EndBayOnly", "ONESIDE" };
            foreach (string mode in modes)
            {
                DslDocument doc = CreateRackDocument(o => o.RackBraceMode = mode);
                DslSemanticResult sem = DslSemanticValidator.ValidateAndHydrate(doc);
                Assert.True(sem.IsValid, $"rackBraceMode={mode} should be valid");
                Assert.Empty(sem.Diagnostics);
            }
        }

        [Fact]
        public void Validator_RackBraceMode_InvalidStringOrNumeric_FailsWithDslOpt002()
        {
            string[] invalidModes = { "InvalidMode", "1", "0", "TwoSides" };
            foreach (string mode in invalidModes)
            {
                DslDocument doc = CreateRackDocument(o => o.RackBraceMode = mode);
                DslSemanticResult sem = DslSemanticValidator.ValidateAndHydrate(doc);
                Assert.False(sem.IsValid, $"rackBraceMode={mode} should fail");
                Assert.Contains(sem.Diagnostics, d => d.Code == "DSL-OPT-002" && d.Severity == CheckSeverity.Fail);
            }
        }

        [Fact]
        public void Validator_ZoneBaysXAndY_ValidChainsWithSections_Pass()
        {
            DslDocument doc = CreateRackDocument(o =>
            {
                o.ZoneBaysXText = "6000,HW250x250x9x14,HN350x175x7x11,,L75x75x6;4000,,,,";
                o.ZoneBaysYText = "3000;3000,HW250x250x9x14,,,";
            });

            DslSemanticResult sem = DslSemanticValidator.ValidateAndHydrate(doc);
            Assert.True(sem.IsValid);
            Assert.Empty(sem.Diagnostics);
        }

        [Fact]
        public void Validator_ZoneBaysX_InvalidLengthOrTooManyFields_FailsWithDslOpt003()
        {
            DslDocument badLen = CreateRackDocument(o => o.ZoneBaysXText = "abc,,,,;4000,,,,");
            DslSemanticResult sem1 = DslSemanticValidator.ValidateAndHydrate(badLen);
            Assert.False(sem1.IsValid);
            Assert.Contains(sem1.Diagnostics, d => d.Code == "DSL-OPT-003" && d.Severity == CheckSeverity.Fail);

            DslDocument negLen = CreateRackDocument(o => o.ZoneBaysXText = "-500,,,,");
            DslSemanticResult sem2 = DslSemanticValidator.ValidateAndHydrate(negLen);
            Assert.False(sem2.IsValid);
            Assert.Contains(sem2.Diagnostics, d => d.Code == "DSL-OPT-003" && d.Severity == CheckSeverity.Fail);

            DslDocument tooMany = CreateRackDocument(o => o.ZoneBaysXText = "6000,HW250x250x9x14,HN350x175x7x11,HN300x150x6.5x9,L75x75x6,EXTRA");
            DslSemanticResult sem3 = DslSemanticValidator.ValidateAndHydrate(tooMany);
            Assert.False(sem3.IsValid);
            Assert.Contains(sem3.Diagnostics, d => d.Code == "DSL-OPT-003" && d.Severity == CheckSeverity.Fail);
        }

        [Fact]
        public void Validator_ZoneBaysY_UnknownSection_FailsInStrictMode_WarnsWithFallback()
        {
            DslDocument strictDoc = CreateRackDocument(o => o.ZoneBaysYText = "4000,UNKNOWN_SEC_999,,,");
            DslSemanticResult strictRes = DslSemanticValidator.ValidateAndHydrate(strictDoc);
            Assert.False(strictRes.IsValid);
            Assert.Contains(strictRes.Diagnostics, d => d.Code == "DSL-SEC-001" && d.Severity == CheckSeverity.Fail);

            DslDocument fallbackDoc = CreateRackDocument(o => o.ZoneBaysYText = "4000,UNKNOWN_SEC_999,,,");
            fallbackDoc.ValidationPolicy.AllowSectionFallback = true;
            DslSemanticResult fallbackRes = DslSemanticValidator.ValidateAndHydrate(fallbackDoc);
            Assert.True(fallbackRes.IsValid);
            Assert.Contains(fallbackRes.Diagnostics, d => d.Code == "DSL-SEC-001" && d.Severity == CheckSeverity.Warning);
        }

        [Fact]
        public void Validator_RackBaySpacings_ValidListPasses_InvalidTokenFailsWithDslOpt004()
        {
            DslDocument validDoc = CreateRackDocument(o => o.RackBaySpacingsText = "6000, 4000; 5000");
            DslSemanticResult validRes = DslSemanticValidator.ValidateAndHydrate(validDoc);
            Assert.True(validRes.IsValid);
            Assert.Empty(validRes.Diagnostics);

            DslDocument invalidDoc = CreateRackDocument(o => o.RackBaySpacingsText = "6000,-100,4000");
            DslSemanticResult invalidRes = DslSemanticValidator.ValidateAndHydrate(invalidDoc);
            Assert.False(invalidRes.IsValid);
            Assert.Contains(invalidRes.Diagnostics, d => d.Code == "DSL-OPT-004" && d.Severity == CheckSeverity.Fail);

            DslDocument nanDoc = CreateRackDocument(o => o.RackBaySpacingsText = "6000,foo");
            DslSemanticResult nanRes = DslSemanticValidator.ValidateAndHydrate(nanDoc);
            Assert.False(nanRes.IsValid);
            Assert.Contains(nanRes.Diagnostics, d => d.Code == "DSL-OPT-004" && d.Severity == CheckSeverity.Fail);
        }

        [Fact]
        public void Validator_PipeSpecsText_ValidDnAndNumericPass_OutOfRangeOrGarbageFailsWithDslOpt005()
        {
            DslDocument validDoc = CreatePipeSupportDocument(o => o.PipeSpecsText = "DN100, dn150, 200; DN50");
            DslSemanticResult validRes = DslSemanticValidator.ValidateAndHydrate(validDoc);
            Assert.True(validRes.IsValid);
            Assert.Empty(validRes.Diagnostics);

            DslDocument tooSmall = CreatePipeSupportDocument(o => o.PipeSpecsText = "DN10");
            DslSemanticResult smallRes = DslSemanticValidator.ValidateAndHydrate(tooSmall);
            Assert.False(smallRes.IsValid);
            Assert.Contains(smallRes.Diagnostics, d => d.Code == "DSL-OPT-005" && d.Severity == CheckSeverity.Fail);

            DslDocument tooLarge = CreatePipeSupportDocument(o => o.PipeSpecsText = "DN3000");
            DslSemanticResult largeRes = DslSemanticValidator.ValidateAndHydrate(tooLarge);
            Assert.False(largeRes.IsValid);
            Assert.Contains(largeRes.Diagnostics, d => d.Code == "DSL-OPT-005" && d.Severity == CheckSeverity.Fail);

            DslDocument garbage = CreatePipeSupportDocument(o => o.PipeSpecsText = "DN100,XYZ");
            DslSemanticResult garbageRes = DslSemanticValidator.ValidateAndHydrate(garbage);
            Assert.False(garbageRes.IsValid);
            Assert.Contains(garbageRes.Diagnostics, d => d.Code == "DSL-OPT-005" && d.Severity == CheckSeverity.Fail);
        }

        [Fact]
        public void Validator_PipeSpacingsText_ValidPositivePass_ZeroOrNegativeFailsWithDslOpt006()
        {
            DslDocument validDoc = CreatePipeSupportDocument(o => o.PipeSpacingsText = "500,300;450");
            DslSemanticResult validRes = DslSemanticValidator.ValidateAndHydrate(validDoc);
            Assert.True(validRes.IsValid);
            Assert.Empty(validRes.Diagnostics);

            DslDocument zeroDoc = CreatePipeSupportDocument(o => o.PipeSpacingsText = "500,0");
            DslSemanticResult zeroRes = DslSemanticValidator.ValidateAndHydrate(zeroDoc);
            Assert.False(zeroRes.IsValid);
            Assert.Contains(zeroRes.Diagnostics, d => d.Code == "DSL-OPT-006" && d.Severity == CheckSeverity.Fail);

            DslDocument negDoc = CreatePipeSupportDocument(o => o.PipeSpacingsText = "-200,300");
            DslSemanticResult negRes = DslSemanticValidator.ValidateAndHydrate(negDoc);
            Assert.False(negRes.IsValid);
            Assert.Contains(negRes.Diagnostics, d => d.Code == "DSL-OPT-006" && d.Severity == CheckSeverity.Fail);
        }

        [Fact]
        public void Validator_EmptyOrWhitespaceOptionalFields_DoNotEmitFalseDiagnostics()
        {
            DslDocument doc = CreateRackDocument(o =>
            {
                o.ZoneBaysXText = "";
                o.ZoneBaysYText = "   ";
                o.RackTierCount = 0;
                o.RackBaySpacingsText = "";
                o.RackBraceMode = "  ";
                o.PipeSpecsText = "";
                o.PipeSpacingsText = "\t";
            });

            DslSemanticResult sem = DslSemanticValidator.ValidateAndHydrate(doc);
            Assert.True(sem.IsValid);
            Assert.Empty(sem.Diagnostics);
        }

        // ---- 5. 字段级差分（DslDocumentDiffer）----

        [Fact]
        public void Differ_DetectsEachOfTheSevenNewFields_Individually()
        {
            var cases = new (string ExpectedField, Action<DslStructureOptionsSpec> Mutate)[]
            {
                ("options.zoneBaysXText", o => o.ZoneBaysXText = "5000,,,,;5000,,,,"),
                ("options.zoneBaysYText", o => o.ZoneBaysYText = "3500,,,,"),
                ("options.rackTierCount", o => o.RackTierCount = 4),
                ("options.rackBaySpacingsText", o => o.RackBaySpacingsText = "5000,5000"),
                ("options.rackBraceMode", o => o.RackBraceMode = "None"),
                ("options.pipeSpecsText", o => o.PipeSpecsText = "DN100,DN200"),
                ("options.pipeSpacingsText", o => o.PipeSpacingsText = "600,400")
            };

            DslDocument baseline = CreateRackDocument(PopulateAllSevenOptions);

            foreach (var c in cases)
            {
                DslDocument modified = CreateRackDocument(o =>
                {
                    PopulateAllSevenOptions(o);
                    c.Mutate(o);
                });

                DslDiffResult diff = DslDocumentDiffer.Diff(baseline, modified);
                Assert.True(diff.HasChanges, $"Expected change for {c.ExpectedField}");
                var change = Assert.Single(diff.Changes);
                Assert.Equal(DslChangeKind.Modified, change.ChangeKind);
                Assert.False(change.RequiresRecreate);
                Assert.Equal(new[] { c.ExpectedField }, change.ChangedFields);
            }
        }

        [Fact]
        public void Differ_IdenticalSevenFields_ProducesZeroChanges_AndPreservesNode()
        {
            DslDocument docA = CreateRackDocument(PopulateAllSevenOptions);
            DslDocument docB = CreateRackDocument(PopulateAllSevenOptions);

            DslDiffResult diff = DslDocumentDiffer.Diff(docA, docB);
            Assert.False(diff.HasChanges);
            Assert.Contains("RACK-01", diff.UnchangedNodeIds);

            DslSemanticResult sem = DslSemanticValidator.ValidateAndHydrate(docB);
            ModelingExecutionPlan plan = DslIrCompiler.Compile(sem);
            var trace = new DslTraceRecord();
            trace.Mappings.Add(new DslTraceMappingItem
            {
                NodeId = "RACK-01",
                Kind = "ZoneAssembly",
                PrimaryHandle = "A100"
            });

            DslIncrementalPlan inc = DslDocumentDiffer.BuildIncrementalPlan(diff, plan, trace);
            Assert.Equal(1, inc.PreservedCount);
            Assert.Equal(0, inc.InPlaceUpdatedCount);
        }

        [Fact]
        public void Differ_NullVsDefaultRackTierCountZero_AndNullVsBothBraceMode_ProduceZeroChanges()
        {
            DslDocument implicitDefaults = CreateRackDocument();
            DslDocument explicitDefaults = CreateRackDocument(o =>
            {
                o.ZoneBaysXText = "";
                o.ZoneBaysYText = " ";
                o.RackTierCount = 0;
                o.RackBaySpacingsText = "";
                o.RackBraceMode = "Both";
                o.PipeSpecsText = "";
                o.PipeSpacingsText = "";
            });

            DslDiffResult diff = DslDocumentDiffer.Diff(implicitDefaults, explicitDefaults);
            Assert.False(diff.HasChanges);
        }

        [Fact]
        public void Differ_ModifiedNewOptionField_RoutesToUpdateStructureInPlace()
        {
            DslDocument docA = CreateRackDocument(o => o.RackTierCount = 2);
            DslDocument docB = CreateRackDocument(o => o.RackTierCount = 4);

            DslDiffResult diff = DslDocumentDiffer.Diff(docA, docB);
            DslSemanticResult sem = DslSemanticValidator.ValidateAndHydrate(docB);
            ModelingExecutionPlan plan = DslIrCompiler.Compile(sem);

            var trace = new DslTraceRecord();
            trace.Mappings.Add(new DslTraceMappingItem
            {
                NodeId = "RACK-01",
                Kind = "ZoneAssembly",
                PrimaryHandle = "B200"
            });

            DslIncrementalPlan inc = DslDocumentDiffer.BuildIncrementalPlan(diff, plan, trace);
            Assert.Equal(1, inc.InPlaceUpdatedCount);
            Assert.Equal(0, inc.RecreatedCount);
            var action = Assert.Single(inc.Actions);
            Assert.Equal(DslIncrementalActionKind.UpdateStructureInPlace, action.ActionKind);
            Assert.Equal("B200", action.TargetHandle);
            Assert.Contains("options.rackTierCount", action.ChangedFields);
        }

        // ---- 6. 双向无损往返与 ZoneBayChain ----

        [Fact]
        public void RoundTrip_BuildSpecExport_Parse_Hydrate_Validate_Compile_PreservesAllSevenFields()
        {
            var originalSpec = new DslStructureBuildSpec
            {
                Tag = "GL-RT",
                StructureType = ParametricStructureType.PipeRackAssembly,
                Origin = new DslWorldPoint { X = 1200, Y = 3400, Z = 0, RotationRad = 0 },
                Span = 4500,
                Length = 10000,
                Height = 6000,
                SubHeight = 2000,
                BayCount = 2,
                ColumnSection = "HW250x250x9x14",
                BeamSection = "HN350x175x7x11",
                BraceSection = "L75x75x6",
                Material = "Q355B",
                SectionAlign = "Center",
                SectionOrientation = "Vertical",
                PlanAlign = "Center",
                ZoneBaysXText = "6000,HW250x250x9x14,HN350x175x7x11,,L75x75x6;4000,,,,",
                ZoneBaysYText = "4500,HW250x250x9x14,,,",
                RackTierCount = 3,
                RackBaySpacingsText = "6000,4000",
                RackBraceMode = "EndBayOnly",
                PipeSpecsText = "DN100,DN150,DN200",
                PipeSpacingsText = "500,350"
            };

            // 1. 反向导出为 DSL
            DslStructureSpec exportedNode = DslRoundTripVerifier.FromStructureBuildSpec("RACK-RT-01", originalSpec);
            var exportedDoc = new DslDocument
            {
                DslVersion = "1.0.0",
                Structures = new List<DslStructureSpec> { exportedNode }
            };

            // 2. 序列化（验证双编码器）-> 解析 -> 水合 -> 语义校验 -> IR 编译
            string json = DslJsonCodec.SerializeDocument(exportedDoc);
            var parsed = DslDocumentParser.Parse(json);
            Assert.True(parsed.IsSuccess);

            DslSemanticResult sem = DslSemanticValidator.ValidateAndHydrate(parsed.Document);
            Assert.True(sem.IsValid);
            Assert.Empty(sem.Diagnostics);

            ModelingExecutionPlan plan = DslIrCompiler.Compile(sem);
            DslStructureBuildSpec rebuilt = Assert.IsType<CreateStructureOp>(plan.Operations.Single()).BuildSpec;

            // 3. 校验全部 7 个字段 100% 无损一致
            Assert.Equal(originalSpec.ZoneBaysXText, rebuilt.ZoneBaysXText);
            Assert.Equal(originalSpec.ZoneBaysYText, rebuilt.ZoneBaysYText);
            Assert.Equal(originalSpec.RackTierCount, rebuilt.RackTierCount);
            Assert.Equal(originalSpec.RackBaySpacingsText, rebuilt.RackBaySpacingsText);
            Assert.Equal(originalSpec.RackBraceMode, rebuilt.RackBraceMode);
            Assert.Equal(originalSpec.PipeSpecsText, rebuilt.PipeSpecsText);
            Assert.Equal(originalSpec.PipeSpacingsText, rebuilt.PipeSpacingsText);
        }

        [Fact]
        public void RoundTrip_DefaultBuildSpecExport_OmitsAllSevenFieldsInJson_AndRestoresDefaults()
        {
            var defaultSpec = new DslStructureBuildSpec
            {
                Tag = "GL-DEF",
                StructureType = ParametricStructureType.PipeRackAssembly,
                Span = 4000,
                Length = 12000,
                Height = 6000,
                SubHeight = 2000,
                BayCount = 2,
                ColumnSection = "HW250x250x9x14",
                BeamSection = "HN350x175x7x11",
                BraceSection = "L75x75x6"
            };

            DslStructureSpec exportedNode = DslRoundTripVerifier.FromStructureBuildSpec("RACK-DEF-01", defaultSpec);
            var exportedDoc = new DslDocument
            {
                DslVersion = "1.0.0",
                Structures = new List<DslStructureSpec> { exportedNode }
            };

            string json = DslJsonCodec.SerializeDocument(exportedDoc);
            foreach (string key in AllNewJsonKeys)
                Assert.DoesNotContain(key, json);

            var parsed = DslDocumentParser.Parse(json);
            Assert.True(parsed.IsSuccess);
            DslSemanticResult sem = DslSemanticValidator.ValidateAndHydrate(parsed.Document);
            Assert.True(sem.IsValid);

            DslStructureBuildSpec rebuilt = Assert.IsType<CreateStructureOp>(DslIrCompiler.Compile(sem).Operations.Single()).BuildSpec;
            Assert.Equal(string.Empty, rebuilt.ZoneBaysXText);
            Assert.Equal(string.Empty, rebuilt.ZoneBaysYText);
            Assert.Equal(0, rebuilt.RackTierCount);
            Assert.Equal(string.Empty, rebuilt.RackBaySpacingsText);
            Assert.Equal("Both", rebuilt.RackBraceMode);
            Assert.Equal(string.Empty, rebuilt.PipeSpecsText);
            Assert.Equal(string.Empty, rebuilt.PipeSpacingsText);
        }

        [Fact]
        public void RoundTripVerifier_Verify_IsLosslessForDocumentWithAllSevenFields()
        {
            DslDocument doc = CreateRackDocument(PopulateAllSevenOptions);

            DslRoundTripReport report = DslRoundTripVerifier.Verify(doc);
            Assert.True(report.IsLossless);
            Assert.Equal(0, report.DifferenceCount);
            Assert.Equal(report.OriginalJsonSha256, report.RoundTrippedJsonSha256);
        }

        [Fact]
        public void ZoneBayChain_ParseSerializeScaleAndCumulativeCoords_WorkCorrectly()
        {
            const string raw = "6000,HW250x250x9x14,HN350x175x7x11,,L75x75x6;4000,,,,";
            ZoneBayChain chain = ZoneBayChain.Parse(raw);

            Assert.True(chain.HasBays);
            Assert.Equal(0, chain.ErrorCount);
            Assert.Equal(2, chain.Bays.Count);
            Assert.Equal(6000.0, chain.Bays[0].BayLengthMm, 3);
            Assert.Equal("HW250x250x9x14", chain.Bays[0].ColumnSection);
            Assert.Equal("HN350x175x7x11", chain.Bays[0].BeamSection);
            Assert.Equal(string.Empty, chain.Bays[0].SecondarySection);
            Assert.Equal("L75x75x6", chain.Bays[0].BraceSection);
            Assert.True(chain.Bays[0].HasCustomSections);
            Assert.False(chain.Bays[1].HasCustomSections);
            Assert.Equal(raw, chain.Serialize());

            double[] coords = chain.BuildCumulativeCoords();
            Assert.Equal(new[] { 0.0, 6000.0, 10000.0 }, coords);

            bool scaled = chain.ScaleTo(20000.0);
            Assert.True(scaled);
            Assert.Equal(12000.0, chain.Bays[0].BayLengthMm, 3);
            Assert.Equal(8000.0, chain.Bays[1].BayLengthMm, 3);
        }

        [Fact]
        public void ParsePipeSpecs_And_ParseRackBaySpacings_SupportChinesePunctuation()
        {
            List<double> dns = PipeSupportPanelRules.ParsePipeSpecs("DN100，DN150；DN200", 3, 50.0);
            Assert.Equal(new[] { 100.0, 150.0, 200.0 }, dns);

            List<double> spacings = ZoneAssemblyTakeoffRules.ParseRackBaySpacings("4000，6000；5000", 15000.0, out bool wasScaled);
            Assert.False(wasScaled);
            Assert.Equal(new[] { 4000.0, 6000.0, 5000.0 }, spacings);
        }

        [Fact]
        public void SixLegacyOptions_HydrateCompileDiffAndRoundTrip_PreserveValues()
        {
            DslDocument doc = CreateRackDocument(o =>
            {
                o.BaseType = "rigidstiffenedbase";
                o.StairLayout = "doubleflightparallel";
                o.SupportRoot = "groundanchorplate";
                o.PipeClamp = "ubolt";
                o.PipeNominalDia = 200.0;
                o.PipeCount = 3;
                o.PipeSpecsText = "DN100，DN150；DN200";
            });

            DslSemanticResult sem = DslSemanticValidator.ValidateAndHydrate(doc);
            Assert.DoesNotContain(sem.Diagnostics, d => d.Severity == CheckSeverity.Fail);

            DslStructureOptionsSpec hydrated = sem.HydratedDocument.Structures[0].Options;
            Assert.Equal("RigidStiffenedBase", hydrated.BaseType);
            Assert.Equal("DoubleFlightParallel", hydrated.StairLayout);
            Assert.Equal("GroundAnchorPlate", hydrated.SupportRoot);
            Assert.Equal("UBolt", hydrated.PipeClamp);
            Assert.Equal(200.0, hydrated.PipeNominalDia);
            Assert.Equal(3, hydrated.PipeCount);

            ModelingExecutionPlan plan = DslIrCompiler.Compile(sem);
            CreateStructureOp op = Assert.Single(plan.Operations.OfType<CreateStructureOp>());
            Assert.Equal("RigidStiffenedBase", op.BuildSpec.BaseType);
            Assert.Equal("DoubleFlightParallel", op.BuildSpec.StairLayout);
            Assert.Equal("GroundAnchorPlate", op.BuildSpec.SupportRoot);
            Assert.Equal("UBolt", op.BuildSpec.PipeClamp);
            Assert.Equal(200.0, op.BuildSpec.PipeNominalDia);
            Assert.Equal(3, op.BuildSpec.PipeCount);

            DslStructureSpec exported = DslRoundTripVerifier.FromStructureBuildSpec("RACK-01", op.BuildSpec);
            Assert.Equal("RigidStiffenedBase", exported.Options.BaseType);
            Assert.Equal("DoubleFlightParallel", exported.Options.StairLayout);
            Assert.Equal("GroundAnchorPlate", exported.Options.SupportRoot);
            Assert.Equal("UBolt", exported.Options.PipeClamp);
            Assert.Equal(200.0, exported.Options.PipeNominalDia);
            Assert.Equal(3, exported.Options.PipeCount);

            DslDocument modified = CreateRackDocument(o =>
            {
                o.BaseType = "RigidStiffenedBase";
                o.StairLayout = "DoubleFlightParallel";
                o.SupportRoot = "GroundAnchorPlate";
                o.PipeClamp = "None";
                o.PipeNominalDia = 200.0;
                o.PipeCount = 4;
                o.PipeSpecsText = "DN100，DN150；DN200";
            });
            DslDiffResult diff = DslDocumentDiffer.Diff(sem.HydratedDocument, modified);
            Assert.True(diff.HasChanges);
            var change = Assert.Single(diff.Changes);
            Assert.Contains("options.pipeClamp", change.ChangedFields);
            Assert.Contains("options.pipeCount", change.ChangedFields);
        }

        [Fact]
        public void SemanticValidator_InvalidSixLegacyOptions_EmitsDslOpt007To012()
        {
            DslDocument doc = CreateRackDocument(o =>
            {
                o.BaseType = "BadBase";
                o.StairLayout = "1";
                o.SupportRoot = "BadRoot";
                o.PipeClamp = "2";
                o.PipeNominalDia = 5.0;
                o.PipeCount = 20;
            });

            DslSemanticResult sem = DslSemanticValidator.ValidateAndHydrate(doc);
            var failCodes = new HashSet<string>(
                sem.Diagnostics.Where(d => d.Severity == CheckSeverity.Fail).Select(d => d.Code),
                StringComparer.OrdinalIgnoreCase);

            Assert.Contains("DSL-OPT-007", failCodes);
            Assert.Contains("DSL-OPT-008", failCodes);
            Assert.Contains("DSL-OPT-009", failCodes);
            Assert.Contains("DSL-OPT-010", failCodes);
            Assert.Contains("DSL-OPT-011", failCodes);
            Assert.Contains("DSL-OPT-012", failCodes);
        }
    }
}

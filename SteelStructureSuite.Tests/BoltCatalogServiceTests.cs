using System;
using System.IO;
using System.Linq;
using SteelStructureSuite.Domain.Connection;
using SteelStructureSuite.Services.Catalog;
using Xunit;

namespace SteelStructureSuite.Tests
{
    public sealed class BoltCatalogServiceTests : IDisposable
    {
        private readonly string _tempDir;
        private readonly string _tempUserCsv;
        private readonly bool _hasWritableTemp;

        public BoltCatalogServiceTests()
        {
            _tempDir = TryCreateWritableTempDir();
            if (!string.IsNullOrEmpty(_tempDir))
            {
                _hasWritableTemp = true;
                _tempUserCsv = Path.Combine(_tempDir, "UserBoltCatalog.csv");
                BoltCatalogService.SetUserCatalogPath(_tempUserCsv);
            }
            else
            {
                _hasWritableTemp = false;
                _tempUserCsv = null;
            }
        }

        private static string TryCreateWritableTempDir()
        {
            string[] candidateRoots =
            {
                SafeGetPath(() => Path.GetTempPath()),
                SafeGetPath(() => AppContext.BaseDirectory),
                SafeGetPath(() => Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)),
                SafeGetPath(() => Directory.GetCurrentDirectory())
            };

            foreach (string root in candidateRoots)
            {
                if (string.IsNullOrWhiteSpace(root)) continue;
                string dir = Path.Combine(root, "SteelStructureSuite_BoltTests_" + Guid.NewGuid().ToString("N"));
                try
                {
                    Directory.CreateDirectory(dir);
                    string probe = Path.Combine(dir, ".write_probe");
                    File.WriteAllText(probe, "ok");
                    File.Delete(probe);
                    return dir;
                }
                catch
                {
                    try
                    {
                        if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
                    }
                    catch { }
                }
            }

            return null;
        }

        private static string SafeGetPath(Func<string> getter)
        {
            try { return getter(); }
            catch { return null; }
        }

        public void Dispose()
        {
            if (_hasWritableTemp)
            {
                BoltCatalogService.SetUserCatalogPath(null);
            }

            try
            {
                if (!string.IsNullOrEmpty(_tempDir) && Directory.Exists(_tempDir))
                    Directory.Delete(_tempDir, recursive: true);
            }
            catch
            {
                // Ignore temp cleanup errors
            }
        }

        [Fact]
        public void DefaultCatalog_LoadsAllStandardKindsAndDiameters()
        {
            var all = BoltCatalogService.GetAll();

            Assert.True(all.Count >= 22);
            // HighStrengthHex M16~M36
            Assert.NotNull(BoltCatalogService.GetByDesignation("M16"));
            Assert.NotNull(BoltCatalogService.GetByDesignation("M20"));
            Assert.NotNull(BoltCatalogService.GetByDesignation("M30"));
            Assert.NotNull(BoltCatalogService.GetByDesignation("M36"));
            // Torshear M16T~M24T
            Assert.NotNull(BoltCatalogService.GetByDesignation("M16T"));
            Assert.NotNull(BoltCatalogService.GetByDesignation("M24T"));
            // OrdinaryHex M8~M24C
            Assert.NotNull(BoltCatalogService.GetByDesignation("M8"));
            Assert.NotNull(BoltCatalogService.GetByDesignation("M10"));
            Assert.NotNull(BoltCatalogService.GetByDesignation("M12"));
            Assert.NotNull(BoltCatalogService.GetByDesignation("M16C"));
            Assert.NotNull(BoltCatalogService.GetByDesignation("M20C"));
            Assert.NotNull(BoltCatalogService.GetByDesignation("M24C"));
            // Anchor M20A~M36A
            Assert.NotNull(BoltCatalogService.GetByDesignation("M20A"));
            Assert.NotNull(BoltCatalogService.GetByDesignation("M24A"));
            Assert.NotNull(BoltCatalogService.GetByDesignation("M36A"));

            Assert.Equal("高强六角螺栓", BoltCatalogService.GetKindDisplayName("HighStrengthHex"));
            Assert.Equal("扭剪型高强螺栓", BoltCatalogService.GetKindDisplayName("Torshear"));
            Assert.Equal("普通六角螺栓", BoltCatalogService.GetKindDisplayName("OrdinaryHex"));
            Assert.Equal("地脚锚栓", BoltCatalogService.GetKindDisplayName("Anchor"));
        }

        [Fact]
        public void GetByDesignation_AndDisplayLabelRoundTrip_WorkCaseInsensitively()
        {
            var m20 = BoltCatalogService.GetByDesignation("m20");
            Assert.NotNull(m20);
            Assert.Equal("M20", m20.Designation);
            Assert.Equal(20, m20.DiameterMm);
            Assert.Equal(22.0, m20.HoleDiameterMm);
            Assert.Equal("高强六角螺栓", m20.BoltKindDisplay);

            string label = BoltCatalogService.FormatDisplayLabel(m20);
            Assert.Equal("M20 (高强六角 · 孔Ø22)", label);

            var labels = BoltCatalogService.GetDisplayLabels();
            Assert.Contains(label, labels);

            Assert.Equal("M20", BoltCatalogService.TryParseDesignationFromDisplay(label));
            Assert.Equal("M20", BoltCatalogService.TryParseDesignationFromDisplay("m20"));
            Assert.Null(BoltCatalogService.TryParseDesignationFromDisplay("NON_EXISTENT"));
            Assert.Null(BoltCatalogService.GetByDesignation("M999"));
        }

        [Fact]
        public void AddOrUpdate_PersistsToTempCsv_AndSurvivesReload()
        {
            Assert.SkipUnless(_hasWritableTemp, "当前环境无可用的可写临时目录，跳过螺栓库 CSV 持久化测试。");
            Assert.Equal(_tempUserCsv, BoltCatalogService.GetUserCatalogPath());

            var custom = new BoltCatalogItem
            {
                Designation = "M42",
                Standard = "GB/T 1228-2006",
                BoltKind = "HighStrengthHex",
                DiameterMm = 42,
                HoleDiameterMm = 45.0,
                EffectiveAreaMm2 = 1121.0,
                Preload10_9Kn = 700.0,
                Preload8_8Kn = 560.0,
                HeadAcrossFlatsMm = 65.0,
                WasherOuterDiaMm = 78.0,
                NutHeightMm = 42.0,
                HeadHeightMm = 26.0,
                WasherThicknessMm = 6.0,
                WrenchClearanceMm = 75.0,
                UnitWeightBaseKg = 1.850,
                WeightPer10MmKg = 0.1088
            };

            BoltCatalogService.AddOrUpdate(custom);
            Assert.True(File.Exists(_tempUserCsv));

            // Reload from disk and verify persistence
            BoltCatalogService.Reload();
            var reloaded = BoltCatalogService.GetByDesignation("M42");
            Assert.NotNull(reloaded);
            Assert.Equal(42, reloaded.DiameterMm);
            Assert.Equal(45.0, reloaded.HoleDiameterMm);
            Assert.Equal(700.0, reloaded.Preload10_9Kn);
            Assert.Equal(1.850, reloaded.UnitWeightBaseKg, 4);

            // Update existing M42 in place
            reloaded.Preload10_9Kn = 710.0;
            BoltCatalogService.AddOrUpdate(reloaded);
            BoltCatalogService.Reload();
            Assert.Equal(710.0, BoltCatalogService.GetByDesignation("M42").Preload10_9Kn);
        }

        [Fact]
        public void Delete_AndResetToDefault_PersistProperly()
        {
            Assert.SkipUnless(_hasWritableTemp, "当前环境无可用的可写临时目录，跳过螺栓库 CSV 持久化测试。");

            // Delete M36 and verify it stays deleted after reload
            bool deleted = BoltCatalogService.Delete("M36");
            Assert.True(deleted);
            Assert.False(BoltCatalogService.Delete("M_NOT_FOUND"));

            BoltCatalogService.Reload();
            Assert.Null(BoltCatalogService.GetByDesignation("M36"));

            // Add a custom bolt, then reset to default
            BoltCatalogService.AddOrUpdate(new BoltCatalogItem
            {
                Designation = "M14X",
                Standard = "CUSTOM",
                BoltKind = "OrdinaryHex",
                DiameterMm = 14,
                HoleDiameterMm = 15.5
            });
            Assert.NotNull(BoltCatalogService.GetByDesignation("M14X"));

            BoltCatalogService.ResetToDefault();
            BoltCatalogService.Reload();

            Assert.Null(BoltCatalogService.GetByDesignation("M14X"));
            Assert.NotNull(BoltCatalogService.GetByDesignation("M36"));
            Assert.True(BoltCatalogService.GetAll().Count >= 22);
        }

        [Fact]
        public void GetRecommendedEdgeMarginMm_FollowsCodeMinimumAnd5MmRounding()
        {
            var m8 = BoltCatalogService.GetByDesignation("M8");   // Hole 9.0 -> 13.5 -> min 25
            var m16 = BoltCatalogService.GetByDesignation("M16"); // Hole 17.5 -> 26.25 -> 30
            var m20 = BoltCatalogService.GetByDesignation("M20"); // Hole 22.0 -> 33.0 -> 35
            var m24 = BoltCatalogService.GetByDesignation("M24"); // Hole 26.0 -> 39.0 -> 40
            var m30 = BoltCatalogService.GetByDesignation("M30"); // Hole 33.0 -> 49.5 -> 50
            var m36 = BoltCatalogService.GetByDesignation("M36"); // Hole 39.0 -> 58.5 -> 60

            Assert.Equal(25.0, BoltCatalogService.GetRecommendedEdgeMarginMm(m8));
            Assert.Equal(30.0, BoltCatalogService.GetRecommendedEdgeMarginMm(m16));
            Assert.Equal(35.0, BoltCatalogService.GetRecommendedEdgeMarginMm(m20));
            Assert.Equal(40.0, BoltCatalogService.GetRecommendedEdgeMarginMm(m24));
            Assert.Equal(50.0, BoltCatalogService.GetRecommendedEdgeMarginMm(m30));
            Assert.Equal(60.0, BoltCatalogService.GetRecommendedEdgeMarginMm(m36));
        }

        [Fact]
        public void ComputeStandardBoltLengthMm_AndUnitWeightKg_AreAccurate()
        {
            var m20 = BoltCatalogService.GetByDesignation("M20");
            Assert.NotNull(m20);

            // grip=24 + nut=20 + 2*washer=8 + thread=8 = 60 -> 60mm
            int len60 = BoltCatalogService.ComputeStandardBoltLengthMm(m20, 24.0);
            Assert.Equal(60, len60);

            // grip=25 + 36 = 61 -> rounded up to 65mm
            int len65 = BoltCatalogService.ComputeStandardBoltLengthMm(m20, 25.0);
            Assert.Equal(65, len65);

            // Unit weight: 0.245 + (60/10)*0.0247 = 0.3932; 0.245 + 6.5*0.0247 = 0.40555 -> 0.4055 (ToEven)
            Assert.Equal(0.3932, BoltCatalogService.ComputeUnitWeightKg(m20, len60), 4);
            Assert.Equal(0.4055, BoltCatalogService.ComputeUnitWeightKg(m20, len65), 4);

            // Preload check
            Assert.Equal(155.0, BoltCatalogService.GetPreloadKn(m20, BoltGrade.Grade10_9S));
            Assert.Equal(125.0, BoltCatalogService.GetPreloadKn(m20, BoltGrade.Grade8_8S));
        }
    }
}

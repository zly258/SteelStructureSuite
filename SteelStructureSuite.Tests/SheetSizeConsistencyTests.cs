using System;
using System.IO;
using System.Text;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Services.Drawing;
using Xunit;

namespace SteelStructureSuite.Tests
{
    public class SheetSizeConsistencyTests
    {
        [Theory]
        [InlineData("A1", 841.0, 594.0)]
        [InlineData("A2", 594.0, 420.0)]
        [InlineData("A3", 420.0, 297.0)]
        [InlineData("A4", 297.0, 210.0)]
        [InlineData("a1", 841.0, 594.0)]
        [InlineData("  a3  ", 420.0, 297.0)]
        [InlineData("INVALID", 594.0, 420.0)]
        [InlineData("", 594.0, 420.0)]
        [InlineData(null, 594.0, 420.0)]
        public void GetStandardSheetPaperMm_ReturnsExpectedDimensions_AndFallsBackToA2(
            string sheetName,
            double expectedW,
            double expectedH)
        {
            SheetSizeResolver.GetStandardSheetPaperMm(sheetName, out double w, out double h);
            Assert.Equal(expectedW, w);
            Assert.Equal(expectedH, h);
        }

        [Theory]
        [InlineData("a1", "A2", "A1")]
        [InlineData("  A2 ", "A3", "A2")]
        [InlineData("a3", "A2", "A3")]
        [InlineData("\tA4\r\n", "A2", "A4")]
        [InlineData("B5", "A2", "A2")]
        [InlineData("", "A3", "A3")]
        [InlineData(null, "A4", "A4")]
        [InlineData("???", "INVALID", "A2")]
        public void NormalizeSheetSizeName_HandlesCaseWhitespaceAndFallbacks(
            string input,
            string fallback,
            string expected)
        {
            string actual = SheetSizeResolver.NormalizeSheetSizeName(input, fallback);
            Assert.Equal(expected, actual);
        }

        [Theory]
        [InlineData(0, "A1")]
        [InlineData(1, "A2")]
        [InlineData(2, "A3")]
        [InlineData(3, "A4")]
        [InlineData(99, "A2")]
        public void ResolvePreferredSheetSizeName_ReadsIsolatedSettingsDirectory(int sheetSizeIndex, string expected)
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "sss_sheet_test_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            try
            {
                string settingsPath = Path.Combine(tempDir, "settings.json");
                File.WriteAllText(
                    settingsPath,
                    "{\"Drawing.SheetSizeIndex\":\"" + sheetSizeIndex + "\"}",
                    Encoding.UTF8);

                SheetSizeResolver.SetSettingsDirectoryOverrideForTesting(tempDir);
                string resolved = SheetSizeResolver.ResolvePreferredSheetSizeName();
                Assert.Equal(expected, resolved);
            }
            finally
            {
                SheetSizeResolver.SetSettingsDirectoryOverrideForTesting(null);
                try { Directory.Delete(tempDir, true); } catch { }
            }
        }

        [Fact]
        public void DrawingGenerationOptions_DefaultSheetSize_FollowsDrawConfig()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "sss_sheet_default_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            try
            {
                File.WriteAllText(
                    Path.Combine(tempDir, "settings.json"),
                    "{\"Drawing.SheetSizeIndex\":\"2\"}",
                    Encoding.UTF8);

                SheetSizeResolver.SetSettingsDirectoryOverrideForTesting(tempDir);
                var options = new DrawingGenerationOptions();
                Assert.Equal("A3", options.SheetSizeName);
            }
            finally
            {
                SheetSizeResolver.SetSettingsDirectoryOverrideForTesting(null);
                try { Directory.Delete(tempDir, true); } catch { }
            }
        }
    }
}

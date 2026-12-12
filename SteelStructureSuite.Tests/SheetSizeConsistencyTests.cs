using System;
using System.IO;
using System.Text;
using SteelStructureSuite.Domain.Connection;
using SteelStructureSuite.Domain.Engineering;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Services.Engineering;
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

        [Theory]
        [InlineData("0", 841.0, 594.0)]
        [InlineData("1", 594.0, 420.0)]
        [InlineData("2", 420.0, 297.0)]
        [InlineData("3", 297.0, 210.0)]
        public void ParametricCalcDrawingSheet_FollowsConfiguredDrawConfigSheetSize(
            string sheetSizeIndex, double expectedW, double expectedH)
        {
            // 计算书 DXF 图幅必须与 SS_DRAWCFG 详图同源（Drawing.SheetSizeIndex → A1~A4），
            // 不再硬编码 A3，从根上解决“图框与详图不一致”的问题。
            string tempDir = Path.Combine(Path.GetTempPath(), "sss_calc_sheet_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            try
            {
                File.WriteAllText(
                    Path.Combine(tempDir, "settings.json"),
                    "{\"Drawing.SheetSizeIndex\":\"" + sheetSizeIndex + "\"}",
                    Encoding.UTF8);

                SheetSizeResolver.SetSettingsDirectoryOverrideForTesting(tempDir);
                var input = ParametricComponentDesignInput.CreateDefaultFor(ParametricStructureType.BoxGirderBeam);
                var res = ParametricComponentEngineeringService.Execute(input);

                Assert.NotNull(res.DrawingSheet);
                Assert.Equal(expectedW, res.DrawingSheet.WidthMm);
                Assert.Equal(expectedH, res.DrawingSheet.HeightMm);
                Assert.False(string.IsNullOrWhiteSpace(res.DxfContent));
            }
            finally
            {
                SheetSizeResolver.SetSettingsDirectoryOverrideForTesting(null);
                try { Directory.Delete(tempDir, true); } catch { }
            }
        }

        [Theory]
        [InlineData("0", 841.0, 594.0)]
        [InlineData("1", 594.0, 420.0)]
        [InlineData("2", 420.0, 297.0)]
        [InlineData("3", 297.0, 210.0)]
        public void PipeSupportCalcDrawingSheet_FollowsConfiguredDrawConfigSheetSize(
            string sheetSizeIndex, double expectedW, double expectedH)
        {
            // 管道支吊架计算书图幅必须与 SS_DRAWCFG 同源，不再固定 A3。
            string tempDir = Path.Combine(Path.GetTempPath(), "sss_ps_sheet_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            try
            {
                File.WriteAllText(
                    Path.Combine(tempDir, "settings.json"),
                    "{\"Drawing.SheetSizeIndex\":\"" + sheetSizeIndex + "\"}",
                    Encoding.UTF8);

                SheetSizeResolver.SetSettingsDirectoryOverrideForTesting(tempDir);
                var input = new PipeSupportDesignInput
                {
                    SupportId = "PS-01",
                    SupportType = ParametricStructureType.PipeSpringHanger
                };
                PipeSupportEngineeringResult res = PipeSupportEngineeringService.Execute(input);

                Assert.NotNull(res.DrawingSheet);
                Assert.Equal(expectedW, res.DrawingSheet.WidthMm);
                Assert.Equal(expectedH, res.DrawingSheet.HeightMm);
                Assert.False(string.IsNullOrWhiteSpace(res.DxfContent));
                Assert.Contains(res.DrawingSheet.Texts, t => t.Text != null && t.Text.Contains("图幅:"));
            }
            finally
            {
                SheetSizeResolver.SetSettingsDirectoryOverrideForTesting(null);
                try { Directory.Delete(tempDir, true); } catch { }
            }
        }

        [Fact]
        public void DxfExport_WritesGbkBytes_ConsistentWithAnsi936Codepage()
        {
            // $DWGCODEPAGE 声明 ANSI_936(GBK)，文件字节也必须是 GBK，否则 AutoCAD 按 GBK 解读 UTF-8 会出现中文乱码。
            var sheet = new ConnectionDrawingSheet { WidthMm = 420, HeightMm = 297 };
            sheet.Texts.Add(new DwgText2D(10, 10, "钢结构计算书主梁", 3.5));

            string content = ConnectionDxfExporter.ExportToDxfString(sheet);
            string path = Path.Combine(Path.GetTempPath(), "sss_dxf_" + Guid.NewGuid().ToString("N") + ".dxf");
            try
            {
                ConnectionDxfExporter.WriteDxfFile(content, path);
                byte[] bytes = File.ReadAllBytes(path);

                Assert.Contains("$DWGCODEPAGE", Encoding.ASCII.GetString(bytes));
                Assert.Contains("ANSI_936", Encoding.ASCII.GetString(bytes));

                Encoding enc = ConnectionDxfExporter.GetDxfWriteEncoding();
                // 必须真的是 GBK(936)；若在 net8 宿主回退 UTF-8，这里会失败（避免自写自读假阳性）
                Assert.Equal(936, enc.CodePage);

                string gbk = enc.GetString(bytes);
                Assert.Contains("钢结构计算书主梁", gbk);

                // “钢”的 GBK 首字节为 0xB8 0xD6；UTF-8 为 0xE9 0x92 0xA2，可据此排除回退
                byte[] expectedGbk = enc.GetBytes("钢结构计算书主梁");
                Assert.True(expectedGbk.Length >= 2 && expectedGbk[0] == 0xB8 && expectedGbk[1] == 0xD6,
                    "“钢”的 GBK 首字节应为 0xB8 0xD6，否则说明编码已回退为 UTF-8。");
                Assert.True(bytes.AsSpan().IndexOf(expectedGbk) >= 0);
            }
            finally
            {
                try { File.Delete(path); } catch { }
            }
        }
    }
}

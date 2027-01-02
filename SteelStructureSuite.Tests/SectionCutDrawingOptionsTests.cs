using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;
using Xunit;

namespace SteelStructureSuite.Tests
{
    /// <summary>剖面出图设置/结果模型与总图新增选项的纯逻辑回归测试。</summary>
    public class SectionCutDrawingOptionsTests
    {
        [Fact]
        public void SectionCutOptions_DefaultsEnableStandardSheetAnnotationsAndTables()
        {
            var o = new SectionCutDrawingOptions();
            Assert.True(o.AutoScale);
            Assert.True(o.IncludeAxisLines);
            Assert.True(o.IncludeDimensions);
            Assert.True(o.IncludeLevelMarks);
            Assert.True(o.IncludeMemberTags);
            Assert.True(o.IncludeCutHatch);
            Assert.True(o.IncludeMemberTable);
            Assert.True(o.UseRealHlrBackground);
            Assert.True(o.MonochromePdf);
            Assert.False(o.OutputToNewDwgFile);
            Assert.False(o.ExportPdf);
            Assert.Equal("SS-", o.DrawingNoPrefix);
        }

        [Fact]
        public void SectionCutOptions_Clone_CopiesAllFieldsWithoutSharing()
        {
            var o = new SectionCutDrawingOptions
            {
                SheetSizeName = "A3",
                DrawingScale = 50.0,
                IncludeAxisLines = false,
                IncludeDimensions = false,
                IncludeMemberTable = false,
                UseRealHlrBackground = false,
                MonochromePdf = false,
                OutputToNewDwgFile = true,
                NewDwgFilePath = @"D:\tmp\sec.dwg",
                SplitDwgPerSheet = true,
                ExportPdf = true,
                PdfSplitPerSheet = true,
                ProjectName = "P",
                DrawingNoPrefix = "GA-",
                Designer = "D",
                Reviewer = "R",
                Approver = "A"
            };
            SectionCutDrawingOptions c = o.Clone();
            Assert.Equal("A3", c.SheetSizeName);
            Assert.Equal(50.0, c.DrawingScale);
            Assert.False(c.AutoScale);
            Assert.False(c.IncludeAxisLines);
            Assert.False(c.IncludeDimensions);
            Assert.False(c.IncludeMemberTable);
            Assert.False(c.UseRealHlrBackground);
            Assert.False(c.MonochromePdf);
            Assert.True(c.OutputToNewDwgFile);
            Assert.Equal(@"D:\tmp\sec.dwg", c.NewDwgFilePath);
            Assert.True(c.SplitDwgPerSheet);
            Assert.True(c.ExportPdf);
            Assert.True(c.PdfSplitPerSheet);
            Assert.Equal("P", c.ProjectName);
            Assert.Equal("GA-", c.DrawingNoPrefix);
            Assert.Equal("D", c.Designer);
            Assert.Equal("R", c.Reviewer);
            Assert.Equal("A", c.Approver);
            c.NewDwgFilePath = "other";
            Assert.Equal(@"D:\tmp\sec.dwg", o.NewDwgFilePath);
        }

        [Fact]
        public void SectionCutRequest_DefaultsToXozPositive()
        {
            var r = new SectionCutDrawingRequest();
            Assert.Equal(SectionCutPlaneKind.XOZ, r.PlaneKind);
            Assert.True(r.PositiveDirection);
            Assert.Equal("A", r.SectionLabel);
            Assert.Equal(0.0, r.OffsetMm);
        }

        [Fact]
        public void GaDrawingOptions_NewSummaryDefaultsAreEnabled()
        {
            var o = new GaDrawingOptions();
            Assert.True(o.IncludeIndexAndBomSheet);
            Assert.True(o.IncludeMemberDetailTable);
            Assert.True(o.IncludeBoltSummary);
            Assert.True(o.MonochromePdf);
        }

        [Fact]
        public void DrawingGenerationOptions_MonochromePdfDefaultsTrueAndClones()
        {
            var o = new DrawingGenerationOptions();
            Assert.True(o.MonochromePdf);
            o.MonochromePdf = false;
            DrawingGenerationOptions c = o.Clone();
            Assert.False(c.MonochromePdf);
        }
    }
}

using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Services.Drawing;

namespace SteelStructureSuite.Domain.Models
{
    /// <summary>标准正交剖面图的单次生成请求（纯数据，可批量）。</summary>
    public sealed class SectionCutDrawingRequest
    {
        public SectionCutPlaneKind PlaneKind { get; set; } = SectionCutPlaneKind.XOZ;
        public bool PositiveDirection { get; set; } = true;
        /// <summary>相对选区包围盒中心沿剖切法向的偏移量（mm）。</summary>
        public double OffsetMm { get; set; }
        /// <summary>剖切代号（A/B/1/2...），决定图名 A-A 剖面图。</summary>
        public string SectionLabel { get; set; } = "A";
        /// <summary>吸附的轴号（如 A、3），仅用于图名与轴线衔接，可为空。</summary>
        public string AxisLabel { get; set; } = string.Empty;
    }

    /// <summary>
    /// 标准剖面出图设置（图幅、比例、标注开关、独立 DWG/PDF 输出、标题栏信息）。
    /// </summary>
    public sealed class SectionCutDrawingOptions
    {
        public string SheetSizeName { get; set; } = SheetSizeResolver.ResolvePreferredSheetSizeName();
        /// <summary>绘图比例分母；≤0 表示按真实图幅可用区自动选标准比例。</summary>
        public double DrawingScale { get; set; } = 0.0;
        public bool AutoScale => DrawingScale <= 0.1;

        public bool IncludeAxisLines { get; set; } = true;
        public bool IncludeDimensions { get; set; } = true;
        public bool IncludeLevelMarks { get; set; } = true;
        public bool IncludeMemberTags { get; set; } = true;
        public bool IncludeCutHatch { get; set; } = true;
        public bool IncludeMemberTable { get; set; } = true;
        public bool IncludeHiddenLines { get; set; } = false;
        /// <summary>背景投影优先使用原生 AsdkHlrApi 精确消隐（不可用时回退轮廓投影）。</summary>
        public bool UseRealHlrBackground { get; set; } = true;
        /// <summary>PDF 导出使用黑白打印样式。</summary>
        public bool MonochromePdf { get; set; } = true;

        public bool OutputToNewDwgFile { get; set; } = false;
        public string NewDwgFilePath { get; set; } = string.Empty;
        public bool OpenNewDwgAfterSave { get; set; } = true;
        /// <summary>批量剖面输出到独立 DWG 时每张剖面拆分为单独 DWG。</summary>
        public bool SplitDwgPerSheet { get; set; } = false;
        public string SplitDwgDirectory { get; set; } = string.Empty;

        public bool ExportPdf { get; set; } = false;
        public string PdfOutputPath { get; set; } = string.Empty;
        public bool PdfSplitPerSheet { get; set; } = false;

        public string ProjectName { get; set; } = string.Empty;
        public string DrawingNoPrefix { get; set; } = "SS-";
        public string Designer { get; set; } = string.Empty;
        public string Reviewer { get; set; } = string.Empty;
        public string Approver { get; set; } = string.Empty;
        public string CustomSheetTitle { get; set; } = string.Empty;

        public SectionCutDrawingOptions Clone()
        {
            return new SectionCutDrawingOptions
            {
                SheetSizeName = SheetSizeName,
                DrawingScale = DrawingScale,
                IncludeAxisLines = IncludeAxisLines,
                IncludeDimensions = IncludeDimensions,
                IncludeLevelMarks = IncludeLevelMarks,
                IncludeMemberTags = IncludeMemberTags,
                IncludeCutHatch = IncludeCutHatch,
                IncludeMemberTable = IncludeMemberTable,
                IncludeHiddenLines = IncludeHiddenLines,
                UseRealHlrBackground = UseRealHlrBackground,
                MonochromePdf = MonochromePdf,
                OutputToNewDwgFile = OutputToNewDwgFile,
                NewDwgFilePath = NewDwgFilePath,
                OpenNewDwgAfterSave = OpenNewDwgAfterSave,
                SplitDwgPerSheet = SplitDwgPerSheet,
                SplitDwgDirectory = SplitDwgDirectory,
                ExportPdf = ExportPdf,
                PdfOutputPath = PdfOutputPath,
                PdfSplitPerSheet = PdfSplitPerSheet,
                ProjectName = ProjectName,
                DrawingNoPrefix = DrawingNoPrefix,
                Designer = Designer,
                Reviewer = Reviewer,
                Approver = Approver,
                CustomSheetTitle = CustomSheetTitle
            };
        }
    }

    /// <summary>单张剖面出图结果（供目录、PDF 导出和命令行提示）。</summary>
    public sealed class SectionCutDrawingResult
    {
        public string DrawingNo { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string SectionLabel { get; set; } = string.Empty;
        public string SheetSizeName { get; set; } = string.Empty;
        public double Scale { get; set; }
        public double FrameWidth { get; set; }
        public double FrameHeight { get; set; }
        public double SheetOriginX { get; set; }
        public double SheetOriginY { get; set; }
        public int CutEntityCount { get; set; }
        public int CutLoopCount { get; set; }
        public bool UsedNativeHlr { get; set; }
        public int BomRowCount { get; set; }
        public string OutputPath { get; set; } = string.Empty;
    }

    /// <summary>一次剖面出图（可多张）的汇总结果。</summary>
    public sealed class SectionCutBatchResult
    {
        public int SheetCount => Sheets.Count;
        public int CutEntityCount { get; set; }
        public int CutLoopCount { get; set; }
        public bool UsedNativeHlr { get; set; }
        public string OutputPath { get; set; } = string.Empty;
        public System.Collections.Generic.List<string> OutputPaths { get; } = new System.Collections.Generic.List<string>();
        public System.Collections.Generic.List<string> PdfOutputPaths { get; } = new System.Collections.Generic.List<string>();
        public System.Collections.Generic.List<SectionCutDrawingResult> Sheets { get; } = new System.Collections.Generic.List<SectionCutDrawingResult>();
        public System.Collections.Generic.List<string> Warnings { get; } = new System.Collections.Generic.List<string>();
    }
}

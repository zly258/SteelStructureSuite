using SteelStructureSuite.Services.Drawing;

namespace SteelStructureSuite.Domain.Models
{
    /// <summary>详图件号引线标注的目标视图。</summary>
    public enum LeaderPlacementMode
    {
        /// <summary>自动：优先轴测图；未勾选轴测图时自动标在平面图，无平面图时标在正立面图。</summary>
        Auto = 0,
        /// <summary>仅标注在轴测图。</summary>
        IsoView = 1,
        /// <summary>标注在平面图右侧避让区。</summary>
        PlanView = 2,
        /// <summary>标注在正立面图右侧避让区。</summary>
        FrontView = 3
    }

    public class DrawingGenerationOptions
    {
        /// <summary>图幅名称，缺省跟随 SS_DRAWCFG 保存的 Drawing.SheetSizeIndex（A1/A2/A3/A4）。</summary>
        public string SheetSizeName { get; set; } = SheetSizeResolver.ResolvePreferredSheetSizeName();
        public bool IncludeFrontView { get; set; } = true;
        public bool IncludeSideView { get; set; } = true;
        public bool IncludePlanView { get; set; } = true;
        public bool IncludeIsoView { get; set; } = true;   // 轴测图默认开启
        /// <summary>正立面图是否显示隐藏虚线（默认开启）。</summary>
        public bool IncludeHiddenLinesFront { get; set; } = true;
        /// <summary>侧立面图是否显示隐藏虚线（默认开启）。</summary>
        public bool IncludeHiddenLinesSide { get; set; } = true;
        /// <summary>平面图是否显示隐藏虚线（默认开启）。</summary>
        public bool IncludeHiddenLinesPlan { get; set; } = true;
        /// <summary>轴测图是否显示隐藏虚线（默认关闭）。</summary>
        public bool IncludeHiddenLinesIso { get; set; } = false;
        /// <summary>平面图是否绘制构件附近的结构轴网（附近无轴网时自动不画）。</summary>
        public bool IncludeAxisGridInPlan { get; set; } = true;
        /// <summary>正立面/侧立面/平面图是否显示自动生成的结构中心轴线（默认开启）。</summary>
        public bool IncludeAxisLines { get; set; } = true;
        public bool IncludeAutoDimensions { get; set; } = true;
        public bool IncludeLeaderAnnotations { get; set; } = true;
        public LeaderPlacementMode LeaderPlacement { get; set; } = LeaderPlacementMode.Auto;
        public bool IncludeEmbeddedBomTable { get; set; } = true;
        public double DrawingScale { get; set; } = 20.0;
        public bool AutoScale { get; set; } = true;
        public bool OutputToNewDwgFile { get; set; } = false;
        public string NewDwgFilePath { get; set; } = string.Empty;
        public bool OpenNewDwgAfterSave { get; set; } = true;
        /// <summary>生成模型空间图框后是否同步直接导出矢量 PDF（无需 Layout）。</summary>
        public bool ExportPdf { get; set; } = false;
        /// <summary>同步导出的 PDF 目标路径（空则默认与 DWG 同目录同主名 .pdf）。</summary>
        public string PdfOutputPath { get; set; } = string.Empty;
        /// <summary>批量出图导 PDF 时是否按单张图框拆分多个 PDF 文件（默认 false=合并为单文件多页 PDF）。</summary>
        public bool PdfSplitPerSheet { get; set; } = false;
        /// <summary>PDF 导出使用黑白打印样式（默认开启，符合施工图打印习惯）。</summary>
        public bool MonochromePdf { get; set; } = true;

        /// <summary>批量/总图输出到独立 DWG 时是否每张图拆分为单独 DWG 文件（输出到 NewDwgFilePath 所在目录）。</summary>
        public bool SplitDwgPerSheet { get; set; } = false;

        /// <summary>拆分为单图 DWG 时的输出目录（空则使用 NewDwgFilePath 所在目录）。</summary>
        public string SplitDwgDirectory { get; set; } = string.Empty;

        /// <summary>是否绘制接头局部放大示意图（斜接/切割处的尺寸图）。</summary>
        public bool IncludeJointDetailViews { get; set; } = false;

        /// <summary>批量出图时是否把完全相同的构件合并为一张图。</summary>
        public bool ReuseIdenticalStructures { get; set; } = true;

        /// <summary>批量出图时是否生成图纸目录表。</summary>
        public bool IncludeDrawingIndex { get; set; } = true;

        /// <summary>批量出图时是否生成汇总材料表。</summary>
        public bool IncludeSummaryBom { get; set; } = true;

        /// <summary>标题栏工程/项目名称。</summary>
        public string ProjectName { get; set; } = string.Empty;

        /// <summary>标题栏图号前缀（如 SS-）。</summary>
        public string DrawingNoPrefix { get; set; } = string.Empty;

        /// <summary>标题栏设计人。</summary>
        public string Designer { get; set; } = string.Empty;

        /// <summary>标题栏校对人。</summary>
        public string Reviewer { get; set; } = string.Empty;

        /// <summary>标题栏审核人。</summary>
        public string Approver { get; set; } = string.Empty;

        /// <summary>自定义图名（留空时自动生成简短图名）。</summary>
        public string CustomSheetTitle { get; set; } = string.Empty;

        /// <summary>自定义图签块名（空表示使用内置标准图签）。</summary>
        public string TitleBlockName { get; set; } = string.Empty;

        /// <summary>外部图签模板 DWG 路径（留空表示仅从当前 DWG 查找图签块）。</summary>
        public string TitleBlockDwgPath { get; set; } = string.Empty;

        /// <summary>自定义图签块属性值（键为属性标记 Tag，忽略大小写）。</summary>
        public System.Collections.Generic.Dictionary<string, string> TitleBlockAttributes { get; set; } =
            new System.Collections.Generic.Dictionary<string, string>(System.StringComparer.OrdinalIgnoreCase);

        public DrawingGenerationOptions Clone()
        {
            return new DrawingGenerationOptions
            {
                SheetSizeName = SheetSizeName,
                IncludeFrontView = IncludeFrontView,
                IncludeSideView = IncludeSideView,
                IncludePlanView = IncludePlanView,
                IncludeIsoView = IncludeIsoView,
                IncludeHiddenLinesFront = IncludeHiddenLinesFront,
                IncludeHiddenLinesSide = IncludeHiddenLinesSide,
                IncludeHiddenLinesPlan = IncludeHiddenLinesPlan,
                IncludeHiddenLinesIso = IncludeHiddenLinesIso,
                IncludeAxisGridInPlan = IncludeAxisGridInPlan,
                IncludeAxisLines = IncludeAxisLines,
                IncludeAutoDimensions = IncludeAutoDimensions,
                IncludeLeaderAnnotations = IncludeLeaderAnnotations,
                LeaderPlacement = LeaderPlacement,
                IncludeEmbeddedBomTable = IncludeEmbeddedBomTable,
                DrawingScale = DrawingScale,
                AutoScale = AutoScale,
                OutputToNewDwgFile = OutputToNewDwgFile,
                NewDwgFilePath = NewDwgFilePath,
                OpenNewDwgAfterSave = OpenNewDwgAfterSave,
                ExportPdf = ExportPdf,
                PdfOutputPath = PdfOutputPath,
                PdfSplitPerSheet = PdfSplitPerSheet,
                MonochromePdf = MonochromePdf,
                SplitDwgPerSheet = SplitDwgPerSheet,
                SplitDwgDirectory = SplitDwgDirectory,
                IncludeJointDetailViews = IncludeJointDetailViews,
                ReuseIdenticalStructures = ReuseIdenticalStructures,
                IncludeDrawingIndex = IncludeDrawingIndex,
                IncludeSummaryBom = IncludeSummaryBom,
                ProjectName = ProjectName,
                DrawingNoPrefix = DrawingNoPrefix,
                Designer = Designer,
                Reviewer = Reviewer,
                Approver = Approver,
                CustomSheetTitle = CustomSheetTitle,
                TitleBlockName = TitleBlockName,
                TitleBlockDwgPath = TitleBlockDwgPath,
                TitleBlockAttributes = TitleBlockAttributes != null
                    ? new System.Collections.Generic.Dictionary<string, string>(TitleBlockAttributes, System.StringComparer.OrdinalIgnoreCase)
                    : new System.Collections.Generic.Dictionary<string, string>(System.StringComparer.OrdinalIgnoreCase)
            };
        }
    }
}

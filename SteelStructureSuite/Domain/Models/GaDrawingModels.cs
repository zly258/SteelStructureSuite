using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace SteelStructureSuite.Domain.Models
{
    /// <summary>全模型总图视图类型。</summary>
    public enum GaViewKind
    {
        /// <summary>全模型总平面布置图（俯视，覆盖全部构件）。</summary>
        PlanOverall = 0,
        /// <summary>指定标高楼层平面布置图（在标高 + 剖切高度处水平剖切并俯视）。</summary>
        PlanLevel = 1,
        /// <summary>正立面图（自 -Y 向 +Y 观察，X 为横向，Z 为竖向）。</summary>
        ElevationFront = 2,
        /// <summary>背立面图（自 +Y 向 -Y 观察，-X 为横向，Z 为竖向）。</summary>
        ElevationBack = 3,
        /// <summary>左立面图（自 -X 向 +X 观察，-Y 为横向，Z 为竖向）。</summary>
        ElevationLeft = 4,
        /// <summary>右立面图（自 +X 向 -X 观察，Y 为横向，Z 为竖向）。</summary>
        ElevationRight = 5,
        /// <summary>过指定 X 轴线的竖向剖面图（YOZ 平面，法向 ±X）。</summary>
        SectionAxisX = 6,
        /// <summary>过指定 Y 轴线的竖向剖面图（XOZ 平面，法向 ±Y）。</summary>
        SectionAxisY = 7,
        /// <summary>自定义标高水平剖切图（XOY 平面，法向 -Z）。</summary>
        SectionLevelZ = 8
    }

    /// <summary>总图轴线定义（世界坐标 mm）。</summary>
    public sealed class GaAxisLine
    {
        public string Label { get; set; } = string.Empty;
        public double CoordMm { get; set; }
        /// <summary>true 表示竖向轴线（X=常数，标号如 1/2/3）；false 表示横向轴线（Y=常数，标号如 A/B/C）。</summary>
        public bool IsVertical { get; set; }
    }

    /// <summary>总图标高标记（世界坐标 Z，mm）。</summary>
    public sealed class GaLevelMark
    {
        public double ElevationMm { get; set; }
        public string Label { get; set; } = string.Empty;
    }

    /// <summary>从模型空间轴网提取出的纯几何总图轴网信息。</summary>
    public sealed class GaGridInfo
    {
        public List<GaAxisLine> XAxes { get; } = new List<GaAxisLine>();
        public List<GaAxisLine> YAxes { get; } = new List<GaAxisLine>();
        public List<GaLevelMark> Levels { get; } = new List<GaLevelMark>();
        public double MinX { get; set; }
        public double MaxX { get; set; }
        public double MinY { get; set; }
        public double MaxY { get; set; }
        public double OriginZ { get; set; }
        public bool IsFrom3DGrid { get; set; }
        public bool HasAxes => XAxes.Count > 0 || YAxes.Count > 0;
        public bool HasLevels => Levels.Count > 0;
    }

    /// <summary>全模型总图出图配置。</summary>
    public sealed class GaDrawingOptions
    {
        public string SheetSizeName { get; set; } = "A1";
        /// <summary>绘图比例分母（0 表示自动匹配标准比例）。</summary>
        public double DrawingScale { get; set; } = 0.0;
        public bool AutoScale => DrawingScale <= 0.1;

        public bool IncludeOverallPlan { get; set; } = true;
        public bool IncludeLevelPlans { get; set; } = true;
        public bool IncludeFrontElevation { get; set; } = true;
        public bool IncludeBackElevation { get; set; } = true;
        public bool IncludeLeftElevation { get; set; } = true;
        public bool IncludeRightElevation { get; set; } = true;

        /// <summary>需生成竖向剖面图的 X 向轴号（逗号/空格分隔，例如 "1,3"；空表示不生成）。</summary>
        public string SectionXAxisLabels { get; set; } = string.Empty;
        /// <summary>需生成竖向剖面图的 Y 向轴号（逗号/空格分隔，例如 "A,B"；空表示不生成）。</summary>
        public string SectionYAxisLabels { get; set; } = string.Empty;
        /// <summary>自定义水平剖切绝对标高（mm，逗号/空格分隔，例如 "3500"；空表示不额外生成）。</summary>
        public string CustomSectionLevelsMm { get; set; } = string.Empty;
        /// <summary>无三维轴网或未勾选具体轴号时，是否自动在模型中点生成两条正交剖面（1-1、A-A）。</summary>
        public bool IncludeDefaultMidSections { get; set; } = false;

        /// <summary>标高平面图相对楼层标高的水平剖切偏移（mm，国标常用 +1200）。</summary>
        public double LevelPlanCutOffsetMm { get; set; } = 1200.0;
        /// <summary>标高平面图向下观察的底界偏移（mm，相对于楼层标高，负值表示向下包含楼面梁）。</summary>
        public double LevelPlanBottomOffsetMm { get; set; } = -600.0;
        /// <summary>竖向剖面图向后观察深度（mm，≤0 时自动取全模型另一方向跨度的 1.05 倍）。</summary>
        public double SectionLookDepthMm { get; set; } = 0.0;

        public bool IncludeHiddenLines { get; set; } = false;
        public bool IncludeHiddenLinesFront { get; set; } = false;
        public bool IncludeHiddenLinesSide { get; set; } = false;
        public bool IncludeHiddenLinesPlan { get; set; } = false;
        public bool IncludeHiddenLinesIso { get; set; } = false;
        /// <summary>是否绘制结构轴线（总图默认绘制）。</summary>
        public bool IncludeAxisLines { get; set; } = true;
        public bool IncludeDimensions { get; set; } = true;
        public bool IncludeLevelMarks { get; set; } = true;
        public bool IncludeMemberTags { get; set; } = true;
        public bool IncludeCutHatch { get; set; } = true;
        public bool IncludeSectionMarksOnPlan { get; set; } = true;
        public bool IncludeIndexAndBomSheet { get; set; } = true;
        /// <summary>总图汇总页中是否附带位号级构件明细表。</summary>
        public bool IncludeMemberDetailTable { get; set; } = true;
        /// <summary>总图汇总页中是否附带深化节点螺栓/锚栓汇总表。</summary>
        public bool IncludeBoltSummary { get; set; } = true;
        /// <summary>总图 PDF 导出使用黑白打印样式。</summary>
        public bool MonochromePdf { get; set; } = true;
        /// <summary>总图是否导出 PDF。</summary>
        public bool ExportPdf { get; set; } = false;
        public string PdfOutputPath { get; set; } = string.Empty;
        public bool PdfSplitPerSheet { get; set; } = false;
        /// <summary>总图输出到独立 DWG 时是否每张图拆分为独立 DWG 文件（输出到 NewDwgFilePath 所在目录）。</summary>
        public bool SplitDwgPerSheet { get; set; } = false;
        /// <summary>拆分为单图 DWG 时的输出目录（空则使用 NewDwgFilePath 所在目录）。</summary>
        public string SplitDwgDirectory { get; set; } = string.Empty;

        public string ProjectName { get; set; } = string.Empty;
        public string DrawingNoPrefix { get; set; } = "GA-";
        public string Designer { get; set; } = string.Empty;
        public string Reviewer { get; set; } = string.Empty;
        public string Approver { get; set; } = string.Empty;

        public bool OutputToNewDwgFile { get; set; } = false;
        public string NewDwgFilePath { get; set; } = string.Empty;
        public bool OpenNewDwgAfterSave { get; set; } = true;
    }

    /// <summary>单张总图生成请求。</summary>
    public sealed class GaSheetRequest
    {
        public int SequenceNo { get; set; }
        public string DrawingNo { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public GaViewKind ViewKind { get; set; }
        /// <summary>剖切面沿法向轴的世界坐标（mm）。</summary>
        public double CutPlaneCoordMm { get; set; }
        /// <summary>水平剖切时的板带范围 [Low, High]（用于过滤可见构件）。</summary>
        public double SlabLowMm { get; set; }
        public double SlabHighMm { get; set; }
        /// <summary>视向符号（true 为正轴向，false 为负轴向）。</summary>
        public bool PositiveDirection { get; set; } = true;
        /// <summary>剖切向后观察深度（mm）。</summary>
        public double LookDepthMm { get; set; }
        /// <summary>剖切索引号（如 "1"、"2"、"A"）。</summary>
        public string SectionSymbol { get; set; } = string.Empty;
        /// <summary>关联的楼层标高（mm，仅标高平面与水平剖切有效）。</summary>
        public double? LevelElevationMm { get; set; }
        /// <summary>是否是需要执行真实 ACIS 截面剖切的视图。</summary>
        public bool IsSectionCut =>
            ViewKind == GaViewKind.PlanLevel ||
            ViewKind == GaViewKind.SectionAxisX ||
            ViewKind == GaViewKind.SectionAxisY ||
            ViewKind == GaViewKind.SectionLevelZ;
    }

    /// <summary>二维构件位号标注候选。</summary>
    public sealed class GaLabelCandidate
    {
        public double X { get; set; }
        public double Y { get; set; }
        public string Text { get; set; } = string.Empty;
        /// <summary>优先级（柱/主梁高，次要连接板低）。</summary>
        public int Priority { get; set; }
    }

    /// <summary>单张已生成的总图框元数据（用于目录汇总与报告）。</summary>
    public sealed class GaSheetSummary
    {
        public string DrawingNo { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string SheetSizeName { get; set; } = string.Empty;
        public double Scale { get; set; }
        public int ProjectedCount { get; set; }
        public int CutLoopCount { get; set; }
        public double OriginX { get; set; }
        public double OriginY { get; set; }
        public double FrameWidth { get; set; }
        public double FrameHeight { get; set; }
    }

    /// <summary>全模型总图出图结果汇总。</summary>
    public sealed class GaDrawingResult
    {
        public int SheetCount => Sheets.Count;
        public int ModelEntityCount { get; set; }
        public bool UsedNativeHlr { get; set; }
        public bool HasAxisGrid { get; set; }
        public string OutputPath { get; set; } = string.Empty;
        public List<string> OutputPaths { get; } = new List<string>();
        public List<string> PdfOutputPaths { get; } = new List<string>();
        public List<GaSheetSummary> Sheets { get; } = new List<GaSheetSummary>();
        public List<string> Warnings { get; } = new List<string>();
    }

    /// <summary>
    /// 全模型总图规划器（纯计算、无 AutoCAD 依赖，便于单元测试）。
    /// 负责轴网信息归一化、图纸清单编排、标准比例选型、标高格式化与位号防重叠。
    /// </summary>
    public static class GaDrawingPlanner
    {
        private static readonly double[] StandardScales =
        {
            20, 25, 30, 40, 50, 60, 75, 100, 125, 150, 200, 250, 300, 400, 500
        };

        /// <summary>按国标建筑/结构制图规则格式化标高（mm → m，三位小数，零点写为 ±0.000）。</summary>
        public static string FormatElevationLabel(double elevationMm)
        {
            double meters = elevationMm / 1000.0;
            if (Math.Abs(meters) < 0.0005) return "±0.000";
            return meters > 0
                ? "+" + meters.ToString("0.000", CultureInfo.InvariantCulture)
                : meters.ToString("0.000", CultureInfo.InvariantCulture);
        }

        /// <summary>从结构轴网参数提取世界坐标 X/Y 轴线与楼层标高。</summary>
        public static GaGridInfo ExtractGridInfo(AxisGridParams p)
        {
            var info = new GaGridInfo();
            if (p == null) return info;

            AxisGridGeometry geom = AxisGridPlanner.Build(p);
            double x = p.OriginX;
            for (int i = 0; i <= p.XSpacings.Count; i++)
            {
                string label = i < geom.XLabels.Count ? geom.XLabels[i] : (i + 1).ToString(CultureInfo.InvariantCulture);
                info.XAxes.Add(new GaAxisLine { Label = label, CoordMm = x, IsVertical = true });
                if (i < p.XSpacings.Count) x += p.XSpacings[i];
            }

            double y = p.OriginY;
            for (int i = 0; i <= p.YSpacings.Count; i++)
            {
                string label = i < geom.YLabels.Count ? geom.YLabels[i] : (i + 1).ToString(CultureInfo.InvariantCulture);
                info.YAxes.Add(new GaAxisLine { Label = label, CoordMm = y, IsVertical = false });
                if (i < p.YSpacings.Count) y += p.YSpacings[i];
            }

            info.MinX = info.XAxes.Count > 0 ? info.XAxes.Min(a => a.CoordMm) : p.OriginX;
            info.MaxX = info.XAxes.Count > 0 ? info.XAxes.Max(a => a.CoordMm) : p.OriginX;
            info.MinY = info.YAxes.Count > 0 ? info.YAxes.Min(a => a.CoordMm) : p.OriginY;
            info.MaxY = info.YAxes.Count > 0 ? info.YAxes.Max(a => a.CoordMm) : p.OriginY;
            info.OriginZ = p.OriginZ;
            info.IsFrom3DGrid = p.Mode == AxisGridMode.ThreeDimensional;

            if (p.Mode == AxisGridMode.ThreeDimensional && p.Levels != null && p.Levels.Count > 0)
            {
                var ordered = p.Levels
                    .Select((lv, idx) => new
                    {
                        ElevationMm = p.OriginZ + lv,
                        Label = (p.LevelLabels != null && idx < p.LevelLabels.Count && !string.IsNullOrWhiteSpace(p.LevelLabels[idx]))
                            ? p.LevelLabels[idx].Trim()
                            : FormatElevationLabel(p.OriginZ + lv)
                    })
                    .OrderBy(item => item.ElevationMm)
                    .ToList();

                foreach (var item in ordered)
                {
                    if (info.Levels.Any(existing => Math.Abs(existing.ElevationMm - item.ElevationMm) < 1.0))
                        continue;
                    info.Levels.Add(new GaLevelMark { ElevationMm = item.ElevationMm, Label = item.Label });
                }
            }

            return info;
        }

        /// <summary>当图纸只有原始 SS_AXIS_GRID 线段/文字而无参数字典时，回退提取正交轴网。</summary>
        public static GaGridInfo BuildFallbackGridFromLines(
            IList<AxisGridSourceLine> lines,
            IList<AxisGridSourceText> texts,
            double modelMinZ,
            double modelMaxZ)
        {
            var info = new GaGridInfo();
            if (lines == null || lines.Count == 0) return info;

            var xCoords = new List<double>();
            var yCoords = new List<double>();
            foreach (var ln in lines)
            {
                double dx = ln.X2 - ln.X1;
                double dy = ln.Y2 - ln.Y1;
                double len = Math.Sqrt(dx * dx + dy * dy);
                if (len < 100.0) continue;

                if (Math.Abs(dx) < Math.Abs(dy) * 0.02)
                {
                    double xc = 0.5 * (ln.X1 + ln.X2);
                    if (!xCoords.Any(c => Math.Abs(c - xc) < 10.0)) xCoords.Add(xc);
                }
                else if (Math.Abs(dy) < Math.Abs(dx) * 0.02)
                {
                    double yc = 0.5 * (ln.Y1 + ln.Y2);
                    if (!yCoords.Any(c => Math.Abs(c - yc) < 10.0)) yCoords.Add(yc);
                }
            }

            xCoords.Sort();
            yCoords.Sort();
            for (int i = 0; i < xCoords.Count; i++)
            {
                double xc = xCoords[i];
                string lbl = MatchNearestText(texts, xc, null, 250.0) ?? (i + 1).ToString(CultureInfo.InvariantCulture);
                info.XAxes.Add(new GaAxisLine { Label = lbl, CoordMm = xc, IsVertical = true });
            }
            for (int i = 0; i < yCoords.Count; i++)
            {
                double yc = yCoords[i];
                string lbl = MatchNearestText(texts, null, yc, 250.0) ?? ((char)('A' + (i % 26))).ToString();
                info.YAxes.Add(new GaAxisLine { Label = lbl, CoordMm = yc, IsVertical = false });
            }

            if (info.XAxes.Count > 0)
            {
                info.MinX = info.XAxes.First().CoordMm;
                info.MaxX = info.XAxes.Last().CoordMm;
            }
            if (info.YAxes.Count > 0)
            {
                info.MinY = info.YAxes.First().CoordMm;
                info.MaxY = info.YAxes.Last().CoordMm;
            }
            if (modelMaxZ > modelMinZ + 50.0)
            {
                info.Levels.Add(new GaLevelMark { ElevationMm = modelMinZ, Label = FormatElevationLabel(modelMinZ) });
                info.Levels.Add(new GaLevelMark { ElevationMm = modelMaxZ, Label = FormatElevationLabel(modelMaxZ) });
            }
            return info;
        }

        private static string MatchNearestText(
            IList<AxisGridSourceText> texts,
            double? targetX,
            double? targetY,
            double tol)
        {
            if (texts == null || texts.Count == 0) return null;
            string best = null;
            double bestDist = tol;
            foreach (var t in texts)
            {
                if (string.IsNullOrWhiteSpace(t.Text)) continue;
                string txt = t.Text.Trim();
                if (txt.Length > 6) continue;
                double d = targetX.HasValue ? Math.Abs(t.X - targetX.Value) : Math.Abs(t.Y - targetY.Value);
                if (d < bestDist)
                {
                    bestDist = d;
                    best = txt;
                }
            }
            return best;
        }

        /// <summary>解析轴号列表（支持逗号、分号、空格分隔）。</summary>
        public static List<string> ParseAxisSelection(string text)
        {
            var result = new List<string>();
            if (string.IsNullOrWhiteSpace(text)) return result;
            string[] parts = text.Split(new[] { ',', ';', '，', '；', ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string raw in parts)
            {
                string trimmed = raw.Trim();
                if (!string.IsNullOrEmpty(trimmed) && !result.Any(x => string.Equals(x, trimmed, StringComparison.OrdinalIgnoreCase)))
                    result.Add(trimmed);
            }
            return result;
        }

        /// <summary>解析自定义水平剖切标高（mm）。</summary>
        public static List<double> ParseCustomLevels(string text)
        {
            var result = new List<double>();
            if (string.IsNullOrWhiteSpace(text)) return result;
            string[] parts = text.Split(new[] { ',', ';', '，', '；', ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string raw in parts)
            {
                if (double.TryParse(raw.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double val) &&
                    !double.IsNaN(val) && !double.IsInfinity(val))
                {
                    if (!result.Any(x => Math.Abs(x - val) < 1.0))
                        result.Add(val);
                }
            }
            return result;
        }

        /// <summary>根据配置、轴网与全模型包络编排完整总图图纸序列。</summary>
        public static List<GaSheetRequest> BuildSheetPlan(
            GaDrawingOptions opts,
            GaGridInfo grid,
            double modelMinX, double modelMaxX,
            double modelMinY, double modelMaxY,
            double modelMinZ, double modelMaxZ)
        {
            var sheets = new List<GaSheetRequest>();
            if (opts == null) opts = new GaDrawingOptions();
            string prefix = string.IsNullOrWhiteSpace(opts.DrawingNoPrefix) ? "GA-" : opts.DrawingNoPrefix.Trim();
            double spanX = Math.Max(1000.0, modelMaxX - modelMinX);
            double spanY = Math.Max(1000.0, modelMaxY - modelMinY);
            double defaultDepthX = opts.SectionLookDepthMm > 10.0 ? opts.SectionLookDepthMm : spanX * 1.1;
            double defaultDepthY = opts.SectionLookDepthMm > 10.0 ? opts.SectionLookDepthMm : spanY * 1.1;
            string xSpanLabel = FormatAxisRange(grid?.XAxes);
            string ySpanLabel = FormatAxisRange(grid?.YAxes);
            int seq = 1;

            void AddSheet(GaSheetRequest req)
            {
                req.SequenceNo = seq;
                req.DrawingNo = $"{prefix}{seq:00}";
                sheets.Add(req);
                seq++;
            }

            // 1. 全模型总平面布置图
            if (opts.IncludeOverallPlan)
            {
                AddSheet(new GaSheetRequest
                {
                    Title = "总平面布置图",
                    ViewKind = GaViewKind.PlanOverall,
                    CutPlaneCoordMm = modelMaxZ + 100.0,
                    SlabLowMm = modelMinZ - 500.0,
                    SlabHighMm = modelMaxZ + 500.0,
                    PositiveDirection = false,
                    LookDepthMm = Math.Max(2000.0, (modelMaxZ - modelMinZ) + 1000.0)
                });
            }

            // 2. 按三维轴网楼层标高逐层生成平面布置图（在标高 + LevelPlanCutOffsetMm 处水平剖切俯视）
            if (opts.IncludeLevelPlans && grid != null && grid.IsFrom3DGrid && grid.Levels.Count > 0)
            {
                foreach (var lv in grid.Levels)
                {
                    if (lv.ElevationMm > modelMaxZ + 200.0 || lv.ElevationMm < modelMinZ - 500.0)
                        continue;
                    double cutZ = lv.ElevationMm + opts.LevelPlanCutOffsetMm;
                    AddSheet(new GaSheetRequest
                    {
                        Title = $"{lv.Label} 平面布置图",
                        ViewKind = GaViewKind.PlanLevel,
                        CutPlaneCoordMm = cutZ,
                        SlabLowMm = lv.ElevationMm + opts.LevelPlanBottomOffsetMm,
                        SlabHighMm = cutZ + 100.0,
                        PositiveDirection = false,
                        LookDepthMm = Math.Max(1800.0, opts.LevelPlanCutOffsetMm - opts.LevelPlanBottomOffsetMm + 200.0),
                        LevelElevationMm = lv.ElevationMm
                    });
                }
            }

            // 3. 四向全模型立面图
            if (opts.IncludeFrontElevation)
            {
                AddSheet(new GaSheetRequest
                {
                    Title = string.IsNullOrEmpty(xSpanLabel) ? "正立面图" : $"{xSpanLabel} 轴立面图（正立面）",
                    ViewKind = GaViewKind.ElevationFront,
                    PositiveDirection = true,
                    LookDepthMm = defaultDepthY
                });
            }
            if (opts.IncludeBackElevation)
            {
                AddSheet(new GaSheetRequest
                {
                    Title = string.IsNullOrEmpty(xSpanLabel) ? "背立面图" : $"{xSpanLabel} 轴背立面图",
                    ViewKind = GaViewKind.ElevationBack,
                    PositiveDirection = false,
                    LookDepthMm = defaultDepthY
                });
            }
            if (opts.IncludeLeftElevation)
            {
                AddSheet(new GaSheetRequest
                {
                    Title = string.IsNullOrEmpty(ySpanLabel) ? "左立面图" : $"{ySpanLabel} 轴立面图（左立面）",
                    ViewKind = GaViewKind.ElevationLeft,
                    PositiveDirection = true,
                    LookDepthMm = defaultDepthX
                });
            }
            if (opts.IncludeRightElevation)
            {
                AddSheet(new GaSheetRequest
                {
                    Title = string.IsNullOrEmpty(ySpanLabel) ? "右立面图" : $"{ySpanLabel} 轴右立面图",
                    ViewKind = GaViewKind.ElevationRight,
                    PositiveDirection = false,
                    LookDepthMm = defaultDepthX
                });
            }

            // 4. 指定轴线竖向剖面图（X 轴向与 Y 轴向）
            List<string> reqX = ParseAxisSelection(opts.SectionXAxisLabels);
            List<string> reqY = ParseAxisSelection(opts.SectionYAxisLabels);
            int secNum = 1;

            if (grid != null && reqX.Count > 0)
            {
                foreach (string lbl in reqX)
                {
                    GaAxisLine ax = grid.XAxes.FirstOrDefault(a => string.Equals(a.Label, lbl, StringComparison.OrdinalIgnoreCase));
                    if (ax == null) continue;
                    string sym = $"{secNum}";
                    AddSheet(new GaSheetRequest
                    {
                        Title = $"{sym}-{sym} 剖面图（{ax.Label} 轴）",
                        ViewKind = GaViewKind.SectionAxisX,
                        CutPlaneCoordMm = ax.CoordMm,
                        PositiveDirection = true,
                        LookDepthMm = defaultDepthX,
                        SectionSymbol = sym
                    });
                    secNum++;
                }
            }

            if (grid != null && reqY.Count > 0)
            {
                foreach (string lbl in reqY)
                {
                    GaAxisLine ax = grid.YAxes.FirstOrDefault(a => string.Equals(a.Label, lbl, StringComparison.OrdinalIgnoreCase));
                    if (ax == null) continue;
                    string sym = $"{secNum}";
                    AddSheet(new GaSheetRequest
                    {
                        Title = $"{sym}-{sym} 剖面图（{ax.Label} 轴）",
                        ViewKind = GaViewKind.SectionAxisY,
                        CutPlaneCoordMm = ax.CoordMm,
                        PositiveDirection = true,
                        LookDepthMm = defaultDepthY,
                        SectionSymbol = sym
                    });
                    secNum++;
                }
            }

            // 5. 自动中线正交剖面（用于未指定轴号但希望一键全套出图的情况）
            if (opts.IncludeDefaultMidSections && reqX.Count == 0 && reqY.Count == 0)
            {
                double midX = 0.5 * (modelMinX + modelMaxX);
                double midY = 0.5 * (modelMinY + modelMaxY);
                string sx = $"{secNum++}";
                AddSheet(new GaSheetRequest
                {
                    Title = $"{sx}-{sx} 横向中剖面图",
                    ViewKind = GaViewKind.SectionAxisX,
                    CutPlaneCoordMm = midX,
                    PositiveDirection = true,
                    LookDepthMm = defaultDepthX,
                    SectionSymbol = sx
                });
                string sy = $"{secNum++}";
                AddSheet(new GaSheetRequest
                {
                    Title = $"{sy}-{sy} 纵向中剖面图",
                    ViewKind = GaViewKind.SectionAxisY,
                    CutPlaneCoordMm = midY,
                    PositiveDirection = true,
                    LookDepthMm = defaultDepthY,
                    SectionSymbol = sy
                });
            }

            // 6. 自定义标高水平剖切图
            foreach (double z in ParseCustomLevels(opts.CustomSectionLevelsMm))
            {
                string lbl = FormatElevationLabel(z);
                AddSheet(new GaSheetRequest
                {
                    Title = $"{lbl} 水平剖切图",
                    ViewKind = GaViewKind.SectionLevelZ,
                    CutPlaneCoordMm = z,
                    SlabLowMm = Math.Min(modelMinZ - 500.0, z - 4000.0),
                    SlabHighMm = z + 100.0,
                    PositiveDirection = false,
                    LookDepthMm = Math.Max(2000.0, z - modelMinZ + 500.0),
                    LevelElevationMm = z
                });
            }

            return sheets;
        }

        private static string FormatAxisRange(IList<GaAxisLine> axes)
        {
            if (axes == null || axes.Count < 2) return string.Empty;
            return $"{axes.First().Label}~{axes.Last().Label}";
        }

        /// <summary>从国标总图常用比例序列中选择可完整容纳视图的最小比例分母。</summary>
        public static double PickStandardScale(double viewW, double viewH, double availW, double availH)
        {
            double needX = viewW / Math.Max(1.0, availW);
            double needY = viewH / Math.Max(1.0, availH);
            double need = Math.Max(needX, needY);
            foreach (double s in StandardScales)
            {
                if (s >= need - 1e-6) return s;
            }
            return Math.Ceiling(need / 100.0) * 100.0;
        }

        /// <summary>按优先级贪心去重，防止总图位号文字重叠糊团。</summary>
        public static List<GaLabelCandidate> DeduplicateLabels(
            IList<GaLabelCandidate> candidates,
            double minDx,
            double minDy,
            int maxLabels = 80)
        {
            var accepted = new List<GaLabelCandidate>();
            if (candidates == null || candidates.Count == 0) return accepted;

            var ordered = candidates
                .Where(c => c != null && !string.IsNullOrWhiteSpace(c.Text))
                .OrderByDescending(c => c.Priority)
                .ThenBy(c => c.X)
                .ThenBy(c => c.Y);

            foreach (var cand in ordered)
            {
                if (accepted.Count >= maxLabels) break;
                bool overlaps = accepted.Any(a =>
                    Math.Abs(a.X - cand.X) < minDx && Math.Abs(a.Y - cand.Y) < minDy);
                if (!overlaps) accepted.Add(cand);
            }
            return accepted;
        }
    }
}

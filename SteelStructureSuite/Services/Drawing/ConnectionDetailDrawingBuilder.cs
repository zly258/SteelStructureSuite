using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using SteelStructureSuite.Domain.Connection;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Services.Catalog;

namespace SteelStructureSuite.Services.Drawing
{
    /// <summary>
    /// 钢结构深化详图标准图层名称常量（依据 T/CSCS 015-2021 与 GB/T 50105-2010）
    /// </summary>
    public static class DwgLayers
    {
        public const string Outline = "SS_OUTLINE";
        public const string Plate = "SS_PLATE";
        public const string Bolt = "SS_BOLT";
        public const string Center = "SS_CENTER";
        public const string Axis = "SS_AXIS";
        public const string Hidden = "SS_HIDDEN";
        public const string Dim = "SS_DIM";
        public const string Text = "SS_TEXT";
        public const string Weld = "SS_WELD";
        public const string Frame = "SS_FRAME";
    }

    /// <summary>二维直线图元（图纸毫米坐标）</summary>
    public sealed class DwgLine2D
    {
        public double X1 { get; set; }
        public double Y1 { get; set; }
        public double X2 { get; set; }
        public double Y2 { get; set; }
        public string Layer { get; set; } = DwgLayers.Outline;
        public string LineType { get; set; } = "BYLAYER";
        public int ColorIndex { get; set; } = 256;

        public DwgLine2D() { }

        public DwgLine2D(double x1, double y1, double x2, double y2, string layer = DwgLayers.Outline, string lineType = "BYLAYER", int colorIndex = 256)
        {
            X1 = x1;
            Y1 = y1;
            X2 = x2;
            Y2 = y2;
            Layer = layer;
            LineType = lineType;
            ColorIndex = colorIndex;
        }
    }

    /// <summary>二维圆图元（图纸毫米坐标）</summary>
    public sealed class DwgCircle2D
    {
        public double CenterX { get; set; }
        public double CenterY { get; set; }
        public double Radius { get; set; }
        public string Layer { get; set; } = DwgLayers.Bolt;
        public string LineType { get; set; } = "BYLAYER";
        public int ColorIndex { get; set; } = 256;

        public DwgCircle2D() { }

        public DwgCircle2D(double cx, double cy, double radius, string layer = DwgLayers.Bolt, string lineType = "BYLAYER", int colorIndex = 256)
        {
            CenterX = cx;
            CenterY = cy;
            Radius = radius;
            Layer = layer;
            LineType = lineType;
            ColorIndex = colorIndex;
        }
    }

    /// <summary>二维多段线图元（图纸毫米坐标）</summary>
    public sealed class DwgPolyline2D
    {
        public List<Point2D> Points { get; set; } = new List<Point2D>();
        public bool IsClosed { get; set; }
        public string Layer { get; set; } = DwgLayers.Outline;
        public string LineType { get; set; } = "BYLAYER";
        public int ColorIndex { get; set; } = 256;
        public double ConstantWidth { get; set; }

        public DwgPolyline2D() { }

        public DwgPolyline2D(IEnumerable<Point2D> points, bool isClosed, string layer = DwgLayers.Outline, double constantWidth = 0.0, string lineType = "BYLAYER", int colorIndex = 256)
        {
            if (points != null)
            {
                Points.AddRange(points);
            }
            IsClosed = isClosed;
            Layer = layer;
            ConstantWidth = constantWidth;
            LineType = lineType;
            ColorIndex = colorIndex;
        }
    }

    /// <summary>二维单行文字图元（图纸毫米坐标）</summary>
    public sealed class DwgText2D
    {
        public double X { get; set; }
        public double Y { get; set; }
        public string Text { get; set; } = string.Empty;
        public double Height { get; set; } = 2.5;
        public double RotationDeg { get; set; }
        public string Layer { get; set; } = DwgLayers.Text;
        /// <summary>DXF 72 水平对齐：0=左，1=居中，2=右</summary>
        public int HorizontalAlignment { get; set; }
        /// <summary>DXF 73 垂直对齐：0=基线，1=底，2=中，3=顶</summary>
        public int VerticalAlignment { get; set; }
        public int ColorIndex { get; set; } = 256;

        public DwgText2D() { }

        public DwgText2D(
            double x,
            double y,
            string text,
            double height = 2.5,
            string layer = DwgLayers.Text,
            int horizontalAlignment = 0,
            int verticalAlignment = 0,
            double rotationDeg = 0.0,
            int colorIndex = 256)
        {
            X = x;
            Y = y;
            Text = text ?? string.Empty;
            Height = height;
            Layer = layer;
            HorizontalAlignment = horizontalAlignment;
            VerticalAlignment = verticalAlignment;
            RotationDeg = rotationDeg;
            ColorIndex = colorIndex;
        }
    }

    /// <summary>线性尺寸标注图元（图纸毫米坐标 + 实际构件标注值）</summary>
    public sealed class DwgDimLinear2D
    {
        public double X1 { get; set; }
        public double Y1 { get; set; }
        public double X2 { get; set; }
        public double Y2 { get; set; }
        public double DimLineX { get; set; }
        public double DimLineY { get; set; }
        public bool IsVertical { get; set; }
        public double MeasuredModelValueMm { get; set; }
        public string TextOverride { get; set; } = string.Empty;
        public double TextHeight { get; set; } = 2.2;
        public string Layer { get; set; } = DwgLayers.Dim;

        public DwgDimLinear2D() { }

        public DwgDimLinear2D(
            double x1,
            double y1,
            double x2,
            double y2,
            double dimLinePos,
            bool isVertical,
            double measuredModelValueMm,
            string textOverride = "",
            double textHeight = 2.2,
            string layer = DwgLayers.Dim)
        {
            X1 = x1;
            Y1 = y1;
            X2 = x2;
            Y2 = y2;
            IsVertical = isVertical;
            DimLineX = isVertical ? dimLinePos : 0.5 * (x1 + x2);
            DimLineY = isVertical ? 0.5 * (y1 + y2) : dimLinePos;
            MeasuredModelValueMm = measuredModelValueMm;
            TextOverride = string.IsNullOrWhiteSpace(textOverride)
                ? Math.Round(measuredModelValueMm, 0).ToString("0", CultureInfo.InvariantCulture)
                : textOverride;
            TextHeight = textHeight;
            Layer = layer;
        }
    }

    /// <summary>国标焊缝符号图元（严格依据 GB/T 324-2008）</summary>
    public sealed class DwgWeldSymbol2D
    {
        public double ArrowX { get; set; }
        public double ArrowY { get; set; }
        public double KneeX { get; set; }
        public double KneeY { get; set; }
        /// <summary>基准线长度（正值向右延伸，负值向左延伸，mm）</summary>
        public double RefLineLength { get; set; } = 16.0;
        /// <summary>焊缝基本符号类型：Fillet / DoubleFillet / BevelGroove / VGroove / FullPenetration</summary>
        public string WeldType { get; set; } = "Fillet";
        /// <summary>箭头侧焊缝尺寸标注（如 hf=8）</summary>
        public string ArrowSideSize { get; set; } = string.Empty;
        /// <summary>非箭头侧焊缝尺寸标注（双面焊时使用）</summary>
        public string OtherSideSize { get; set; } = string.Empty;
        public bool IsDoubleSided { get; set; }
        public bool IsFieldWeld { get; set; }
        public bool IsAllAround { get; set; }
        /// <summary>尾部补充说明（如 二级 / 全熔透 / E50）</summary>
        public string TailNote { get; set; } = string.Empty;
        public string Layer { get; set; } = DwgLayers.Weld;
    }

    /// <summary>节点深化二维详图完整图纸模型（标准 A3 横向 420×297 mm）</summary>
    public sealed class ConnectionDrawingSheet
    {
        public string SheetTitle { get; set; } = string.Empty;
        public string SheetNumber { get; set; } = "S-JD-01";
        public string ScaleText { get; set; } = "1:10";
        /// <summary>与三维节点模型同步的统一局部坐标系方向基准摘要（由 ConnectionFrameMath 生成）。</summary>
        public string OrientationSummary { get; set; } = string.Empty;
        public double WidthMm { get; set; } = 420.0;
        public double HeightMm { get; set; } = 297.0;
        public List<DwgLine2D> Lines { get; set; } = new List<DwgLine2D>();
        public List<DwgCircle2D> Circles { get; set; } = new List<DwgCircle2D>();
        public List<DwgPolyline2D> Polylines { get; set; } = new List<DwgPolyline2D>();
        public List<DwgText2D> Texts { get; set; } = new List<DwgText2D>();
        public List<DwgDimLinear2D> Dimensions { get; set; } = new List<DwgDimLinear2D>();
        public List<DwgWeldSymbol2D> WeldSymbols { get; set; } = new List<DwgWeldSymbol2D>();
        public List<string> Notes { get; set; } = new List<string>();
    }

    /// <summary>
    /// 钢结构节点深化二维详图自动生成器
    /// 严格依据 T/CSCS 015-2021、GB/T 50105-2010 与 GB/T 324-2008 在国标 A3 图框内完成多视图排布
    /// </summary>
    public static class ConnectionDetailDrawingBuilder
    {
        private const double SheetWidth = 420.0;
        private const double SheetHeight = 297.0;

        // 国标 A3 内图框边界（装订边 a=25mm，其余三边 c=5mm）
        private const double FrameLeft = 25.0;
        private const double FrameRight = 415.0;
        private const double FrameBottom = 5.0;
        private const double FrameTop = 292.0;

        // 六大非重叠功能分区（图纸 mm 坐标）
        // 1. 节点主立面大样图区：X [30, 195], Y [108, 286]
        private const double ElevZoneX1 = 30.0;
        private const double ElevZoneY1 = 108.0;
        private const double ElevZoneX2 = 195.0;
        private const double ElevZoneY2 = 286.0;

        // 2. A-A 侧视/剖面图区：X [199, 295], Y [108, 286]
        private const double SecZoneX1 = 199.0;
        private const double SecZoneY1 = 108.0;
        private const double SecZoneX2 = 295.0;
        private const double SecZoneY2 = 286.0;

        // 3. 钢板零件下料加工图区：X [30, 295], Y [9, 104]
        private const double PartsZoneX1 = 30.0;
        private const double PartsZoneY1 = 9.0;
        private const double PartsZoneX2 = 295.0;
        private const double PartsZoneY2 = 104.0;

        // 4. 材料明细表 (BOM) 与螺栓清单表区：X [299, 412], Y [154, 288]
        private const double BomZoneX1 = 299.0;
        private const double BomZoneY1 = 154.0;
        private const double BomZoneX2 = 412.0;
        private const double BomZoneY2 = 288.0;

        // 5. 技术说明与复核摘要区：X [299, 412], Y [54, 150]
        private const double NotesZoneX1 = 299.0;
        private const double NotesZoneY1 = 54.0;
        private const double NotesZoneX2 = 412.0;
        private const double NotesZoneY2 = 150.0;

        // 6. 国标标题栏区：X [299, 415], Y [5, 50]（紧贴内图框右下角）
        private const double TitleZoneX1 = 299.0;
        private const double TitleZoneY1 = 5.0;
        private const double TitleZoneX2 = 415.0;
        private const double TitleZoneY2 = 50.0;

        private static readonly double[] StandardScaleDenominators = { 5.0, 10.0, 15.0, 20.0, 25.0, 30.0 };

        /// <summary>视图坐标变换器：将构件真实毫米坐标映射至图纸毫米坐标</summary>
        private sealed class ViewTransform
        {
            public double OriginPaperX { get; }
            public double OriginPaperY { get; }
            public double Scale { get; }

            public ViewTransform(double originPaperX, double originPaperY, double scale)
            {
                OriginPaperX = originPaperX;
                OriginPaperY = originPaperY;
                Scale = scale;
            }

            public double ToX(double modelX) => OriginPaperX + modelX * Scale;
            public double ToY(double modelY) => OriginPaperY + modelY * Scale;
            public double ToLen(double modelLen) => modelLen * Scale;
        }

        /// <summary>
        /// 构建完整国标 A3 节点深化二维详图
        /// </summary>
        public static ConnectionDrawingSheet BuildSheet(
            ConnectionDesignInput input,
            ConnectionCalculationResult calcResult,
            ConnectionReviewResult reviewResult = null)
        {
            if (input == null) throw new ArgumentNullException(nameof(input));
            if (ExtendedConnectionDrawingBuilder.CanHandle(input.ConnectionType))
                return ExtendedConnectionDrawingBuilder.BuildSheet(input, calcResult, reviewResult);
            if (calcResult == null) calcResult = new ConnectionCalculationResult { Input = input };

            EnsureValidSections(input);

            // 根据节点总体几何尺寸自动选择标准国标比例（1:5 / 1:10 / 1:15 / 1:20）
            double scaleDenom = SelectStandardScale(input);
            double scale = 1.0 / scaleDenom;
            string scaleText = "1:" + scaleDenom.ToString("0", CultureInfo.InvariantCulture);

            string connId = string.IsNullOrWhiteSpace(input.ConnectionId) ? "JD-01" : input.ConnectionId.Trim();
            string nodeLabel = string.IsNullOrWhiteSpace(input.NodeLabel) ? GetConnectionTypeName(input.ConnectionType) : input.NodeLabel.Trim();

            ConnectionFrameResult resolvedFrame = ConnectionFrameMath.ResolveFrame(
                input.ConnectionType,
                ConnectionVec3.UnitZ,
                ConnectionVec3.UnitX);
            string orientationSummary = ConnectionFrameMath.BuildDrawingOrientationNote(resolvedFrame.Type);

            var sheet = new ConnectionDrawingSheet
            {
                SheetTitle = connId + " " + nodeLabel + "深化详图",
                SheetNumber = "S-" + connId,
                ScaleText = scaleText,
                OrientationSummary = orientationSummary,
                WidthMm = SheetWidth,
                HeightMm = SheetHeight
            };

            // 1. 绘制国标 A3 图框与分区引导框线
            DrawSheetFrameAndDividers(sheet);

            // 2. 绘制节点主立面大样图（含构件、连接板、加劲肋、螺栓、尺寸标注与国标焊缝符号）
            DrawMainElevationView(sheet, input, calcResult, scale, scaleText);

            // 3. 绘制节点侧视/剖面图（A-A 剖面或柱脚俯视剖面）
            DrawSectionAAView(sheet, input, calcResult, scale, scaleText);

            // 4. 绘制钢板零件下料加工图（最多前 4 块主要零件）
            DrawPlateFabricationDetails(sheet, input, calcResult);

            // 5. 绘制节点材料明细表（BOM）与螺栓清单表
            DrawBomAndBoltTables(sheet, input, calcResult);

            // 6. 构建并绘制设计施工技术说明栏
            BuildTechnicalNotes(sheet, input, calcResult, reviewResult);
            DrawTechnicalNotesBlock(sheet);

            // 7. 绘制国标标题栏
            DrawTitleBlock(sheet, input, calcResult, reviewResult, scaleText);

            return sheet;
        }

        private static void EnsureValidSections(ConnectionDesignInput input)
        {
            if (input.MainSection == null)
            {
                input.MainSection = new SectionProfile { Name = "HW300x300x10x15", H = 300, B = 300, Tw = 10, Tf = 15 };
            }
            if (input.SecondarySection == null)
            {
                input.SecondarySection = new SectionProfile { Name = "HN400x200x8x13", H = 400, B = 200, Tw = 8, Tf = 13 };
            }
        }

        private static double SelectStandardScale(ConnectionDesignInput input)
        {
            double mainH = Math.Max(100.0, input.MainSection.H);
            double secH = Math.Max(100.0, input.SecondarySection.H);
            double plateH = Math.Max(100.0, input.PlateHeightMm);
            double plateW = Math.Max(80.0, input.PlateWidthMm);

            double estModelW;
            double estModelH;

            switch (input.ConnectionType)
            {
                case ConnectionType.BeamSpliceBolted:
                    estModelW = Math.Max(input.FlangeSplicePlateLengthMm, plateW) + 320.0;
                    estModelH = Math.Max(mainH, secH) + 220.0;
                    break;
                case ConnectionType.ColumnBasePlate:
                    estModelW = Math.Max(input.FoundationWidthMm, plateW + 200.0);
                    estModelH = Math.Max(450.0, input.AnchorEmbedDepthMm * 0.65) + 520.0;
                    break;
                case ConnectionType.BraceGussetPlate:
                    estModelW = Math.Max(plateW, 360.0) + 460.0;
                    estModelH = Math.Max(plateH, mainH) + 420.0;
                    break;
                default:
                    estModelW = mainH + Math.Max(plateW, 240.0) + 360.0;
                    estModelH = Math.Max(Math.Max(secH, plateH) + 340.0, 680.0);
                    break;
            }

            // 主视图可用绘图区约 126mm × 132mm（预留四周标注和焊缝符号空间）
            const double availW = 126.0;
            const double availH = 132.0;

            foreach (double denom in StandardScaleDenominators)
            {
                if (estModelW / denom <= availW && estModelH / denom <= availH)
                {
                    return denom;
                }
            }
            return StandardScaleDenominators[StandardScaleDenominators.Length - 1];
        }

        // =========================================================================
        // 1. 国标 A3 图框与分区分割线
        // =========================================================================

        private static void DrawSheetFrameAndDividers(ConnectionDrawingSheet sheet)
        {
            // 外图幅裁剪线 (0,0)-(420,297)
            AddRect(sheet, 0.0, 0.0, SheetWidth, SheetHeight, DwgLayers.Frame, 0.15);

            // 内图框粗实线 (25,5)-(415,292)
            AddRect(sheet, FrameLeft, FrameBottom, FrameRight - FrameLeft, FrameTop - FrameBottom, DwgLayers.Frame, 0.50);

            // 装订线标识文字（左侧装订边）
            sheet.Lines.Add(new DwgLine2D(12.0, FrameBottom + 20.0, 12.0, FrameTop - 20.0, DwgLayers.Center));
            sheet.Texts.Add(new DwgText2D(9.5, 148.5, "装 订 边", 3.0, DwgLayers.Frame, 1, 2, 90.0));

            // 视图区与右侧信息区之间的细分隔线
            sheet.Lines.Add(new DwgLine2D(297.0, FrameBottom, 297.0, FrameTop, DwgLayers.Frame));

            // 主视图/剖面图 与 钢板零件下料图 之间的细水平分隔线
            sheet.Lines.Add(new DwgLine2D(FrameLeft, 106.0, 297.0, 106.0, DwgLayers.Frame));

            // 主立面与 A-A 剖面之间的细竖向分隔线（虚点画/细实线）
            sheet.Lines.Add(new DwgLine2D(197.0, 106.0, 197.0, FrameTop, DwgLayers.Hidden));
        }

        // =========================================================================
        // 2. 节点主立面大样图（支持全部 6 类节点）
        // =========================================================================

        private static void DrawMainElevationView(
            ConnectionDrawingSheet sheet,
            ConnectionDesignInput input,
            ConnectionCalculationResult calcResult,
            double scale,
            string scaleText)
        {
            double cx = 0.5 * (ElevZoneX1 + ElevZoneX2);
            double cy = 0.5 * (ElevZoneY1 + 16.0 + ElevZoneY2 - 8.0);
            var tf = new ViewTransform(cx, cy, scale);

            string title = "节点主立面大样图  " + scaleText;
            DrawViewTitle(sheet, cx, ElevZoneY1 + 3.0, title);
            ConnectionAuditSpec orientSpec = ConnectionFrameMath.GetAuditSpec(input.ConnectionType);
            string orientBanner = "3D/2D方向基准：" + orientSpec.MainDirDesc + " | " + orientSpec.PlateNormalDesc;
            sheet.Texts.Add(new DwgText2D(ElevZoneX1 + 2.5, ElevZoneY2 - 4.2, TruncateText(orientBanner, 46), 1.8, DwgLayers.Text, 0, 0));

            switch (input.ConnectionType)
            {
                case ConnectionType.BeamColumnEndPlateMoment:
                    DrawElevationEndPlateMoment(sheet, input, tf);
                    break;
                case ConnectionType.BeamColumnWeldedBoltedMoment:
                    DrawElevationWeldedBoltedMoment(sheet, input, tf);
                    break;
                case ConnectionType.BeamToBeamShearPlate:
                    DrawElevationBeamToBeamShearPlate(sheet, input, tf);
                    break;
                case ConnectionType.BraceGussetPlate:
                    DrawElevationBraceGusset(sheet, input, tf);
                    break;
                case ConnectionType.BeamSpliceBolted:
                    DrawElevationBeamSplice(sheet, input, tf);
                    break;
                case ConnectionType.ColumnBasePlate:
                    DrawElevationColumnBasePlate(sheet, input, tf);
                    break;
                default:
                    DrawElevationEndPlateMoment(sheet, input, tf);
                    break;
            }
        }

        /// <summary>2.1 梁-柱外伸/平齐端板高强螺栓刚接（主立面）</summary>
        private static void DrawElevationEndPlateMoment(ConnectionDrawingSheet sheet, ConnectionDesignInput input, ViewTransform tf)
        {
            double colH = Math.Max(120.0, input.MainSection.H);
            double colTf = Math.Max(6.0, input.MainSection.Tf);
            double beamH = Math.Max(150.0, input.SecondarySection.H);
            double beamTf = Math.Max(6.0, input.SecondarySection.Tf);

            double epT = Math.Max(10.0, input.PlateThicknessMm);
            double topExt = input.IsExtendedEndPlate ? Math.Max(0.0, input.EndPlateTopExtensionMm) : 15.0;
            double botExt = input.IsExtendedEndPlate ? Math.Max(0.0, input.EndPlateBottomExtensionMm) : 15.0;
            double epH = Math.Max(input.PlateHeightMm, beamH + topExt + botExt);
            double epBot = -beamH * 0.5 - botExt;
            double epTop = epBot + epH;

            double colLenHalf = Math.Max(epH * 0.5 + 130.0, 380.0);
            double beamLen = Math.Max(340.0, beamH * 0.9);

            // 坐标系：柱右翼缘外表面为 X=0，梁中心线为 Y=0
            double colRight = 0.0;
            double colLeft = -colH;
            double epLeft = 0.0;
            double epRight = epT;
            double beamStart = epRight;
            double beamEnd = beamStart + beamLen;

            // --- 钢柱轮廓 ---
            AddModelRect(sheet, tf, colLeft, -colLenHalf, colH, colLenHalf * 2.0, DwgLayers.Outline);
            // 柱左右翼缘内侧线
            AddModelLine(sheet, tf, colLeft + colTf, -colLenHalf, colLeft + colTf, colLenHalf, DwgLayers.Outline);
            AddModelLine(sheet, tf, colRight - colTf, -colLenHalf, colRight - colTf, colLenHalf, DwgLayers.Outline);
            // 柱中心线
            AddModelLine(sheet, tf, -colH * 0.5, -colLenHalf - 25.0, -colH * 0.5, colLenHalf + 25.0, DwgLayers.Axis);
            // 上下截断波浪/折断线
            DrawModelBreakLineHorizontal(sheet, tf, colLeft - 15.0, colRight + 15.0, colLenHalf);
            DrawModelBreakLineHorizontal(sheet, tf, colLeft - 15.0, colRight + 15.0, -colLenHalf);

            // --- 柱腹板水平加劲肋（与梁上下翼缘对齐） ---
            if (input.HasColumnWebStiffener)
            {
                double stT = Math.Max(8.0, input.ColumnStiffenerThicknessMm);
                double topY = beamH * 0.5 - stT;
                double botY = -beamH * 0.5;
                AddModelRect(sheet, tf, colLeft + colTf, topY, colH - 2.0 * colTf, stT, DwgLayers.Plate);
                AddModelRect(sheet, tf, colLeft + colTf, botY, colH - 2.0 * colTf, stT, DwgLayers.Plate);
            }

            // --- 端板 ---
            AddModelRect(sheet, tf, epLeft, epBot, epT, epH, DwgLayers.Plate);

            // --- 钢梁轮廓 ---
            AddModelRect(sheet, tf, beamStart, -beamH * 0.5, beamLen, beamH, DwgLayers.Outline);
            AddModelLine(sheet, tf, beamStart, beamH * 0.5 - beamTf, beamEnd, beamH * 0.5 - beamTf, DwgLayers.Outline);
            AddModelLine(sheet, tf, beamStart, -beamH * 0.5 + beamTf, beamEnd, -beamH * 0.5 + beamTf, DwgLayers.Outline);
            // 梁中心线
            AddModelLine(sheet, tf, -colH * 0.5 - 20.0, 0.0, beamEnd + 30.0, 0.0, DwgLayers.Axis);
            // 梁右端截断线
            DrawModelBreakLineVertical(sheet, tf, beamEnd, -beamH * 0.5 - 20.0, beamH * 0.5 + 20.0);

            // --- 外伸端板三角形加劲肋 ---
            if (input.HasEndPlateStiffener && input.IsExtendedEndPlate)
            {
                double ribL = Math.Max(topExt * 1.35, 90.0);
                if (topExt > 15.0)
                {
                    AddModelPolygon(sheet, tf, new[]
                    {
                        new Point2D(epRight, beamH * 0.5),
                        new Point2D(epRight + ribL, beamH * 0.5),
                        new Point2D(epRight, epTop - 5.0)
                    }, true, DwgLayers.Plate);
                }
                if (botExt > 15.0)
                {
                    AddModelPolygon(sheet, tf, new[]
                    {
                        new Point2D(epRight, -beamH * 0.5),
                        new Point2D(epRight + ribL, -beamH * 0.5),
                        new Point2D(epRight, epBot + 5.0)
                    }, true, DwgLayers.Plate);
                }
            }

            // --- 螺栓行（侧面穿透柱翼缘与端板） ---
            var boltCatalog = BoltCatalogService.GetByDiameter(input.BoltDiameterMm, false);
            var boltYs = ComputeEndPlateBoltRowY(input, beamH, epBot, epTop);
            foreach (double by in boltYs)
            {
                DrawModelHorizontalBoltSideView(sheet, tf, -colTf, epRight, by, boltCatalog);
            }

            // --- 剖切符号 A-A ---
            DrawSectionCutMark(sheet, tf, epRight + 45.0, epTop + 45.0, epBot - 45.0, "A", -1);

            // --- 构件规格引出文字 ---
            sheet.Texts.Add(new DwgText2D(tf.ToX(-colH * 0.5), tf.ToY(colLenHalf + 35.0), input.MainSection.Name, 2.2, DwgLayers.Text, 1, 0));
            sheet.Texts.Add(new DwgText2D(tf.ToX(beamStart + beamLen * 0.55), tf.ToY(beamH * 0.5 + 32.0), input.SecondarySection.Name, 2.2, DwgLayers.Text, 1, 0));

            // --- 尺寸标注 ---
            double dimLeftX = tf.ToX(colLeft) - 10.0;
            AddLinearDim(sheet, tf.ToX(colLeft), tf.ToY(epBot), tf.ToX(colLeft), tf.ToY(epTop), dimLeftX, true, epH, FormatNum(epH));

            double dimTopY = tf.ToY(colLenHalf) + 6.0;
            AddLinearDim(sheet, tf.ToX(colLeft), tf.ToY(colLenHalf), tf.ToX(colRight), tf.ToY(colLenHalf), dimTopY, false, colH, FormatNum(colH));

            double dimRightX = tf.ToX(beamEnd) + 8.0;
            AddLinearDim(sheet, tf.ToX(beamEnd), tf.ToY(-beamH * 0.5), tf.ToX(beamEnd), tf.ToY(beamH * 0.5), dimRightX, true, beamH, FormatNum(beamH));

            // 螺栓间距汇总标注
            if (boltYs.Count >= 2)
            {
                double bMin = boltYs.Min();
                double bMax = boltYs.Max();
                double dimBoltX = tf.ToX(colLeft) - 4.5;
                AddLinearDim(sheet, tf.ToX(epLeft), tf.ToY(bMin), tf.ToX(epLeft), tf.ToY(bMax), dimBoltX, true, bMax - bMin,
                    string.Format(CultureInfo.InvariantCulture, "{0}排/{1:0}", boltYs.Count, bMax - bMin));
            }

            // 端板厚度引注
            sheet.Texts.Add(new DwgText2D(tf.ToX(epRight + 10.0), tf.ToY(epBot - 28.0),
                string.Format(CultureInfo.InvariantCulture, "端板 -{0:0}×{1:0}×{2:0}", epT, input.PlateWidthMm, epH), 2.1, DwgLayers.Text, 0, 2));

            // --- GB/T 324-2008 国标焊缝符号 ---
            string gradeStr = GetWeldGradeShort(input.WeldQualityGrade);
            // 1) 梁上翼缘与端板焊缝
            sheet.WeldSymbols.Add(new DwgWeldSymbol2D
            {
                ArrowX = tf.ToX(epRight),
                ArrowY = tf.ToY(beamH * 0.5),
                KneeX = tf.ToX(epRight + 85.0),
                KneeY = tf.ToY(epTop + 55.0),
                RefLineLength = 18.0,
                WeldType = input.IsFlangeFullPenetrationWeld ? "BevelGroove" : "DoubleFillet",
                ArrowSideSize = input.IsFlangeFullPenetrationWeld ? "全熔透" : "hf=" + FormatNum(input.FlangeFilletLegMm),
                OtherSideSize = input.IsFlangeFullPenetrationWeld ? "" : "hf=" + FormatNum(input.FlangeFilletLegMm),
                IsDoubleSided = !input.IsFlangeFullPenetrationWeld,
                IsFieldWeld = false,
                TailNote = gradeStr + " " + input.WeldElectrode
            });

            // 2) 梁腹板与端板双面角焊缝
            sheet.WeldSymbols.Add(new DwgWeldSymbol2D
            {
                ArrowX = tf.ToX(epRight),
                ArrowY = tf.ToY(-beamH * 0.15),
                KneeX = tf.ToX(epRight + 115.0),
                KneeY = tf.ToY(-beamH * 0.5 - 70.0),
                RefLineLength = 16.0,
                WeldType = "DoubleFillet",
                ArrowSideSize = "hf=" + FormatNum(input.WebFilletLegMm),
                OtherSideSize = "hf=" + FormatNum(input.WebFilletLegMm),
                IsDoubleSided = true,
                IsFieldWeld = false,
                TailNote = "三级"
            });
        }

        /// <summary>2.2 梁-柱栓焊混合刚接（主立面）</summary>
        private static void DrawElevationWeldedBoltedMoment(ConnectionDrawingSheet sheet, ConnectionDesignInput input, ViewTransform tf)
        {
            double colH = Math.Max(120.0, input.MainSection.H);
            double colTf = Math.Max(6.0, input.MainSection.Tf);
            double beamH = Math.Max(150.0, input.SecondarySection.H);
            double beamTf = Math.Max(6.0, input.SecondarySection.Tf);
            double tabW = Math.Max(80.0, input.PlateWidthMm);
            double tabH = Math.Max(100.0, Math.Min(input.PlateHeightMm, beamH - 2.0 * beamTf - 30.0));
            double gap = Math.Max(8.0, input.EndClearanceMm);
            double accessR = Math.Max(15.0, Math.Min(35.0, input.WeldAccessHoleRadiusMm));

            double colLenHalf = Math.Max(beamH * 0.5 + 160.0, 380.0);
            double beamLen = Math.Max(360.0, tabW + 220.0);

            // 钢柱
            AddModelRect(sheet, tf, -colH, -colLenHalf, colH, colLenHalf * 2.0, DwgLayers.Outline);
            AddModelLine(sheet, tf, -colH + colTf, -colLenHalf, -colH + colTf, colLenHalf, DwgLayers.Outline);
            AddModelLine(sheet, tf, -colTf, -colLenHalf, -colTf, colLenHalf, DwgLayers.Outline);
            AddModelLine(sheet, tf, -colH * 0.5, -colLenHalf - 25.0, -colH * 0.5, colLenHalf + 25.0, DwgLayers.Axis);
            DrawModelBreakLineHorizontal(sheet, tf, -colH - 15.0, 15.0, colLenHalf);
            DrawModelBreakLineHorizontal(sheet, tf, -colH - 15.0, 15.0, -colLenHalf);

            // 柱加劲肋
            if (input.HasColumnWebStiffener)
            {
                double stT = Math.Max(8.0, input.ColumnStiffenerThicknessMm);
                AddModelRect(sheet, tf, -colH + colTf, beamH * 0.5 - stT, colH - 2.0 * colTf, stT, DwgLayers.Plate);
                AddModelRect(sheet, tf, -colH + colTf, -beamH * 0.5, colH - 2.0 * colTf, stT, DwgLayers.Plate);
            }

            // 钢梁翼缘直通柱面（全熔透对接焊），腹板留安装间隙与过焊孔
            AddModelRect(sheet, tf, 0.0, beamH * 0.5 - beamTf, beamLen, beamTf, DwgLayers.Outline);
            AddModelRect(sheet, tf, 0.0, -beamH * 0.5, beamLen, beamTf, DwgLayers.Outline);
            AddModelLine(sheet, tf, gap, -beamH * 0.5 + beamTf + accessR, gap, beamH * 0.5 - beamTf - accessR, DwgLayers.Outline);
            AddModelLine(sheet, tf, beamLen, -beamH * 0.5, beamLen, beamH * 0.5, DwgLayers.Outline);
            AddModelLine(sheet, tf, -colH * 0.5 - 15.0, 0.0, beamLen + 25.0, 0.0, DwgLayers.Axis);
            DrawModelBreakLineVertical(sheet, tf, beamLen, -beamH * 0.5 - 20.0, beamH * 0.5 + 20.0);

            // 上下过焊孔（圆弧近似为圆）
            sheet.Circles.Add(new DwgCircle2D(tf.ToX(gap), tf.ToY(beamH * 0.5 - beamTf), tf.ToLen(accessR * 0.65), DwgLayers.Outline));
            sheet.Circles.Add(new DwgCircle2D(tf.ToX(gap), tf.ToY(-beamH * 0.5 + beamTf), tf.ToLen(accessR * 0.65), DwgLayers.Outline));

            // 腹板剪力板
            AddModelRect(sheet, tf, 0.0, -tabH * 0.5, tabW, tabH, DwgLayers.Plate);

            // 剪力板高强螺栓群
            var boltCatalog = BoltCatalogService.GetByDiameter(input.BoltDiameterMm, false);
            int rows = Math.Max(2, input.BoltRows);
            int cols = Math.Max(1, input.BoltColumns);
            double pitch = Math.Max(boltCatalog.DiameterMm * 3.0, input.BoltPitchMm);
            double colSpacing = Math.Max(boltCatalog.DiameterMm * 3.0, input.BoltGaugeMm * 0.6);
            double startX = Math.Max(gap + input.EndDistanceMm, tabW - input.EndDistanceMm - (cols - 1) * colSpacing);
            double startY = -0.5 * (rows - 1) * pitch;

            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    double bx = startX + c * colSpacing;
                    double by = startY + r * pitch;
                    DrawModelBoltFaceView(sheet, tf, bx, by, boltCatalog.HoleDiameterMm * 0.5);
                }
            }

            // 剖切符号 A-A
            DrawSectionCutMark(sheet, tf, tabW + 45.0, beamH * 0.5 + 45.0, -beamH * 0.5 - 45.0, "A", -1);

            // 尺寸标注
            AddLinearDim(sheet, tf.ToX(-colH), tf.ToY(colLenHalf), tf.ToX(0.0), tf.ToY(colLenHalf), tf.ToY(colLenHalf) + 6.0, false, colH, FormatNum(colH));
            AddLinearDim(sheet, tf.ToX(beamLen), tf.ToY(-beamH * 0.5), tf.ToX(beamLen), tf.ToY(beamH * 0.5), tf.ToX(beamLen) + 8.0, true, beamH, FormatNum(beamH));
            AddLinearDim(sheet, tf.ToX(0.0), tf.ToY(-tabH * 0.5), tf.ToX(tabW), tf.ToY(-tabH * 0.5), tf.ToY(-beamH * 0.5) - 10.0, false, tabW, FormatNum(tabW));

            // 焊缝符号：1）翼缘现场全熔透坡口焊
            sheet.WeldSymbols.Add(new DwgWeldSymbol2D
            {
                ArrowX = tf.ToX(0.0),
                ArrowY = tf.ToY(beamH * 0.5),
                KneeX = tf.ToX(70.0),
                KneeY = tf.ToY(beamH * 0.5 + 75.0),
                RefLineLength = 18.0,
                WeldType = "BevelGroove",
                ArrowSideSize = "全熔透",
                IsFieldWeld = true,
                TailNote = "一级 " + input.WeldElectrode
            });
            // 2）剪力板工厂双面角焊缝
            sheet.WeldSymbols.Add(new DwgWeldSymbol2D
            {
                ArrowX = tf.ToX(0.0),
                ArrowY = tf.ToY(-tabH * 0.25),
                KneeX = tf.ToX(95.0),
                KneeY = tf.ToY(-beamH * 0.5 - 75.0),
                RefLineLength = 16.0,
                WeldType = "DoubleFillet",
                ArrowSideSize = "hf=" + FormatNum(input.WebFilletLegMm),
                OtherSideSize = "hf=" + FormatNum(input.WebFilletLegMm),
                IsDoubleSided = true,
                IsFieldWeld = false,
                TailNote = GetWeldGradeShort(input.WeldQualityGrade)
            });

            sheet.Texts.Add(new DwgText2D(tf.ToX(-colH * 0.5), tf.ToY(colLenHalf + 34.0), input.MainSection.Name, 2.2, DwgLayers.Text, 1, 0));
            sheet.Texts.Add(new DwgText2D(tf.ToX(beamLen * 0.6), tf.ToY(beamH * 0.5 + 32.0), input.SecondarySection.Name, 2.2, DwgLayers.Text, 1, 0));
        }

        /// <summary>2.3 主梁-次梁剪力板高强螺栓铰接（含切角 Cope，主立面）</summary>
        private static void DrawElevationBeamToBeamShearPlate(ConnectionDrawingSheet sheet, ConnectionDesignInput input, ViewTransform tf)
        {
            double mainH = Math.Max(200.0, input.MainSection.H);
            double mainB = Math.Max(120.0, input.MainSection.B);
            double mainTf = Math.Max(8.0, input.MainSection.Tf);
            double mainTw = Math.Max(6.0, input.MainSection.Tw);

            double secH = Math.Max(150.0, input.SecondarySection.H);
            double secTf = Math.Max(6.0, input.SecondarySection.Tf);

            double gap = Math.Max(10.0, input.EndClearanceMm);
            double tabW = Math.Max(80.0, input.PlateWidthMm);
            double tabH = Math.Max(100.0, Math.Min(input.PlateHeightMm, secH - 2.0 * secTf - 20.0));
            double secLen = Math.Max(360.0, tabW + 220.0);

            // 主梁截面端视（中心 X = -mainB*0.5, 顶面对齐 Y = +mainH*0.5）
            double mainCx = -mainB * 0.5;
            double mainTop = mainH * 0.5;
            double mainBot = -mainH * 0.5;
            DrawModelHSectionOutline(sheet, tf, mainCx, 0.0, mainH, mainB, mainTw, mainTf, DwgLayers.Outline);
            AddModelLine(sheet, tf, mainCx, mainBot - 25.0, mainCx, mainTop + 25.0, DwgLayers.Axis);

            // 次梁与主梁顶平齐（或居中）
            double secTop = input.HasTopCope ? mainTop : secH * 0.5;
            double secBot = secTop - secH;
            double webFaceX = mainCx + mainTw * 0.5;
            double secStartX = webFaceX + gap;
            double secEndX = secStartX + secLen;

            double topCopeL = input.HasTopCope ? Math.Max(input.TopCopeLengthMm, mainB * 0.5 + 20.0) : 0.0;
            double topCopeD = input.HasTopCope ? Math.Max(input.TopCopeDepthMm, mainTf + 12.0) : 0.0;
            double botCopeL = input.HasBottomCope ? Math.Max(input.BottomCopeLengthMm, mainB * 0.5 + 20.0) : 0.0;
            double botCopeD = input.HasBottomCope ? Math.Max(input.BottomCopeDepthMm, mainTf + 12.0) : 0.0;

            // 次梁外轮廓多段线（考虑上/下翼缘切角 Cope）
            var beamPts = new List<Point2D>();
            if (input.HasTopCope)
            {
                beamPts.Add(new Point2D(secStartX, secTop - topCopeD));
                beamPts.Add(new Point2D(secStartX + topCopeL, secTop - topCopeD));
                beamPts.Add(new Point2D(secStartX + topCopeL, secTop));
            }
            else
            {
                beamPts.Add(new Point2D(secStartX, secTop));
            }
            beamPts.Add(new Point2D(secEndX, secTop));
            beamPts.Add(new Point2D(secEndX, secBot));
            if (input.HasBottomCope)
            {
                beamPts.Add(new Point2D(secStartX + botCopeL, secBot));
                beamPts.Add(new Point2D(secStartX + botCopeL, secBot + botCopeD));
                beamPts.Add(new Point2D(secStartX, secBot + botCopeD));
            }
            else
            {
                beamPts.Add(new Point2D(secStartX, secBot));
            }
            AddModelPolygon(sheet, tf, beamPts, true, DwgLayers.Outline);

            // 次梁翼缘内线
            AddModelLine(sheet, tf, secStartX + (input.HasTopCope ? topCopeL : 0.0), secTop - secTf, secEndX, secTop - secTf, DwgLayers.Outline);
            AddModelLine(sheet, tf, secStartX + (input.HasBottomCope ? botCopeL : 0.0), secBot + secTf, secEndX, secBot + secTf, DwgLayers.Outline);
            DrawModelBreakLineVertical(sheet, tf, secEndX, secBot - 20.0, secTop + 20.0);

            // 剪力板（从主梁腹板伸出）
            double tabCy = 0.5 * (secTop - topCopeD + secBot + botCopeD);
            AddModelRect(sheet, tf, webFaceX, tabCy - tabH * 0.5, tabW, tabH, DwgLayers.Plate);

            // 螺栓群
            var boltCatalog = BoltCatalogService.GetByDiameter(input.BoltDiameterMm, false);
            int rows = Math.Max(2, input.BoltRows);
            int cols = Math.Max(1, input.BoltColumns);
            double pitch = Math.Max(boltCatalog.DiameterMm * 3.0, input.BoltPitchMm);
            double colSpacing = Math.Max(boltCatalog.DiameterMm * 3.0, input.BoltGaugeMm * 0.55);
            double bx0 = webFaceX + tabW - input.EndDistanceMm - (cols - 1) * colSpacing;
            double by0 = tabCy - 0.5 * (rows - 1) * pitch;

            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    DrawModelBoltFaceView(sheet, tf, bx0 + c * colSpacing, by0 + r * pitch, boltCatalog.HoleDiameterMm * 0.5);
                }
            }

            // 剖切符号 A-A
            DrawSectionCutMark(sheet, tf, webFaceX + tabW + 40.0, mainTop + 45.0, mainBot - 45.0, "A", -1);

            // 尺寸标注
            AddLinearDim(sheet, tf.ToX(mainCx - mainB * 0.5), tf.ToY(mainBot), tf.ToX(mainCx - mainB * 0.5), tf.ToY(mainTop),
                tf.ToX(mainCx - mainB * 0.5) - 9.0, true, mainH, FormatNum(mainH));
            AddLinearDim(sheet, tf.ToX(secEndX), tf.ToY(secBot), tf.ToX(secEndX), tf.ToY(secTop),
                tf.ToX(secEndX) + 8.0, true, secH, FormatNum(secH));
            if (input.HasTopCope)
            {
                AddLinearDim(sheet, tf.ToX(secStartX), tf.ToY(secTop), tf.ToX(secStartX + topCopeL), tf.ToY(secTop),
                    tf.ToY(mainTop) + 8.0, false, topCopeL, "切角" + FormatNum(topCopeL));
            }

            // 焊缝符号：剪力板与主梁腹板双面角焊缝
            sheet.WeldSymbols.Add(new DwgWeldSymbol2D
            {
                ArrowX = tf.ToX(webFaceX),
                ArrowY = tf.ToY(tabCy - tabH * 0.3),
                KneeX = tf.ToX(webFaceX + 95.0),
                KneeY = tf.ToY(mainBot - 55.0),
                RefLineLength = 16.0,
                WeldType = "DoubleFillet",
                ArrowSideSize = "hf=" + FormatNum(input.WebFilletLegMm),
                OtherSideSize = "hf=" + FormatNum(input.WebFilletLegMm),
                IsDoubleSided = true,
                IsFieldWeld = false,
                TailNote = GetWeldGradeShort(input.WeldQualityGrade)
            });

            sheet.Texts.Add(new DwgText2D(tf.ToX(mainCx), tf.ToY(mainTop + 30.0), input.MainSection.Name, 2.2, DwgLayers.Text, 1, 0));
            sheet.Texts.Add(new DwgText2D(tf.ToX(secStartX + secLen * 0.55), tf.ToY(secTop + 28.0), input.SecondarySection.Name, 2.2, DwgLayers.Text, 1, 0));
        }

        /// <summary>2.4 支撑节点板高强螺栓/焊接连接（主立面）</summary>
        private static void DrawElevationBraceGusset(ConnectionDrawingSheet sheet, ConnectionDesignInput input, ViewTransform tf)
        {
            double mainH = Math.Max(150.0, input.MainSection.H);
            double mainTf = Math.Max(8.0, input.MainSection.Tf);
            double braceH = Math.Max(80.0, input.SecondarySection.H);
            double gussetW = Math.Max(200.0, input.PlateWidthMm);
            double gussetH = Math.Max(180.0, input.PlateHeightMm);
            double angleDeg = Math.Max(25.0, Math.Min(75.0, input.IntersectionAngleDeg));
            double rad = angleDeg * Math.PI / 180.0;
            double cosA = Math.Cos(rad);
            double sinA = Math.Sin(rad);

            // 主构件（水平梁，顶面 Y=0，底面 Y=-mainH）
            double beamHalfLen = Math.Max(gussetW * 0.75 + 160.0, 340.0);
            AddModelRect(sheet, tf, -beamHalfLen, -mainH, beamHalfLen * 2.0, mainH, DwgLayers.Outline);
            AddModelLine(sheet, tf, -beamHalfLen, -mainTf, beamHalfLen, -mainTf, DwgLayers.Outline);
            AddModelLine(sheet, tf, -beamHalfLen, -mainH + mainTf, beamHalfLen, -mainH + mainTf, DwgLayers.Outline);
            AddModelLine(sheet, tf, -beamHalfLen - 20.0, -mainH * 0.5, beamHalfLen + 20.0, -mainH * 0.5, DwgLayers.Axis);
            DrawModelBreakLineVertical(sheet, tf, -beamHalfLen, -mainH - 15.0, 15.0);
            DrawModelBreakLineVertical(sheet, tf, beamHalfLen, -mainH - 15.0, 15.0);

            // 节点板（五边形切角节点板，底部焊于主构件顶面 Y=0）
            double gLeft = -gussetW * 0.35;
            double gRight = gussetW * 0.65;
            var gussetPts = new List<Point2D>
            {
                new Point2D(gLeft, 0.0),
                new Point2D(gRight, 0.0),
                new Point2D(gRight, gussetH * 0.55),
                new Point2D(gLeft + gussetW * 0.55, gussetH),
                new Point2D(gLeft, gussetH * 0.65)
            };
            AddModelPolygon(sheet, tf, gussetPts, true, DwgLayers.Plate);

            // 斜撑杆件（沿交角方向伸出）
            double wpX = 0.0;
            double wpY = -mainH * 0.5;
            double startDist = mainH * 0.5 / Math.Max(0.25, sinA) + 25.0;
            double braceLen = Math.Max(340.0, gussetH * 1.45);
            double endDist = startDist + braceLen;

            double nx = -sinA;
            double ny = cosA;
            double halfB = braceH * 0.5;

            var bracePts = new List<Point2D>
            {
                new Point2D(wpX + startDist * cosA + halfB * nx, wpY + startDist * sinA + halfB * ny),
                new Point2D(wpX + endDist * cosA + halfB * nx, wpY + endDist * sinA + halfB * ny),
                new Point2D(wpX + endDist * cosA - halfB * nx, wpY + endDist * sinA - halfB * ny),
                new Point2D(wpX + startDist * cosA - halfB * nx, wpY + startDist * sinA - halfB * ny)
            };
            AddModelPolygon(sheet, tf, bracePts, true, DwgLayers.Outline);

            // 斜撑轴线（指向工作点 WP）
            AddModelLine(sheet, tf, wpX, wpY, wpX + (endDist + 35.0) * cosA, wpY + (endDist + 35.0) * sinA, DwgLayers.Axis);

            // 沿斜撑轴线布置螺栓群
            var boltCatalog = BoltCatalogService.GetByDiameter(input.BoltDiameterMm, false);
            int rows = Math.Max(2, input.BoltRows);
            int cols = Math.Max(1, input.BoltColumns);
            double pitch = Math.Max(boltCatalog.DiameterMm * 3.0, input.BoltPitchMm);
            double gauge = Math.Max(boltCatalog.DiameterMm * 2.5, Math.Min(input.BoltGaugeMm, braceH * 0.55));
            double firstDist = startDist + input.EndDistanceMm;

            for (int r = 0; r < rows; r++)
            {
                double d = firstDist + r * pitch;
                for (int c = 0; c < cols; c++)
                {
                    double offset = cols == 1 ? 0.0 : (-0.5 * (cols - 1) + c) * gauge;
                    double bx = wpX + d * cosA + offset * nx;
                    double by = wpY + d * sinA + offset * ny;
                    DrawModelBoltFaceView(sheet, tf, bx, by, boltCatalog.HoleDiameterMm * 0.5);
                }
            }

            // 标注
            AddLinearDim(sheet, tf.ToX(gLeft), tf.ToY(0.0), tf.ToX(gRight), tf.ToY(0.0), tf.ToY(-mainH) - 10.0, false, gussetW, FormatNum(gussetW));
            AddLinearDim(sheet, tf.ToX(gLeft), tf.ToY(0.0), tf.ToX(gLeft), tf.ToY(gussetH), tf.ToX(-beamHalfLen) - 8.0, true, gussetH, FormatNum(gussetH));
            sheet.Texts.Add(new DwgText2D(tf.ToX(gRight + 25.0), tf.ToY(45.0),
                string.Format(CultureInfo.InvariantCulture, "α={0:0.#}°", angleDeg), 2.3, DwgLayers.Dim, 0, 2));

            // 焊缝符号：节点板底边双面角焊缝
            sheet.WeldSymbols.Add(new DwgWeldSymbol2D
            {
                ArrowX = tf.ToX(gRight - 35.0),
                ArrowY = tf.ToY(0.0),
                KneeX = tf.ToX(gRight + 75.0),
                KneeY = tf.ToY(-mainH - 45.0),
                RefLineLength = 16.0,
                WeldType = "DoubleFillet",
                ArrowSideSize = "hf=" + FormatNum(input.FlangeFilletLegMm),
                OtherSideSize = "hf=" + FormatNum(input.FlangeFilletLegMm),
                IsDoubleSided = true,
                IsFieldWeld = false,
                TailNote = GetWeldGradeShort(input.WeldQualityGrade)
            });

            sheet.Texts.Add(new DwgText2D(tf.ToX(0.0), tf.ToY(-mainH - 42.0), input.MainSection.Name, 2.2, DwgLayers.Text, 1, 0));
            sheet.Texts.Add(new DwgText2D(tf.ToX(wpX + (endDist - 30.0) * cosA), tf.ToY(wpY + (endDist - 30.0) * sinA + 35.0),
                input.SecondarySection.Name, 2.2, DwgLayers.Text, 1, 0));
        }

        /// <summary>2.5 梁现场高强螺栓拼接节点（主立面）</summary>
        private static void DrawElevationBeamSplice(ConnectionDrawingSheet sheet, ConnectionDesignInput input, ViewTransform tf)
        {
            double beamH = Math.Max(200.0, input.MainSection.H);
            double beamTf = Math.Max(8.0, input.MainSection.Tf);
            double gap = Math.Max(6.0, input.EndClearanceMm);

            double flgLen = Math.Max(240.0, input.FlangeSplicePlateLengthMm);
            double flgT = Math.Max(8.0, input.FlangeSplicePlateThicknessMm);
            double webW = Math.Max(160.0, input.PlateWidthMm);
            double webH = Math.Max(120.0, Math.Min(input.PlateHeightMm, beamH - 2.0 * beamTf - 30.0));

            double beamHalfTotal = Math.Max(flgLen * 0.5 + 130.0, 380.0);

            // 左右两段钢梁
            AddModelRect(sheet, tf, -beamHalfTotal, -beamH * 0.5, beamHalfTotal - gap * 0.5, beamH, DwgLayers.Outline);
            AddModelRect(sheet, tf, gap * 0.5, -beamH * 0.5, beamHalfTotal - gap * 0.5, beamH, DwgLayers.Outline);
            // 翼缘内线
            AddModelLine(sheet, tf, -beamHalfTotal, beamH * 0.5 - beamTf, -gap * 0.5, beamH * 0.5 - beamTf, DwgLayers.Outline);
            AddModelLine(sheet, tf, -beamHalfTotal, -beamH * 0.5 + beamTf, -gap * 0.5, -beamH * 0.5 + beamTf, DwgLayers.Outline);
            AddModelLine(sheet, tf, gap * 0.5, beamH * 0.5 - beamTf, beamHalfTotal, beamH * 0.5 - beamTf, DwgLayers.Outline);
            AddModelLine(sheet, tf, gap * 0.5, -beamH * 0.5 + beamTf, beamHalfTotal, -beamH * 0.5 + beamTf, DwgLayers.Outline);
            // 中心线与截断线
            AddModelLine(sheet, tf, -beamHalfTotal - 20.0, 0.0, beamHalfTotal + 20.0, 0.0, DwgLayers.Axis);
            AddModelLine(sheet, tf, 0.0, -beamH * 0.5 - flgT - 30.0, 0.0, beamH * 0.5 + flgT + 30.0, DwgLayers.Axis);
            DrawModelBreakLineVertical(sheet, tf, -beamHalfTotal, -beamH * 0.5 - 15.0, beamH * 0.5 + 15.0);
            DrawModelBreakLineVertical(sheet, tf, beamHalfTotal, -beamH * 0.5 - 15.0, beamH * 0.5 + 15.0);

            // 上下翼缘外拼接板 + 内拼接板
            AddModelRect(sheet, tf, -flgLen * 0.5, beamH * 0.5, flgLen, flgT, DwgLayers.Plate);
            AddModelRect(sheet, tf, -flgLen * 0.5, -beamH * 0.5 - flgT, flgLen, flgT, DwgLayers.Plate);
            AddModelRect(sheet, tf, -flgLen * 0.5, beamH * 0.5 - beamTf - flgT * 0.85, flgLen, flgT * 0.85, DwgLayers.Plate);
            AddModelRect(sheet, tf, -flgLen * 0.5, -beamH * 0.5 + beamTf, flgLen, flgT * 0.85, DwgLayers.Plate);

            // 腹板双面拼接板
            AddModelRect(sheet, tf, -webW * 0.5, -webH * 0.5, webW, webH, DwgLayers.Plate);

            // 翼缘螺栓（每侧 FlangeBoltRowsPerSide 排）
            var boltCatalog = BoltCatalogService.GetByDiameter(input.BoltDiameterMm, false);
            int fRows = Math.Max(2, input.FlangeBoltRowsPerSide);
            double fPitch = Math.Max(boltCatalog.DiameterMm * 3.0, input.BoltPitchMm);
            for (int side = -1; side <= 1; side += 2)
            {
                for (int i = 0; i < fRows; i++)
                {
                    double bx = side * (gap * 0.5 + input.EndDistanceMm + i * fPitch);
                    if (Math.Abs(bx) < flgLen * 0.5 - 10.0)
                    {
                        DrawModelVerticalBoltSideView(sheet, tf, bx, beamH * 0.5 - beamTf - flgT * 0.85, beamH * 0.5 + flgT, boltCatalog);
                        DrawModelVerticalBoltSideView(sheet, tf, bx, -beamH * 0.5 - flgT, -beamH * 0.5 + beamTf + flgT * 0.85, boltCatalog);
                    }
                }
            }

            // 腹板螺栓群（左右对称）
            int wRows = Math.Max(2, input.BoltRows);
            int wCols = Math.Max(1, input.BoltColumns);
            double wPitch = Math.Max(boltCatalog.DiameterMm * 3.0, input.BoltPitchMm);
            double wColSpace = Math.Max(boltCatalog.DiameterMm * 3.0, input.BoltGaugeMm * 0.55);
            double wy0 = -0.5 * (wRows - 1) * wPitch;

            for (int side = -1; side <= 1; side += 2)
            {
                for (int r = 0; r < wRows; r++)
                {
                    for (int c = 0; c < wCols; c++)
                    {
                        double bx = side * (gap * 0.5 + input.EndDistanceMm + c * wColSpace);
                        double by = wy0 + r * wPitch;
                        if (Math.Abs(bx) < webW * 0.5 - 8.0 && Math.Abs(by) < webH * 0.5 - 8.0)
                        {
                            DrawModelBoltFaceView(sheet, tf, bx, by, boltCatalog.HoleDiameterMm * 0.5);
                        }
                    }
                }
            }

            // 剖切符号 A-A
            DrawSectionCutMark(sheet, tf, webW * 0.5 + 35.0, beamH * 0.5 + flgT + 45.0, -beamH * 0.5 - flgT - 45.0, "A", -1);

            // 尺寸标注
            AddLinearDim(sheet, tf.ToX(-flgLen * 0.5), tf.ToY(beamH * 0.5 + flgT), tf.ToX(flgLen * 0.5), tf.ToY(beamH * 0.5 + flgT),
                tf.ToY(beamH * 0.5 + flgT) + 9.0, false, flgLen, FormatNum(flgLen));
            AddLinearDim(sheet, tf.ToX(-webW * 0.5), tf.ToY(-beamH * 0.5 - flgT), tf.ToX(webW * 0.5), tf.ToY(-beamH * 0.5 - flgT),
                tf.ToY(-beamH * 0.5 - flgT) - 9.0, false, webW, FormatNum(webW));
            AddLinearDim(sheet, tf.ToX(beamHalfTotal), tf.ToY(-beamH * 0.5), tf.ToX(beamHalfTotal), tf.ToY(beamH * 0.5),
                tf.ToX(beamHalfTotal) + 8.0, true, beamH, FormatNum(beamH));

            sheet.Texts.Add(new DwgText2D(tf.ToX(-beamHalfTotal * 0.65), tf.ToY(beamH * 0.5 + flgT + 38.0), input.MainSection.Name, 2.2, DwgLayers.Text, 1, 0));
        }

        /// <summary>2.6 外露式柱脚底板、加劲肋、抗剪键与锚栓（主立面）</summary>
        private static void DrawElevationColumnBasePlate(ConnectionDrawingSheet sheet, ConnectionDesignInput input, ViewTransform tf)
        {
            double colH = Math.Max(150.0, input.MainSection.H);
            double colTf = Math.Max(8.0, input.MainSection.Tf);
            double bpW = Math.Max(colH + 140.0, input.PlateWidthMm);
            double bpT = Math.Max(16.0, input.PlateThicknessMm);
            double groutT = 40.0;
            double fdW = Math.Max(bpW + 160.0, input.FoundationWidthMm);
            double embedDraw = Math.Min(Math.Max(260.0, input.AnchorEmbedDepthMm * 0.55), 380.0);
            double fdH = embedDraw + 90.0;
            double colTopY = bpT + 340.0;

            // 坐标系：底板底面为 Y=0，柱轴线为 X=0
            // 1) 混凝土基础轮廓
            AddModelRect(sheet, tf, -fdW * 0.5, -groutT - fdH, fdW, fdH, DwgLayers.Outline);
            // 基础混凝土示意斜线（底部与两侧角部短斜线）
            for (double hx = -fdW * 0.5 + 35.0; hx < fdW * 0.5 - 20.0; hx += 65.0)
            {
                AddModelLine(sheet, tf, hx, -groutT - fdH + 15.0, hx + 18.0, -groutT - fdH + 33.0, DwgLayers.Hidden);
            }
            sheet.Texts.Add(new DwgText2D(tf.ToX(-fdW * 0.5 + 25.0), tf.ToY(-groutT - fdH + 55.0),
                "混凝土基础 " + (string.IsNullOrWhiteSpace(input.ConcreteGrade) ? "C30" : input.ConcreteGrade), 2.1, DwgLayers.Text, 0, 2));

            // 2) 二次灌浆层
            AddModelRect(sheet, tf, -bpW * 0.5 - 20.0, -groutT, bpW + 40.0, groutT, DwgLayers.Hidden);

            // 3) 柱脚底板
            AddModelRect(sheet, tf, -bpW * 0.5, 0.0, bpW, bpT, DwgLayers.Plate);

            // 4) 抗剪键（如有）
            if (input.HasShearKey)
            {
                double skH = Math.Max(60.0, input.ShearKeyHeightMm);
                double skT = Math.Max(10.0, input.ShearKeyThicknessMm);
                AddModelRect(sheet, tf, -skT * 0.5, -skH, skT, skH, DwgLayers.Plate);
            }

            // 5) 钢柱
            AddModelRect(sheet, tf, -colH * 0.5, bpT, colH, colTopY - bpT, DwgLayers.Outline);
            AddModelLine(sheet, tf, -colH * 0.5 + colTf, bpT, -colH * 0.5 + colTf, colTopY, DwgLayers.Outline);
            AddModelLine(sheet, tf, colH * 0.5 - colTf, bpT, colH * 0.5 - colTf, colTopY, DwgLayers.Outline);
            AddModelLine(sheet, tf, 0.0, -groutT - fdH - 25.0, 0.0, colTopY + 30.0, DwgLayers.Axis);
            DrawModelBreakLineHorizontal(sheet, tf, -colH * 0.5 - 20.0, colH * 0.5 + 20.0, colTopY);

            // 6) 柱脚加劲肋（靴梁/三角形加劲肋）
            if (input.HasEndPlateStiffener || input.HasColumnWebStiffener)
            {
                double stH = Math.Min(200.0, (colTopY - bpT) * 0.58);
                double stEdge = bpW * 0.5 - 10.0;
                AddModelPolygon(sheet, tf, new[]
                {
                    new Point2D(-colH * 0.5, bpT),
                    new Point2D(-stEdge, bpT),
                    new Point2D(-stEdge, bpT + 25.0),
                    new Point2D(-colH * 0.5, bpT + stH)
                }, true, DwgLayers.Plate);
                AddModelPolygon(sheet, tf, new[]
                {
                    new Point2D(colH * 0.5, bpT),
                    new Point2D(stEdge, bpT),
                    new Point2D(stEdge, bpT + 25.0),
                    new Point2D(colH * 0.5, bpT + stH)
                }, true, DwgLayers.Plate);
            }

            // 7) 锚栓（左右对称，含底部弯钩/锚板与顶部双螺母垫板）
            double anchorDia = Math.Max(16.0, input.AnchorBoltDiameterMm);
            double anchorOffset = Math.Min(bpW * 0.5 - Math.Max(45.0, input.EdgeDistanceMm), Math.Max(colH * 0.5 + 45.0, input.BoltGaugeMm * 0.5));
            for (int side = -1; side <= 1; side += 2)
            {
                double ax = side * anchorOffset;
                // 锚栓中心线
                AddModelLine(sheet, tf, ax, -groutT - embedDraw - 25.0, ax, bpT + 95.0, DwgLayers.Center);
                // 锚栓杆身
                AddModelRect(sheet, tf, ax - anchorDia * 0.5, -groutT - embedDraw, anchorDia, groutT + embedDraw + bpT + 70.0, DwgLayers.Bolt);
                // 底部锚板
                AddModelRect(sheet, tf, ax - anchorDia * 1.5, -groutT - embedDraw - 14.0, anchorDia * 3.0, 14.0, DwgLayers.Bolt);
                // 顶部垫板 + 双螺母
                AddModelRect(sheet, tf, ax - anchorDia * 1.3, bpT, anchorDia * 2.6, 12.0, DwgLayers.Bolt);
                AddModelRect(sheet, tf, ax - anchorDia * 0.9, bpT + 12.0, anchorDia * 1.8, anchorDia * 0.85, DwgLayers.Bolt);
                AddModelRect(sheet, tf, ax - anchorDia * 0.9, bpT + 12.0 + anchorDia * 0.85, anchorDia * 1.8, anchorDia * 0.85, DwgLayers.Bolt);
            }

            // 尺寸标注
            AddLinearDim(sheet, tf.ToX(-bpW * 0.5), tf.ToY(bpT), tf.ToX(bpW * 0.5), tf.ToY(bpT), tf.ToY(colTopY) + 7.0, false, bpW, FormatNum(bpW));
            AddLinearDim(sheet, tf.ToX(-fdW * 0.5), tf.ToY(-groutT - fdH), tf.ToX(fdW * 0.5), tf.ToY(-groutT - fdH), tf.ToY(-groutT - fdH) - 8.0, false, fdW, FormatNum(fdW));
            AddLinearDim(sheet, tf.ToX(fdW * 0.5), tf.ToY(-groutT - embedDraw), tf.ToX(fdW * 0.5), tf.ToY(-groutT),
                tf.ToX(fdW * 0.5) + 8.0, true, input.AnchorEmbedDepthMm, "埋深" + FormatNum(input.AnchorEmbedDepthMm));

            // 焊缝符号：柱脚与底板双面角焊缝
            sheet.WeldSymbols.Add(new DwgWeldSymbol2D
            {
                ArrowX = tf.ToX(colH * 0.5),
                ArrowY = tf.ToY(bpT),
                KneeX = tf.ToX(bpW * 0.5 + 55.0),
                KneeY = tf.ToY(bpT + 150.0),
                RefLineLength = 16.0,
                WeldType = "DoubleFillet",
                ArrowSideSize = "hf=" + FormatNum(input.FlangeFilletLegMm),
                OtherSideSize = "hf=" + FormatNum(input.FlangeFilletLegMm),
                IsDoubleSided = true,
                IsAllAround = true,
                TailNote = GetWeldGradeShort(input.WeldQualityGrade)
            });

            sheet.Texts.Add(new DwgText2D(tf.ToX(0.0), tf.ToY(colTopY + 32.0), input.MainSection.Name, 2.2, DwgLayers.Text, 1, 0));
        }

        // =========================================================================
        // 3. A-A 侧视/剖面图
        // =========================================================================

        private static void DrawSectionAAView(
            ConnectionDrawingSheet sheet,
            ConnectionDesignInput input,
            ConnectionCalculationResult calcResult,
            double mainScale,
            string mainScaleText)
        {
            double cx = 0.5 * (SecZoneX1 + SecZoneX2);
            double cy = 0.5 * (SecZoneY1 + 16.0 + SecZoneY2 - 8.0);

            // 检查侧视图宽度是否适合与主立面同比例，必要时适当缩小至标准比例
            double secModelW = Math.Max(input.MainSection.B, Math.Max(input.PlateWidthMm, input.SecondarySection.B)) + 160.0;
            double secScale = mainScale;
            string secScaleText = mainScaleText;
            if (secModelW * secScale > 68.0)
            {
                foreach (double d in StandardScaleDenominators)
                {
                    if (secModelW / d <= 68.0)
                    {
                        secScale = 1.0 / d;
                        secScaleText = "1:" + d.ToString("0", CultureInfo.InvariantCulture);
                        break;
                    }
                }
            }

            var tf = new ViewTransform(cx, cy, secScale);
            string title = input.ConnectionType == ConnectionType.ColumnBasePlate
                ? "底板平面图 (A-A)  " + secScaleText
                : "A-A 剖面图  " + secScaleText;
            DrawViewTitle(sheet, cx, SecZoneY1 + 3.0, title);

            switch (input.ConnectionType)
            {
                case ConnectionType.BeamColumnEndPlateMoment:
                    DrawSectionAAEndPlate(sheet, input, tf);
                    break;
                case ConnectionType.BeamColumnWeldedBoltedMoment:
                case ConnectionType.BeamToBeamShearPlate:
                    DrawSectionAAShearPlate(sheet, input, tf);
                    break;
                case ConnectionType.BraceGussetPlate:
                    DrawSectionAABraceGusset(sheet, input, tf);
                    break;
                case ConnectionType.BeamSpliceBolted:
                    DrawSectionAABeamSplice(sheet, input, tf);
                    break;
                case ConnectionType.ColumnBasePlate:
                    DrawSectionAAColumnBasePlan(sheet, input, tf);
                    break;
                default:
                    DrawSectionAAEndPlate(sheet, input, tf);
                    break;
            }
        }

        private static void DrawSectionAAEndPlate(ConnectionDrawingSheet sheet, ConnectionDesignInput input, ViewTransform tf)
        {
            double colB = Math.Max(120.0, input.MainSection.B);
            double colTw = Math.Max(6.0, input.MainSection.Tw);
            double beamH = Math.Max(150.0, input.SecondarySection.H);
            double beamB = Math.Max(100.0, input.SecondarySection.B);
            double beamTw = Math.Max(6.0, input.SecondarySection.Tw);
            double beamTf = Math.Max(6.0, input.SecondarySection.Tf);

            double epW = Math.Max(beamB + 20.0, input.PlateWidthMm);
            double topExt = input.IsExtendedEndPlate ? Math.Max(0.0, input.EndPlateTopExtensionMm) : 15.0;
            double botExt = input.IsExtendedEndPlate ? Math.Max(0.0, input.EndPlateBottomExtensionMm) : 15.0;
            double epH = Math.Max(input.PlateHeightMm, beamH + topExt + botExt);
            double epBot = -beamH * 0.5 - botExt;
            double epTop = epBot + epH;
            double colLenHalf = epH * 0.5 + 90.0;

            // 柱翼缘背景轮廓与隐藏柱腹板
            AddModelRect(sheet, tf, -colB * 0.5, -colLenHalf, colB, colLenHalf * 2.0, DwgLayers.Outline);
            AddModelLine(sheet, tf, -colTw * 0.5, -colLenHalf, -colTw * 0.5, colLenHalf, DwgLayers.Hidden);
            AddModelLine(sheet, tf, colTw * 0.5, -colLenHalf, colTw * 0.5, colLenHalf, DwgLayers.Hidden);
            AddModelLine(sheet, tf, 0.0, -colLenHalf - 20.0, 0.0, colLenHalf + 20.0, DwgLayers.Axis);

            // 端板轮廓
            AddModelRect(sheet, tf, -epW * 0.5, epBot, epW, epH, DwgLayers.Plate);

            // 梁断面（H型钢）
            DrawModelHSectionOutline(sheet, tf, 0.0, 0.0, beamH, beamB, beamTw, beamTf, DwgLayers.Outline);

            // 端板加劲肋厚度表达
            if (input.HasEndPlateStiffener && input.IsExtendedEndPlate)
            {
                double ribT = Math.Max(6.0, input.EndPlateStiffenerThicknessMm);
                if (topExt > 15.0)
                    AddModelRect(sheet, tf, -ribT * 0.5, beamH * 0.5, ribT, topExt - 5.0, DwgLayers.Plate);
                if (botExt > 15.0)
                    AddModelRect(sheet, tf, -ribT * 0.5, epBot + 5.0, ribT, botExt - 5.0, DwgLayers.Plate);
            }

            // 螺栓横向间距 BoltGaugeMm × 竖向行
            var boltCatalog = BoltCatalogService.GetByDiameter(input.BoltDiameterMm, false);
            var boltYs = ComputeEndPlateBoltRowY(input, beamH, epBot, epTop);
            double gauge = Math.Max(beamTw + boltCatalog.WrenchClearanceMm * 1.4, Math.Min(input.BoltGaugeMm, epW - 2.0 * Math.Max(25.0, input.EdgeDistanceMm)));

            foreach (double by in boltYs)
            {
                DrawModelBoltFaceView(sheet, tf, -gauge * 0.5, by, boltCatalog.HoleDiameterMm * 0.5);
                DrawModelBoltFaceView(sheet, tf, gauge * 0.5, by, boltCatalog.HoleDiameterMm * 0.5);
            }

            // 横向栓距与端板宽标注
            AddLinearDim(sheet, tf.ToX(-gauge * 0.5), tf.ToY(epTop), tf.ToX(gauge * 0.5), tf.ToY(epTop),
                tf.ToY(epTop) + 6.0, false, gauge, "g=" + FormatNum(gauge));
            AddLinearDim(sheet, tf.ToX(-epW * 0.5), tf.ToY(epBot), tf.ToX(epW * 0.5), tf.ToY(epBot),
                tf.ToY(epBot) - 8.0, false, epW, FormatNum(epW));
            AddLinearDim(sheet, tf.ToX(-colB * 0.5), tf.ToY(-colLenHalf), tf.ToX(colB * 0.5), tf.ToY(-colLenHalf),
                tf.ToY(-colLenHalf) - 7.0, false, colB, "B=" + FormatNum(colB));
        }

        private static void DrawSectionAAShearPlate(ConnectionDrawingSheet sheet, ConnectionDesignInput input, ViewTransform tf)
        {
            double beamH = Math.Max(150.0, input.SecondarySection.H);
            double beamB = Math.Max(100.0, input.SecondarySection.B);
            double beamTw = Math.Max(6.0, input.SecondarySection.Tw);
            double beamTf = Math.Max(6.0, input.SecondarySection.Tf);
            double plateT = Math.Max(8.0, input.PlateThicknessMm);
            double plateH = Math.Max(100.0, Math.Min(input.PlateHeightMm, beamH - 2.0 * beamTf - 20.0));

            // 次梁断面
            DrawModelHSectionOutline(sheet, tf, 0.0, 0.0, beamH, beamB, beamTw, beamTf, DwgLayers.Outline);
            AddModelLine(sheet, tf, 0.0, -beamH * 0.5 - 25.0, 0.0, beamH * 0.5 + 25.0, DwgLayers.Axis);

            // 剪力板紧贴梁腹板右侧
            AddModelRect(sheet, tf, beamTw * 0.5, -plateH * 0.5, plateT, plateH, DwgLayers.Plate);

            // 螺栓穿透梁腹板与剪力板
            var boltCatalog = BoltCatalogService.GetByDiameter(input.BoltDiameterMm, false);
            int rows = Math.Max(2, input.BoltRows);
            double pitch = Math.Max(boltCatalog.DiameterMm * 3.0, input.BoltPitchMm);
            double by0 = -0.5 * (rows - 1) * pitch;
            for (int r = 0; r < rows; r++)
            {
                double by = by0 + r * pitch;
                if (Math.Abs(by) <= plateH * 0.5 - 10.0)
                {
                    DrawModelHorizontalBoltSideView(sheet, tf, -beamTw * 0.5, beamTw * 0.5 + plateT, by, boltCatalog);
                }
            }

            AddLinearDim(sheet, tf.ToX(-beamB * 0.5), tf.ToY(beamH * 0.5), tf.ToX(beamB * 0.5), tf.ToY(beamH * 0.5),
                tf.ToY(beamH * 0.5) + 7.0, false, beamB, FormatNum(beamB));
            AddLinearDim(sheet, tf.ToX(beamTw * 0.5 + plateT), tf.ToY(-plateH * 0.5), tf.ToX(beamTw * 0.5 + plateT), tf.ToY(plateH * 0.5),
                tf.ToX(beamB * 0.5) + 7.0, true, plateH, FormatNum(plateH));

            sheet.Texts.Add(new DwgText2D(tf.ToX(0.0), tf.ToY(-beamH * 0.5 - 38.0),
                string.Format(CultureInfo.InvariantCulture, "剪力板厚 t={0:0}  腹板 tw={1:0}", plateT, beamTw), 2.1, DwgLayers.Text, 1, 2));
        }

        private static void DrawSectionAABraceGusset(ConnectionDrawingSheet sheet, ConnectionDesignInput input, ViewTransform tf)
        {
            double gussetT = Math.Max(8.0, input.PlateThicknessMm);
            double braceH = Math.Max(80.0, input.SecondarySection.H);
            double braceB = Math.Max(60.0, input.SecondarySection.B);
            double braceTw = Math.Max(6.0, input.SecondarySection.Tw);
            double gussetShowH = braceH + 90.0;

            // 中间节点板断面
            AddModelRect(sheet, tf, -gussetT * 0.5, -gussetShowH * 0.5, gussetT, gussetShowH, DwgLayers.Plate);
            AddModelLine(sheet, tf, 0.0, -gussetShowH * 0.5 - 20.0, 0.0, gussetShowH * 0.5 + 20.0, DwgLayers.Axis);

            // 双拼角钢/槽钢夹持节点板示意
            double legW = Math.Max(50.0, braceB * 0.45);
            // 左侧肢
            AddModelRect(sheet, tf, -gussetT * 0.5 - braceTw, -braceH * 0.5, braceTw, braceH, DwgLayers.Outline);
            AddModelRect(sheet, tf, -gussetT * 0.5 - legW, -braceH * 0.5, legW, braceTw, DwgLayers.Outline);
            // 右侧肢
            AddModelRect(sheet, tf, gussetT * 0.5, -braceH * 0.5, braceTw, braceH, DwgLayers.Outline);
            AddModelRect(sheet, tf, gussetT * 0.5, -braceH * 0.5, legW, braceTw, DwgLayers.Outline);

            // 贯穿高强螺栓
            var boltCatalog = BoltCatalogService.GetByDiameter(input.BoltDiameterMm, false);
            DrawModelHorizontalBoltSideView(sheet, tf, -gussetT * 0.5 - braceTw, gussetT * 0.5 + braceTw, 0.0, boltCatalog);

            AddLinearDim(sheet, tf.ToX(-gussetT * 0.5), tf.ToY(gussetShowH * 0.5), tf.ToX(gussetT * 0.5), tf.ToY(gussetShowH * 0.5),
                tf.ToY(gussetShowH * 0.5) + 7.0, false, gussetT, "t=" + FormatNum(gussetT));
            AddLinearDim(sheet, tf.ToX(gussetT * 0.5 + legW), tf.ToY(-braceH * 0.5), tf.ToX(gussetT * 0.5 + legW), tf.ToY(braceH * 0.5),
                tf.ToX(gussetT * 0.5 + legW) + 7.0, true, braceH, FormatNum(braceH));
        }

        private static void DrawSectionAABeamSplice(ConnectionDrawingSheet sheet, ConnectionDesignInput input, ViewTransform tf)
        {
            double beamH = Math.Max(200.0, input.MainSection.H);
            double beamB = Math.Max(120.0, input.MainSection.B);
            double beamTw = Math.Max(6.0, input.MainSection.Tw);
            double beamTf = Math.Max(8.0, input.MainSection.Tf);
            double flgW = Math.Max(beamB * 0.85, input.FlangeSplicePlateWidthMm);
            double flgT = Math.Max(8.0, input.FlangeSplicePlateThicknessMm);
            double webT = Math.Max(8.0, input.PlateThicknessMm);
            double webH = Math.Max(120.0, Math.Min(input.PlateHeightMm, beamH - 2.0 * beamTf - 30.0));

            DrawModelHSectionOutline(sheet, tf, 0.0, 0.0, beamH, beamB, beamTw, beamTf, DwgLayers.Outline);
            AddModelLine(sheet, tf, 0.0, -beamH * 0.5 - flgT - 25.0, 0.0, beamH * 0.5 + flgT + 25.0, DwgLayers.Axis);

            // 上下翼缘拼接板
            AddModelRect(sheet, tf, -flgW * 0.5, beamH * 0.5, flgW, flgT, DwgLayers.Plate);
            AddModelRect(sheet, tf, -flgW * 0.5, -beamH * 0.5 - flgT, flgW, flgT, DwgLayers.Plate);
            // 左右腹板双面拼接板
            AddModelRect(sheet, tf, -beamTw * 0.5 - webT, -webH * 0.5, webT, webH, DwgLayers.Plate);
            AddModelRect(sheet, tf, beamTw * 0.5, -webH * 0.5, webT, webH, DwgLayers.Plate);

            // 翼缘螺栓（横向间距 BoltGaugeMm）
            var boltCatalog = BoltCatalogService.GetByDiameter(input.BoltDiameterMm, false);
            double gauge = Math.Max(beamTw + 50.0, Math.Min(input.BoltGaugeMm, flgW - 50.0));
            DrawModelVerticalBoltSideView(sheet, tf, -gauge * 0.5, beamH * 0.5 - beamTf, beamH * 0.5 + flgT, boltCatalog);
            DrawModelVerticalBoltSideView(sheet, tf, gauge * 0.5, beamH * 0.5 - beamTf, beamH * 0.5 + flgT, boltCatalog);
            DrawModelVerticalBoltSideView(sheet, tf, -gauge * 0.5, -beamH * 0.5 - flgT, -beamH * 0.5 + beamTf, boltCatalog);
            DrawModelVerticalBoltSideView(sheet, tf, gauge * 0.5, -beamH * 0.5 - flgT, -beamH * 0.5 + beamTf, boltCatalog);

            // 腹板横向螺栓
            DrawModelHorizontalBoltSideView(sheet, tf, -beamTw * 0.5 - webT, beamTw * 0.5 + webT, webH * 0.25, boltCatalog);
            DrawModelHorizontalBoltSideView(sheet, tf, -beamTw * 0.5 - webT, beamTw * 0.5 + webT, -webH * 0.25, boltCatalog);

            AddLinearDim(sheet, tf.ToX(-gauge * 0.5), tf.ToY(beamH * 0.5 + flgT), tf.ToX(gauge * 0.5), tf.ToY(beamH * 0.5 + flgT),
                tf.ToY(beamH * 0.5 + flgT) + 7.0, false, gauge, "g=" + FormatNum(gauge));
            AddLinearDim(sheet, tf.ToX(-beamB * 0.5), tf.ToY(-beamH * 0.5 - flgT), tf.ToX(beamB * 0.5), tf.ToY(-beamH * 0.5 - flgT),
                tf.ToY(-beamH * 0.5 - flgT) - 8.0, false, beamB, FormatNum(beamB));
        }

        private static void DrawSectionAAColumnBasePlan(ConnectionDrawingSheet sheet, ConnectionDesignInput input, ViewTransform tf)
        {
            double colH = Math.Max(150.0, input.MainSection.H);
            double colB = Math.Max(150.0, input.MainSection.B);
            double colTw = Math.Max(8.0, input.MainSection.Tw);
            double colTf = Math.Max(10.0, input.MainSection.Tf);
            double bpW = Math.Max(colH + 140.0, input.PlateWidthMm);
            double bpL = Math.Max(colB + 140.0, input.PlateHeightMm);
            double fdW = Math.Max(bpW + 140.0, input.FoundationWidthMm);
            double fdL = Math.Max(bpL + 140.0, input.FoundationLengthMm);

            // 基础外框（虚线）
            AddModelRect(sheet, tf, -fdW * 0.5, -fdL * 0.5, fdW, fdL, DwgLayers.Hidden);
            // 底板外框
            AddModelRect(sheet, tf, -bpW * 0.5, -bpL * 0.5, bpW, bpL, DwgLayers.Plate);
            // 十字轴线
            AddModelLine(sheet, tf, -bpW * 0.5 - 30.0, 0.0, bpW * 0.5 + 30.0, 0.0, DwgLayers.Axis);
            AddModelLine(sheet, tf, 0.0, -bpL * 0.5 - 30.0, 0.0, bpL * 0.5 + 30.0, DwgLayers.Axis);
            // 柱断面
            DrawModelHSectionOutline(sheet, tf, 0.0, 0.0, colB, colH, colTw, colTf, DwgLayers.Outline);

            // 锚栓孔（四角或 6/8 颗对称布置）
            var anchorCat = BoltCatalogService.GetByDiameter(input.AnchorBoltDiameterMm, true);
            double ax = Math.Min(bpW * 0.5 - Math.Max(45.0, input.EdgeDistanceMm), Math.Max(colH * 0.5 + 40.0, input.BoltGaugeMm * 0.5));
            double ay = Math.Min(bpL * 0.5 - Math.Max(45.0, input.EdgeDistanceMm), Math.Max(colB * 0.5 + 40.0, input.BoltPitchMm * 0.5));
            DrawModelBoltFaceView(sheet, tf, -ax, -ay, anchorCat.HoleDiameterMm * 0.5);
            DrawModelBoltFaceView(sheet, tf, ax, -ay, anchorCat.HoleDiameterMm * 0.5);
            DrawModelBoltFaceView(sheet, tf, -ax, ay, anchorCat.HoleDiameterMm * 0.5);
            DrawModelBoltFaceView(sheet, tf, ax, ay, anchorCat.HoleDiameterMm * 0.5);
            if (input.AnchorBoltCount >= 6)
            {
                DrawModelBoltFaceView(sheet, tf, 0.0, -ay, anchorCat.HoleDiameterMm * 0.5);
                DrawModelBoltFaceView(sheet, tf, 0.0, ay, anchorCat.HoleDiameterMm * 0.5);
            }

            AddLinearDim(sheet, tf.ToX(-ax), tf.ToY(bpL * 0.5), tf.ToX(ax), tf.ToY(bpL * 0.5), tf.ToY(bpL * 0.5) + 6.0, false, ax * 2.0, FormatNum(ax * 2.0));
            AddLinearDim(sheet, tf.ToX(-bpW * 0.5), tf.ToY(-bpL * 0.5), tf.ToX(bpW * 0.5), tf.ToY(-bpL * 0.5), tf.ToY(-bpL * 0.5) - 7.0, false, bpW, FormatNum(bpW));
            AddLinearDim(sheet, tf.ToX(bpW * 0.5), tf.ToY(-bpL * 0.5), tf.ToX(bpW * 0.5), tf.ToY(bpL * 0.5), tf.ToX(bpW * 0.5) + 7.0, true, bpL, FormatNum(bpL));
        }

        // =========================================================================
        // 4. 钢板零件下料加工图（最多前 4 块主要零件）
        // =========================================================================

        private static void DrawPlateFabricationDetails(
            ConnectionDrawingSheet sheet,
            ConnectionDesignInput input,
            ConnectionCalculationResult calcResult)
        {
            sheet.Texts.Add(new DwgText2D(PartsZoneX1 + 2.0, PartsZoneY2 - 3.5, "钢板零件下料加工图（单位：mm）", 2.8, DwgLayers.Text, 0, 2));
            sheet.Lines.Add(new DwgLine2D(PartsZoneX1, PartsZoneY2 - 6.5, PartsZoneX2, PartsZoneY2 - 6.5, DwgLayers.Frame));

            var parts = (calcResult.PlateParts ?? new List<ConnectionPlatePart>()).Take(4).ToList();
            if (parts.Count == 0)
            {
                // 若外部尚未生成零件清单，自动根据主连接板参数构造 1 块默认零件以便图纸完整
                parts.Add(new ConnectionPlatePart
                {
                    PartMark = "PL-1",
                    Role = "主连接板",
                    SteelGrade = input.PlateSteelGrade,
                    ThicknessMm = input.PlateThicknessMm,
                    WidthMm = input.PlateWidthMm,
                    LengthMm = input.PlateHeightMm,
                    Quantity = 1
                });
            }

            int count = parts.Count;
            double totalW = PartsZoneX2 - PartsZoneX1;
            double cellW = totalW / count;
            double cellY1 = PartsZoneY1;
            double cellY2 = PartsZoneY2 - 7.5;

            for (int i = 0; i < count; i++)
            {
                double x1 = PartsZoneX1 + i * cellW;
                double x2 = x1 + cellW;
                if (i > 0)
                {
                    sheet.Lines.Add(new DwgLine2D(x1, cellY1, x1, cellY2, DwgLayers.Hidden));
                }

                DrawSinglePlatePartCell(sheet, parts[i], x1, cellY1, x2, cellY2);
            }
        }

        private static void DrawSinglePlatePartCell(
            ConnectionDrawingSheet sheet,
            ConnectionPlatePart part,
            double x1,
            double y1,
            double x2,
            double y2)
        {
            // 构建有效外轮廓多边形
            List<Point2D> poly;
            if (part.OutlinePolygon != null && part.OutlinePolygon.Count >= 3)
            {
                poly = part.OutlinePolygon;
            }
            else
            {
                double w = Math.Max(20.0, part.WidthMm);
                double h = Math.Max(20.0, part.LengthMm);
                poly = new List<Point2D>
                {
                    new Point2D(0, 0),
                    new Point2D(w, 0),
                    new Point2D(w, h),
                    new Point2D(0, h)
                };
            }

            double minX = poly.Min(p => p.X);
            double maxX = poly.Max(p => p.X);
            double minY = poly.Min(p => p.Y);
            double maxY = poly.Max(p => p.Y);
            double realW = Math.Max(1.0, maxX - minX);
            double realH = Math.Max(1.0, maxY - minY);

            // 留出底部文字区(14mm)、顶部尺寸(9mm)、左右尺寸(10mm)
            double drawW = Math.Max(16.0, (x2 - x1) - 22.0);
            double drawH = Math.Max(16.0, (y2 - y1) - 26.0);
            double scale = Math.Min(drawW / realW, drawH / realH);

            double cx = 0.5 * (x1 + x2);
            double cy = y1 + 15.0 + drawH * 0.5;
            double modelCx = 0.5 * (minX + maxX);
            double modelCy = 0.5 * (minY + maxY);

            Func<double, double> tx = mx => cx + (mx - modelCx) * scale;
            Func<double, double> ty = my => cy + (my - modelCy) * scale;

            // 绘制钢板真实多边形外轮廓
            var paperPts = poly.Select(p => new Point2D(tx(p.X), ty(p.Y))).ToList();
            sheet.Polylines.Add(new DwgPolyline2D(paperPts, true, DwgLayers.Plate, 0.25));

            // 零件中心对称线
            sheet.Lines.Add(new DwgLine2D(tx(minX) - 2.0, cy, tx(maxX) + 2.0, cy, DwgLayers.Center));
            sheet.Lines.Add(new DwgLine2D(cx, ty(minY) - 2.0, cx, ty(maxY) + 2.0, DwgLayers.Center));

            // 绘制全部 BoltHole2D 螺栓孔及十字中心线
            var holes = part.Holes ?? new List<BoltHole2D>();
            foreach (var hole in holes)
            {
                double hx = tx(hole.X);
                double hy = ty(hole.Y);
                double hr = Math.Max(0.75, Math.Min(3.0, (hole.DiameterMm * 0.5) * scale));
                sheet.Circles.Add(new DwgCircle2D(hx, hy, hr, DwgLayers.Bolt));
                double ch = hr + 1.0;
                sheet.Lines.Add(new DwgLine2D(hx - ch, hy, hx + ch, hy, DwgLayers.Center));
                sheet.Lines.Add(new DwgLine2D(hx, hy - ch, hx, hy + ch, DwgLayers.Center));
            }

            // 外形宽 × 高线性标注
            AddLinearDim(sheet, tx(minX), ty(maxY), tx(maxX), ty(maxY), ty(maxY) + 4.5, false, realW, FormatNum(realW), 1.9);
            AddLinearDim(sheet, tx(maxX), ty(minY), tx(maxX), ty(maxY), tx(maxX) + 4.8, true, realH, FormatNum(realH), 1.9);

            // 若存在多孔位，标注孔距范围
            if (holes.Count >= 2)
            {
                var distinctX = holes.Select(h => Math.Round(h.X, 1)).Distinct().OrderBy(v => v).ToList();
                if (distinctX.Count >= 2)
                {
                    double hx1 = distinctX.First();
                    double hx2 = distinctX.Last();
                    AddLinearDim(sheet, tx(hx1), ty(minY), tx(hx2), ty(minY), ty(minY) - 4.2, false, hx2 - hx1,
                        "孔距" + FormatNum(hx2 - hx1), 1.7);
                }
            }

            // 零件编号、板厚、材质与孔径汇总文字
            string header = string.Format(
                CultureInfo.InvariantCulture,
                "{0}  -{1:0}  {2}  n={3}",
                part.PartMark,
                part.ThicknessMm,
                part.SteelGrade,
                part.Quantity);
            sheet.Texts.Add(new DwgText2D(cx, y1 + 6.2, header, 2.2, DwgLayers.Text, 1, 2));

            string holeDesc;
            if (holes.Count > 0)
            {
                double d0 = holes[0].DiameterMm;
                holeDesc = string.Format(CultureInfo.InvariantCulture, "{0}  {1}-Ø{2:0.#}", part.Role, holes.Count, d0);
            }
            else
            {
                holeDesc = string.Format(CultureInfo.InvariantCulture, "{0}  无螺栓孔", part.Role);
            }
            sheet.Texts.Add(new DwgText2D(cx, y1 + 2.4, holeDesc, 1.9, DwgLayers.Text, 1, 2));
        }

        // =========================================================================
        // 5. 节点材料明细表（BOM）与螺栓清单表
        // =========================================================================

        private static void DrawBomAndBoltTables(
            ConnectionDrawingSheet sheet,
            ConnectionDesignInput input,
            ConnectionCalculationResult calcResult)
        {
            // --- 5.1 钢板零件明细表 (Y: 210 .. 288) ---
            double plateTableTop = BomZoneY2;
            double tableLeft = BomZoneX1;
            double tableWidth = BomZoneX2 - BomZoneX1; // 113 mm

            double[] pCols = { 14.0, 25.0, 31.0, 12.0, 9.0, 22.0 }; // 合计 113 mm
            string[] pHeaders = { "件号", "零件名称", "规格(mm)", "材质", "数量", "净重(kg)" };

            double curY = plateTableTop;
            // 标题行
            DrawTableMergedRow(sheet, tableLeft, curY, tableWidth, 6.0, "节点钢板零件明细表 (BOM)", 2.6);
            curY -= 6.0;
            // 表头行
            DrawTableRow(sheet, tableLeft, curY, pCols, 5.5, pHeaders, 2.0, true);
            curY -= 5.5;

            var parts = calcResult.PlateParts ?? new List<ConnectionPlatePart>();
            int maxPlateRows = 9;
            int shownParts = Math.Min(parts.Count, maxPlateRows);
            double sumPlateWt = 0.0;
            for (int i = 0; i < parts.Count; i++)
            {
                sumPlateWt += parts[i].NetWeightKg > 0 ? parts[i].NetWeightKg : parts[i].GrossWeightKg;
            }
            if (calcResult.TotalPlateWeightKg > 0) sumPlateWt = calcResult.TotalPlateWeightKg;

            for (int i = 0; i < shownParts; i++)
            {
                var p = parts[i];
                double wt = p.NetWeightKg > 0 ? p.NetWeightKg : p.GrossWeightKg;
                string spec = string.Format(CultureInfo.InvariantCulture, "-{0:0}×{1:0}×{2:0}", p.ThicknessMm, p.WidthMm, p.LengthMm);
                string[] cells =
                {
                    p.PartMark,
                    TruncateText(p.Role, 7),
                    spec,
                    p.SteelGrade.ToString(),
                    p.Quantity.ToString(CultureInfo.InvariantCulture),
                    wt.ToString("0.00", CultureInfo.InvariantCulture)
                };
                DrawTableRow(sheet, tableLeft, curY, pCols, 5.2, cells, 1.85, false);
                curY -= 5.2;
            }

            if (parts.Count == 0)
            {
                DrawTableMergedRow(sheet, tableLeft, curY, tableWidth, 5.2, "（暂无钢板零件数据）", 1.9);
                curY -= 5.2;
            }

            // 钢板小计行
            DrawTableMergedRow(
                sheet,
                tableLeft,
                curY,
                tableWidth,
                5.5,
                string.Format(CultureInfo.InvariantCulture, "钢板零件合计：{0} 项    总净重：{1:0.00} kg", parts.Count, sumPlateWt),
                2.0);

            // --- 5.2 螺栓/锚栓清单表 (Y: 154 .. 205) ---
            double boltTableTop = Math.Min(curY - 8.5, 205.0);
            double[] bCols = { 18.0, 16.0, 14.0, 13.0, 10.0, 42.0 }; // 合计 113 mm
            string[] bHeaders = { "规格", "等级", "长度", "孔径", "数量", "标准 / 总重(kg)" };

            curY = boltTableTop;
            DrawTableMergedRow(sheet, tableLeft, curY, tableWidth, 6.0, "螺栓 / 锚栓采购清单", 2.6);
            curY -= 6.0;
            DrawTableRow(sheet, tableLeft, curY, bCols, 5.5, bHeaders, 2.0, true);
            curY -= 5.5;

            var bolts = calcResult.BoltBillItems ?? new List<ConnectionBoltBillItem>();
            int maxBoltRows = 5;
            int shownBolts = Math.Min(bolts.Count, maxBoltRows);
            double sumBoltWt = calcResult.TotalBoltWeightKg > 0
                ? calcResult.TotalBoltWeightKg
                : bolts.Sum(b => b.TotalWeightKg);

            for (int i = 0; i < shownBolts; i++)
            {
                var b = bolts[i];
                string stdWt = string.Format(
                    CultureInfo.InvariantCulture,
                    "{0} ({1:0.00}kg)",
                    TruncateText(b.Standard, 13),
                    b.TotalWeightKg);
                string[] cells =
                {
                    string.IsNullOrWhiteSpace(b.Specification) ? ("M" + b.DiameterMm) : b.Specification,
                    FormatBoltGradeShort(b.Grade),
                    b.LengthMm.ToString(CultureInfo.InvariantCulture),
                    "Ø" + b.HoleDiameterMm.ToString("0.#", CultureInfo.InvariantCulture),
                    b.Quantity.ToString(CultureInfo.InvariantCulture),
                    stdWt
                };
                DrawTableRow(sheet, tableLeft, curY, bCols, 5.2, cells, 1.85, false);
                curY -= 5.2;
            }

            if (bolts.Count == 0)
            {
                DrawTableMergedRow(sheet, tableLeft, curY, tableWidth, 5.2, "（无螺栓清单项）", 1.9);
                curY -= 5.2;
            }

            // 螺栓与节点总重汇总行
            DrawTableMergedRow(
                sheet,
                tableLeft,
                curY,
                tableWidth,
                5.5,
                string.Format(CultureInfo.InvariantCulture, "螺栓重：{0:0.00} kg    节点总重：{1:0.00} kg", sumBoltWt, sumPlateWt + sumBoltWt),
                2.0);
        }

        // =========================================================================
        // 6. 设计施工技术说明与复核摘要栏
        // =========================================================================

        private static void BuildTechnicalNotes(
            ConnectionDrawingSheet sheet,
            ConnectionDesignInput input,
            ConnectionCalculationResult calcResult,
            ConnectionReviewResult reviewResult)
        {
            sheet.Notes.Clear();
            sheet.Notes.Add("1. 制图与验收标准：GB 50017-2017、GB 50205-2020、T/CSCS 015-2021、GB/T 324-2008。");
            sheet.Notes.Add(string.Format(
                CultureInfo.InvariantCulture,
                "2. 钢材材质：主构件 {0}，次构件 {1}，连接板/加劲肋 {2}；焊条采用 {3} 型。",
                input.MainSteelGrade,
                input.SecondarySteelGrade,
                input.PlateSteelGrade,
                input.WeldElectrode));

            if (input.ConnectionType == ConnectionType.ColumnBasePlate)
            {
                sheet.Notes.Add(string.Format(
                    CultureInfo.InvariantCulture,
                    "3. 柱脚锚栓：M{0} ({1}) 共 {2} 根，埋深 {3:0}mm，双螺母锁紧；基础混凝土 {4}。",
                    input.AnchorBoltDiameterMm,
                    FormatBoltGradeShort(input.AnchorBoltGrade),
                    input.AnchorBoltCount,
                    input.AnchorEmbedDepthMm,
                    input.ConcreteGrade));
            }
            else
            {
                sheet.Notes.Add(string.Format(
                    CultureInfo.InvariantCulture,
                    "3. 螺栓连接：M{0} {1} ({2})，摩擦面{3}，按 JGJ 82-2011 初拧与终拧施工。",
                    input.BoltDiameterMm,
                    FormatBoltGradeShort(input.BoltGrade),
                    FormatBoltKindName(input.BoltKind),
                    FormatSurfaceTreatmentName(input.SurfaceTreatment)));
            }

            sheet.Notes.Add(string.Format(
                CultureInfo.InvariantCulture,
                "4. 焊缝等级：{0}；翼缘焊脚/坡口 {1}，腹板角焊缝 hf={2:0}mm，焊前预热及探伤按规范执行。",
                GetWeldGradeFull(input.WeldQualityGrade),
                input.IsFlangeFullPenetrationWeld ? "全熔透对接" : ("hf=" + FormatNum(input.FlangeFilletLegMm) + "mm"),
                input.WebFilletLegMm));

            sheet.Notes.Add("5. 防腐涂装：构件抛丸除锈 Sa2.5 级，高强螺栓摩擦面严禁涂刷非允许油漆。");
            sheet.Notes.Add("6. " + ConnectionFrameMath.BuildDrawingOrientationNote(input.ConnectionType));
        }

        private static void DrawTechnicalNotesBlock(ConnectionDrawingSheet sheet)
        {
            double x1 = NotesZoneX1;
            double y1 = NotesZoneY1;
            double w = NotesZoneX2 - NotesZoneX1;
            double h = NotesZoneY2 - NotesZoneY1;

            AddRect(sheet, x1, y1, w, h, DwgLayers.Frame, 0.25);
            sheet.Lines.Add(new DwgLine2D(x1, NotesZoneY2 - 6.0, NotesZoneX2, NotesZoneY2 - 6.0, DwgLayers.Frame));
            sheet.Texts.Add(new DwgText2D(x1 + w * 0.5, NotesZoneY2 - 3.0, "设计施工技术说明与复核摘要", 2.6, DwgLayers.Text, 1, 2));

            double curY = NotesZoneY2 - 9.5;
            const int maxCharsPerLine = 34;
            foreach (string note in sheet.Notes)
            {
                foreach (string wrapped in WrapChineseLine(note, maxCharsPerLine))
                {
                    if (curY < y1 + 2.5) break;
                    sheet.Texts.Add(new DwgText2D(x1 + 2.0, curY, wrapped, 1.9, DwgLayers.Text, 0, 2));
                    curY -= 4.2;
                }
                curY -= 0.8;
            }
        }

        // =========================================================================
        // 7. 国标标题栏（GB/T 50001）
        // =========================================================================

        private static void DrawTitleBlock(
            ConnectionDrawingSheet sheet,
            ConnectionDesignInput input,
            ConnectionCalculationResult calcResult,
            ConnectionReviewResult reviewResult,
            string scaleText)
        {
            double x1 = TitleZoneX1;
            double y1 = TitleZoneY1;
            double w = TitleZoneX2 - TitleZoneX1; // 116 mm
            double h = TitleZoneY2 - TitleZoneY1; // 45 mm

            // 外框
            AddRect(sheet, x1, y1, w, h, DwgLayers.Frame, 0.45);

            // 5 行横线：自顶向下高度 11, 10, 8, 8, 8 (合计 45mm)
            double r1Bot = TitleZoneY2 - 11.0; // 39
            double r2Bot = r1Bot - 10.0;       // 29
            double r3Bot = r2Bot - 8.0;        // 21
            double r4Bot = r3Bot - 8.0;        // 13
            double r5Bot = y1;                 // 5

            sheet.Lines.Add(new DwgLine2D(x1, r1Bot, TitleZoneX2, r1Bot, DwgLayers.Frame));
            sheet.Lines.Add(new DwgLine2D(x1, r2Bot, TitleZoneX2, r2Bot, DwgLayers.Frame));
            sheet.Lines.Add(new DwgLine2D(x1, r3Bot, TitleZoneX2, r3Bot, DwgLayers.Frame));
            sheet.Lines.Add(new DwgLine2D(x1, r4Bot, TitleZoneX2, r4Bot, DwgLayers.Frame));

            // Row 1: 工程名称
            sheet.Texts.Add(new DwgText2D(x1 + w * 0.5, r1Bot + 5.5,
                string.IsNullOrWhiteSpace(input.ProjectName) ? "钢结构节点深化设计工程" : input.ProjectName, 3.2, DwgLayers.Text, 1, 2));

            // Row 2: 图名
            sheet.Texts.Add(new DwgText2D(x1 + w * 0.5, r2Bot + 5.0, sheet.SheetTitle, 2.8, DwgLayers.Text, 1, 2));

            // Row 3: 节点编号 | 比例 | 图号
            double c31 = x1 + 42.0;
            double c32 = x1 + 76.0;
            sheet.Lines.Add(new DwgLine2D(c31, r3Bot, c31, r2Bot, DwgLayers.Frame));
            sheet.Lines.Add(new DwgLine2D(c32, r3Bot, c32, r2Bot, DwgLayers.Frame));
            sheet.Texts.Add(new DwgText2D(x1 + 21.0, r3Bot + 4.0, "节点: " + input.ConnectionId, 2.1, DwgLayers.Text, 1, 2));
            sheet.Texts.Add(new DwgText2D(c31 + 17.0, r3Bot + 4.0, "比例 " + scaleText, 2.1, DwgLayers.Text, 1, 2));
            sheet.Texts.Add(new DwgText2D(c32 + 20.0, r3Bot + 4.0, "图号 " + sheet.SheetNumber, 2.1, DwgLayers.Text, 1, 2));

            // Row 4: 设计 | 复核 | 日期
            sheet.Lines.Add(new DwgLine2D(c31, r4Bot, c31, r3Bot, DwgLayers.Frame));
            sheet.Lines.Add(new DwgLine2D(c32, r4Bot, c32, r3Bot, DwgLayers.Frame));
            sheet.Texts.Add(new DwgText2D(x1 + 21.0, r4Bot + 4.0, "设计: " + TruncateText(input.Designer, 9), 2.0, DwgLayers.Text, 1, 2));
            sheet.Texts.Add(new DwgText2D(c31 + 17.0, r4Bot + 4.0, "复核: " + TruncateText(input.Reviewer, 7), 2.0, DwgLayers.Text, 1, 2));
            sheet.Texts.Add(new DwgText2D(c32 + 20.0, r4Bot + 4.0, DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), 2.0, DwgLayers.Text, 1, 2));

            // Row 5: 复核状态摘要 | 制图标准
            double c51 = x1 + 72.0;
            sheet.Lines.Add(new DwgLine2D(c51, r5Bot, c51, r4Bot, DwgLayers.Frame));
            string reviewText = reviewResult != null
                ? string.Format(CultureInfo.InvariantCulture, "复核:{0}  η={1:0.00}", FormatSeverityName(reviewResult.OverallStatus), calcResult.MaxUtilizationRatio)
                : string.Format(CultureInfo.InvariantCulture, "验算:{0}  η={1:0.00}", calcResult.IsStrengthSafe ? "通过" : "超限", calcResult.MaxUtilizationRatio);
            sheet.Texts.Add(new DwgText2D(x1 + 36.0, r5Bot + 4.0, reviewText, 2.0, DwgLayers.Text, 1, 2));
            sheet.Texts.Add(new DwgText2D(c51 + 22.0, r5Bot + 4.0, "T/CSCS 015-2021", 1.9, DwgLayers.Text, 1, 2));
        }

        // =========================================================================
        // 几何绘图与表格辅助工具方法
        // =========================================================================

        private static List<double> ComputeEndPlateBoltRowY(ConnectionDesignInput input, double beamH, double epBot, double epTop)
        {
            var result = new List<double>();
            int rows = Math.Max(2, input.BoltRows);
            double pitch = Math.Max(input.BoltDiameterMm * 3.0, input.BoltPitchMm);

            if (input.IsExtendedEndPlate && rows >= 4)
            {
                // 外伸端板典型 16G519 布置：上下翼缘外侧各 1 排 + 内侧成对布置
                double topOut = Math.Min(epTop - Math.Max(30.0, input.EdgeDistanceMm * 0.8), beamH * 0.5 + Math.Max(35.0, input.EndPlateTopExtensionMm * 0.5));
                double botOut = Math.Max(epBot + Math.Max(30.0, input.EdgeDistanceMm * 0.8), -beamH * 0.5 - Math.Max(35.0, input.EndPlateBottomExtensionMm * 0.5));
                result.Add(topOut);
                result.Add(botOut);

                int innerRows = rows - 2;
                double innerTop = beamH * 0.5 - input.SecondarySection.Tf - Math.Max(45.0, input.BoltDiameterMm * 2.2);
                double innerBot = -beamH * 0.5 + input.SecondarySection.Tf + Math.Max(45.0, input.BoltDiameterMm * 2.2);
                if (innerRows == 1)
                {
                    result.Add(0.0);
                }
                else
                {
                    double span = Math.Max(pitch, innerTop - innerBot);
                    double step = span / (innerRows - 1);
                    for (int i = 0; i < innerRows; i++)
                    {
                        result.Add(innerBot + i * step);
                    }
                }
            }
            else
            {
                double startY = -0.5 * (rows - 1) * pitch;
                for (int i = 0; i < rows; i++)
                {
                    result.Add(startY + i * pitch);
                }
            }

            result.Sort();
            return result;
        }

        private static void DrawModelHSectionOutline(
            ConnectionDrawingSheet sheet,
            ViewTransform tf,
            double cx,
            double cy,
            double h,
            double b,
            double tw,
            double tfThick,
            string layer)
        {
            double hh = h * 0.5;
            double hb = b * 0.5;
            double htw = tw * 0.5;
            var pts = new List<Point2D>
            {
                new Point2D(cx - hb, cy + hh),
                new Point2D(cx + hb, cy + hh),
                new Point2D(cx + hb, cy + hh - tfThick),
                new Point2D(cx + htw, cy + hh - tfThick),
                new Point2D(cx + htw, cy - hh + tfThick),
                new Point2D(cx + hb, cy - hh + tfThick),
                new Point2D(cx + hb, cy - hh),
                new Point2D(cx - hb, cy - hh),
                new Point2D(cx - hb, cy - hh + tfThick),
                new Point2D(cx - htw, cy - hh + tfThick),
                new Point2D(cx - htw, cy + hh - tfThick),
                new Point2D(cx - hb, cy + hh - tfThick)
            };
            AddModelPolygon(sheet, tf, pts, true, layer);
        }

        private static void DrawModelBoltFaceView(ConnectionDrawingSheet sheet, ViewTransform tf, double mx, double my, double holeRadiusModel)
        {
            double px = tf.ToX(mx);
            double py = tf.ToY(my);
            double pr = Math.Max(0.85, tf.ToLen(holeRadiusModel));
            sheet.Circles.Add(new DwgCircle2D(px, py, pr, DwgLayers.Bolt));
            // 螺栓头外轮廓示意圆（约 1.45 倍孔半径）
            sheet.Circles.Add(new DwgCircle2D(px, py, pr * 1.4, DwgLayers.Bolt));
            double ch = pr * 1.75 + 0.8;
            sheet.Lines.Add(new DwgLine2D(px - ch, py, px + ch, py, DwgLayers.Center));
            sheet.Lines.Add(new DwgLine2D(px, py - ch, px, py + ch, DwgLayers.Center));
        }

        private static void DrawModelHorizontalBoltSideView(
            ConnectionDrawingSheet sheet,
            ViewTransform tf,
            double gripLeftX,
            double gripRightX,
            double yModel,
            BoltCatalogItem bolt)
        {
            double d = bolt.DiameterMm;
            double headH = Math.Max(10.0, bolt.HeadHeightMm);
            double nutH = Math.Max(14.0, bolt.NutHeightMm);
            double af = Math.Max(d * 1.5, bolt.HeadAcrossFlatsMm);

            // 螺栓中心线
            AddModelLine(sheet, tf, gripLeftX - headH - 22.0, yModel, gripRightX + nutH + 28.0, yModel, DwgLayers.Center);
            // 杆身
            AddModelRect(sheet, tf, gripLeftX, yModel - d * 0.5, (gripRightX - gripLeftX) + nutH + 10.0, d, DwgLayers.Bolt);
            // 左侧螺栓头
            AddModelRect(sheet, tf, gripLeftX - headH, yModel - af * 0.5, headH, af, DwgLayers.Bolt);
            // 右侧螺母
            AddModelRect(sheet, tf, gripRightX, yModel - af * 0.5, nutH, af, DwgLayers.Bolt);
        }

        private static void DrawModelVerticalBoltSideView(
            ConnectionDrawingSheet sheet,
            ViewTransform tf,
            double xModel,
            double gripBotY,
            double gripTopY,
            BoltCatalogItem bolt)
        {
            double d = bolt.DiameterMm;
            double headH = Math.Max(10.0, bolt.HeadHeightMm);
            double nutH = Math.Max(14.0, bolt.NutHeightMm);
            double af = Math.Max(d * 1.5, bolt.HeadAcrossFlatsMm);

            AddModelLine(sheet, tf, xModel, gripBotY - nutH - 20.0, xModel, gripTopY + headH + 20.0, DwgLayers.Center);
            AddModelRect(sheet, tf, xModel - d * 0.5, gripBotY - nutH - 8.0, d, (gripTopY - gripBotY) + nutH + 8.0, DwgLayers.Bolt);
            AddModelRect(sheet, tf, xModel - af * 0.5, gripTopY, af, headH, DwgLayers.Bolt);
            AddModelRect(sheet, tf, xModel - af * 0.5, gripBotY - nutH, af, nutH, DwgLayers.Bolt);
        }

        private static void DrawModelBreakLineHorizontal(ConnectionDrawingSheet sheet, ViewTransform tf, double x1, double x2, double y)
        {
            double mid = 0.5 * (x1 + x2);
            double zig = Math.Min(18.0, Math.Abs(x2 - x1) * 0.08);
            var pts = new[]
            {
                new Point2D(tf.ToX(x1), tf.ToY(y)),
                new Point2D(tf.ToX(mid - zig), tf.ToY(y)),
                new Point2D(tf.ToX(mid - zig * 0.35), tf.ToY(y + zig * 0.85)),
                new Point2D(tf.ToX(mid + zig * 0.35), tf.ToY(y - zig * 0.85)),
                new Point2D(tf.ToX(mid + zig), tf.ToY(y)),
                new Point2D(tf.ToX(x2), tf.ToY(y))
            };
            sheet.Polylines.Add(new DwgPolyline2D(pts, false, DwgLayers.Outline));
        }

        private static void DrawModelBreakLineVertical(ConnectionDrawingSheet sheet, ViewTransform tf, double x, double y1, double y2)
        {
            double mid = 0.5 * (y1 + y2);
            double zig = Math.Min(18.0, Math.Abs(y2 - y1) * 0.08);
            var pts = new[]
            {
                new Point2D(tf.ToX(x), tf.ToY(y1)),
                new Point2D(tf.ToX(x), tf.ToY(mid - zig)),
                new Point2D(tf.ToX(x + zig * 0.85), tf.ToY(mid - zig * 0.35)),
                new Point2D(tf.ToX(x - zig * 0.85), tf.ToY(mid + zig * 0.35)),
                new Point2D(tf.ToX(x), tf.ToY(mid + zig)),
                new Point2D(tf.ToX(x), tf.ToY(y2))
            };
            sheet.Polylines.Add(new DwgPolyline2D(pts, false, DwgLayers.Outline));
        }

        private static void DrawSectionCutMark(ConnectionDrawingSheet sheet, ViewTransform tf, double xModel, double yTopModel, double yBotModel, string label, int dirSign)
        {
            double px = tf.ToX(xModel);
            double pyTop = tf.ToY(yTopModel);
            double pyBot = tf.ToY(yBotModel);
            double arm = 4.5 * dirSign;

            // 上下剖切位置粗短线 + 投影方向短线 + 剖面字母
            sheet.Lines.Add(new DwgLine2D(px, pyTop, px, pyTop - 5.0, DwgLayers.Text));
            sheet.Lines.Add(new DwgLine2D(px, pyTop, px + arm, pyTop, DwgLayers.Text));
            sheet.Texts.Add(new DwgText2D(px + arm * 1.4, pyTop + 1.0, label, 2.8, DwgLayers.Text, 1, 0));

            sheet.Lines.Add(new DwgLine2D(px, pyBot, px, pyBot + 5.0, DwgLayers.Text));
            sheet.Lines.Add(new DwgLine2D(px, pyBot, px + arm, pyBot, DwgLayers.Text));
            sheet.Texts.Add(new DwgText2D(px + arm * 1.4, pyBot - 3.0, label, 2.8, DwgLayers.Text, 1, 0));
        }

        private static void DrawViewTitle(ConnectionDrawingSheet sheet, double centerX, double y, string title)
        {
            sheet.Texts.Add(new DwgText2D(centerX, y + 2.2, title, 3.0, DwgLayers.Text, 1, 0));
            double halfW = Math.Min(42.0, title.Length * 1.6);
            sheet.Lines.Add(new DwgLine2D(centerX - halfW, y + 1.0, centerX + halfW, y + 1.0, DwgLayers.Text));
            sheet.Lines.Add(new DwgLine2D(centerX - halfW, y + 0.3, centerX + halfW, y + 0.3, DwgLayers.Text));
        }

        private static void AddRect(ConnectionDrawingSheet sheet, double x, double y, double w, double h, string layer, double constantWidth = 0.0)
        {
            sheet.Polylines.Add(new DwgPolyline2D(new[]
            {
                new Point2D(x, y),
                new Point2D(x + w, y),
                new Point2D(x + w, y + h),
                new Point2D(x, y + h)
            }, true, layer, constantWidth));
        }

        private static void AddModelRect(ConnectionDrawingSheet sheet, ViewTransform tf, double x, double y, double w, double h, string layer)
        {
            AddRect(sheet, tf.ToX(x), tf.ToY(y), tf.ToLen(w), tf.ToLen(h), layer);
        }

        private static void AddModelLine(ConnectionDrawingSheet sheet, ViewTransform tf, double x1, double y1, double x2, double y2, string layer)
        {
            sheet.Lines.Add(new DwgLine2D(tf.ToX(x1), tf.ToY(y1), tf.ToX(x2), tf.ToY(y2), layer));
        }

        private static void AddModelPolygon(ConnectionDrawingSheet sheet, ViewTransform tf, IEnumerable<Point2D> modelPts, bool closed, string layer)
        {
            var pts = modelPts.Select(p => new Point2D(tf.ToX(p.X), tf.ToY(p.Y))).ToList();
            sheet.Polylines.Add(new DwgPolyline2D(pts, closed, layer));
        }

        private static void AddLinearDim(
            ConnectionDrawingSheet sheet,
            double x1,
            double y1,
            double x2,
            double y2,
            double dimLinePos,
            bool isVertical,
            double modelValueMm,
            string textOverride,
            double textHeight = 2.1)
        {
            sheet.Dimensions.Add(new DwgDimLinear2D(x1, y1, x2, y2, dimLinePos, isVertical, modelValueMm, textOverride, textHeight));
        }

        private static void DrawTableMergedRow(ConnectionDrawingSheet sheet, double left, double top, double width, double height, string text, double textHeight)
        {
            AddRect(sheet, left, top - height, width, height, DwgLayers.Frame);
            sheet.Texts.Add(new DwgText2D(left + width * 0.5, top - height * 0.5, text, textHeight, DwgLayers.Text, 1, 2));
        }

        private static void DrawTableRow(ConnectionDrawingSheet sheet, double left, double top, double[] colWidths, double height, string[] values, double textHeight, bool isHeader)
        {
            double x = left;
            double totalW = colWidths.Sum();
            AddRect(sheet, left, top - height, totalW, height, DwgLayers.Frame);

            for (int i = 0; i < colWidths.Length; i++)
            {
                if (i > 0)
                {
                    sheet.Lines.Add(new DwgLine2D(x, top, x, top - height, DwgLayers.Frame));
                }
                string val = i < values.Length ? (values[i] ?? string.Empty) : string.Empty;
                sheet.Texts.Add(new DwgText2D(x + colWidths[i] * 0.5, top - height * 0.5, val, textHeight, DwgLayers.Text, 1, 2));
                x += colWidths[i];
            }
        }

        // =========================================================================
        // 文本格式化辅助方法
        // =========================================================================

        private static string FormatNum(double v) => Math.Round(v, 1).ToString("0.#", CultureInfo.InvariantCulture);

        private static string TruncateText(string text, int maxLen)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            return text.Length <= maxLen ? text : text.Substring(0, Math.Max(1, maxLen - 1)) + "…";
        }

        private static IEnumerable<string> WrapChineseLine(string text, int maxUnits)
        {
            if (string.IsNullOrEmpty(text)) yield break;
            int idx = 0;
            while (idx < text.Length)
            {
                int len = 0;
                double units = 0.0;
                while (idx + len < text.Length)
                {
                    char c = text[idx + len];
                    double w = c > 127 ? 1.0 : 0.55;
                    if (units + w > maxUnits && len > 0) break;
                    units += w;
                    len++;
                }
                yield return text.Substring(idx, len);
                idx += len;
            }
        }

        private static string GetConnectionTypeName(ConnectionType type)
        {
            switch (type)
            {
                case ConnectionType.BeamColumnEndPlateMoment: return "梁柱端板刚接节点";
                case ConnectionType.BeamColumnWeldedBoltedMoment: return "梁柱栓焊混合刚接节点";
                case ConnectionType.BeamToBeamShearPlate: return "主次梁剪力板铰接节点";
                case ConnectionType.BraceGussetPlate: return "支撑节点板连接节点";
                case ConnectionType.BeamSpliceBolted: return "梁高强螺栓拼接节点";
                case ConnectionType.ColumnBasePlate: return "外露式柱脚节点";
                default: return "钢结构连接节点";
            }
        }

        private static string GetWeldGradeShort(WeldQualityGrade grade)
        {
            switch (grade)
            {
                case WeldQualityGrade.Grade1: return "一级";
                case WeldQualityGrade.Grade2: return "二级";
                default: return "三级";
            }
        }

        private static string GetWeldGradeFull(WeldQualityGrade grade)
        {
            switch (grade)
            {
                case WeldQualityGrade.Grade1: return "一级焊缝（100% UT 探伤）";
                case WeldQualityGrade.Grade2: return "二级焊缝（20% UT 探伤）";
                default: return "三级焊缝（外观全检）";
            }
        }

        private static string FormatBoltGradeShort(BoltGrade grade)
        {
            switch (grade)
            {
                case BoltGrade.Grade10_9S: return "10.9S";
                case BoltGrade.Grade8_8S: return "8.8S";
                case BoltGrade.Grade8_8: return "8.8级";
                case BoltGrade.Grade4_8: return "4.8级";
                case BoltGrade.Grade4_6: return "4.6级";
                case BoltGrade.AnchorQ235: return "Q235";
                case BoltGrade.AnchorQ355: return "Q355";
                default: return grade.ToString();
            }
        }

        private static string FormatBoltKindName(BoltConnectionKind kind)
        {
            switch (kind)
            {
                case BoltConnectionKind.HighStrengthFriction: return "高强摩擦型";
                case BoltConnectionKind.HighStrengthBearing: return "高强承压型";
                case BoltConnectionKind.OrdinaryBolt: return "普通螺栓";
                case BoltConnectionKind.AnchorBolt: return "柱脚锚栓";
                default: return kind.ToString();
            }
        }

        private static string FormatSurfaceTreatmentName(SurfaceTreatment treatment)
        {
            switch (treatment)
            {
                case SurfaceTreatment.Sandblasted: return "喷砂(丸)处理";
                case SurfaceTreatment.SandblastedZincRich: return "喷砂后涂无机富锌漆";
                case SurfaceTreatment.SandblastedRust: return "喷砂后生赤锈";
                case SurfaceTreatment.WireBrushed: return "钢丝刷除浮锈";
                default: return "按设计处理";
            }
        }

        private static string FormatSeverityName(CheckSeverity severity)
        {
            switch (severity)
            {
                case CheckSeverity.Pass: return "通过";
                case CheckSeverity.Warning: return "通过(含警告)";
                case CheckSeverity.Fail: return "不通过";
                default: return severity.ToString();
            }
        }
    }
}

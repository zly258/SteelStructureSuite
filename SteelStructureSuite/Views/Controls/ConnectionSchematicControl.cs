using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using SteelStructureSuite.Domain.Connection;

namespace SteelStructureSuite.Views.Controls
{
    /// <summary>
    /// 32 类钢结构节点三维等轴测构造示意图控件（基于 ConnectionSchematicGeometry 纯几何数据渲染）。
    /// 支持自适应缩放居中、多边形面填充与轮廓边、角色分层线宽与配色、局部 X/Y/Z 坐标小标与构造简注。
    /// </summary>
    public sealed class ConnectionSchematicControl : FrameworkElement
    {
        public static readonly DependencyProperty ConnectionTypeProperty =
            DependencyProperty.Register(
                nameof(ConnectionType),
                typeof(ConnectionType),
                typeof(ConnectionSchematicControl),
                new FrameworkPropertyMetadata(
                    ConnectionType.BeamColumnEndPlateMoment,
                    FrameworkPropertyMetadataOptions.AffectsRender,
                    OnSchematicInputChanged));

        public static readonly DependencyProperty DesignInputProperty =
            DependencyProperty.Register(
                nameof(DesignInput),
                typeof(ConnectionDesignInput),
                typeof(ConnectionSchematicControl),
                new FrameworkPropertyMetadata(
                    null,
                    FrameworkPropertyMetadataOptions.AffectsRender,
                    OnSchematicInputChanged));

        private static readonly Brush BackgroundBrush = FreezeBrush(new SolidColorBrush(Color.FromRgb(248, 250, 252)));
        private static readonly Brush BorderBrush = FreezeBrush(new SolidColorBrush(Color.FromRgb(226, 232, 240)));

        // 严格遵循单一强调色 #2F6F9F + 中性灰/钢蓝体系
        private static readonly Brush MainMemberStroke = FreezeBrush(new SolidColorBrush(Color.FromRgb(47, 111, 159)));
        private static readonly Brush MainMemberFill = FreezeBrush(new SolidColorBrush(Color.FromArgb(40, 47, 111, 159)));

        private static readonly Brush SecondaryMemberStroke = FreezeBrush(new SolidColorBrush(Color.FromRgb(100, 116, 139)));
        private static readonly Brush SecondaryMemberFill = FreezeBrush(new SolidColorBrush(Color.FromArgb(34, 148, 163, 184)));

        private static readonly Brush PlateStroke = FreezeBrush(new SolidColorBrush(Color.FromRgb(59, 110, 148)));
        private static readonly Brush PlateFill = FreezeBrush(new SolidColorBrush(Color.FromArgb(72, 186, 210, 230)));

        private static readonly Brush StiffenerStroke = FreezeBrush(new SolidColorBrush(Color.FromRgb(71, 85, 105)));
        private static readonly Brush StiffenerFill = FreezeBrush(new SolidColorBrush(Color.FromArgb(56, 203, 213, 225)));

        private static readonly Brush BoltStroke = FreezeBrush(new SolidColorBrush(Color.FromRgb(30, 41, 59)));
        private static readonly Brush WeldStroke = FreezeBrush(new SolidColorBrush(Color.FromRgb(47, 111, 159)));
        private static readonly Brush AxisStroke = FreezeBrush(new SolidColorBrush(Color.FromRgb(148, 163, 184)));
        private static readonly Brush CaptionBrush = FreezeBrush(new SolidColorBrush(Color.FromRgb(71, 85, 105)));
        private static readonly Brush TriadLabelBrush = FreezeBrush(new SolidColorBrush(Color.FromRgb(100, 116, 139)));

        private static readonly Pen FramePen = FreezePen(new Pen(BorderBrush, 1.0));
        private static readonly DashStyle DashedStyle = FreezeDash(new DashStyle(new double[] { 4.0, 3.0 }, 0.0));
        private static readonly Typeface UiTypeface = new Typeface(new FontFamily("Microsoft YaHei UI, Segoe UI"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
        private static readonly Typeface UiSemiBoldTypeface = new Typeface(new FontFamily("Microsoft YaHei UI, Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);

        private ConnectionSchematicScene _scene;

        public ConnectionSchematicControl()
        {
            ClipToBounds = true;
            SnapsToDevicePixels = true;
            MinHeight = 200;
            RebuildScene();
        }

        public ConnectionType ConnectionType
        {
            get => (ConnectionType)GetValue(ConnectionTypeProperty);
            set => SetValue(ConnectionTypeProperty, value);
        }

        public ConnectionDesignInput DesignInput
        {
            get => (ConnectionDesignInput)GetValue(DesignInputProperty);
            set => SetValue(DesignInputProperty, value);
        }

        /// <summary>主动更新节点类型与构造参数并触发重绘。</summary>
        public void UpdateSchematic(ConnectionType type, ConnectionDesignInput input)
        {
            SetCurrentValue(ConnectionTypeProperty, type);
            SetCurrentValue(DesignInputProperty, input);
            RebuildScene();
            InvalidateVisual();
        }

        private static void OnSchematicInputChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is ConnectionSchematicControl ctrl)
            {
                ctrl.RebuildScene();
                ctrl.InvalidateVisual();
            }
        }

        private void RebuildScene()
        {
            ConnectionDesignInput input = DesignInput ?? new ConnectionDesignInput { ConnectionType = ConnectionType };
            _scene = ConnectionSchematicGeometry.BuildScene(ConnectionType, input);
        }

        /// <summary>标准工程等轴测投影：X 向右下，Y 向右上进深，Z 竖直向上。</summary>
        private static Point ProjectIso(SchematicPoint3 p)
        {
            double u = p.X * 0.88 + p.Y * 0.56;
            double v = p.X * 0.28 - p.Y * 0.42 - p.Z * 0.96;
            return new Point(u, v);
        }

        /// <summary>用于多边形画家算法的近似深度值（值越大越靠前）。</summary>
        private static double DepthKey(SchematicPolygon poly)
        {
            if (poly == null || poly.Vertices == null || poly.Vertices.Count == 0) return 0.0;
            double sx = 0.0, sy = 0.0, sz = 0.0;
            for (int i = 0; i < poly.Vertices.Count; i++)
            {
                sx += poly.Vertices[i].X;
                sy += poly.Vertices[i].Y;
                sz += poly.Vertices[i].Z;
            }
            double inv = 1.0 / poly.Vertices.Count;
            double cx = sx * inv;
            double cy = sy * inv;
            double cz = sz * inv;
            return cx * 0.45 - cy * 0.85 + cz * 0.20;
        }

        protected override void OnRender(DrawingContext dc)
        {
            base.OnRender(dc);

            double w = ActualWidth;
            double h = ActualHeight;
            if (w <= 8.0 || h <= 8.0) return;

            // 背景与 1px 浅边框
            dc.DrawRoundedRectangle(BackgroundBrush, FramePen, new Rect(0.5, 0.5, Math.Max(0.0, w - 1.0), Math.Max(0.0, h - 1.0)), 2.0, 2.0);

            if (_scene == null)
                RebuildScene();
            if (_scene == null) return;

            double minU = double.MaxValue, maxU = double.MinValue;
            double minV = double.MaxValue, maxV = double.MinValue;

            for (int i = 0; i < _scene.Segments.Count; i++)
            {
                SchematicSegment seg = _scene.Segments[i];
                IncludePoint(ProjectIso(seg.Start), ref minU, ref maxU, ref minV, ref maxV);
                IncludePoint(ProjectIso(seg.End), ref minU, ref maxU, ref minV, ref maxV);
            }
            for (int i = 0; i < _scene.Polygons.Count; i++)
            {
                List<SchematicPoint3> verts = _scene.Polygons[i].Vertices;
                if (verts == null) continue;
                for (int j = 0; j < verts.Count; j++)
                    IncludePoint(ProjectIso(verts[j]), ref minU, ref maxU, ref minV, ref maxV);
            }

            if (minU >= maxU || minV >= maxV) return;

            const double padLeft = 24.0;
            const double padRight = 20.0;
            const double padTop = 26.0;
            const double padBottom = 34.0;

            double availW = Math.Max(40.0, w - padLeft - padRight);
            double availH = Math.Max(40.0, h - padTop - padBottom);
            double spanU = Math.Max(1.0, maxU - minU);
            double spanV = Math.Max(1.0, maxV - minV);
            double scale = Math.Min(availW / spanU, availH / spanV);

            double midU = (minU + maxU) * 0.5;
            double midV = (minV + maxV) * 0.5;
            double centerX = padLeft + availW * 0.5;
            double centerY = padTop + availH * 0.5;

            Func<SchematicPoint3, Point> toScreen = pt =>
            {
                Point iso = ProjectIso(pt);
                return new Point(centerX + (iso.X - midU) * scale, centerY + (iso.Y - midV) * scale);
            };

            // 1. 先绘制多边形面片（按深度由远及近）
            List<SchematicPolygon> sortedPolys = _scene.Polygons
                .Where(p => p != null && p.Vertices != null && p.Vertices.Count >= 3)
                .OrderBy(DepthKey)
                .ToList();

            for (int i = 0; i < sortedPolys.Count; i++)
            {
                SchematicPolygon poly = sortedPolys[i];
                var geo = new StreamGeometry();
                using (StreamGeometryContext ctx = geo.Open())
                {
                    Point p0 = toScreen(poly.Vertices[0]);
                    ctx.BeginFigure(p0, isFilled: true, isClosed: true);
                    for (int j = 1; j < poly.Vertices.Count; j++)
                        ctx.LineTo(toScreen(poly.Vertices[j]), isStroked: true, isSmoothJoin: false);
                }
                geo.Freeze();

                Brush fill = GetPolygonFill(poly.Role);
                Pen pen = CreateRolePen(poly.Role, 1.15, dashed: false);
                dc.DrawGeometry(fill, pen, geo);
            }

            // 2. 分层绘制三维线段（辅助轴 -> 次构件/加劲肋 -> 板件 -> 主构件 -> 焊缝/螺栓）
            List<SchematicSegment> orderedSegs = _scene.Segments
                .OrderBy(s => GetSegmentLayerOrder(s.Role))
                .ToList();

            for (int i = 0; i < orderedSegs.Count; i++)
            {
                SchematicSegment seg = orderedSegs[i];
                Point a = toScreen(seg.Start);
                Point b = toScreen(seg.End);
                double thickness = Math.Max(0.85, Math.Min(2.8, seg.StrokeWeight));
                Pen pen = CreateRolePen(seg.Role, thickness, seg.IsDashed);
                dc.DrawLine(pen, a, b);
            }

            // 3. 左下角 X/Y/Z 坐标小标
            double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
            DrawCoordinateTriad(dc, 28.0, h - 28.0, 20.0, dpi);

            // 4. 顶部左对齐构造简注（纯文字，无装饰符号）
            if (!string.IsNullOrWhiteSpace(_scene.SummaryText))
            {
                var ft = new FormattedText(
                    _scene.SummaryText,
                    CultureInfo.CurrentUICulture,
                    FlowDirection.LeftToRight,
                    UiTypeface,
                    11.0,
                    CaptionBrush,
                    dpi);
                ft.MaxTextWidth = Math.Max(60.0, w - 20.0);
                ft.MaxLineCount = 1;
                ft.Trimming = TextTrimming.CharacterEllipsis;
                dc.DrawText(ft, new Point(10.0, 6.0));
            }
        }

        private static void DrawCoordinateTriad(DrawingContext dc, double ox, double oy, double axisLen, double dpi)
        {
            var origin = new Point(ox, oy);
            Point xEnd = new Point(ox + 0.88 * axisLen, oy + 0.28 * axisLen);
            Point yEnd = new Point(ox + 0.56 * axisLen, oy - 0.42 * axisLen);
            Point zEnd = new Point(ox, oy - 0.96 * axisLen);

            Pen penXY = FreezePen(new Pen(TriadLabelBrush, 1.1));
            Pen penZ = FreezePen(new Pen(MainMemberStroke, 1.4));

            dc.DrawLine(penXY, origin, xEnd);
            dc.DrawLine(penXY, origin, yEnd);
            dc.DrawLine(penZ, origin, zEnd);

            DrawTriadLabel(dc, "X", xEnd.X + 2.0, xEnd.Y - 6.0, TriadLabelBrush, dpi);
            DrawTriadLabel(dc, "Y", yEnd.X + 2.0, yEnd.Y - 8.0, TriadLabelBrush, dpi);
            DrawTriadLabel(dc, "Z", zEnd.X - 4.0, zEnd.Y - 13.0, MainMemberStroke, dpi);
        }

        private static void DrawTriadLabel(DrawingContext dc, string text, double x, double y, Brush brush, double dpi)
        {
            var ft = new FormattedText(
                text,
                CultureInfo.InvariantCulture,
                FlowDirection.LeftToRight,
                UiSemiBoldTypeface,
                9.5,
                brush,
                dpi);
            dc.DrawText(ft, new Point(x, y));
        }

        private static void IncludePoint(Point p, ref double minU, ref double maxU, ref double minV, ref double maxV)
        {
            if (p.X < minU) minU = p.X;
            if (p.X > maxU) maxU = p.X;
            if (p.Y < minV) minV = p.Y;
            if (p.Y > maxV) maxV = p.Y;
        }

        private static int GetSegmentLayerOrder(SchematicRole role)
        {
            switch (role)
            {
                case SchematicRole.Axis: return 0;
                case SchematicRole.SecondaryMember: return 1;
                case SchematicRole.Stiffener: return 2;
                case SchematicRole.Plate: return 3;
                case SchematicRole.MainMember: return 4;
                case SchematicRole.Weld: return 5;
                case SchematicRole.Bolt: return 6;
                default: return 3;
            }
        }

        private static Brush GetPolygonFill(SchematicRole role)
        {
            switch (role)
            {
                case SchematicRole.MainMember: return MainMemberFill;
                case SchematicRole.SecondaryMember: return SecondaryMemberFill;
                case SchematicRole.Plate: return PlateFill;
                case SchematicRole.Stiffener: return StiffenerFill;
                default: return Brushes.Transparent;
            }
        }

        private static Pen CreateRolePen(SchematicRole role, double thickness, bool dashed)
        {
            Brush brush;
            switch (role)
            {
                case SchematicRole.MainMember:
                    brush = MainMemberStroke;
                    break;
                case SchematicRole.SecondaryMember:
                    brush = SecondaryMemberStroke;
                    break;
                case SchematicRole.Plate:
                    brush = PlateStroke;
                    break;
                case SchematicRole.Bolt:
                    brush = BoltStroke;
                    break;
                case SchematicRole.Stiffener:
                    brush = StiffenerStroke;
                    break;
                case SchematicRole.Weld:
                    brush = WeldStroke;
                    break;
                default:
                    brush = AxisStroke;
                    break;
            }

            var pen = new Pen(brush, thickness)
            {
                StartLineCap = PenLineCap.Round,
                EndLineCap = PenLineCap.Round,
                LineJoin = PenLineJoin.Round
            };
            if (dashed || role == SchematicRole.Axis)
                pen.DashStyle = DashedStyle;
            if (pen.CanFreeze) pen.Freeze();
            return pen;
        }

        private static Brush FreezeBrush(SolidColorBrush brush)
        {
            if (brush.CanFreeze) brush.Freeze();
            return brush;
        }

        private static Pen FreezePen(Pen pen)
        {
            if (pen.CanFreeze) pen.Freeze();
            return pen;
        }

        private static DashStyle FreezeDash(DashStyle style)
        {
            if (style.CanFreeze) style.Freeze();
            return style;
        }
    }
}

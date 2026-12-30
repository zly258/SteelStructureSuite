using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Services.Dsl;

namespace SteelStructureSuite.Views.Controls
{
    /// <summary>
    /// DSL 参数化总成交互式三维轴测示意图控件：
    /// 1. 直接从编译后的 ModelingExecutionPlan 绘制真实特征轮廓（圆筒/封头/球冠/多边形拉伸/梯子/柱梁）；
    /// 2. 支持鼠标左键拖拽旋转、滚轮缩放、一键切换视角（等轴测/正视/俯视/侧视/自适应）；
    /// 3. 支持分组高亮（highlightNodeIds）与包络尺寸标注。
    /// </summary>
    public sealed class DslSchematicControl : Border
    {
        public sealed class DimLabel
        {
            public string Label { get; set; }
            public string ValueText { get; set; }
            public string AxisHint { get; set; } // "X", "Y", "Z", or empty
        }

        private readonly Canvas _canvas;
        private readonly Grid _root;
        private ModelingExecutionPlan _lastPlan;
        private IReadOnlyList<DimLabel> _lastDims;
        private string _lastTitle;
        private ISet<string> _highlightNodeIds;

        // 交互相机参数
        private double _yawRad = Math.PI * 0.25;      // 绕 Z 轴水平旋转
        private double _pitchRad = Math.PI * 0.196;   // 俯仰角 (~35.26° 标准等轴测)
        private double _zoom = 1.0;
        private bool _dragging;
        private Point _lastMouse;

        private static readonly Brush BgBrush = Freeze(new SolidColorBrush(Color.FromRgb(248, 250, 252)));
        private static readonly Brush BorderLineBrush = Freeze(new SolidColorBrush(Color.FromRgb(203, 213, 225)));
        private static readonly Brush RefLineBrush = Freeze(new SolidColorBrush(Color.FromRgb(148, 163, 184)));
        private static readonly Brush PrimaryBrush = Freeze(new SolidColorBrush(Color.FromRgb(15, 108, 189)));
        private static readonly Brush HighlightBrush = Freeze(new SolidColorBrush(Color.FromRgb(47, 111, 159)));
        private static readonly Brush DimmedBrush = Freeze(new SolidColorBrush(Color.FromRgb(203, 213, 225)));
        private static readonly Brush SecondaryBrush = Freeze(new SolidColorBrush(Color.FromRgb(16, 124, 65)));
        private static readonly Brush SubBlueBrush = Freeze(new SolidColorBrush(Color.FromRgb(59, 130, 246)));
        private static readonly Brush PlateBrush = Freeze(new SolidColorBrush(Color.FromRgb(71, 85, 105)));
        private static readonly Brush DimLineBrush = Freeze(new SolidColorBrush(Color.FromRgb(217, 119, 6)));
        private static readonly Brush DimTextBrush = Freeze(new SolidColorBrush(Color.FromRgb(180, 83, 9)));
        private static readonly Brush TitleBrush = Freeze(new SolidColorBrush(Color.FromRgb(30, 41, 59)));
        private static readonly Brush MutedBrush = Freeze(new SolidColorBrush(Color.FromRgb(100, 116, 139)));
        private static readonly Brush TriadXBrush = Freeze(new SolidColorBrush(Color.FromRgb(220, 38, 38)));
        private static readonly Brush TriadYBrush = Freeze(new SolidColorBrush(Color.FromRgb(22, 163, 74)));
        private static readonly Brush TriadZBrush = Freeze(new SolidColorBrush(Color.FromRgb(37, 99, 235)));
        private static readonly Brush LabelBgBrush = Freeze(new SolidColorBrush(Color.FromArgb(230, 255, 251, 235)));
        private static readonly Brush ToolbarBgBrush = Freeze(new SolidColorBrush(Color.FromRgb(241, 245, 249)));

        private static Brush Freeze(SolidColorBrush b)
        {
            if (b.CanFreeze) b.Freeze();
            return b;
        }

        private struct Pt3
        {
            public double X, Y, Z;
            public Pt3(double x, double y, double z) { X = x; Y = y; Z = z; }
        }

        private sealed class Seg3
        {
            public Pt3 A, B;
            public Brush Stroke;
            public double Thickness;
            public bool Dashed;
            public int Layer;
            public string NodeId;
        }

        public DslSchematicControl()
        {
            HorizontalAlignment = HorizontalAlignment.Stretch;
            VerticalAlignment = VerticalAlignment.Stretch;
            MinHeight = 240;
            MinWidth = 220;
            Background = BgBrush;
            BorderBrush = BorderLineBrush;
            BorderThickness = new Thickness(1);
            CornerRadius = new CornerRadius(3);
            ClipToBounds = true;

            _root = new Grid();
            _root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            _root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            var toolbar = BuildViewToolbar();
            Grid.SetRow(toolbar, 0);
            _root.Children.Add(toolbar);

            _canvas = new Canvas
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch,
                Background = Brushes.Transparent,
                Cursor = Cursors.Hand
            };
            _canvas.MouseLeftButtonDown += (_, e) =>
            {
                _dragging = true;
                _lastMouse = e.GetPosition(_canvas);
                _canvas.CaptureMouse();
            };
            _canvas.MouseLeftButtonUp += (_, __) =>
            {
                _dragging = false;
                _canvas.ReleaseMouseCapture();
            };
            _canvas.MouseMove += (_, e) =>
            {
                if (!_dragging) return;
                Point cur = e.GetPosition(_canvas);
                double dx = cur.X - _lastMouse.X;
                double dy = cur.Y - _lastMouse.Y;
                _lastMouse = cur;
                _yawRad -= dx * 0.01;
                _pitchRad = Math.Max(-Math.PI * 0.49, Math.Min(Math.PI * 0.49, _pitchRad + dy * 0.01));
                Redraw();
            };
            _canvas.MouseWheel += (_, e) =>
            {
                double factor = e.Delta > 0 ? 1.12 : (1.0 / 1.12);
                _zoom = Math.Max(0.35, Math.Min(5.0, _zoom * factor));
                Redraw();
            };

            Grid.SetRow(_canvas, 1);
            _root.Children.Add(_canvas);
            Child = _root;
            SizeChanged += (_, __) => Redraw();
        }

        private UIElement BuildViewToolbar()
        {
            var bar = new Border
            {
                Background = ToolbarBgBrush,
                BorderBrush = BorderLineBrush,
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(6, 3, 6, 3)
            };
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            void AddBtn(string text, Action onClick)
            {
                var btn = new Button
                {
                    Content = text,
                    FontSize = 11,
                    Padding = new Thickness(6, 1, 6, 1),
                    Margin = new Thickness(0, 0, 4, 0),
                    Background = Brushes.White,
                    BorderBrush = BorderLineBrush,
                    BorderThickness = new Thickness(1),
                    Cursor = Cursors.Hand
                };
                btn.Click += (_, __) => { onClick(); Redraw(); };
                sp.Children.Add(btn);
            }

            AddBtn("等轴测", () => { _yawRad = Math.PI * 0.25; _pitchRad = Math.PI * 0.196; _zoom = 1.0; });
            AddBtn("正视", () => { _yawRad = 0; _pitchRad = 0; _zoom = 1.0; });
            AddBtn("侧视", () => { _yawRad = Math.PI * 0.5; _pitchRad = 0; _zoom = 1.0; });
            AddBtn("俯视", () => { _yawRad = 0; _pitchRad = Math.PI * 0.49; _zoom = 1.0; });
            AddBtn("自适应", () => { _zoom = 1.0; });

            bar.Child = sp;
            return bar;
        }

        public void RenderPlan(
            ModelingExecutionPlan plan,
            IReadOnlyList<DimLabel> dims = null,
            string title = null,
            ISet<string> highlightNodeIds = null)
        {
            _lastPlan = plan;
            _lastDims = dims;
            _lastTitle = title;
            _highlightNodeIds = highlightNodeIds != null && highlightNodeIds.Count > 0 ? highlightNodeIds : null;
            Redraw();
        }

        private void Redraw()
        {
            _canvas.Children.Clear();
            double w = _canvas.ActualWidth > 0 ? _canvas.ActualWidth : (!double.IsNaN(Width) && Width > 0 ? Width : ActualWidth);
            double h = _canvas.ActualHeight > 0 ? _canvas.ActualHeight : (!double.IsNaN(Height) && Height > 0 ? Height - 26 : ActualHeight - 26);
            if (w < 60 || h < 60) return;

            if (_lastPlan == null || _lastPlan.Operations == null || _lastPlan.Operations.Count == 0)
            {
                DrawCenteredMessage("暂无可预览几何", w, h);
                return;
            }

            var segs = new List<Seg3>();
            double minX = double.PositiveInfinity, minY = double.PositiveInfinity, minZ = double.PositiveInfinity;
            double maxX = double.NegativeInfinity, maxY = double.NegativeInfinity, maxZ = double.NegativeInfinity;

            void Expand(Pt3 p)
            {
                if (double.IsNaN(p.X) || double.IsInfinity(p.X) ||
                    double.IsNaN(p.Y) || double.IsInfinity(p.Y) ||
                    double.IsNaN(p.Z) || double.IsInfinity(p.Z))
                    return;
                if (p.X < minX) minX = p.X;
                if (p.Y < minY) minY = p.Y;
                if (p.Z < minZ) minZ = p.Z;
                if (p.X > maxX) maxX = p.X;
                if (p.Y > maxY) maxY = p.Y;
                if (p.Z > maxZ) maxZ = p.Z;
            }

            string currentNodeId = null;
            void AddLine(Pt3 a, Pt3 b, Brush stroke, double thickness = 1.8, bool dashed = false, int layer = 2)
            {
                Expand(a);
                Expand(b);
                segs.Add(new Seg3 { A = a, B = b, Stroke = stroke, Thickness = thickness, Dashed = dashed, Layer = layer, NodeId = currentNodeId });
            }

            void AddBox(double x0, double y0, double z0, double x1, double y1, double z1,
                Brush stroke, double thickness = 1.5, bool dashed = false, int layer = 1)
            {
                var p000 = new Pt3(x0, y0, z0); var p100 = new Pt3(x1, y0, z0);
                var p110 = new Pt3(x1, y1, z0); var p010 = new Pt3(x0, y1, z0);
                var p001 = new Pt3(x0, y0, z1); var p101 = new Pt3(x1, y0, z1);
                var p111 = new Pt3(x1, y1, z1); var p011 = new Pt3(x0, y1, z1);
                AddLine(p000, p100, stroke, thickness, dashed, layer);
                AddLine(p100, p110, stroke, thickness, dashed, layer);
                AddLine(p110, p010, stroke, thickness, dashed, layer);
                AddLine(p010, p000, stroke, thickness, dashed, layer);
                AddLine(p001, p101, stroke, thickness, dashed, layer);
                AddLine(p101, p111, stroke, thickness, dashed, layer);
                AddLine(p111, p011, stroke, thickness, dashed, layer);
                AddLine(p011, p001, stroke, thickness, dashed, layer);
                AddLine(p000, p001, stroke, thickness, dashed, layer);
                AddLine(p100, p101, stroke, thickness, dashed, layer);
                AddLine(p110, p111, stroke, thickness, dashed, layer);
                AddLine(p010, p011, stroke, thickness, dashed, layer);
            }

            int memberCount = 0;
            foreach (var op in _lastPlan.Operations)
            {
                currentNodeId = op?.SourceNodeId;
                if (op is CreateStructureOp sop && sop.BuildSpec != null)
                {
                    memberCount++;
                    AddStructureOp(sop.BuildSpec, AddLine, AddBox);
                }
                else if (op is CreateProfileExtrusionOp eop)
                {
                    memberCount++;
                    AddExtrusionOp(eop, AddLine, AddBox);
                }
                else if (op is CreateProfileRevolutionOp rop)
                {
                    memberCount++;
                    AddRevolutionOp(rop, AddLine, AddBox);
                }
                else if (op is CreateEllipsoidalHeadOp hop)
                {
                    memberCount++;
                    AddEllipsoidalHeadOp(hop, AddLine, AddBox);
                }
                else if (op is CreateSphericalCapOp cop)
                {
                    memberCount++;
                    AddSphericalCapOp(cop, AddLine, AddBox);
                }
                else if (op is CreateSphericalJointOp jop)
                {
                    memberCount++;
                    AddSphericalJointOp(jop, AddLine, AddBox);
                }
                else if (op is CreateCircularTubePathOp top && top.Source?.CircularTubePath != null)
                {
                    memberCount++;
                    AddCircularTubePathOp(top, AddLine);
                }
                else if (op is CreateConnectionOp cnop && cnop.Origin != null)
                {
                    double x = cnop.Origin.X, y = cnop.Origin.Y, z = cnop.Origin.Z;
                    AddBox(x - 60, y - 60, z - 60, x + 60, y + 60, z + 60, DimLineBrush, 1.4, false, 3);
                }
            }

            if (segs.Count == 0 || double.IsInfinity(minX))
            {
                DrawCenteredMessage("已解析参数，等待几何实体", w, h);
                return;
            }

            double dx = Math.Max(1.0, maxX - minX);
            double dy = Math.Max(1.0, maxY - minY);
            double dz = Math.Max(1.0, maxZ - minZ);
            double cx = (minX + maxX) * 0.5;
            double cy = (minY + maxY) * 0.5;
            double cz = (minZ + maxZ) * 0.5;
            double diag = Math.Max(dx, Math.Max(dy, dz));

            double cyaw = Math.Cos(_yawRad), syaw = Math.Sin(_yawRad);
            double cp = Math.Cos(_pitchRad), sp = Math.Sin(_pitchRad);
            Point ProjectRaw(Pt3 p)
            {
                double rx = p.X - cx, ry = p.Y - cy, rz = p.Z - cz;
                double x1 = rx * cyaw - ry * syaw;
                double y1 = rx * syaw + ry * cyaw;
                double y2 = y1 * sp - rz * cp;
                return new Point(x1, y2);
            }

            double dimOff = diag * 0.14;
            var boundsPts = new[]
            {
                new Pt3(minX, minY, minZ), new Pt3(maxX, minY, minZ),
                new Pt3(maxX, maxY, minZ), new Pt3(minX, maxY, minZ),
                new Pt3(minX, minY, maxZ), new Pt3(maxX, minY, maxZ),
                new Pt3(maxX, maxY, maxZ), new Pt3(minX, maxY, maxZ),
                new Pt3(minX - dimOff, minY - dimOff, minZ),
                new Pt3(maxX + dimOff, maxY + dimOff, maxZ)
            };
            double pMinX = double.PositiveInfinity, pMaxX = double.NegativeInfinity;
            double pMinY = double.PositiveInfinity, pMaxY = double.NegativeInfinity;
            foreach (var bp in boundsPts)
            {
                var pt = ProjectRaw(bp);
                if (pt.X < pMinX) pMinX = pt.X;
                if (pt.X > pMaxX) pMaxX = pt.X;
                if (pt.Y < pMinY) pMinY = pt.Y;
                if (pt.Y > pMaxY) pMaxY = pt.Y;
            }

            double padLeft = 24, padRight = 24, padTop = 30, padBottom = 34;
            double availW = Math.Max(40, w - padLeft - padRight);
            double availH = Math.Max(40, h - padTop - padBottom);
            double scale = Math.Min(availW / Math.Max(1.0, pMaxX - pMinX), availH / Math.Max(1.0, pMaxY - pMinY)) * _zoom;
            double pMidX = (pMinX + pMaxX) * 0.5;
            double pMidY = (pMinY + pMaxY) * 0.5;
            double offX = padLeft + availW * 0.5;
            double offY = padTop + availH * 0.5;

            Point Proj(Pt3 p)
            {
                var raw = ProjectRaw(p);
                return new Point(offX + (raw.X - pMidX) * scale, offY + (raw.Y - pMidY) * scale);
            }

            // 绘制全部三维线段（支持分组高亮与淡化）
            bool hasHighlight = _highlightNodeIds != null && _highlightNodeIds.Count > 0;
            foreach (var s in segs.OrderBy(x => x.Layer).ThenBy(x => hasHighlight && x.NodeId != null && _highlightNodeIds.Contains(x.NodeId) ? 1 : 0))
            {
                bool isHi = hasHighlight && s.NodeId != null && _highlightNodeIds.Contains(s.NodeId);
                Brush brush = hasHighlight ? (isHi ? HighlightBrush : DimmedBrush) : s.Stroke;
                double thick = hasHighlight ? (isHi ? Math.Max(2.2, s.Thickness + 0.8) : Math.Max(0.8, s.Thickness * 0.7)) : s.Thickness;
                var pa = Proj(s.A);
                var pb = Proj(s.B);
                var line = new Line
                {
                    X1 = pa.X, Y1 = pa.Y, X2 = pb.X, Y2 = pb.Y,
                    Stroke = brush,
                    StrokeThickness = thick,
                    StrokeStartLineCap = PenLineCap.Round,
                    StrokeEndLineCap = PenLineCap.Round
                };
                if (s.Dashed) line.StrokeDashArray = new DoubleCollection { 4, 3 };
                _canvas.Children.Add(line);
            }

            // 包络尺寸标注
            if (dx >= 10) DrawDim(Proj(new Pt3(minX, minY, minZ)), Proj(new Pt3(maxX, minY, minZ)), Proj(new Pt3(minX, minY - dimOff * 0.65, minZ)), Proj(new Pt3(maxX, minY - dimOff * 0.65, minZ)), BuildAxisLabel("X", "长/跨", dx, _lastDims));
            if (dy >= 10) DrawDim(Proj(new Pt3(maxX, minY, minZ)), Proj(new Pt3(maxX, maxY, minZ)), Proj(new Pt3(maxX + dimOff * 0.65, minY, minZ)), Proj(new Pt3(maxX + dimOff * 0.65, maxY, minZ)), BuildAxisLabel("Y", "宽/深", dy, _lastDims));
            if (dz >= 10) DrawDim(Proj(new Pt3(maxX, maxY, minZ)), Proj(new Pt3(maxX, maxY, maxZ)), Proj(new Pt3(maxX + dimOff * 0.65, maxY + dimOff * 0.25, minZ)), Proj(new Pt3(maxX + dimOff * 0.65, maxY + dimOff * 0.25, maxZ)), BuildAxisLabel("Z", "高", dz, _lastDims));

            // 标题与构件摘要
            var tbTitle = new TextBlock
            {
                Text = string.IsNullOrWhiteSpace(_lastTitle) ? "DSL 交互示意（拖拽旋转 / 滚轮缩放）" : _lastTitle,
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = TitleBrush,
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxWidth = Math.Max(80, w - 150)
            };
            Canvas.SetLeft(tbTitle, 8);
            Canvas.SetTop(tbTitle, 6);
            _canvas.Children.Add(tbTitle);

            var tbMeta = new TextBlock
            {
                Text = $"{memberCount} 构件 | {dx:0}×{dy:0}×{dz:0} mm",
                FontSize = 10.5,
                Foreground = MutedBrush
            };
            tbMeta.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Canvas.SetLeft(tbMeta, Math.Max(8, w - tbMeta.DesiredSize.Width - 8));
            Canvas.SetTop(tbMeta, 7);
            _canvas.Children.Add(tbMeta);

            DrawTriad(28, h - 24, cyaw, syaw, cp, sp);
        }

        private static string BuildAxisLabel(string axis, string fallbackName, double actualMm, IReadOnlyList<DimLabel> dims)
        {
            var matched = dims?.FirstOrDefault(d => string.Equals(d.AxisHint, axis, StringComparison.OrdinalIgnoreCase));
            return matched != null ? $"{matched.Label} {matched.ValueText}" : $"{fallbackName} {actualMm:0}";
        }

        private void DrawDim(Point a, Point b, Point da, Point db, string text)
        {
            _canvas.Children.Add(new Line { X1 = a.X, Y1 = a.Y, X2 = da.X, Y2 = da.Y, Stroke = DimLineBrush, StrokeThickness = 0.8, StrokeDashArray = new DoubleCollection { 2, 2 } });
            _canvas.Children.Add(new Line { X1 = b.X, Y1 = b.Y, X2 = db.X, Y2 = db.Y, Stroke = DimLineBrush, StrokeThickness = 0.8, StrokeDashArray = new DoubleCollection { 2, 2 } });
            _canvas.Children.Add(new Line { X1 = da.X, Y1 = da.Y, X2 = db.X, Y2 = db.Y, Stroke = DimLineBrush, StrokeThickness = 1.2 });
            var border = new Border
            {
                Background = LabelBgBrush,
                Padding = new Thickness(3, 0, 3, 0),
                Child = new TextBlock { Text = text, FontSize = 10.5, FontWeight = FontWeights.SemiBold, Foreground = DimTextBrush }
            };
            border.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Canvas.SetLeft(border, (da.X + db.X) * 0.5 - border.DesiredSize.Width * 0.5);
            Canvas.SetTop(border, (da.Y + db.Y) * 0.5 - border.DesiredSize.Height * 0.5);
            _canvas.Children.Add(border);
        }

        private void DrawTriad(double ox, double oy, double cyaw, double syaw, double cp, double sp)
        {
            const double len = 18;
            void Axis(double x, double y, double z, Brush brush, string name)
            {
                double x1 = x * cyaw - y * syaw;
                double y1 = x * syaw + y * cyaw;
                double y2 = y1 * sp - z * cp;
                _canvas.Children.Add(new Line { X1 = ox, Y1 = oy, X2 = ox + x1 * len, Y2 = oy + y2 * len, Stroke = brush, StrokeThickness = 1.5 });
                var tb = new TextBlock { Text = name, FontSize = 9.5, Foreground = brush, FontWeight = FontWeights.SemiBold };
                Canvas.SetLeft(tb, ox + x1 * (len + 5) - 3);
                Canvas.SetTop(tb, oy + y2 * (len + 5) - 6);
                _canvas.Children.Add(tb);
            }
            Axis(1, 0, 0, TriadXBrush, "X");
            Axis(0, 1, 0, TriadYBrush, "Y");
            Axis(0, 0, 1, TriadZBrush, "Z");
        }

        private void DrawCenteredMessage(string message, double w, double h)
        {
            var tb = new TextBlock { Text = message, FontSize = 12, Foreground = MutedBrush };
            tb.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Canvas.SetLeft(tb, (w - tb.DesiredSize.Width) * 0.5);
            Canvas.SetTop(tb, (h - tb.DesiredSize.Height) * 0.5);
            _canvas.Children.Add(tb);
        }

        private static void AddStructureOp(DslStructureBuildSpec s, Action<Pt3, Pt3, Brush, double, bool, int> addLine, Action<double, double, double, double, double, double, Brush, double, bool, int> addBox)
        {
            double ox = s.Origin?.X ?? 0, oy = s.Origin?.Y ?? 0, oz = s.Origin?.Z ?? 0;
            double span = s.Span, len = s.Length, h = s.Height, dz = s.EndPointOffsetZ ?? 0;
            switch (s.StructureType)
            {
                case ParametricStructureType.SteelColumn:
                    addLine(new Pt3(ox, oy, oz), new Pt3(ox, oy, oz + Math.Max(100, h)), PrimaryBrush, 2.4, false, 3);
                    break;
                case ParametricStructureType.LinearSteelMember:
                case ParametricStructureType.ArcSteelMember:
                case ParametricStructureType.SpiralSteelMember:
                    addLine(new Pt3(ox, oy, oz), new Pt3(ox + Math.Max(50, span > 0 ? span : len), oy, oz + dz), PrimaryBrush, 2.1, false, 3);
                    break;
                case ParametricStructureType.SteelPlate:
                    double px = Math.Max(20, span > 0 ? span : 200), py = Math.Max(20, len > 0 ? len : 200), pt = Math.Max(4, s.PlateThicknessMm > 0 ? s.PlateThicknessMm : 12);
                    addBox(ox - px * 0.5, oy - py * 0.5, oz, ox + px * 0.5, oy + py * 0.5, oz + pt, PlateBrush, 1.4, false, 1);
                    break;
                case ParametricStructureType.StraightStair:
                case ParametricStructureType.StairAssembly:
                case ParametricStructureType.SafetyCagedLadder:
                case ParametricStructureType.RoofAccessLadder:
                case ParametricStructureType.GantryAccessLadder500kV:
                case ParametricStructureType.SpiralStair:
                case ParametricStructureType.SlabSpiralStair:
                    double sRun = Math.Max(200, len > 0 ? len : span), sWid = Math.Max(200, span > 0 ? span : 900), sRise = Math.Max(200, h > 0 ? h : 2700);
                    addLine(new Pt3(ox, oy, oz), new Pt3(ox + sRun, oy, oz + sRise), PrimaryBrush, 2.2, false, 3);
                    addLine(new Pt3(ox, oy + sWid, oz), new Pt3(ox + sRun, oy + sWid, oz + sRise), PrimaryBrush, 2.2, false, 3);
                    int steps = Math.Max(3, Math.Min(12, (int)Math.Round(sRise / 250.0)));
                    for (int i = 1; i < steps; i++)
                    {
                        double t = (double)i / steps;
                        addLine(new Pt3(ox + sRun * t, oy, oz + sRise * t), new Pt3(ox + sRun * t, oy + sWid, oz + sRise * t), SubBlueBrush, 1.3, false, 2);
                    }
                    break;
                case ParametricStructureType.HandrailGuardrail:
                case ParametricStructureType.TankRoofHandrail:
                    double rLen = Math.Max(100, span > 0 ? span : len), rH = Math.Max(200, h > 0 ? h : 1100);
                    addLine(new Pt3(ox, oy, oz), new Pt3(ox, oy, oz + rH), SecondaryBrush, 1.5, false, 2);
                    addLine(new Pt3(ox + rLen, oy, oz), new Pt3(ox + rLen, oy, oz + rH), SecondaryBrush, 1.5, false, 2);
                    addLine(new Pt3(ox, oy, oz + rH), new Pt3(ox + rLen, oy, oz + rH), SubBlueBrush, 1.8, false, 2);
                    addLine(new Pt3(ox, oy, oz + rH * 0.5), new Pt3(ox + rLen, oy, oz + rH * 0.5), SubBlueBrush, 1.2, false, 2);
                    break;
                default:
                    addBox(ox, oy, oz, ox + Math.Max(100, span > 0 ? span : 1000), oy + Math.Max(100, len > 0 ? len : 1000), oz + Math.Max(100, h > 0 ? h : 1000), PrimaryBrush, 1.6, false, 2);
                    break;
            }
        }

        private static void AddExtrusionOp(CreateProfileExtrusionOp op, Action<Pt3, Pt3, Brush, double, bool, int> addLine, Action<double, double, double, double, double, double, Brush, double, bool, int> addBox)
        {
            var spec = op.Spec;
            if (spec?.Profile != null && spec.Profile.Count >= 3 && op.Origin?.Count >= 3 &&
                spec.AxisX?.Count >= 3 && spec.AxisY?.Count >= 3 && spec.Direction?.Count >= 3)
            {
                Pt3 Map(double u, double v, double w) => new Pt3(
                    op.Origin[0] + spec.AxisX[0] * u + spec.AxisY[0] * v + spec.Direction[0] * w,
                    op.Origin[1] + spec.AxisX[1] * u + spec.AxisY[1] * v + spec.Direction[1] * w,
                    op.Origin[2] + spec.AxisX[2] * u + spec.AxisY[2] * v + spec.Direction[2] * w);
                int n = spec.Profile.Count;
                for (int i = 0; i < n; i++)
                {
                    var a = spec.Profile[i]; var b = spec.Profile[(i + 1) % n];
                    if (a?.Count < 2 || b?.Count < 2) continue;
                    var a0 = Map(a[0], a[1], 0); var b0 = Map(b[0], b[1], 0);
                    var a1 = Map(a[0], a[1], spec.LengthMm); var b1 = Map(b[0], b[1], spec.LengthMm);
                    addLine(a0, b0, PlateBrush, 1.5, false, 2);
                    addLine(a1, b1, PlateBrush, 1.5, false, 2);
                    addLine(a0, a1, PlateBrush, 1.1, false, 1);
                }
                return;
            }
            if (op.Bounds != null) AddBounds(op.Bounds, PlateBrush, 1.5, addBox);
        }

        private static void AddRevolutionOp(CreateProfileRevolutionOp op, Action<Pt3, Pt3, Brush, double, bool, int> addLine, Action<double, double, double, double, double, double, Brush, double, bool, int> addBox)
        {
            var rev = op.Source?.ProfileRevolution;
            var ori = op.Source?.Placement?.Origin;
            if (rev == null || ori == null || ori.Count < 3 || rev.Axis == null || rev.Axis.Count < 3)
            {
                if (op.Bounds != null) AddBounds(op.Bounds, SubBlueBrush, 1.6, addBox);
                return;
            }
            double axLen = Math.Sqrt(rev.Axis[0] * rev.Axis[0] + rev.Axis[1] * rev.Axis[1] + rev.Axis[2] * rev.Axis[2]);
            if (axLen < 1e-6) return;
            Pt3 axis = new Pt3(rev.Axis[0] / axLen, rev.Axis[1] / axLen, rev.Axis[2] / axLen);
            BuildOrthoBasis(axis, out Pt3 u, out Pt3 v);
            Pt3 o = new Pt3(ori[0], ori[1], ori[2]);

            double rBase = rev.RadiusMm;
            double rOut = rBase;
            double z0 = 0, z1 = 100;
            if (rev.Profile != null && rev.Profile.Count > 0)
            {
                rOut = rev.Profile.Max(pt => rBase + pt[0]);
                z0 = rev.Profile.Min(pt => pt[1]);
                z1 = rev.Profile.Max(pt => pt[1]);
            }
            double sweep = (rev.SweepDeg > 0 && rev.SweepDeg <= 360.0 ? rev.SweepDeg : 360.0) * Math.PI / 180.0;
            int segs = 20;
            AddRing(o, axis, u, v, rOut, z0, sweep, segs, PrimaryBrush, 1.6, addLine);
            if (Math.Abs(z1 - z0) > 1e-3)
            {
                AddRing(o, axis, u, v, rOut, z1, sweep, segs, PrimaryBrush, 1.6, addLine);
                for (int k = 0; k < 6; k++)
                {
                    double ang = sweep * k / 6.0;
                    Pt3 a = RingPt(o, axis, u, v, rOut, z0, ang);
                    Pt3 b = RingPt(o, axis, u, v, rOut, z1, ang);
                    addLine(a, b, SubBlueBrush, 1.1, false, 1);
                }
            }
        }

        private static void AddEllipsoidalHeadOp(CreateEllipsoidalHeadOp op, Action<Pt3, Pt3, Brush, double, bool, int> addLine, Action<double, double, double, double, double, double, Brush, double, bool, int> addBox)
        {
            var s = op.Source?.EllipsoidalHead;
            var ori = op.Source?.Placement?.Origin;
            if (s == null || ori == null || ori.Count < 3 || s.Axis == null || s.Axis.Count < 3)
            {
                if (op.Bounds != null) AddBounds(op.Bounds, SubBlueBrush, 1.6, addBox);
                return;
            }
            double axLen = Math.Sqrt(s.Axis[0] * s.Axis[0] + s.Axis[1] * s.Axis[1] + s.Axis[2] * s.Axis[2]);
            if (axLen < 1e-6) return;
            Pt3 axis = new Pt3(s.Axis[0] / axLen, s.Axis[1] / axLen, s.Axis[2] / axLen);
            BuildOrthoBasis(axis, out Pt3 u, out Pt3 v);
            Pt3 o = new Pt3(ori[0], ori[1], ori[2]);
            double r = s.OuterDiameterMm * 0.5;
            double h = s.RiseMm;
            AddRing(o, axis, u, v, r, 0, Math.PI * 2.0, 20, PrimaryBrush, 1.6, addLine);
            for (int k = 0; k < 4; k++)
            {
                double ang = Math.PI * 0.5 * k;
                Pt3 prev = RingPt(o, axis, u, v, r, 0, ang);
                for (int i = 1; i <= 8; i++)
                {
                    double t = Math.PI * 0.5 * i / 8.0;
                    Pt3 cur = RingPt(o, axis, u, v, r * Math.Cos(t), h * Math.Sin(t), ang);
                    addLine(prev, cur, SubBlueBrush, 1.2, false, 2);
                    prev = cur;
                }
            }
        }

        private static void AddSphericalCapOp(CreateSphericalCapOp op, Action<Pt3, Pt3, Brush, double, bool, int> addLine, Action<double, double, double, double, double, double, Brush, double, bool, int> addBox)
        {
            if (op.Source?.SphericalCap == null || op.Source.Placement?.Origin?.Count < 3)
            {
                if (op.Bounds != null) AddBounds(op.Bounds, SubBlueBrush, 1.6, addBox);
                return;
            }
            var s = op.Source.SphericalCap;
            var ori = op.Source.Placement.Origin;
            Pt3 o = new Pt3(ori[0], ori[1], ori[2]);
            Pt3 axis = new Pt3(0, 0, 1);
            BuildOrthoBasis(axis, out Pt3 u, out Pt3 v);
            double r = s.BaseDiameterMm * 0.5;
            double h = s.RiseMm;
            AddRing(o, axis, u, v, r, 0, Math.PI * 2.0, 20, PrimaryBrush, 1.6, addLine);
            for (int k = 0; k < 4; k++)
            {
                double ang = Math.PI * 0.5 * k;
                Pt3 prev = RingPt(o, axis, u, v, r, 0, ang);
                for (int i = 1; i <= 6; i++)
                {
                    double t = Math.PI * 0.5 * i / 6.0;
                    Pt3 cur = RingPt(o, axis, u, v, r * Math.Cos(t), h * Math.Sin(t), ang);
                    addLine(prev, cur, SubBlueBrush, 1.2, false, 2);
                    prev = cur;
                }
            }
        }

        private static void AddSphericalJointOp(CreateSphericalJointOp op, Action<Pt3, Pt3, Brush, double, bool, int> addLine, Action<double, double, double, double, double, double, Brush, double, bool, int> addBox)
        {
            if (op.Source?.SphericalJoint == null || op.Source.Placement?.Origin?.Count < 3)
            {
                if (op.Bounds != null) AddBounds(op.Bounds, PrimaryBrush, 1.6, addBox);
                return;
            }
            var oArr = op.Source.Placement.Origin;
            Pt3 o = new Pt3(oArr[0], oArr[1], oArr[2]);
            double r = op.Source.SphericalJoint.OuterDiameterMm * 0.5;
            AddRing(o, new Pt3(0, 0, 1), new Pt3(1, 0, 0), new Pt3(0, 1, 0), r, 0, Math.PI * 2.0, 16, PrimaryBrush, 1.5, addLine);
            AddRing(o, new Pt3(1, 0, 0), new Pt3(0, 1, 0), new Pt3(0, 0, 1), r, 0, Math.PI * 2.0, 16, SubBlueBrush, 1.1, addLine);
            AddRing(o, new Pt3(0, 1, 0), new Pt3(1, 0, 0), new Pt3(0, 0, 1), r, 0, Math.PI * 2.0, 16, SubBlueBrush, 1.1, addLine);
        }

        private static void AddCircularTubePathOp(CreateCircularTubePathOp op, Action<Pt3, Pt3, Brush, double, bool, int> addLine)
        {
            var tp = op.Source.CircularTubePath;
            var ori = op.Source.Placement?.Origin;
            if (ori == null || ori.Count < 3) return;
            if (tp.HelixRadiusMm.HasValue && tp.HelixRadiusMm.Value > 0 && tp.HelixSweepDeg.HasValue)
            {
                double r = tp.HelixRadiusMm.Value;
                double rise = tp.HelixRiseMm ?? 0;
                double sweep = tp.HelixSweepDeg.Value * Math.PI / 180.0;
                int segs = 24;
                Pt3 prev = new Pt3(ori[0] + r, ori[1], ori[2]);
                for (int i = 1; i <= segs; i++)
                {
                    double t = (double)i / segs;
                    Pt3 cur = new Pt3(ori[0] + r * Math.Cos(sweep * t), ori[1] + r * Math.Sin(sweep * t), ori[2] + rise * t);
                    addLine(prev, cur, SecondaryBrush, 1.6, false, 2);
                    prev = cur;
                }
            }
        }

        private static void BuildOrthoBasis(Pt3 axis, out Pt3 u, out Pt3 v)
        {
            Pt3 refV = Math.Abs(axis.Z) < 0.9 ? new Pt3(0, 0, 1) : new Pt3(1, 0, 0);
            u = new Pt3(axis.Y * refV.Z - axis.Z * refV.Y, axis.Z * refV.X - axis.X * refV.Z, axis.X * refV.Y - axis.Y * refV.X);
            double ul = Math.Sqrt(u.X * u.X + u.Y * u.Y + u.Z * u.Z);
            u = new Pt3(u.X / ul, u.Y / ul, u.Z / ul);
            v = new Pt3(axis.Y * u.Z - axis.Z * u.Y, axis.Z * u.X - axis.X * u.Z, axis.X * u.Y - axis.Y * u.X);
        }

        private static Pt3 RingPt(Pt3 o, Pt3 axis, Pt3 u, Pt3 v, double r, double axial, double ang)
        {
            double ca = Math.Cos(ang), sa = Math.Sin(ang);
            return new Pt3(
                o.X + axis.X * axial + (u.X * ca + v.X * sa) * r,
                o.Y + axis.Y * axial + (u.Y * ca + v.Y * sa) * r,
                o.Z + axis.Z * axial + (u.Z * ca + v.Z * sa) * r);
        }

        private static void AddRing(Pt3 o, Pt3 axis, Pt3 u, Pt3 v, double r, double axial, double sweep, int segs, Brush brush, double thick, Action<Pt3, Pt3, Brush, double, bool, int> addLine)
        {
            Pt3 prev = RingPt(o, axis, u, v, r, axial, 0);
            for (int i = 1; i <= segs; i++)
            {
                Pt3 cur = RingPt(o, axis, u, v, r, axial, sweep * i / segs);
                addLine(prev, cur, brush, thick, false, 2);
                prev = cur;
            }
        }

        private static void AddBounds(double[][] bounds, Brush stroke, double thickness, Action<double, double, double, double, double, double, Brush, double, bool, int> addBox)
        {
            if (bounds == null || bounds.Length < 2 || bounds[0]?.Length < 3 || bounds[1]?.Length < 3) return;
            addBox(bounds[0][0], bounds[0][1], bounds[0][2], bounds[1][0], bounds[1][1], bounds[1][2], stroke, thickness, false, 1);
        }
    }
}

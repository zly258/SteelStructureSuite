using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Services.Dsl;

namespace SteelStructureSuite.Views.Controls
{
    /// <summary>
    /// DSL 参数化总成自动轴测示意图控件：
    /// 直接从编译后的 <see cref="ModelingExecutionPlan"/> 提取真实三维构件骨架与包围盒，
    /// 并叠加参数填写尺寸标注（与内置 <see cref="StructureSchematicControl"/> 保持统一视觉风格）。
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
        private ModelingExecutionPlan _lastPlan;
        private IReadOnlyList<DimLabel> _lastDims;
        private string _lastTitle;

        private static readonly Brush BgBrush = Freeze(new SolidColorBrush(Color.FromRgb(248, 250, 252)));
        private static readonly Brush BorderLineBrush = Freeze(new SolidColorBrush(Color.FromRgb(203, 213, 225)));
        private static readonly Brush RefLineBrush = Freeze(new SolidColorBrush(Color.FromRgb(148, 163, 184)));
        private static readonly Brush PrimaryBrush = Freeze(new SolidColorBrush(Color.FromRgb(15, 108, 189)));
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
        private static readonly Brush LabelBgBrush = Freeze(new SolidColorBrush(Color.FromArgb(228, 255, 251, 235)));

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

            _canvas = new Canvas
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch
            };
            Child = _canvas;
            SizeChanged += (_, __) => Redraw();
        }

        public void RenderPlan(ModelingExecutionPlan plan, IReadOnlyList<DimLabel> dims = null, string title = null)
        {
            _lastPlan = plan;
            _lastDims = dims;
            _lastTitle = title;
            Redraw();
        }

        private void Redraw()
        {
            _canvas.Children.Clear();
            double w = ActualWidth > 0 ? ActualWidth : _canvas.ActualWidth;
            double h = ActualHeight > 0 ? ActualHeight : _canvas.ActualHeight;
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

            void AddLine(Pt3 a, Pt3 b, Brush stroke, double thickness = 2.0, bool dashed = false, int layer = 2)
            {
                Expand(a);
                Expand(b);
                segs.Add(new Seg3 { A = a, B = b, Stroke = stroke, Thickness = thickness, Dashed = dashed, Layer = layer });
            }

            void AddBox(double x0, double y0, double z0, double x1, double y1, double z1,
                Brush stroke, double thickness = 1.6, bool dashed = false, int layer = 1)
            {
                var p000 = new Pt3(x0, y0, z0);
                var p100 = new Pt3(x1, y0, z0);
                var p110 = new Pt3(x1, y1, z0);
                var p010 = new Pt3(x0, y1, z0);
                var p001 = new Pt3(x0, y0, z1);
                var p101 = new Pt3(x1, y0, z1);
                var p111 = new Pt3(x1, y1, z1);
                var p011 = new Pt3(x0, y1, z1);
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
                else if (op is CreateProfileRevolutionOp rop && rop.Bounds != null)
                {
                    memberCount++;
                    AddBounds(rop.Bounds, SubBlueBrush, 1.8, AddBox);
                }
                else if (op is CreateEllipsoidalHeadOp hop && hop.Bounds != null)
                {
                    memberCount++;
                    AddBounds(hop.Bounds, SubBlueBrush, 1.8, AddBox);
                }
                else if (op is CreateSphericalJointOp jop && jop.Bounds != null)
                {
                    memberCount++;
                    AddBounds(jop.Bounds, PrimaryBrush, 2.0, AddBox);
                }
                else if (op is CreateConnectionOp cop && cop.Origin != null)
                {
                    double x = cop.Origin.X, y = cop.Origin.Y, z = cop.Origin.Z;
                    double r = 80;
                    AddBox(x - r, y - r, z - r, x + r, y + r, z + r, DimLineBrush, 1.5, false, 3);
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

            // 投影包围盒（含尺寸标注外扩余量）
            double dimOff = diag * 0.14;
            Point ProjectRaw(Pt3 p)
            {
                double rx = p.X - cx, ry = p.Y - cy, rz = p.Z - cz;
                double ix = (rx - ry) * 0.8660254;
                double iy = (rx + ry) * 0.5 - rz;
                return new Point(ix, iy);
            }

            var boundsPts = new List<Pt3>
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

            double padLeft = 28, padRight = 28, padTop = 34, padBottom = 38;
            double availW = Math.Max(40, w - padLeft - padRight);
            double availH = Math.Max(40, h - padTop - padBottom);
            double spanX = Math.Max(1.0, pMaxX - pMinX);
            double spanY = Math.Max(1.0, pMaxY - pMinY);
            double scale = Math.Min(availW / spanX, availH / spanY);
            double pMidX = (pMinX + pMaxX) * 0.5;
            double pMidY = (pMinY + pMaxY) * 0.5;
            double offX = padLeft + availW * 0.5;
            double offY = padTop + availH * 0.5;

            Point Proj(Pt3 p)
            {
                var raw = ProjectRaw(p);
                return new Point(offX + (raw.X - pMidX) * scale, offY + (raw.Y - pMidY) * scale);
            }

            // 地面参考包围框
            AddBoxLine(new Pt3(minX, minY, minZ), new Pt3(maxX, minY, minZ));
            AddBoxLine(new Pt3(maxX, minY, minZ), new Pt3(maxX, maxY, minZ));
            AddBoxLine(new Pt3(maxX, maxY, minZ), new Pt3(minX, maxY, minZ));
            AddBoxLine(new Pt3(minX, maxY, minZ), new Pt3(minX, minY, minZ));

            void AddBoxLine(Pt3 a, Pt3 b)
            {
                var pa = Proj(a);
                var pb = Proj(b);
                _canvas.Children.Add(new Line
                {
                    X1 = pa.X, Y1 = pa.Y, X2 = pb.X, Y2 = pb.Y,
                    Stroke = RefLineBrush, StrokeThickness = 1.0,
                    StrokeDashArray = new DoubleCollection { 4, 3 }
                });
            }

            // 绘制全部三维线段（分层：参考 -> 钢板 -> 次构件 -> 主构件）
            foreach (var s in segs.OrderBy(x => x.Layer))
            {
                var pa = Proj(s.A);
                var pb = Proj(s.B);
                var line = new Line
                {
                    X1 = pa.X, Y1 = pa.Y, X2 = pb.X, Y2 = pb.Y,
                    Stroke = s.Stroke,
                    StrokeThickness = s.Thickness,
                    StrokeStartLineCap = PenLineCap.Round,
                    StrokeEndLineCap = PenLineCap.Round
                };
                if (s.Dashed) line.StrokeDashArray = new DoubleCollection { 4, 3 };
                _canvas.Children.Add(line);
            }

            // 自动标注包围盒与对应参数名称
            string labelX = BuildAxisLabel("X", "跨/长", dx, _lastDims);
            string labelY = BuildAxisLabel("Y", "宽/深", dy, _lastDims);
            string labelZ = BuildAxisLabel("Z", "高", dz, _lastDims);

            if (dx >= 10)
            {
                DrawDim(Proj(new Pt3(minX, minY, minZ)), Proj(new Pt3(maxX, minY, minZ)),
                    Proj(new Pt3(minX, minY - dimOff * 0.72, minZ)), Proj(new Pt3(maxX, minY - dimOff * 0.72, minZ)), labelX);
            }
            if (dy >= 10)
            {
                DrawDim(Proj(new Pt3(maxX, minY, minZ)), Proj(new Pt3(maxX, maxY, minZ)),
                    Proj(new Pt3(maxX + dimOff * 0.72, minY, minZ)), Proj(new Pt3(maxX + dimOff * 0.72, maxY, minZ)), labelY);
            }
            if (dz >= 10)
            {
                DrawDim(Proj(new Pt3(maxX, maxY, minZ)), Proj(new Pt3(maxX, maxY, maxZ)),
                    Proj(new Pt3(maxX + dimOff * 0.72, maxY + dimOff * 0.3, minZ)),
                    Proj(new Pt3(maxX + dimOff * 0.72, maxY + dimOff * 0.3, maxZ)), labelZ);
            }

            // 标题与总体尺寸摘要
            string header = string.IsNullOrWhiteSpace(_lastTitle) ? "DSL 自动示意（轴测）" : _lastTitle;
            var tbTitle = new TextBlock
            {
                Text = header,
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = TitleBrush,
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxWidth = Math.Max(80, w - 120)
            };
            Canvas.SetLeft(tbTitle, 10);
            Canvas.SetTop(tbTitle, 7);
            _canvas.Children.Add(tbTitle);

            var tbMeta = new TextBlock
            {
                Text = $"{memberCount} 构件 | {dx:0}×{dy:0}×{dz:0} mm",
                FontSize = 10.5,
                Foreground = MutedBrush
            };
            tbMeta.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Canvas.SetLeft(tbMeta, Math.Max(10, w - tbMeta.DesiredSize.Width - 10));
            Canvas.SetTop(tbMeta, 8);
            _canvas.Children.Add(tbMeta);

            DrawTriad(28, h - 24);
        }

        private static string BuildAxisLabel(string axis, string fallbackName, double actualMm, IReadOnlyList<DimLabel> dims)
        {
            var matched = dims?.Where(d => string.Equals(d.AxisHint, axis, StringComparison.OrdinalIgnoreCase)).Take(2).ToList();
            if (matched != null && matched.Count > 0)
            {
                string first = $"{matched[0].Label} {matched[0].ValueText}";
                return first;
            }
            return $"{fallbackName} {actualMm:0}";
        }

        private void DrawDim(Point a, Point b, Point da, Point db, string text)
        {
            _canvas.Children.Add(new Line { X1 = a.X, Y1 = a.Y, X2 = da.X, Y2 = da.Y, Stroke = DimLineBrush, StrokeThickness = 0.85, StrokeDashArray = new DoubleCollection { 2, 2 } });
            _canvas.Children.Add(new Line { X1 = b.X, Y1 = b.Y, X2 = db.X, Y2 = db.Y, Stroke = DimLineBrush, StrokeThickness = 0.85, StrokeDashArray = new DoubleCollection { 2, 2 } });
            _canvas.Children.Add(new Line { X1 = da.X, Y1 = da.Y, X2 = db.X, Y2 = db.Y, Stroke = DimLineBrush, StrokeThickness = 1.25 });

            double len = Math.Sqrt((db.X - da.X) * (db.X - da.X) + (db.Y - da.Y) * (db.Y - da.Y));
            if (len > 1)
            {
                double nx = -(db.Y - da.Y) / len * 3.5;
                double ny = (db.X - da.X) / len * 3.5;
                _canvas.Children.Add(new Line { X1 = da.X - nx, Y1 = da.Y - ny, X2 = da.X + nx, Y2 = da.Y + ny, Stroke = DimLineBrush, StrokeThickness = 1.25 });
                _canvas.Children.Add(new Line { X1 = db.X - nx, Y1 = db.Y - ny, X2 = db.X + nx, Y2 = db.Y + ny, Stroke = DimLineBrush, StrokeThickness = 1.25 });
            }

            var border = new Border
            {
                Background = LabelBgBrush,
                BorderThickness = new Thickness(0),
                Padding = new Thickness(3, 0, 3, 0),
                Child = new TextBlock
                {
                    Text = text,
                    FontSize = 10.5,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = DimTextBrush
                }
            };
            border.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            double mx = (da.X + db.X) * 0.5 - border.DesiredSize.Width * 0.5;
            double my = (da.Y + db.Y) * 0.5 - border.DesiredSize.Height * 0.5;
            Canvas.SetLeft(border, mx);
            Canvas.SetTop(border, my);
            _canvas.Children.Add(border);
        }

        private void DrawTriad(double ox, double oy)
        {
            const double len = 18;
            void Axis(double dx, double dy, Brush brush, string name)
            {
                _canvas.Children.Add(new Line { X1 = ox, Y1 = oy, X2 = ox + dx, Y2 = oy + dy, Stroke = brush, StrokeThickness = 1.5 });
                var tb = new TextBlock { Text = name, FontSize = 9.5, Foreground = brush, FontWeight = FontWeights.SemiBold };
                Canvas.SetLeft(tb, ox + dx * 1.15 - 3);
                Canvas.SetTop(tb, oy + dy * 1.15 - 6);
                _canvas.Children.Add(tb);
            }
            Axis(len * 0.866, len * 0.5, TriadXBrush, "X");
            Axis(-len * 0.866, len * 0.5, TriadYBrush, "Y");
            Axis(0, -len, TriadZBrush, "Z");
        }

        private void DrawCenteredMessage(string message, double w, double h)
        {
            var tb = new TextBlock { Text = message, FontSize = 12, Foreground = MutedBrush };
            tb.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Canvas.SetLeft(tb, (w - tb.DesiredSize.Width) * 0.5);
            Canvas.SetTop(tb, (h - tb.DesiredSize.Height) * 0.5);
            _canvas.Children.Add(tb);
        }

        private static void AddStructureOp(
            DslStructureBuildSpec s,
            Action<Pt3, Pt3, Brush, double, bool, int> addLine,
            Action<double, double, double, double, double, double, Brush, double, bool, int> addBox)
        {
            double ox = s.Origin?.X ?? 0;
            double oy = s.Origin?.Y ?? 0;
            double oz = s.Origin?.Z ?? 0;
            double span = s.Span;
            double len = s.Length;
            double h = s.Height;
            double dz = s.EndPointOffsetZ ?? 0;

            switch (s.StructureType)
            {
                case ParametricStructureType.SteelColumn:
                    addLine(new Pt3(ox, oy, oz), new Pt3(ox, oy, oz + Math.Max(100, h)), PrimaryBrush, 2.6, false, 3);
                    break;

                case ParametricStructureType.LinearSteelMember:
                case ParametricStructureType.ArcSteelMember:
                case ParametricStructureType.SpiralSteelMember:
                    double bLen = Math.Max(50, span > 0 ? span : len);
                    addLine(new Pt3(ox, oy, oz), new Pt3(ox + bLen, oy, oz + dz), PrimaryBrush, 2.2, false, 3);
                    break;

                case ParametricStructureType.SteelPlate:
                    double px = Math.Max(20, span > 0 ? span : 200);
                    double py = Math.Max(20, len > 0 ? len : 200);
                    double pt = Math.Max(4, s.PlateThicknessMm > 0 ? s.PlateThicknessMm : 12);
                    addBox(ox - px * 0.5, oy - py * 0.5, oz, ox + px * 0.5, oy + py * 0.5, oz + pt, PlateBrush, 1.5, false, 1);
                    break;

                case ParametricStructureType.StraightStair:
                case ParametricStructureType.StairAssembly:
                case ParametricStructureType.SafetyCagedLadder:
                case ParametricStructureType.RoofAccessLadder:
                case ParametricStructureType.GantryAccessLadder500kV:
                case ParametricStructureType.SpiralStair:
                case ParametricStructureType.SlabSpiralStair:
                    double sRun = Math.Max(200, len > 0 ? len : span);
                    double sWid = Math.Max(200, span > 0 ? span : 900);
                    double sRise = Math.Max(200, h > 0 ? h : 2700);
                    addLine(new Pt3(ox, oy, oz), new Pt3(ox + sRun, oy, oz + sRise), PrimaryBrush, 2.4, false, 3);
                    addLine(new Pt3(ox, oy + sWid, oz), new Pt3(ox + sRun, oy + sWid, oz + sRise), PrimaryBrush, 2.4, false, 3);
                    int steps = Math.Max(3, Math.Min(12, (int)Math.Round(sRise / 250.0)));
                    for (int i = 1; i < steps; i++)
                    {
                        double t = (double)i / steps;
                        double tx = ox + sRun * t;
                        double tz = oz + sRise * t;
                        addLine(new Pt3(tx, oy, tz), new Pt3(tx, oy + sWid, tz), SubBlueBrush, 1.4, false, 2);
                    }
                    break;

                case ParametricStructureType.HandrailGuardrail:
                case ParametricStructureType.TankRoofHandrail:
                    double rLen = Math.Max(100, span > 0 ? span : len);
                    double rH = Math.Max(200, h > 0 ? h : 1100);
                    addLine(new Pt3(ox, oy, oz), new Pt3(ox, oy, oz + rH), SecondaryBrush, 1.6, false, 2);
                    addLine(new Pt3(ox + rLen, oy, oz), new Pt3(ox + rLen, oy, oz + rH), SecondaryBrush, 1.6, false, 2);
                    addLine(new Pt3(ox, oy, oz + rH), new Pt3(ox + rLen, oy, oz + rH), SubBlueBrush, 2.0, false, 2);
                    addLine(new Pt3(ox, oy, oz + rH * 0.5), new Pt3(ox + rLen, oy, oz + rH * 0.5), SubBlueBrush, 1.3, false, 2);
                    break;

                default:
                    double bx = Math.Max(100, span > 0 ? span : 1000);
                    double by = Math.Max(100, len > 0 ? len : 1000);
                    double bz = Math.Max(100, h > 0 ? h : 1000);
                    addBox(ox, oy, oz, ox + bx, oy + by, oz + bz, PrimaryBrush, 1.8, false, 2);
                    break;
            }
        }

        private static void AddExtrusionOp(
            CreateProfileExtrusionOp op,
            Action<Pt3, Pt3, Brush, double, bool, int> addLine,
            Action<double, double, double, double, double, double, Brush, double, bool, int> addBox)
        {
            var spec = op.Spec;
            if (spec?.Profile != null && spec.Profile.Count >= 3 &&
                op.Origin != null && op.Origin.Count >= 3 &&
                spec.AxisX != null && spec.AxisX.Count >= 3 &&
                spec.AxisY != null && spec.AxisY.Count >= 3 &&
                spec.Direction != null && spec.Direction.Count >= 3)
            {
                Pt3 Map(double u, double v, double w) => new Pt3(
                    op.Origin[0] + spec.AxisX[0] * u + spec.AxisY[0] * v + spec.Direction[0] * w,
                    op.Origin[1] + spec.AxisX[1] * u + spec.AxisY[1] * v + spec.Direction[1] * w,
                    op.Origin[2] + spec.AxisX[2] * u + spec.AxisY[2] * v + spec.Direction[2] * w);

                int n = spec.Profile.Count;
                for (int i = 0; i < n; i++)
                {
                    var a = spec.Profile[i];
                    var b = spec.Profile[(i + 1) % n];
                    if (a == null || b == null || a.Count < 2 || b.Count < 2) continue;
                    var a0 = Map(a[0], a[1], 0);
                    var b0 = Map(b[0], b[1], 0);
                    var a1 = Map(a[0], a[1], spec.LengthMm);
                    var b1 = Map(b[0], b[1], spec.LengthMm);
                    addLine(a0, b0, PlateBrush, 1.6, false, 2);
                    addLine(a1, b1, PlateBrush, 1.6, false, 2);
                    addLine(a0, a1, PlateBrush, 1.2, false, 1);
                }
                return;
            }
            if (op.Bounds != null) AddBounds(op.Bounds, PlateBrush, 1.6, addBox);
        }

        private static void AddBounds(
            double[][] bounds,
            Brush stroke,
            double thickness,
            Action<double, double, double, double, double, double, Brush, double, bool, int> addBox)
        {
            if (bounds == null || bounds.Length < 2 || bounds[0] == null || bounds[1] == null) return;
            if (bounds[0].Length < 3 || bounds[1].Length < 3) return;
            addBox(bounds[0][0], bounds[0][1], bounds[0][2], bounds[1][0], bounds[1][1], bounds[1][2], stroke, thickness, false, 1);
        }
    }
}

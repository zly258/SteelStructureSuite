using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using SteelStructureSuite.Domain.Models;

namespace SteelStructureSuite.Views.Controls
{
    /// <summary>
    /// 轴网动态示意图：二维按平面投影绘制，三维按工程轴测投影绘制，
    /// 随参数即时重绘，并在画布内自适应缩放居中。
    /// </summary>
    public class AxisGridSchematicControl : Border
    {
        private readonly Canvas _canvas;
        private AxisGridParams _lastParams;
        private string _message;

        private static readonly Brush BgBrush = new SolidColorBrush(Color.FromRgb(248, 250, 252));
        private static readonly Brush BorderLineBrush = new SolidColorBrush(Color.FromRgb(203, 213, 225));
        private static readonly Brush AxisLineBrush = new SolidColorBrush(Color.FromRgb(71, 85, 105));
        private static readonly Brush PlanLineBrush = new SolidColorBrush(Color.FromRgb(148, 163, 184));
        // 统一单一强调色 #2F6F9F 与系统灰阶
        private static readonly Brush VerticalLineBrush = new SolidColorBrush(Color.FromRgb(47, 111, 159));
        private static readonly Brush BubbleStrokeBrush = new SolidColorBrush(Color.FromRgb(51, 65, 85));
        private static readonly Brush BubbleFillBrush = new SolidColorBrush(Color.FromRgb(255, 255, 255));
        private static readonly Brush TextBrush = new SolidColorBrush(Color.FromRgb(30, 41, 59));
        private static readonly Brush MutedTextBrush = new SolidColorBrush(Color.FromRgb(100, 116, 139));
        private static readonly Brush LeaderBrush = new SolidColorBrush(Color.FromRgb(47, 111, 159));
        private static readonly Brush LeaderTextBrush = new SolidColorBrush(Color.FromRgb(47, 111, 159));

        static AxisGridSchematicControl()
        {
            foreach (var b in new[]
            {
                BgBrush, BorderLineBrush, AxisLineBrush, PlanLineBrush, VerticalLineBrush,
                BubbleStrokeBrush, BubbleFillBrush, TextBrush, MutedTextBrush,
                LeaderBrush, LeaderTextBrush
            })
            {
                if (b.CanFreeze) b.Freeze();
            }
        }

        public AxisGridSchematicControl()
        {
            HorizontalAlignment = HorizontalAlignment.Stretch;
            VerticalAlignment = VerticalAlignment.Stretch;
            MinHeight = 240;
            Background = BgBrush;
            BorderBrush = BorderLineBrush;
            BorderThickness = new Thickness(1);
            CornerRadius = new CornerRadius(3);
            Margin = new Thickness(0);
            ClipToBounds = true;

            _canvas = new Canvas
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch
            };
            Child = _canvas;

            SizeChanged += (_, __) => Draw();
        }

        /// <summary>按当前参数重绘示意图。</summary>
        public void RenderAxisGrid(AxisGridParams parameters)
        {
            _lastParams = parameters;
            _message = null;
            Draw();
        }

        /// <summary>参数不完整时显示提示文字。</summary>
        public void ShowMessage(string message)
        {
            _lastParams = null;
            _message = message ?? string.Empty;
            Draw();
        }

        private void Draw()
        {
            if (_canvas == null) return;
            _canvas.Children.Clear();

            double w = _canvas.ActualWidth > 40 ? _canvas.ActualWidth : ActualWidth;
            double h = _canvas.ActualHeight > 40 ? _canvas.ActualHeight : ActualHeight;
            if (w < 60 || h < 60) return;

            if (_lastParams == null)
            {
                DrawMessage(w, h, _message);
                return;
            }

            AxisGridGeometry geometry;
            try
            {
                geometry = AxisGridPlanner.Build(_lastParams);
            }
            catch (Exception ex)
            {
                DrawMessage(w, h, "轴网示意绘制失败：" + ex.Message);
                return;
            }

            bool is3D = _lastParams.Mode == AxisGridMode.ThreeDimensional;

            double minU = double.PositiveInfinity, maxU = double.NegativeInfinity;
            double minV = double.PositiveInfinity, maxV = double.NegativeInfinity;

            void Include(double x, double y, double z)
            {
                Point q = Project(x, y, z, is3D);
                if (q.X < minU) minU = q.X;
                if (q.X > maxU) maxU = q.X;
                if (q.Y < minV) minV = q.Y;
                if (q.Y > maxV) maxV = q.Y;
            }

            foreach (AxisGridSegment s in geometry.Segments)
            {
                Include(s.Start.X, s.Start.Y, s.Start.Z);
                Include(s.End.X, s.End.Y, s.End.Z);
            }
            foreach (AxisGridBubble b in geometry.Bubbles)
            {
                Include(b.Center.X - b.Radius, b.Center.Y - b.Radius, b.Center.Z);
                Include(b.Center.X + b.Radius, b.Center.Y + b.Radius, b.Center.Z);
            }
            foreach (AxisGridLevelLabel l in geometry.LevelLabels)
            {
                Include(l.Position.X, l.Position.Y, l.Position.Z);
                if (l.HasLeader) Include(l.LeaderStart.X, l.LeaderStart.Y, l.LeaderStart.Z);
            }

            if (double.IsInfinity(minU) || double.IsInfinity(minV))
            {
                DrawMessage(w, h, "暂无可绘制的轴网数据。");
                return;
            }

            double padL = 44, padR = 56, padT = 34, padB = 46;
            double availW = Math.Max(60, w - padL - padR);
            double availH = Math.Max(60, h - padT - padB);
            double spanU = Math.Max(1e-6, maxU - minU);
            double spanV = Math.Max(1e-6, maxV - minV);
            double scale = Math.Min(availW / spanU, availH / spanV);

            double midU = (minU + maxU) * 0.5;
            double midV = (minV + maxV) * 0.5;
            double cx = padL + availW * 0.5;
            double cy = padT + availH * 0.5;

            Point ToCanvas(double x, double y, double z)
            {
                Point q = Project(x, y, z, is3D);
                return new Point(cx + (q.X - midU) * scale, cy + (q.Y - midV) * scale);
            }

            // 1. 轴线：三维分层轴线用浅灰，竖向贯通轴线用蓝色，二维轴线用深灰。
            foreach (AxisGridSegment s in geometry.Segments)
            {
                bool vertical = Math.Abs(s.Start.X - s.End.X) < 1e-6 && Math.Abs(s.Start.Y - s.End.Y) < 1e-6;
                Brush stroke = !is3D ? AxisLineBrush : (vertical ? VerticalLineBrush : PlanLineBrush);
                double thickness = !is3D ? 1.25 : (vertical ? 0.9 : 0.85);

                Point p1 = ToCanvas(s.Start.X, s.Start.Y, s.Start.Z);
                Point p2 = ToCanvas(s.End.X, s.End.Y, s.End.Z);
                _canvas.Children.Add(new Line
                {
                    X1 = p1.X,
                    Y1 = p1.Y,
                    X2 = p2.X,
                    Y2 = p2.Y,
                    Stroke = stroke,
                    StrokeThickness = thickness,
                    SnapsToDevicePixels = true
                });
            }

            // 2. 轴号气泡与轴号文字
            foreach (AxisGridBubble bubble in geometry.Bubbles)
            {
                Point c = ToCanvas(bubble.Center.X, bubble.Center.Y, bubble.Center.Z);
                double rPx = Math.Max(9, bubble.Radius * scale);

                var ellipse = new Ellipse
                {
                    Width = rPx * 2,
                    Height = rPx * 2,
                    Stroke = BubbleStrokeBrush,
                    StrokeThickness = 1.1,
                    Fill = BubbleFillBrush
                };
                Canvas.SetLeft(ellipse, c.X - rPx);
                Canvas.SetTop(ellipse, c.Y - rPx);
                _canvas.Children.Add(ellipse);

                double fontSize = Math.Min(14, Math.Max(8, rPx * 0.85));
                TextBlock text = CreateText(bubble.Text, TextBrush, fontSize);
                text.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                Canvas.SetLeft(text, c.X - text.DesiredSize.Width * 0.5);
                Canvas.SetTop(text, c.Y - text.DesiredSize.Height * 0.5);
                _canvas.Children.Add(text);
            }

            // 3. 三维标高文字：引线 + 短横线 + 文字
            foreach (AxisGridLevelLabel label in geometry.LevelLabels)
            {
                Point p = ToCanvas(label.Position.X, label.Position.Y, label.Position.Z);
                if (label.HasLeader)
                {
                    Point start = ToCanvas(label.LeaderStart.X, label.LeaderStart.Y, label.LeaderStart.Z);
                    _canvas.Children.Add(new Line
                    {
                        X1 = start.X,
                        Y1 = start.Y,
                        X2 = p.X,
                        Y2 = p.Y,
                        Stroke = LeaderBrush,
                        StrokeThickness = 1.0,
                        SnapsToDevicePixels = true
                    });

                    var anchor = new Ellipse
                    {
                        Width = 4,
                        Height = 4,
                        Fill = LeaderBrush
                    };
                    Canvas.SetLeft(anchor, start.X - 2);
                    Canvas.SetTop(anchor, start.Y - 2);
                    _canvas.Children.Add(anchor);
                }

                _canvas.Children.Add(new Line
                {
                    X1 = p.X,
                    Y1 = p.Y,
                    X2 = p.X + 16,
                    Y2 = p.Y,
                    Stroke = LeaderBrush,
                    StrokeThickness = 1.2,
                    SnapsToDevicePixels = true
                });

                TextBlock text = CreateText(label.Text, LeaderTextBrush, 11);
                text.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                Canvas.SetLeft(text, p.X + 19);
                Canvas.SetTop(text, p.Y - text.DesiredSize.Height * 0.5);
                _canvas.Children.Add(text);
            }

            // 4. 标题与摘要
            TextBlock title = CreateText(
                is3D ? "轴网示意图 · 三维空间轴网" : "轴网示意图 · 二维平面轴网",
                TextBrush, 12, bold: true);
            Canvas.SetLeft(title, 10);
            Canvas.SetTop(title, 6);
            _canvas.Children.Add(title);

            string slope = Math.Abs(_lastParams.SlopePercent) < 1e-9
                ? "水平"
                : $"{_lastParams.SlopePercent:0.###}%（{(_lastParams.SlopeDirection == AxisGridSlopeDirection.AlongX ? "沿 X 向" : "沿 Y 向")}）";
            string summary = is3D
                ? $"X 向 {geometry.XLabels.Count} 道 · Y 向 {geometry.YLabels.Count} 道 · {_lastParams.Levels.Count} 层标高 · 坡度 {slope}"
                : $"X 向 {geometry.XLabels.Count} 道 · Y 向 {geometry.YLabels.Count} 道 · 坡度 {slope}";

            TextBlock summaryText = CreateText(summary, MutedTextBrush, 11);
            summaryText.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Canvas.SetLeft(summaryText, 10);
            Canvas.SetTop(summaryText, h - summaryText.DesiredSize.Height - 8);
            _canvas.Children.Add(summaryText);
        }

        private void DrawMessage(double w, double h, string message)
        {
            TextBlock text = CreateText(
                string.IsNullOrWhiteSpace(message) ? "调整右侧参数查看轴网示意。" : message,
                MutedTextBrush, 12);
            text.MaxWidth = Math.Max(80, w - 40);
            text.TextWrapping = TextWrapping.Wrap;
            text.TextAlignment = TextAlignment.Center;
            text.Measure(new Size(text.MaxWidth, double.PositiveInfinity));
            Canvas.SetLeft(text, (w - text.DesiredSize.Width) * 0.5);
            Canvas.SetTop(text, (h - text.DesiredSize.Height) * 0.5);
            _canvas.Children.Add(text);
        }

        private static TextBlock CreateText(string text, Brush brush, double fontSize, bool bold = false)
        {
            return new TextBlock
            {
                Text = text ?? string.Empty,
                Foreground = brush,
                FontSize = fontSize,
                FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
                FontFamily = SystemFonts.MessageFontFamily
            };
        }

        /// <summary>二维用平面投影（Y 轴向上）；三维用工程轴测投影（X 右下、Y 右上、Z 向上）。</summary>
        private static Point Project(double x, double y, double z, bool is3D)
        {
            if (!is3D) return new Point(x, -y);
            double u = x * 0.88 + y * 0.56;
            double v = x * 0.28 - y * 0.42 - z * 0.96;
            return new Point(u, v);
        }
    }
}

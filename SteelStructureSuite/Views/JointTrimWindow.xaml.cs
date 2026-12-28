using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using SteelStructureSuite.Services.Modeling;

namespace SteelStructureSuite.Views
{
    public partial class JointTrimWindow : Window
    {
        public JointTrimMode SelectedMode { get; private set; } = JointTrimMode.Auto;
        public double WeldGapMm { get; private set; } = 0.0;
        public double BevelAngleDeg { get; private set; } = 45.0;
        public bool BevelInWebPlane { get; private set; } = true;
        public bool HorizontalBottomEnd { get; private set; } = true;
        public double? CustomTargetZ { get; private set; }

        public JointTrimWindow()
        {
            InitializeComponent();
            UpdateParameterPanel();
            Loaded += (_, __) => RenderPreview();
        }

        private void OnModeChanged(object sender, RoutedEventArgs e)
        {
            UpdateParameterPanel();
            RenderPreview();
        }

        private void OnParamChanged(object sender, RoutedEventArgs e) => RenderPreview();

        private void OnPreviewSizeChanged(object sender, SizeChangedEventArgs e) => RenderPreview();

        private void UpdateParameterPanel()
        {
            if (PanelFlush == null || PanelBevel == null || PanelHorizontal == null || TxtNoParamHint == null)
                return;

            PanelFlush.Visibility = Visibility.Collapsed;
            PanelBevel.Visibility = Visibility.Collapsed;
            PanelHorizontal.Visibility = Visibility.Collapsed;
            TxtNoParamHint.Visibility = Visibility.Collapsed;

            if (RbFlush.IsChecked == true)
            {
                PanelFlush.Visibility = Visibility.Visible;
            }
            else if (RbBevel.IsChecked == true)
            {
                PanelBevel.Visibility = Visibility.Visible;
            }
            else if (RbHorizontal.IsChecked == true)
            {
                PanelHorizontal.Visibility = Visibility.Visible;
            }
            else
            {
                TxtNoParamHint.Text = RbRestoreFlat != null && RbRestoreFlat.IsChecked == true
                    ? "该模式将清除所选构件的切平记忆记录，按原始截面与长度重建完整平端。"
                    : "该模式将自动识别所选构件空间交点与角平分面，无需额外参数。";
                TxtNoParamHint.Visibility = Visibility.Visible;
            }
        }

        private void RenderPreview()
        {
            if (CanvasPreview == null) return;
            CanvasPreview.Children.Clear();

            double w = CanvasPreview.ActualWidth > 40 ? CanvasPreview.ActualWidth : 240;
            double h = CanvasPreview.ActualHeight > 40 ? CanvasPreview.ActualHeight : 290;

            var priFill = new SolidColorBrush(Color.FromArgb(40, 15, 108, 189));
            var priStroke = new SolidColorBrush(Color.FromRgb(15, 108, 189));
            var secFill = new SolidColorBrush(Color.FromArgb(40, 15, 118, 110));
            var secStroke = new SolidColorBrush(Color.FromRgb(15, 118, 110));
            var extStroke = new SolidColorBrush(Color.FromRgb(148, 163, 184));
            var cutStroke = new SolidColorBrush(Color.FromRgb(220, 38, 38));
            var textBrush = new SolidColorBrush(Color.FromRgb(30, 41, 59));

            void AddPoly(PointCollection pts, Brush fill, Brush stroke, double th = 2.0, bool dashed = false)
            {
                var p = new Polygon { Points = pts, Fill = fill, Stroke = stroke, StrokeThickness = th };
                if (dashed) p.StrokeDashArray = new DoubleCollection { 4, 3 };
                CanvasPreview.Children.Add(p);
            }
            void AddLine(double x1, double y1, double x2, double y2, Brush stroke, double th = 2.0, bool dashed = false)
            {
                var l = new Line { X1 = x1, Y1 = y1, X2 = x2, Y2 = y2, Stroke = stroke, StrokeThickness = th };
                if (dashed) l.StrokeDashArray = new DoubleCollection { 4, 3 };
                CanvasPreview.Children.Add(l);
            }
            void AddLabel(string txt, double x, double y, Brush brush = null, double size = 11.0, FontWeight? fw = null)
            {
                var tb = new TextBlock
                {
                    Text = txt,
                    FontSize = size,
                    Foreground = brush ?? textBrush,
                    FontWeight = fw ?? FontWeights.Normal
                };
                Canvas.SetLeft(tb, x);
                Canvas.SetTop(tb, y);
                CanvasPreview.Children.Add(tb);
            }

            if (RbRestoreFlat != null && RbRestoreFlat.IsChecked == true)
            {
                AddLabel("恢复原始完整平端", 14, 12, priStroke, 12, FontWeights.SemiBold);
                // 虚线旧切口 + 蓝色实线平端
                AddPoly(new PointCollection { new Point(35, 105), new Point(w - 35, 105), new Point(w - 35, 185), new Point(35, 185) },
                    priFill, priStroke, 2.2);
                AddLine(w - 65, 105, w - 35, 185, cutStroke, 1.5, true);
                AddLine(w - 35, 95, w - 35, 195, priStroke, 2.0);
                AddLabel("清除斜切记忆，还原端面", 35, 205, textBrush, 11);
                return;
            }

            if (RbFlush.IsChecked == true || RbAuto.IsChecked == true)
            {
                double gap = 0;
                double.TryParse(TxtWeldGap?.Text?.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out gap);
                double gapPx = Math.Max(0, Math.Min(12, gap * 1.5));

                AddLabel(RbAuto.IsChecked == true ? "智能贴面平切（主从节点）" : "贴面平切（先延长后切平）",
                    14, 12, priStroke, 12, FontWeights.SemiBold);

                // 主柱（竖直蓝色）
                double colL = 42, colR = 92;
                AddPoly(new PointCollection { new Point(colL, 48), new Point(colR, 48), new Point(colR, h - 38), new Point(colL, h - 38) },
                    priFill, priStroke, 2.2);
                // 虚线延长至主柱内部
                AddPoly(new PointCollection { new Point(colR - 14, 145), new Point(colR + gapPx, 122), new Point(colR + gapPx, 178), new Point(colR - 14, 195) },
                    null, extStroke, 1.3, true);
                // 次梁/斜撑（青色斜接）
                AddPoly(new PointCollection
                {
                    new Point(colR + gapPx, 122), new Point(w - 28, 74),
                    new Point(w - 28, 128), new Point(colR + gapPx, 178)
                }, secFill, secStroke, 2.2);
                // 切平面红线
                AddLine(colR + gapPx, 95, colR + gapPx, 200, cutStroke, 2.0, true);
                AddLabel(gap > 0 ? $"焊缝间隙 {gap:0.#} mm" : "贴紧主杆外皮 (0 mm)", colR + 10, h - 62, cutStroke, 11);
                return;
            }

            if (RbMiter.IsChecked == true)
            {
                AddLabel("对角斜切（先延长外角再角平分）", 14, 12, priStroke, 12, FontWeights.SemiBold);
                double cx = 92, cy = 96, thick = 44;
                // 外角延长虚线
                AddLine(cx - thick, cy - thick, cx + 10, cy - thick, extStroke, 1.3, true);
                AddLine(cx + 10, cy - thick, cx + 10, cy + 10, extStroke, 1.3, true);
                // 水平主梁
                AddPoly(new PointCollection { new Point(cx - thick, cy - thick), new Point(w - 26, cy - thick), new Point(w - 26, cy), new Point(cx, cy) },
                    priFill, priStroke, 2.2);
                // 竖向柱/斜梁
                AddPoly(new PointCollection { new Point(cx - thick, cy - thick), new Point(cx, cy), new Point(cx, h - 40), new Point(cx - thick, h - 40) },
                    secFill, secStroke, 2.2);
                // 45度角平分红线
                AddLine(cx - thick - 8, cy - thick - 8, cx + 12, cy + 12, cutStroke, 2.2, true);
                AddLabel("角平分斜接面 (外角完整)", cx + 12, cy + 16, cutStroke, 11);
                return;
            }

            if (RbBevel.IsChecked == true)
            {
                double ang = 45;
                double.TryParse(TxtBevelAngle?.Text?.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out ang);
                double absAng = Math.Max(15, Math.Min(75, Math.Abs(ang)));
                string planeStr = RbBevelFlange?.IsChecked == true ? "翼缘面" : "腹板面";
                AddLabel($"单杆定角斜切 ({ang:0.#}° / {planeStr})", 14, 12, priStroke, 12, FontWeights.SemiBold);

                double yTop = 105, yBot = 175, xL = 32, xBase = w - 65;
                double dx = (yBot - yTop) / Math.Tan(absAng * Math.PI / 180.0);
                dx = Math.Max(18, Math.Min(75, dx));
                double xTopCut = ang >= 0 ? xBase - dx * 0.5 : xBase + dx * 0.5;
                double xBotCut = ang >= 0 ? xBase + dx * 0.5 : xBase - dx * 0.5;

                // 延长虚线轮廓
                AddPoly(new PointCollection { new Point(xTopCut, yTop), new Point(w - 24, yTop), new Point(w - 24, yBot), new Point(xBotCut, yBot) },
                    null, extStroke, 1.3, true);
                // 切后实体
                AddPoly(new PointCollection { new Point(xL, yTop), new Point(xTopCut, yTop), new Point(xBotCut, yBot), new Point(xL, yBot) },
                    secFill, secStroke, 2.2);
                AddLine(xTopCut, yTop - 12, xBotCut, yBot + 12, cutStroke, 2.0, true);
                AddLabel($"θ={ang:0.#}°", xBase - 18, yBot + 18, cutStroke, 11);
                return;
            }

            // 水平切平
            bool isBottom = RbHorizBottom == null || RbHorizBottom.IsChecked == true;
            string zLabel = (ChkCustomZ != null && ChkCustomZ.IsChecked == true)
                ? $"Z={TxtTargetZ?.Text?.Trim()} mm"
                : (isBottom ? "底端水平切平" : "顶端水平切平");
            AddLabel($"水平切平 ({zLabel})", 14, 12, priStroke, 12, FontWeights.SemiBold);

            double yCut = isBottom ? h - 70 : 88;
            if (isBottom)
            {
                AddPoly(new PointCollection { new Point(92, 62), new Point(140, 62), new Point(95, yCut + 28), new Point(48, yCut + 28) },
                    null, extStroke, 1.3, true);
                AddPoly(new PointCollection { new Point(92, 62), new Point(140, 62), new Point(108, yCut), new Point(60, yCut) },
                    secFill, secStroke, 2.2);
            }
            else
            {
                AddPoly(new PointCollection { new Point(92, yCut - 28), new Point(140, yCut - 28), new Point(95, h - 42), new Point(48, h - 42) },
                    null, extStroke, 1.3, true);
                AddPoly(new PointCollection { new Point(82, yCut), new Point(130, yCut), new Point(95, h - 42), new Point(48, h - 42) },
                    secFill, secStroke, 2.2);
            }
            AddLine(30, yCut, w - 30, yCut, cutStroke, 2.0, true);
            AddLabel(zLabel, w - 115, yCut + (isBottom ? 6 : -20), cutStroke, 11);
        }

        private void OnOkClick(object sender, RoutedEventArgs e)
        {
            if (RbFlush.IsChecked == true)
            {
                SelectedMode = JointTrimMode.FlushToPrimary;
                if (!double.TryParse(TxtWeldGap.Text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double gap) ||
                    gap < -5.0 || gap > 50.0)
                {
                    MessageBox.Show(this, "端面间隙请输入 -5 ~ 50 之间的有效数值 (mm)。", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                WeldGapMm = gap;
            }
            else if (RbMiter.IsChecked == true)
            {
                SelectedMode = JointTrimMode.MiterBisector;
            }
            else if (RbBevel.IsChecked == true)
            {
                SelectedMode = JointTrimMode.BevelEnd;
                if (!double.TryParse(TxtBevelAngle.Text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double ang) ||
                    Math.Abs(ang) < 15.0 || Math.Abs(ang) > 75.0)
                {
                    MessageBox.Show(this, "斜切角度绝对值应在 15° ~ 75° 之间（支持负值反向斜切）。", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                BevelAngleDeg = ang;
                BevelInWebPlane = RbBevelWeb.IsChecked == true;
            }
            else if (RbHorizontal.IsChecked == true)
            {
                SelectedMode = JointTrimMode.HorizontalLevel;
                HorizontalBottomEnd = RbHorizBottom.IsChecked == true;
                if (ChkCustomZ.IsChecked == true)
                {
                    if (!double.TryParse(TxtTargetZ.Text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double zVal))
                    {
                        MessageBox.Show(this, "请输入有效的标高 Z 数值 (mm)。", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }
                    CustomTargetZ = zVal;
                }
                else
                {
                    CustomTargetZ = null;
                }
            }
            else if (RbRestoreFlat != null && RbRestoreFlat.IsChecked == true)
            {
                SelectedMode = JointTrimMode.RestoreFlat;
            }
            else
            {
                SelectedMode = JointTrimMode.Auto;
            }

            DialogResult = true;
            Close();
        }
    }
}

using System;
using System.Globalization;
using System.Windows;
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
        }

        private void OnModeChanged(object sender, RoutedEventArgs e)
        {
            UpdateParameterPanel();
        }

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
                TxtNoParamHint.Visibility = Visibility.Visible;
            }
        }

        private void OnOkClick(object sender, RoutedEventArgs e)
        {
            if (RbFlush.IsChecked == true)
            {
                SelectedMode = JointTrimMode.FlushToPrimary;
                if (!double.TryParse(TxtWeldGap.Text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double gap) ||
                    gap < -5.0 || gap > 50.0)
                {
                    MessageBox.Show("端面间隙请输入 -5 ~ 50 之间的有效数值 (mm)。", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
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
                    MessageBox.Show("斜切角度绝对值应在 15° ~ 75° 之间（支持负值反向斜切）。", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                BevelAngleDeg = ang;
                BevelInWebPlane = CmbBevelPlane.SelectedIndex == 0;
            }
            else if (RbHorizontal.IsChecked == true)
            {
                SelectedMode = JointTrimMode.HorizontalLevel;
                HorizontalBottomEnd = CmbHorizEnd.SelectedIndex == 0;
                if (ChkCustomZ.IsChecked == true)
                {
                    if (!double.TryParse(TxtTargetZ.Text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double zVal))
                    {
                        MessageBox.Show("请输入有效的标高 Z 数值 (mm)。", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }
                    CustomTargetZ = zVal;
                }
                else
                {
                    CustomTargetZ = null;
                }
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

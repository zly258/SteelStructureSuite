using System;
using System.Globalization;
using System.Windows;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Services.Settings;

namespace SteelStructureSuite.Views
{
    /// <summary>
    /// 独立的自动连接设置窗口（连续绘制 / 转角连接参数）。
    /// </summary>
    public partial class ConnectionSettingsWindow : Window
    {
        private CornerJointSettings _cornerCache = new CornerJointSettings();
        private CornerSplitMethod _activeSplitMethod = CornerSplitMethod.EqualSegments;
        private bool _suppressCornerEvents;

        public ConnectionSettingsWindow()
        {
            InitializeComponent();
            UserSettings.AlignWindowToAutoCadScreen(this, "ConnectionSettingsWindow");
            Closing += (s, e) => UserSettings.SaveWindowState(this, "ConnectionSettingsWindow");

            LoadCornerJointSettings(UserSettings.GetCornerJointSettings());
        }

        private void LoadCornerJointSettings(CornerJointSettings cfg)
        {
            _cornerCache = cfg ?? new CornerJointSettings();
            _activeSplitMethod = _cornerCache.SplitMethod;
            _suppressCornerEvents = true;
            try
            {
                if (RbCornerArc != null) RbCornerArc.IsChecked = _cornerCache.Mode == CornerJointMode.Arc;
                if (RbCornerAutoSplit != null) RbCornerAutoSplit.IsChecked = _cornerCache.Mode == CornerJointMode.AutoSplit;
                if (RbCornerRightAngle != null) RbCornerRightAngle.IsChecked = _cornerCache.Mode == CornerJointMode.RightAngle;

                if (TxtCornerArcRadius != null)
                    TxtCornerArcRadius.Text = _cornerCache.ArcRadiusMm.ToString("0.##", CultureInfo.InvariantCulture);

                if (RbSplitEqual != null) RbSplitEqual.IsChecked = _cornerCache.SplitMethod == CornerSplitMethod.EqualSegments;
                if (RbSplitChord != null) RbSplitChord.IsChecked = _cornerCache.SplitMethod == CornerSplitMethod.MaxChordLength;
                if (RbSplitAngle != null) RbSplitAngle.IsChecked = _cornerCache.SplitMethod == CornerSplitMethod.TurnAngle;
            }
            finally
            {
                _suppressCornerEvents = false;
            }
            UpdateCornerUiState();
        }

        private void CommitCurrentSplitParamToCache()
        {
            if (TxtCornerSplitParam == null) return;
            if (_activeSplitMethod == CornerSplitMethod.EqualSegments)
                _cornerCache.SplitSegments = Math.Max(2, Math.Min(32, (int)Math.Round(ParseDouble(TxtCornerSplitParam.Text, _cornerCache.SplitSegments))));
            else if (_activeSplitMethod == CornerSplitMethod.MaxChordLength)
                _cornerCache.MaxChordLengthMm = Math.Max(20.0, ParseDouble(TxtCornerSplitParam.Text, _cornerCache.MaxChordLengthMm));
            else if (_activeSplitMethod == CornerSplitMethod.TurnAngle)
                _cornerCache.TurnAngleDeg = Math.Max(3.0, Math.Min(60.0, ParseDouble(TxtCornerSplitParam.Text, _cornerCache.TurnAngleDeg)));
        }

        private void OnCornerModeChanged(object sender, RoutedEventArgs e)
        {
            if (_suppressCornerEvents) return;
            CommitCurrentSplitParamToCache();
            UpdateCornerUiState();
        }

        private void OnCornerSplitMethodChanged(object sender, RoutedEventArgs e)
        {
            if (_suppressCornerEvents) return;
            CommitCurrentSplitParamToCache();
            UpdateCornerUiState();
        }

        private void UpdateCornerUiState()
        {
            if (TxtCornerArcRadius == null || TxtCornerSplitParam == null || LblCornerSplitParam == null || PanelCornerSplitMethod == null)
                return;

            bool isRightAngle = RbCornerRightAngle?.IsChecked == true;
            bool isAutoSplit = RbCornerAutoSplit?.IsChecked == true;

            TxtCornerArcRadius.IsEnabled = !isRightAngle;
            PanelCornerSplitMethod.IsEnabled = isAutoSplit;
            TxtCornerSplitParam.IsEnabled = isAutoSplit;

            if (RbSplitChord?.IsChecked == true)
            {
                _activeSplitMethod = CornerSplitMethod.MaxChordLength;
                LblCornerSplitParam.Text = "最大弦长 (mm)";
                TxtCornerSplitParam.Text = _cornerCache.MaxChordLengthMm.ToString("0.##", CultureInfo.InvariantCulture);
            }
            else if (RbSplitAngle?.IsChecked == true)
            {
                _activeSplitMethod = CornerSplitMethod.TurnAngle;
                LblCornerSplitParam.Text = "单段转角 (°)";
                TxtCornerSplitParam.Text = _cornerCache.TurnAngleDeg.ToString("0.##", CultureInfo.InvariantCulture);
            }
            else
            {
                _activeSplitMethod = CornerSplitMethod.EqualSegments;
                LblCornerSplitParam.Text = "等分段数 (2~32)";
                TxtCornerSplitParam.Text = _cornerCache.SplitSegments.ToString(CultureInfo.InvariantCulture);
            }
        }

        private CornerJointSettings BuildCornerJointSettingsFromUi()
        {
            CommitCurrentSplitParamToCache();
            var cfg = new CornerJointSettings
            {
                Mode = RbCornerAutoSplit?.IsChecked == true
                    ? CornerJointMode.AutoSplit
                    : (RbCornerRightAngle?.IsChecked == true ? CornerJointMode.RightAngle : CornerJointMode.Arc),
                ArcRadiusMm = Math.Max(0.0, ParseDouble(TxtCornerArcRadius?.Text, 0.0)),
                SplitMethod = RbSplitChord?.IsChecked == true
                    ? CornerSplitMethod.MaxChordLength
                    : (RbSplitAngle?.IsChecked == true ? CornerSplitMethod.TurnAngle : CornerSplitMethod.EqualSegments),
                SplitSegments = _cornerCache.SplitSegments,
                MaxChordLengthMm = _cornerCache.MaxChordLengthMm,
                TurnAngleDeg = _cornerCache.TurnAngleDeg
            };

            if (cfg.SplitMethod == CornerSplitMethod.EqualSegments)
                cfg.SplitSegments = Math.Max(2, Math.Min(32, (int)Math.Round(ParseDouble(TxtCornerSplitParam?.Text, 4))));
            else if (cfg.SplitMethod == CornerSplitMethod.MaxChordLength)
                cfg.MaxChordLengthMm = Math.Max(20.0, ParseDouble(TxtCornerSplitParam?.Text, 150.0));
            else if (cfg.SplitMethod == CornerSplitMethod.TurnAngle)
                cfg.TurnAngleDeg = Math.Max(3.0, Math.Min(60.0, ParseDouble(TxtCornerSplitParam?.Text, 15.0)));

            return cfg;
        }

        private static double ParseDouble(string text, double fallback)
            => double.TryParse((text ?? string.Empty).Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : fallback;

        private void BtnReset_Click(object sender, RoutedEventArgs e)
        {
            LoadCornerJointSettings(new CornerJointSettings());
        }

        private void BtnOk_Click(object sender, RoutedEventArgs e)
        {
            UserSettings.SaveCornerJointSettings(BuildCornerJointSettingsFromUi());
            DialogResult = true;
            Close();
        }
    }
}

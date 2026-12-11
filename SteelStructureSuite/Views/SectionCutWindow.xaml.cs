using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using Autodesk.AutoCAD.Geometry;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Services.Settings;

namespace SteelStructureSuite.Views
{
    /// <summary>
    /// 标准正交剖面出图设置窗口（XOY / YOZ / XOZ + 正反向 + 中心偏移/图面拾取）。
    /// </summary>
    public partial class SectionCutWindow : Window
    {
        private readonly Point3d _bboxCenter;
        private readonly int _entityCount;
        private bool _suppressEvents;

        public SectionCutPlaneKind SelectedPlane { get; private set; } = SectionCutPlaneKind.XOZ;
        public bool PositiveDirection { get; private set; } = true;
        public double OffsetMm { get; private set; }
        public string SectionLabel { get; private set; } = "A";
        public bool RequestPickPosition { get; private set; }
        public bool UseLegacyLineMode { get; private set; }

        public SectionCutWindow(
            int entityCount,
            Point3d bboxCenter,
            SectionCutPlaneKind initialPlane,
            bool initialPositive,
            double initialOffsetMm,
            string initialLabel = "A")
        {
            _entityCount = entityCount;
            _bboxCenter = bboxCenter;

            InitializeComponent();
            UserSettings.AlignWindowToAutoCadScreen(this, "SectionCutWindow");
            Closing += (s, e) => UserSettings.SaveWindowState(this, "SectionCutWindow");

            _suppressEvents = true;
            try
            {
                TxtSelectionSummary.Text =
                    $"已选 {_entityCount} 个实体｜包围盒中心：X={_bboxCenter.X:0.#}, Y={_bboxCenter.Y:0.#}, Z={_bboxCenter.Z:0.#} mm";

                RbPlaneXoy.IsChecked = initialPlane == SectionCutPlaneKind.XOY;
                RbPlaneYoz.IsChecked = initialPlane == SectionCutPlaneKind.YOZ;
                RbPlaneXoz.IsChecked = initialPlane == SectionCutPlaneKind.XOZ;

                RbDirPositive.IsChecked = initialPositive;
                RbDirNegative.IsChecked = !initialPositive;

                TxtOffsetMm.Text = Math.Round(initialOffsetMm, 1).ToString("0.#", CultureInfo.InvariantCulture);
                TxtSectionLabel.Text = string.IsNullOrWhiteSpace(initialLabel) ? "A" : initialLabel.Trim().ToUpperInvariant();
            }
            finally
            {
                _suppressEvents = false;
            }

            RefreshDirectionAndCoordLabels();
        }

        private SectionCutPlaneKind ReadPlaneFromUi()
        {
            if (RbPlaneXoy?.IsChecked == true) return SectionCutPlaneKind.XOY;
            if (RbPlaneYoz?.IsChecked == true) return SectionCutPlaneKind.YOZ;
            return SectionCutPlaneKind.XOZ;
        }

        private void RefreshDirectionAndCoordLabels()
        {
            if (RbDirPositive == null || RbDirNegative == null || TxtActualCoord == null) return;

            SectionCutPlaneKind plane = ReadPlaneFromUi();
            string axis = SectionCutPlaneHelper.GetNormalAxisName(plane);
            RbDirPositive.Content = $"正向 (+{axis})";
            RbDirNegative.Content = $"反向 (-{axis})";

            double offset = ParseDouble(TxtOffsetMm?.Text, 0.0);
            double baseVal = plane == SectionCutPlaneKind.XOY
                ? _bboxCenter.Z
                : (plane == SectionCutPlaneKind.YOZ ? _bboxCenter.X : _bboxCenter.Y);
            double actual = baseVal + offset;
            string elevHint = plane == SectionCutPlaneKind.XOY
                ? $"（标高 {(actual / 1000.0):+0.000;-0.000;0.000} m）"
                : string.Empty;
            TxtActualCoord.Text = $"{axis} = {actual:0.#} mm{elevHint}";
        }

        private void OnPlaneOrDirChanged(object sender, RoutedEventArgs e)
        {
            if (_suppressEvents) return;
            RefreshDirectionAndCoordLabels();
        }

        private void OnOffsetTextChanged(object sender, TextChangedEventArgs e)
        {
            if (_suppressEvents) return;
            RefreshDirectionAndCoordLabels();
        }

        private void CaptureFields()
        {
            SelectedPlane = ReadPlaneFromUi();
            PositiveDirection = RbDirPositive?.IsChecked != false;
            OffsetMm = ParseDouble(TxtOffsetMm?.Text, 0.0);
            string lbl = (TxtSectionLabel?.Text ?? "A").Trim().ToUpperInvariant();
            SectionLabel = string.IsNullOrEmpty(lbl) ? "A" : lbl;
        }

        private void BtnPickPosition_Click(object sender, RoutedEventArgs e)
        {
            CaptureFields();
            RequestPickPosition = true;
            DialogResult = true;
            Close();
        }

        private void BtnLegacyLine_Click(object sender, RoutedEventArgs e)
        {
            CaptureFields();
            UseLegacyLineMode = true;
            DialogResult = true;
            Close();
        }

        private void BtnOk_Click(object sender, RoutedEventArgs e)
        {
            CaptureFields();
            DialogResult = true;
            Close();
        }

        private static double ParseDouble(string text, double fallback)
            => double.TryParse((text ?? string.Empty).Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : fallback;
    }
}

using System;
using System.Collections.Generic;
using System.Globalization;
using Autodesk.AutoCAD.DatabaseServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Services.Settings;

namespace SteelStructureSuite.Views
{
    /// <summary>
    /// 图层、颜色、文字与标注样式设置窗口。
    /// </summary>
    public partial class CadSettingsWindow : Window
    {
        private static readonly string[] CommonAciItems =
        {
            "1 - 红",
            "2 - 黄",
            "3 - 绿",
            "4 - 青",
            "5 - 蓝",
            "6 - 洋红",
            "7 - 白/黑",
            "8 - 灰",
            "9 - 浅灰",
            "30 - 橙",
            "140 - 钢蓝"
        };

        private static readonly string[] DimAciItems =
        {
            "256 - 随层 (ByLayer)",
            "1 - 红",
            "2 - 黄",
            "3 - 绿",
            "4 - 青",
            "5 - 蓝",
            "6 - 洋红",
            "7 - 白/黑",
            "8 - 灰"
        };

        private static readonly string[] CommonFonts =
        {
            "仿宋",
            "SimSun",
            "宋体",
            "微软雅黑",
            "Arial",
            "Tahoma"
        };

        public CadSettingsWindow()
        {
            InitializeComponent();
            UserSettings.AlignWindowToAutoCadScreen(this, "CadSettingsWindow");
            Closing += (s, e) => UserSettings.SaveWindowState(this, "CadSettingsWindow");

            InitCombos();
            LoadFromSettings(UserSettings.GetCadDisplaySettings());
            LoadCornerJointSettings(UserSettings.GetCornerJointSettings());
        }

        private CornerJointSettings _cornerCache = new CornerJointSettings();
        private bool _suppressCornerEvents;

        private void LoadCornerJointSettings(CornerJointSettings cfg)
        {
            _cornerCache = cfg ?? new CornerJointSettings();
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

        private void OnCornerModeChanged(object sender, RoutedEventArgs e)
        {
            if (_suppressCornerEvents) return;
            UpdateCornerUiState();
        }

        private void OnCornerSplitMethodChanged(object sender, RoutedEventArgs e)
        {
            if (_suppressCornerEvents) return;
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
                LblCornerSplitParam.Text = "最大弦长 (mm)";
                TxtCornerSplitParam.Text = _cornerCache.MaxChordLengthMm.ToString("0.##", CultureInfo.InvariantCulture);
            }
            else if (RbSplitAngle?.IsChecked == true)
            {
                LblCornerSplitParam.Text = "单段转角 (°)";
                TxtCornerSplitParam.Text = _cornerCache.TurnAngleDeg.ToString("0.##", CultureInfo.InvariantCulture);
            }
            else
            {
                LblCornerSplitParam.Text = "等分段数 (2~32)";
                TxtCornerSplitParam.Text = _cornerCache.SplitSegments.ToString(CultureInfo.InvariantCulture);
            }
        }

        private CornerJointSettings BuildCornerJointSettingsFromUi()
        {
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

        private void InitCombos()
        {
            LoadCurrentDrawingTables(
                out List<string> drawingLayers,
                out List<string> drawingTextStyles,
                out List<string> drawingDimStyles);

            ComboBox[] layerNameCombos =
            {
                TxtLayerModel3D, TxtLayerModelWire, TxtLayerVisible,
                TxtLayerHidden, TxtLayerAxis, TxtLayerDim, TxtLayerFrame
            };
            foreach (ComboBox cmb in layerNameCombos)
            {
                foreach (string name in drawingLayers)
                    cmb.Items.Add(name);
            }

            foreach (string name in drawingTextStyles)
                TxtTextStyleName.Items.Add(name);

            foreach (string name in drawingDimStyles)
                TxtDimStyleName.Items.Add(name);

            ComboBox[] layerColorCombos =
            {
                CmbColorModel3D, CmbColorModelWire, CmbColorVisible,
                CmbColorHidden, CmbColorAxis, CmbColorDim, CmbColorFrame
            };
            Border[] swatches =
            {
                SwatchModel3D, SwatchModelWire, SwatchVisible,
                SwatchHidden, SwatchAxis, SwatchDim, SwatchFrame
            };

            for (int i = 0; i < layerColorCombos.Length; i++)
            {
                ComboBox cmb = layerColorCombos[i];
                Border swatch = swatches[i];
                foreach (string item in CommonAciItems)
                    cmb.Items.Add(item);
                cmb.SelectionChanged += (s, e) => UpdateSwatch(cmb, swatch);
                cmb.AddHandler(System.Windows.Controls.Primitives.TextBoxBase.TextChangedEvent,
                    new TextChangedEventHandler((s, e) => UpdateSwatch(cmb, swatch)));
            }

            foreach (string item in DimAciItems)
            {
                CmbDimLineColor.Items.Add(item);
                CmbDimTextColor.Items.Add(item);
            }

            foreach (string f in CommonFonts)
                CmbTextFont.Items.Add(f);
        }

        private static void LoadCurrentDrawingTables(
            out List<string> layers,
            out List<string> textStyles,
            out List<string> dimStyles)
        {
            layers = new List<string>();
            textStyles = new List<string>();
            dimStyles = new List<string>();

            try
            {
                Database db = Autodesk.AutoCAD.ApplicationServices.Application
                    .DocumentManager?.MdiActiveDocument?.Database;
                if (db == null) return;

                var layerSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var textSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var dimSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                using (Transaction tr = db.TransactionManager.StartOpenCloseTransaction())
                {
                    if (tr.GetObject(db.LayerTableId, OpenMode.ForRead) is LayerTable lt)
                    {
                        foreach (ObjectId id in lt)
                        {
                            if (tr.GetObject(id, OpenMode.ForRead, false) is LayerTableRecord rec &&
                                !rec.IsErased &&
                                !string.IsNullOrWhiteSpace(rec.Name) &&
                                rec.Name.IndexOf('|') < 0 &&
                                layerSet.Add(rec.Name))
                            {
                                layers.Add(rec.Name);
                            }
                        }
                    }

                    if (tr.GetObject(db.TextStyleTableId, OpenMode.ForRead) is TextStyleTable tst)
                    {
                        foreach (ObjectId id in tst)
                        {
                            if (tr.GetObject(id, OpenMode.ForRead, false) is TextStyleTableRecord rec &&
                                !rec.IsErased &&
                                !rec.IsShapeFile &&
                                !string.IsNullOrWhiteSpace(rec.Name) &&
                                rec.Name.IndexOf('|') < 0 &&
                                textSet.Add(rec.Name))
                            {
                                textStyles.Add(rec.Name);
                            }
                        }
                    }

                    if (tr.GetObject(db.DimStyleTableId, OpenMode.ForRead) is DimStyleTable dst)
                    {
                        foreach (ObjectId id in dst)
                        {
                            if (tr.GetObject(id, OpenMode.ForRead, false) is DimStyleTableRecord rec &&
                                !rec.IsErased &&
                                !string.IsNullOrWhiteSpace(rec.Name) &&
                                rec.Name.IndexOf('|') < 0 &&
                                dimSet.Add(rec.Name))
                            {
                                dimStyles.Add(rec.Name);
                            }
                        }
                    }

                    tr.Commit();
                }

                layers.Sort(StringComparer.OrdinalIgnoreCase);
                textStyles.Sort(StringComparer.OrdinalIgnoreCase);
                dimStyles.Sort(StringComparer.OrdinalIgnoreCase);
            }
            catch
            {
                // 非 AutoCAD 运行上下文或无活动文档时保持可手动输入
            }
        }

        private static void SetEditableComboText(ComboBox cmb, string value)
        {
            string target = value ?? string.Empty;
            foreach (object item in cmb.Items)
            {
                if (item is string s && string.Equals(s, target, StringComparison.OrdinalIgnoreCase))
                {
                    cmb.SelectedItem = item;
                    return;
                }
            }
            cmb.SelectedItem = null;
            cmb.Text = target;
        }

        private void LoadFromSettings(CadDisplaySettings cfg)
        {
            if (cfg == null) cfg = CadDisplaySettings.CreateDefault();

            SetEditableComboText(TxtLayerModel3D, cfg.LayerModel3D);
            SetAciCombo(CmbColorModel3D, cfg.ColorModel3D);
            SetEditableComboText(TxtLayerModelWire, cfg.LayerModelWire);
            SetAciCombo(CmbColorModelWire, cfg.ColorModelWire);

            SetEditableComboText(TxtLayerVisible, cfg.LayerVisible);
            SetAciCombo(CmbColorVisible, cfg.ColorVisible);
            SetEditableComboText(TxtLayerHidden, cfg.LayerHidden);
            SetAciCombo(CmbColorHidden, cfg.ColorHidden);
            SetEditableComboText(TxtLayerAxis, cfg.LayerAxis);
            SetAciCombo(CmbColorAxis, cfg.ColorAxis);
            SetEditableComboText(TxtLayerDim, cfg.LayerDim);
            SetAciCombo(CmbColorDim, cfg.ColorDim);
            SetEditableComboText(TxtLayerFrame, cfg.LayerFrame);
            SetAciCombo(CmbColorFrame, cfg.ColorFrame);

            SetEditableComboText(TxtTextStyleName, cfg.TextStyleName);
            CmbTextFont.Text = cfg.TextFontName;
            TxtBaseTextHeight.Text = cfg.BaseTextHeightMm.ToString("0.##", CultureInfo.InvariantCulture);
            TxtTextWidthFactor.Text = cfg.TextWidthFactor.ToString("0.##", CultureInfo.InvariantCulture);

            SetEditableComboText(TxtDimStyleName, cfg.DimStyleName);
            TxtDimArrowSize.Text = cfg.DimArrowSizeMm.ToString("0.##", CultureInfo.InvariantCulture);
            TxtDimExtExceed.Text = cfg.DimExtExceedMm.ToString("0.##", CultureInfo.InvariantCulture);
            SetAciCombo(CmbDimLineColor, cfg.DimLineColor);
            SetAciCombo(CmbDimTextColor, cfg.DimTextColor);

            UpdateSwatch(CmbColorModel3D, SwatchModel3D);
            UpdateSwatch(CmbColorModelWire, SwatchModelWire);
            UpdateSwatch(CmbColorVisible, SwatchVisible);
            UpdateSwatch(CmbColorHidden, SwatchHidden);
            UpdateSwatch(CmbColorAxis, SwatchAxis);
            UpdateSwatch(CmbColorDim, SwatchDim);
            UpdateSwatch(CmbColorFrame, SwatchFrame);
        }

        private static void SetAciCombo(ComboBox cmb, short aci)
        {
            foreach (object item in cmb.Items)
            {
                if (item is string s && ParseAci(s, -1) == aci)
                {
                    cmb.SelectedItem = item;
                    return;
                }
            }
            cmb.Text = aci.ToString(CultureInfo.InvariantCulture);
        }

        private static short ParseAci(string text, short fallback)
        {
            if (string.IsNullOrWhiteSpace(text)) return fallback;
            int dash = text.IndexOf('-');
            string num = dash >= 0 ? text.Substring(0, dash).Trim() : text.Trim();
            return short.TryParse(num, NumberStyles.Integer, CultureInfo.InvariantCulture, out short v) ? v : fallback;
        }

        private static double ParseDouble(string text, double fallback)
            => double.TryParse((text ?? string.Empty).Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : fallback;

        private static void UpdateSwatch(ComboBox cmb, Border swatch)
        {
            if (swatch == null || cmb == null) return;
            short aci = ParseAci(cmb.Text, 7);
            swatch.Background = new SolidColorBrush(AciToWpfColor(aci));
        }

        private static Color AciToWpfColor(short aci)
        {
            switch (aci)
            {
                case 1: return Color.FromRgb(235, 50, 50);
                case 2: return Color.FromRgb(240, 220, 40);
                case 3: return Color.FromRgb(40, 205, 70);
                case 4: return Color.FromRgb(40, 210, 215);
                case 5: return Color.FromRgb(55, 115, 240);
                case 6: return Color.FromRgb(220, 65, 220);
                case 7: return Color.FromRgb(245, 245, 245);
                case 8: return Color.FromRgb(128, 128, 128);
                case 9: return Color.FromRgb(185, 185, 185);
                case 30: return Color.FromRgb(240, 140, 35);
                case 140: return Color.FromRgb(65, 145, 215);
                default:
                    try
                    {
                        var acCol = Autodesk.AutoCAD.Colors.Color.FromColorIndex(
                            Autodesk.AutoCAD.Colors.ColorMethod.ByAci, aci);
                        var sysCol = acCol.ColorValue;
                        return Color.FromRgb(sysCol.R, sysCol.G, sysCol.B);
                    }
                    catch
                    {
                        return Color.FromRgb(180, 180, 180);
                    }
            }
        }

        private void BtnReset_Click(object sender, RoutedEventArgs e)
        {
            LoadFromSettings(CadDisplaySettings.CreateDefault());
            LoadCornerJointSettings(new CornerJointSettings());
        }

        private void BtnOk_Click(object sender, RoutedEventArgs e)
        {
            var cfg = new CadDisplaySettings
            {
                LayerModel3D = TxtLayerModel3D.Text,
                ColorModel3D = ParseAci(CmbColorModel3D.Text, 140),
                LayerModelWire = TxtLayerModelWire.Text,
                ColorModelWire = ParseAci(CmbColorModelWire.Text, 8),

                LayerVisible = TxtLayerVisible.Text,
                ColorVisible = ParseAci(CmbColorVisible.Text, 7),
                LayerHidden = TxtLayerHidden.Text,
                ColorHidden = ParseAci(CmbColorHidden.Text, 8),
                LayerAxis = TxtLayerAxis.Text,
                ColorAxis = ParseAci(CmbColorAxis.Text, 1),
                LayerDim = TxtLayerDim.Text,
                ColorDim = ParseAci(CmbColorDim.Text, 3),
                LayerFrame = TxtLayerFrame.Text,
                ColorFrame = ParseAci(CmbColorFrame.Text, 7),

                TextStyleName = TxtTextStyleName.Text,
                TextFontName = CmbTextFont.Text,
                BaseTextHeightMm = ParseDouble(TxtBaseTextHeight.Text, 3.5),
                TextWidthFactor = ParseDouble(TxtTextWidthFactor.Text, 0.80),

                DimStyleName = TxtDimStyleName.Text,
                DimArrowSizeMm = ParseDouble(TxtDimArrowSize.Text, 2.5),
                DimExtExceedMm = ParseDouble(TxtDimExtExceed.Text, 1.5),
                DimLineColor = ParseAci(CmbDimLineColor.Text, 256),
                DimTextColor = ParseAci(CmbDimTextColor.Text, 256)
            };

            UserSettings.SaveCadDisplaySettings(cfg);
            UserSettings.SaveCornerJointSettings(BuildCornerJointSettingsFromUi());
            DialogResult = true;
            Close();
        }
    }
}

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Services.Dsl;
using SteelStructureSuite.Services.Settings;
using SteelStructureSuite.Views.Controls;

namespace SteelStructureSuite.Views
{
    public partial class ColumnBaseEditWindow : Window
    {
        public SteelStructureParams Data { get; }
        private readonly SectionProfile _profile;
        private bool _initializing;
        private readonly WpfSchematicPreviewHost<BasePreviewRequest, BasePreviewResult> _previewHost;

        private sealed class BasePreviewRequest
        {
            public SteelStructureParams Snapshot;
            public bool ShowBadge;
            public bool FocusOnColumnBase;
            public bool SingleLineMode;
            public bool EnableHlr;
            public double YawRad;
            public double PitchRad;
        }

        private sealed class BasePreviewResult
        {
            public SteelStructureParams Snapshot;
            public ModelingExecutionPlan Plan;
            public WireframeModel Wireframe;
        }

        public ColumnBaseEditWindow(SteelStructureParams seed, SectionProfile profile)
        {
            InitializeComponent();
            Data = seed?.Clone() ?? new SteelStructureParams();
            _profile = profile;
            if (Data.BaseType == ColumnBaseType.None)
                ApplyRememberedBase();

            _initializing = true;
            ColumnBaseType initialBase = ClampBase(Data.BaseType);
            PanelBaseType.Children.Clear();
            foreach (ColumnBaseType t in Enum.GetValues(typeof(ColumnBaseType)))
            {
                var rb = new System.Windows.Controls.RadioButton
                {
                    Content = BaseTypeName(t),
                    Tag = t,
                    GroupName = "ColBaseTypeEdit",
                    IsChecked = (t == initialBase),
                    Margin = new Thickness(0, 2, 12, 4),
                    VerticalAlignment = VerticalAlignment.Center
                };
                rb.Checked += OnBaseTypeRadioChecked;
                PanelBaseType.Children.Add(rb);
            }

            TxtPlateThickness.Text = Data.BasePlateThickness.ToString("0.#", CultureInfo.InvariantCulture);
            TxtPlateMargin.Text = Data.BasePlateMargin.ToString("0.#", CultureInfo.InvariantCulture);
            TxtStiffenerHeight.Text = Data.BaseStiffenerHeight.ToString("0.#", CultureInfo.InvariantCulture);
            TxtBoltDia.Text = Data.AnchorBoltDia.ToString("0.#", CultureInfo.InvariantCulture);
            TxtBoltCount.Text = Data.AnchorBoltCount.ToString(CultureInfo.InvariantCulture);
            TxtPedestalLength.Text = Data.PedestalLength.ToString("0.#", CultureInfo.InvariantCulture);
            TxtPedestalWidth.Text = Data.PedestalWidth.ToString("0.#", CultureInfo.InvariantCulture);
            TxtPedestalDepth.Text = Data.PedestalDepth.ToString("0.#", CultureInfo.InvariantCulture);
            _previewHost = new WpfSchematicPreviewHost<BasePreviewRequest, BasePreviewResult>(
                Dispatcher,
                debounceMs: 120,
                buildFunc: BuildBasePreview,
                onApplied: ApplyBasePreview,
                onFailed: ex =>
                {
                    if (TxtError != null && ex != null)
                        TxtError.Text = ex.Message;
                });
            Closed += (s, e) => _previewHost?.Dispose();

            _initializing = false;
            Preview.Loaded += (s, e) =>
            {
                _previewHost.InvalidateSignature();
                SchedulePreview(immediate: true);
            };
            Preview.SizeChanged += (s, e) =>
            {
                if (Preview.IsLoaded) Preview.RedrawOnly();
            };
            UpdateState(immediate: true);
        }

        private static ColumnBaseType ClampBase(ColumnBaseType t) =>
            Enum.IsDefined(typeof(ColumnBaseType), t) ? t : ColumnBaseType.None;

        private void ApplyRememberedBase()
        {
            string saved = UserSettings.GetString("Base.Type", null);
            if (!string.IsNullOrEmpty(saved) && Enum.TryParse(saved, true, out ColumnBaseType t))
                Data.BaseType = ClampBase(t);
            Data.BasePlateThickness = UserSettings.GetDouble("Base.PlateThickness", Data.BasePlateThickness);
            Data.BasePlateMargin = UserSettings.GetDouble("Base.PlateMargin", Data.BasePlateMargin);
            Data.BaseStiffenerHeight = UserSettings.GetDouble("Base.StiffenerHeight", Data.BaseStiffenerHeight);
            Data.AnchorBoltDia = UserSettings.GetDouble("Base.BoltDia", Data.AnchorBoltDia);
            double bolts = UserSettings.GetDouble("Base.BoltCount", Data.AnchorBoltCount);
            Data.AnchorBoltCount = Math.Max(4, Math.Min(12, (int)bolts));
            Data.PedestalLength = UserSettings.GetDouble("Base.PedestalLength", Data.PedestalLength);
            Data.PedestalWidth = UserSettings.GetDouble("Base.PedestalWidth", Data.PedestalWidth);
            Data.PedestalDepth = UserSettings.GetDouble("Base.PedestalDepth", Data.PedestalDepth);
        }

        private void RememberBase()
        {
            UserSettings.SetString("Base.Type", Data.BaseType.ToString());
            UserSettings.SetDouble("Base.PlateThickness", Data.BasePlateThickness);
            UserSettings.SetDouble("Base.PlateMargin", Data.BasePlateMargin);
            UserSettings.SetDouble("Base.StiffenerHeight", Data.BaseStiffenerHeight);
            UserSettings.SetDouble("Base.BoltDia", Data.AnchorBoltDia);
            UserSettings.SetDouble("Base.BoltCount", Data.AnchorBoltCount);
            UserSettings.SetDouble("Base.PedestalLength", Data.PedestalLength);
            UserSettings.SetDouble("Base.PedestalWidth", Data.PedestalWidth);
            UserSettings.SetDouble("Base.PedestalDepth", Data.PedestalDepth);
            UserSettings.Save();
        }

        public static string BaseTypeName(ColumnBaseType t)
        {
            switch (t)
            {
                case ColumnBaseType.None: return "无基础/垫板";
                case ColumnBaseType.SimplePadPlate: return "简易钢垫板";
                case ColumnBaseType.HingedBasePlate: return "铰接柱脚(底板+地脚螺栓)";
                case ColumnBaseType.RigidStiffenedBase: return "刚接加劲柱脚(四面肋+螺栓)";
                case ColumnBaseType.ShoeBoxBase: return "靴座式柱脚(靴板+顶压板)";
                case ColumnBaseType.ConcretePedestalBase: return "混凝土基础墩+刚接柱脚";
                default: return t.ToString();
            }
        }

        private ColumnBaseType SelectedType
        {
            get
            {
                if (PanelBaseType != null)
                {
                    foreach (object child in PanelBaseType.Children)
                    {
                        if (child is System.Windows.Controls.RadioButton rb &&
                            rb.IsChecked == true &&
                            rb.Tag is ColumnBaseType bt)
                        {
                            return bt;
                        }
                    }
                }
                return ColumnBaseType.None;
            }
        }

        private void SelectBaseTypeRadio(ColumnBaseType target)
        {
            if (PanelBaseType == null) return;
            foreach (object child in PanelBaseType.Children)
            {
                if (child is System.Windows.Controls.RadioButton rb &&
                    rb.Tag is ColumnBaseType bt)
                {
                    rb.IsChecked = (bt == target);
                }
            }
        }

        private void OnBaseTypeRadioChecked(object sender, RoutedEventArgs e)
        {
            if (_initializing) return;
            UpdateState(immediate: true);
        }

        private void OnFieldChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
        {
            if (_initializing) return;
            UpdateState(immediate: false);
        }

        private void UpdateState(bool immediate = false)
        {
            ColumnBaseType t = SelectedType;
            bool hasSteelBase = t != ColumnBaseType.None;
            bool hasRibs = t == ColumnBaseType.RigidStiffenedBase || t == ColumnBaseType.ConcretePedestalBase ||
                           t == ColumnBaseType.ShoeBoxBase;
            bool hasBolts = t == ColumnBaseType.HingedBasePlate || t == ColumnBaseType.RigidStiffenedBase ||
                            t == ColumnBaseType.ShoeBoxBase || t == ColumnBaseType.ConcretePedestalBase;
            bool hasPedestal = t == ColumnBaseType.ConcretePedestalBase;

            TxtPlateThickness.IsEnabled = hasSteelBase;
            TxtPlateMargin.IsEnabled = hasSteelBase;
            TxtStiffenerHeight.IsEnabled = hasRibs;
            TxtBoltDia.IsEnabled = hasBolts;
            TxtBoltCount.IsEnabled = hasBolts;
            TxtPedestalLength.IsEnabled = hasPedestal;
            TxtPedestalWidth.IsEnabled = hasPedestal;
            TxtPedestalDepth.IsEnabled = hasPedestal;

            ReadFieldsInto(Data);
            TxtPreviewSummary.Text = BuildSummary();
            SchedulePreview(immediate);
        }

        private void SchedulePreview(bool immediate)
        {
            if (_previewHost == null || Data == null) return;
            var snapshot = Data.Clone();
            var inner = Preview?.InnerControl;
            var req = new BasePreviewRequest
            {
                Snapshot = snapshot,
                ShowBadge = Preview != null ? Preview.ShowBadge : true,
                FocusOnColumnBase = Preview != null && Preview.FocusOnColumnBase,
                SingleLineMode = inner != null ? inner.SingleLineMode : true,
                EnableHlr = inner != null ? inner.EnableHlr : true,
                YawRad = inner != null ? inner.CameraYawRad : Math.PI * 0.25,
                PitchRad = inner != null ? inner.CameraPitchRad : Math.PI * 0.196
            };
            string sig = SchematicInputSignature.ForStructureParams(
                snapshot, req.ShowBadge, req.FocusOnColumnBase, req.SingleLineMode, req.EnableHlr);
            _previewHost.Request(req, sig, immediate);
        }

        private static BasePreviewResult BuildBasePreview(BasePreviewRequest req, System.Threading.CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            var plan = DslSchematicWireframe.ToExecutionPlan(req.Snapshot, req.FocusOnColumnBase);
            token.ThrowIfCancellationRequested();
            string title = req.FocusOnColumnBase ? "柱脚细部示意" : req.Snapshot.StructureType.ToString();
            var wf = DslSchematicWireframe.BuildPrepared(
                plan,
                recipe: null,
                parameterValues: null,
                selectedParameterName: null,
                title: title,
                labelFormatter: null,
                singleLineMode: req.SingleLineMode,
                enableHlr: req.EnableHlr,
                yawRad: req.YawRad,
                pitchRad: req.PitchRad);
            token.ThrowIfCancellationRequested();
            return new BasePreviewResult
            {
                Snapshot = req.Snapshot,
                Plan = plan,
                Wireframe = wf
            };
        }

        private void ApplyBasePreview(BasePreviewResult res)
        {
            if (res == null || res.Snapshot == null || Preview == null) return;
            if (Preview.IsLoaded)
            {
                Preview.ApplyPreparedWireframe(res.Snapshot, res.Plan, res.Wireframe);
            }
        }

        private void ReadFieldsInto(SteelStructureParams p)
        {
            p.BaseType = SelectedType;
            p.BasePlateThickness = Parse(TxtPlateThickness.Text, p.BasePlateThickness, 6, 80);
            p.BasePlateMargin = Parse(TxtPlateMargin.Text, p.BasePlateMargin, 20, 800);
            p.BaseStiffenerHeight = Parse(TxtStiffenerHeight.Text, p.BaseStiffenerHeight, 60, 1200);
            p.AnchorBoltDia = Parse(TxtBoltDia.Text, p.AnchorBoltDia, 12, 64);
            p.AnchorBoltCount = Math.Max(4, Math.Min(12, (int)Parse(TxtBoltCount.Text, p.AnchorBoltCount, 4, 12)));
            p.PedestalLength = Parse(TxtPedestalLength.Text, p.PedestalLength, 200, 10000);
            p.PedestalWidth = Parse(TxtPedestalWidth.Text, p.PedestalWidth, 200, 10000);
            p.PedestalDepth = Parse(TxtPedestalDepth.Text, p.PedestalDepth, 100, 6000);
        }

        private static double Parse(string text, double fallback, double min, double max)
        {
            if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double v))
                return fallback;
            return Math.Max(min, Math.Min(max, v));
        }

        private string BuildSummary()
        {
            if (Data.BaseType == ColumnBaseType.None) return "当前构件不附加柱脚/垫板。";
            string sec = _profile == null ? "" : $"截面 {_profile.Name}";
            double px = (_profile?.H ?? 200) + Data.BasePlateMargin * 2.0;
            double py = (_profile?.B ?? 160) + Data.BasePlateMargin * 2.0;
            string s = $"{sec}  底板 {px:0}×{py:0}×{Data.BasePlateThickness:0}mm，" +
                       $"外扩 {Data.BasePlateMargin:0}mm";
            if (Data.BaseType == ColumnBaseType.ConcretePedestalBase)
                s += $"；混凝土墩 {Data.PedestalLength:0}×{Data.PedestalWidth:0}×深{Data.PedestalDepth:0}mm";
            return s;
        }

        private void OnRecommendClick(object sender, RoutedEventArgs e)
        {
            double h = _profile?.H ?? 200.0;
            ColumnBaseType t = SelectedType;
            _initializing = true;

            Data.BasePlateThickness = h >= 350 ? 30 : h >= 250 ? 25 : h >= 180 ? 20 : 16;
            Data.BasePlateMargin = Math.Max(100.0, Math.Round(h * 0.6 / 10.0) * 10.0);
            Data.BaseStiffenerHeight = Math.Max(180.0, Math.Round(h * 0.9 / 10.0) * 10.0);
            Data.AnchorBoltDia = h >= 350 ? 30 : h >= 250 ? 24 : 20;
            Data.AnchorBoltCount = h >= 350 ? 8 : 4;
            double plateX = h + Data.BasePlateMargin * 2.0;
            double plateY = (_profile?.B ?? h) + Data.BasePlateMargin * 2.0;
            Data.PedestalLength = Math.Round((Math.Max(plateX, 400) + 300) / 50) * 50;
            Data.PedestalWidth = Math.Round((Math.Max(plateY, 400) + 300) / 50) * 50;
            Data.PedestalDepth = 600;

            TxtPlateThickness.Text = Data.BasePlateThickness.ToString("0.#", CultureInfo.InvariantCulture);
            TxtPlateMargin.Text = Data.BasePlateMargin.ToString("0.#", CultureInfo.InvariantCulture);
            TxtStiffenerHeight.Text = Data.BaseStiffenerHeight.ToString("0.#", CultureInfo.InvariantCulture);
            TxtBoltDia.Text = Data.AnchorBoltDia.ToString("0.#", CultureInfo.InvariantCulture);
            TxtBoltCount.Text = Data.AnchorBoltCount.ToString(CultureInfo.InvariantCulture);
            TxtPedestalLength.Text = Data.PedestalLength.ToString("0.#", CultureInfo.InvariantCulture);
            TxtPedestalWidth.Text = Data.PedestalWidth.ToString("0.#", CultureInfo.InvariantCulture);
            TxtPedestalDepth.Text = Data.PedestalDepth.ToString("0.#", CultureInfo.InvariantCulture);
            _initializing = false;

            if (t == ColumnBaseType.None) SelectBaseTypeRadio(ColumnBaseType.RigidStiffenedBase);
            UpdateState(immediate: true);
            TxtHint.Text = "已按当前截面推荐常用尺寸，可继续手动调整。";
        }

        private void OnConfirmClick(object sender, RoutedEventArgs e)
        {
            if (SelectedType != ColumnBaseType.None && Data.BasePlateMargin < 40)
            {
                TxtError.Text = "底板外扩边距不应小于 40 mm。";
                return;
            }
            ReadFieldsInto(Data);
            RememberBase();
            DialogResult = true;
        }
    }

    /// <summary>轻量柱脚立面示意图（直接 OnRender 绘制，不使用 Canvas 布局）。</summary>
    public sealed class ColumnBasePreviewControl : FrameworkElement
    {
        public SteelStructureParams Data { get; set; }
        public SectionProfile Profile { get; set; }

        private static readonly Brush CanvasBrush = Freeze(new SolidColorBrush(Color.FromRgb(248, 250, 252)));
        private static readonly Pen BorderPen = Freeze(new Pen(new SolidColorBrush(Color.FromRgb(203, 213, 225)), 1));
        private static readonly Pen SteelPen = Freeze(new Pen(new SolidColorBrush(Color.FromRgb(15, 108, 189)), 2.2));
        private static readonly Brush SteelFill = Freeze(new SolidColorBrush(Color.FromRgb(219, 234, 254)));
        private static readonly Brush PlateBrush = Freeze(new SolidColorBrush(Color.FromRgb(71, 85, 105)));
        private static readonly Brush RibBrush = Freeze(new SolidColorBrush(Color.FromRgb(100, 116, 139)));
        private static readonly Brush ConcreteBrush = Freeze(new SolidColorBrush(Color.FromRgb(226, 232, 240)));
        private static readonly Pen ConcretePen = Freeze(new Pen(new SolidColorBrush(Color.FromRgb(148, 163, 184)), 1.4));
        private static readonly Pen BoltPen = Freeze(new Pen(new SolidColorBrush(Color.FromRgb(30, 41, 59)), 2.0));
        private static readonly Pen DimPen = Freeze(new Pen(new SolidColorBrush(Color.FromRgb(217, 119, 6)), 1.2));
        private static readonly Brush DimTextBrush = Freeze(new SolidColorBrush(Color.FromRgb(180, 83, 9)));
        private static readonly Brush LabelBrush = Freeze(new SolidColorBrush(Color.FromRgb(30, 41, 59)));
        private static readonly Brush HintBrush = Freeze(new SolidColorBrush(Color.FromRgb(71, 85, 105)));

        private static T Freeze<T>(T freezable) where T : Freezable
        {
            freezable.Freeze();
            return freezable;
        }

        protected override void OnRender(DrawingContext dc)
        {
            base.OnRender(dc);
            double w = ActualWidth;
            double h = ActualHeight;
            if (w < 40 || h < 40) return;

            dc.DrawRoundedRectangle(CanvasBrush, BorderPen, new Rect(0.5, 0.5, w - 1, h - 1), 4, 4);
            if (Data == null) return;

            double margin = Math.Max(Data.BasePlateMargin, 20);
            double secH = Profile?.H ?? 200;
            double secB = Profile?.B ?? 160;
            double plateW = secH + margin * 2;
            double plateT = Math.Max(Data.BasePlateThickness, 8);
            double pedW = Data.BaseType == ColumnBaseType.ConcretePedestalBase
                ? Math.Max(Data.PedestalLength, plateW) : 0;
            double maxW = Math.Max(plateW, pedW > 0 ? pedW : plateW);
            double pedDepth = Data.BaseType == ColumnBaseType.ConcretePedestalBase
                ? Math.Max(Data.PedestalDepth, 100) : 0;
            double colHeight = Math.Max(Data.Height, 200);
            double modelH = colHeight + pedDepth + plateT;
            double scale = Math.Min((w - 130) / maxW, (h - 110) / modelH);
            double cx = w * 0.5;
            double columnTop = 44.0;
            double groundY = columnTop + colHeight * scale;
            double tH = Data.BaseType == ColumnBaseType.None ? 0.0 : Math.Max(plateT * scale, 6.0);

            double colHalf = Math.Max(secH * 0.5 * scale, 9.0);
            double platePx = Math.Max(plateW * scale, colHalf * 2.0 + 18.0);
            double pedPx = Math.Max(pedW * scale, platePx + 18.0);

            if (Data.BaseType == ColumnBaseType.ConcretePedestalBase)
            {
                double dH = pedDepth * scale;
                var rect = new Rect(cx - pedPx * 0.5, groundY + tH, pedPx, dH);
                dc.DrawRectangle(ConcreteBrush, ConcretePen, rect);
                for (double yy = rect.Top + 12; yy < rect.Bottom - 4; yy += 12)
                {
                    dc.DrawLine(new Pen(new SolidColorBrush(Color.FromArgb(60, 148, 163, 184)), 1),
                        new Point(rect.Left + 2, yy), new Point(rect.Right - 2, yy));
                }
            }

            dc.DrawRectangle(SteelFill, SteelPen, new Rect(cx - colHalf, columnTop, colHalf * 2, groundY - columnTop));
            dc.DrawLine(SteelPen, new Point(cx - colHalf, columnTop), new Point(cx + colHalf, columnTop));

            if (Data.BaseType != ColumnBaseType.None)
            {
                dc.DrawRectangle(PlateBrush, BorderPen, new Rect(cx - platePx * 0.5, groundY, platePx, tH));

                bool ribs = Data.BaseType == ColumnBaseType.RigidStiffenedBase ||
                            Data.BaseType == ColumnBaseType.ConcretePedestalBase ||
                            Data.BaseType == ColumnBaseType.ShoeBoxBase;
                if (ribs)
                {
                    double ribH = Math.Max(Math.Max(Data.BaseStiffenerHeight, 80) * scale, 12.0);
                    double ribW = Math.Max(margin * 0.7 * scale, 10.0);
                    DrawTriangle(dc, RibBrush, SteelPen, cx - colHalf, groundY, cx - colHalf - ribW, groundY, cx - colHalf, groundY - ribH);
                    DrawTriangle(dc, RibBrush, SteelPen, cx + colHalf, groundY, cx + colHalf + ribW, groundY, cx + colHalf, groundY - ribH);
                }

                if (Data.BaseType == ColumnBaseType.ShoeBoxBase)
                {
                    double shoeH = Math.Max(Math.Max(Data.BaseStiffenerHeight, 180) * scale, 16.0);
                    double shoeT = Math.Max(14 * scale, 4.0);
                    double half = Math.Max(platePx * 0.5 * 0.75, colHalf + 8.0);
                    dc.DrawRectangle(RibBrush, SteelPen, new Rect(cx - half, groundY - shoeH, shoeT, shoeH));
                    dc.DrawRectangle(RibBrush, SteelPen, new Rect(cx + half - shoeT, groundY - shoeH, shoeT, shoeH));
                }

                bool bolts = Data.BaseType != ColumnBaseType.SimplePadPlate;
                if (bolts)
                {
                    double inset = Math.Min(platePx * 0.5 - 10.0, Math.Max(plateW * 0.5 - Math.Min(70, plateW * 0.15), 30) * scale);
                    inset = Math.Max(inset, 10.0);
                    double boltLen = Math.Max(75 * scale, 11.0);
                    foreach (double sign in new[] { -1.0, 1.0 })
                    {
                        double bx = cx + sign * inset;
                        dc.DrawLine(BoltPen, new Point(bx, groundY - boltLen * 0.35), new Point(bx, groundY + tH + boltLen * 0.65));
                        dc.DrawRectangle(Brushes.White, BoltPen, new Rect(bx - 5, groundY - boltLen * 0.35, 10, 5));
                    }
                }
            }

            // 与既有参数化示意图一致的橙色尺寸线与文字
            double bottomY = groundY + tH + pedDepth * scale;
            double dimY = Math.Min(h - 30, bottomY + 26);
            double halfPlate = platePx * 0.5;
            DrawDimension(dc, cx - halfPlate, dimY, cx + halfPlate, dimY, $"B={plateW:0}", true);
            DrawDimension(dc, cx - halfPlate - 26, groundY + tH, cx - halfPlate - 26, columnTop, $"H={Data.Height:0}", false);
            if (pedDepth > 0)
                DrawDimension(dc, cx + halfPlate + 26, groundY + tH, cx + halfPlate + 26, bottomY, $"埋深={pedDepth:0}", false);

            DrawLabel(dc, $"柱 {Profile?.Name ?? "型钢"}", 12, 12, LabelBrush);
            DrawLabel(dc, $"底板 {plateW:0}×{(Profile?.B ?? secB) + margin * 2:0}×{Data.BasePlateThickness:0}", 12, h - 22, HintBrush);
        }

        private static void DrawTriangle(DrawingContext dc, Brush fill, Pen pen, double x1, double y1, double x2, double y2, double x3, double y3)
        {
            var geo = new StreamGeometry();
            using (StreamGeometryContext ctx = geo.Open())
            {
                ctx.BeginFigure(new Point(x1, y1), true, true);
                ctx.LineTo(new Point(x2, y2), true, false);
                ctx.LineTo(new Point(x3, y3), true, false);
            }
            geo.Freeze();
            dc.DrawGeometry(fill, pen, geo);
        }

        private static void DrawLabel(DrawingContext dc, string text, double x, double y, Brush brush)
        {
            var ft = new FormattedText(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                new Typeface("Microsoft YaHei"), 11, brush, 1.0);
            dc.DrawText(ft, new Point(x, y));
        }

        private static void DrawDimension(
            DrawingContext dc,
            double x1, double y1, double x2, double y2,
            string text, bool horizontal)
        {
            dc.DrawLine(DimPen, new Point(x1, y1), new Point(x2, y2));
            if (horizontal)
            {
                dc.DrawLine(DimPen, new Point(x1, y1 - 4), new Point(x1, y1 + 4));
                dc.DrawLine(DimPen, new Point(x2, y2 - 4), new Point(x2, y2 + 4));
            }
            else
            {
                dc.DrawLine(DimPen, new Point(x1 - 4, y1), new Point(x1 + 4, y1));
                dc.DrawLine(DimPen, new Point(x2 - 4, y2), new Point(x2 + 4, y2));
            }

            var ft = new FormattedText(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                new Typeface("Microsoft YaHei"), 10.5, DimTextBrush, 1.0);
            double tx = horizontal ? (x1 + x2) * 0.5 - ft.Width * 0.5 : x1 + 6;
            double ty = horizontal ? y1 - ft.Height - 3 : (y1 + y2) * 0.5 - ft.Height * 0.5;
            dc.DrawText(ft, new Point(tx, ty));
        }
    }
}

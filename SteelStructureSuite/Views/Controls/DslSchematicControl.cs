using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Services.Dsl;

namespace SteelStructureSuite.Views.Controls
{
    /// <summary>
    /// DSL 参数化总成交互式三维轴测示意图控件（仅负责投影、绘制与交互；图元与参数映射全部委托给 DslSchematicWireframe）：
    /// 1. 支持鼠标左键拖拽旋转、滚轮缩放、一键切换视角（等轴测/正视/侧视/俯视/自适应）；
    /// 2. 支持选中参数联动高亮受影响的全部节点，并绘制带「参数名 + 当前值 + 单位」的引线标注；
    /// 3. 支持点击图上标注反向定位到属性网格对应参数行。
    /// </summary>
    public sealed class DslSchematicControl : Border
    {
        public sealed class DimLabel
        {
            public string Label { get; set; }
            public string ValueText { get; set; }
            public string AxisHint { get; set; } // "X", "Y", "Z", or empty
        }

        public event Action<string> CalloutClicked;

        private readonly Canvas _canvas;
        private readonly Grid _root;
        private readonly UIElement _toolbar;

        private bool _showToolbar = true;
        private bool _showFrameAndTitle = true;
        private bool _singleLineMode = true;
        private bool _enableHlr = true;
        private bool _twoDimMode = false;

        private Button _btn3DMode;
        private Button _btn2DMode;

        /// <summary>是否切换为二维单线 + 工程符号双视图模式（左正立面 + 右俯视平面）。</summary>
        public bool TwoDimMode
        {
            get { return _twoDimMode; }
            set
            {
                if (_twoDimMode == value) return;
                _twoDimMode = value;
                UpdateModeButtonVisuals();
                Redraw(skipHlrCompute: true);
            }
        }

        private ModelingExecutionPlan _lastPlan;
        private AssemblyParameterRecipe _lastRecipe;
        private IReadOnlyDictionary<string, string> _lastParamValues;
        private Func<AssemblyParameterDefinition, string> _lastLabelFormatter;
        private IReadOnlyList<DimLabel> _lastFallbackDims;
        private string _lastTitle;
        private string _selectedParameterName;
        private ISet<string> _fallbackHighlightNodeIds;
        private WireframeModel _currentWireframe;

        /// <summary>二维单线视图的尺寸/构件命中区（每次重绘后重建）。</summary>
        private readonly List<Schematic2DHitTarget> _hitTargets2D =
            new List<Schematic2DHitTarget>();

        // 交互相机参数（参数更新时保持不变，确保过渡平稳不跳动）
        private double _yawRad = Math.PI * 0.25;      // 绕 Z 轴水平旋转
        private double _pitchRad = Math.PI * 0.196;   // 俯仰角 (~35.26° 标准等轴测)
        private double _zoom = 1.0;
        private bool _dragging;
        private Point _lastMouse;
        private readonly DispatcherTimer _hlrDebounceTimer;

        // 严格遵循单一强调色 #2F6F9F 与中性灰阶，无渐变阴影、无装饰图标
        private static readonly Brush BgBrush = Freeze(new SolidColorBrush(Color.FromRgb(255, 255, 255)));
        private static readonly Brush BorderLineBrush = Freeze(new SolidColorBrush(Color.FromRgb(203, 213, 225)));
        private static readonly Brush ToolbarBgBrush = Freeze(new SolidColorBrush(Color.FromRgb(247, 247, 247)));
        private static readonly Brush AccentBrush = Freeze(new SolidColorBrush(Color.FromRgb(47, 111, 159)));         // #2F6F9F
        private static readonly Brush InkBrush = Freeze(new SolidColorBrush(Color.FromRgb(17, 24, 39)));              // 墨线
        private static readonly Brush DimensionBrush = Freeze(new SolidColorBrush(Color.FromRgb(55, 65, 81)));        // 尺寸线
        private static readonly Brush FrameBrush = Freeze(new SolidColorBrush(Color.FromRgb(30, 41, 59)));            // 图框
        private static readonly Brush AccentSoftBgBrush = Freeze(new SolidColorBrush(Color.FromRgb(238, 244, 248)));
        private static readonly Brush PrimaryLineBrush = Freeze(new SolidColorBrush(Color.FromRgb(30, 41, 59)));
        private static readonly Brush SecondaryLineBrush = Freeze(new SolidColorBrush(Color.FromRgb(71, 85, 105)));
        private static readonly Brush PlateLineBrush = Freeze(new SolidColorBrush(Color.FromRgb(100, 116, 139)));
        private static readonly Brush RefLineBrush = Freeze(new SolidColorBrush(Color.FromRgb(148, 163, 184)));
        private static readonly Brush DimmedBrush = Freeze(new SolidColorBrush(Color.FromRgb(203, 213, 225)));
        private static readonly Brush CalloutLineBrush = Freeze(new SolidColorBrush(Color.FromRgb(100, 116, 139)));
        private static readonly Brush CalloutBgBrush = Freeze(new SolidColorBrush(Color.FromArgb(240, 255, 255, 255)));
        private static readonly Brush TitleBrush = Freeze(new SolidColorBrush(Color.FromRgb(30, 41, 59)));
        private static readonly Brush MutedBrush = Freeze(new SolidColorBrush(Color.FromRgb(100, 116, 139)));

        private static Brush Freeze(SolidColorBrush b)
        {
            if (b.CanFreeze) b.Freeze();
            return b;
        }

        public WireframeModel CurrentWireframe { get { return _currentWireframe; } }
        public double CameraYawRad { get { return _yawRad; } }
        public double CameraPitchRad { get { return _pitchRad; } }
        public double CameraZoom { get { return _zoom; } }

        /// <summary>是否显示顶部视角切换工具栏。</summary>
        public bool ShowToolbar
        {
            get { return _showToolbar; }
            set
            {
                if (_showToolbar == value) return;
                _showToolbar = value;
                if (_toolbar != null)
                    _toolbar.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
                Redraw(skipHlrCompute: true);
            }
        }

        /// <summary>是否绘制工业制图图框、标题栏与三元轴（缩略图模式可关闭）。</summary>
        public bool ShowFrameAndTitle
        {
            get { return _showFrameAndTitle; }
            set
            {
                if (_showFrameAndTitle == value) return;
                _showFrameAndTitle = value;
                Redraw(skipHlrCompute: true);
            }
        }

        /// <summary>是否启用单线简化模式（默认开启，型钢收束为轴线、钢板收束为外轮廓，去除实体盒子感）。</summary>
        public bool SingleLineMode
        {
            get { return _singleLineMode; }
            set
            {
                if (_singleLineMode == value) return;
                _singleLineMode = value;
                RebuildWireframeAndRedraw();
            }
        }

        /// <summary>是否启用纯 C# 确定性消隐（被遮挡线段淡化虚线显示）。</summary>
        public bool EnableHlr
        {
            get { return _enableHlr; }
            set
            {
                if (_enableHlr == value) return;
                _enableHlr = value;
                Redraw();
            }
        }

        public DslSchematicControl()
        {
            HorizontalAlignment = HorizontalAlignment.Stretch;
            VerticalAlignment = VerticalAlignment.Stretch;
            MinHeight = 80;
            MinWidth = 80;
            Background = BgBrush;
            BorderBrush = BorderLineBrush;
            BorderThickness = new Thickness(1);
            CornerRadius = new CornerRadius(3);
            ClipToBounds = true;

            _root = new Grid();
            _root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            _root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            _toolbar = BuildViewToolbar();
            Grid.SetRow(_toolbar, 0);
            _root.Children.Add(_toolbar);

            _canvas = new Canvas
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch,
                Background = Brushes.Transparent,
                Cursor = Cursors.Hand
            };
            _hlrDebounceTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(90) };
            _hlrDebounceTimer.Tick += (_, __) =>
            {
                _hlrDebounceTimer.Stop();
                if (!_dragging && _enableHlr && _currentWireframe != null)
                {
                    Redraw(skipHlrCompute: false);
                }
            };

            _canvas.MouseLeftButtonDown += (_, e) =>
            {
                if (e.Handled) return;
                if (_twoDimMode && _hitTargets2D.Count > 0)
                {
                    var hitKey = DslSchematic2DRenderer.HitTest(_hitTargets2D, e.GetPosition(_canvas));
                    if (!string.IsNullOrEmpty(hitKey))
                    {
                        _selectedParameterName = hitKey;
                        CalloutClicked?.Invoke(hitKey);
                        Redraw(skipHlrCompute: true);
                        e.Handled = true;
                        return;
                    }
                }
                _dragging = true;
                _hlrDebounceTimer.Stop();
                _lastMouse = e.GetPosition(_canvas);
                _canvas.CaptureMouse();
            };
            _canvas.MouseLeftButtonUp += (_, __) =>
            {
                bool wasDragging = _dragging;
                _dragging = false;
                if (_canvas.IsMouseCaptured)
                    _canvas.ReleaseMouseCapture();
                if (wasDragging && _enableHlr && _currentWireframe != null)
                {
                    _hlrDebounceTimer.Stop();
                    _hlrDebounceTimer.Start();
                }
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
                Redraw(skipHlrCompute: true);
            };
            _canvas.MouseWheel += (_, e) =>
            {
                double factor = e.Delta > 0 ? 1.12 : (1.0 / 1.12);
                _zoom = Math.Max(0.35, Math.Min(5.0, _zoom * factor));
                Redraw(skipHlrCompute: true);
            };

            Grid.SetRow(_canvas, 1);
            _root.Children.Add(_canvas);
            Child = _root;
            SizeChanged += (_, __) => Redraw(skipHlrCompute: true);
            Unloaded += (_, __) => _hlrDebounceTimer.Stop();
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

            Func<string, Action, Button> addBtn = delegate (string text, Action onClick)
            {
                var btn = new Button
                {
                    Content = text,
                    FontSize = 11,
                    Padding = new Thickness(6, 1, 6, 1),
                    Margin = new Thickness(0, 0, 4, 0),
                    Background = Brushes.White,
                    Foreground = TitleBrush,
                    BorderBrush = BorderLineBrush,
                    BorderThickness = new Thickness(1),
                    Cursor = Cursors.Hand
                };
                btn.Click += (_, __) => { onClick(); UpdateModeButtonVisuals(); Redraw(); };
                sp.Children.Add(btn);
                return btn;
            };

            addBtn("等轴测", () => { _yawRad = Math.PI * 0.25; _pitchRad = Math.PI * 0.196; _zoom = 1.0; });
            addBtn("正视", () => { _yawRad = 0; _pitchRad = 0; _zoom = 1.0; });
            addBtn("侧视", () => { _yawRad = Math.PI * 0.5; _pitchRad = 0; _zoom = 1.0; });
            addBtn("俯视", () => { _yawRad = 0; _pitchRad = Math.PI * 0.49; _zoom = 1.0; });
            addBtn("自适应", () => { _zoom = 1.0; });
            sp.Children.Add(new Border { Width = 1, Margin = new Thickness(4, 2, 6, 2), Background = BorderLineBrush });
            _btn3DMode = addBtn("3D 交互预览", () => { _twoDimMode = false; });
            _btn2DMode = addBtn("2D 单线简图", () => { _twoDimMode = true; });
            UpdateModeButtonVisuals();

            bar.Child = sp;
            return bar;
        }

        private void UpdateModeButtonVisuals()
        {
            if (_btn3DMode != null)
            {
                bool active3d = !_twoDimMode;
                _btn3DMode.BorderBrush = active3d ? AccentBrush : BorderLineBrush;
                _btn3DMode.Foreground = active3d ? AccentBrush : TitleBrush;
                _btn3DMode.Background = active3d ? AccentSoftBgBrush : Brushes.White;
                _btn3DMode.FontWeight = active3d ? FontWeights.SemiBold : FontWeights.Normal;
            }
            if (_btn2DMode != null)
            {
                bool active2d = _twoDimMode;
                _btn2DMode.BorderBrush = active2d ? AccentBrush : BorderLineBrush;
                _btn2DMode.Foreground = active2d ? AccentBrush : TitleBrush;
                _btn2DMode.Background = active2d ? AccentSoftBgBrush : Brushes.White;
                _btn2DMode.FontWeight = active2d ? FontWeights.SemiBold : FontWeights.Normal;
            }
        }

        /// <summary>
        /// 兼容既有调用方的重载（无 recipe 时仍使用 DslSchematicWireframe 构建全部 14 种 IR op 真实线框）。
        /// </summary>
        public void RenderPlan(
            ModelingExecutionPlan plan,
            IReadOnlyList<DimLabel> dims = null,
            string title = null,
            ISet<string> highlightNodeIds = null)
        {
            _lastPlan = plan;
            _lastRecipe = null;
            _lastParamValues = null;
            _lastLabelFormatter = null;
            _lastFallbackDims = dims;
            _lastTitle = title;
            _selectedParameterName = null;
            _fallbackHighlightNodeIds = highlightNodeIds != null && highlightNodeIds.Count > 0 ? highlightNodeIds : null;
            RebuildWireframeAndRedraw();
        }

        /// <summary>
        /// 带配方绑定与参数联动的完整渲染入口。
        /// </summary>
        public void RenderPlan(
            ModelingExecutionPlan plan,
            AssemblyParameterRecipe recipe,
            IReadOnlyDictionary<string, string> parameterValues,
            string selectedParameterName = null,
            string title = null,
            ISet<string> highlightNodeIds = null,
            Func<AssemblyParameterDefinition, string> labelFormatter = null)
        {
            _lastPlan = plan;
            _lastRecipe = recipe;
            _lastParamValues = parameterValues;
            _lastLabelFormatter = labelFormatter;
            _lastFallbackDims = null;
            _lastTitle = title;
            _selectedParameterName = string.IsNullOrWhiteSpace(selectedParameterName) ? null : selectedParameterName.Trim();
            _fallbackHighlightNodeIds = highlightNodeIds != null && highlightNodeIds.Count > 0 ? highlightNodeIds : null;
            RebuildWireframeAndRedraw();
        }

        /// <summary>
        /// 切换当前选中/悬停参数（保持当前相机视角不变，平稳刷新高亮与引线标注）。
        /// </summary>
        public void SetSelectedParameter(string parameterName, ISet<string> fallbackHighlightNodeIds = null)
        {
            string normalized = string.IsNullOrWhiteSpace(parameterName) ? null : parameterName.Trim();
            bool fallbackChanged = false;
            if (fallbackHighlightNodeIds != null)
            {
                var nextFallback = fallbackHighlightNodeIds.Count > 0 ? fallbackHighlightNodeIds : null;
                if (!ReferenceEquals(_fallbackHighlightNodeIds, nextFallback))
                {
                    if (_fallbackHighlightNodeIds == null || nextFallback == null ||
                        _fallbackHighlightNodeIds.Count != nextFallback.Count ||
                        !_fallbackHighlightNodeIds.SetEquals(nextFallback))
                    {
                        _fallbackHighlightNodeIds = nextFallback;
                        fallbackChanged = true;
                    }
                }
            }
            if (string.Equals(_selectedParameterName, normalized, StringComparison.Ordinal) && !fallbackChanged)
            {
                return;
            }
            _selectedParameterName = normalized;
            if (_currentWireframe != null)
            {
                DslSchematicWireframe.ApplySelectionOverlay(_currentWireframe, _lastRecipe, _lastParamValues, _selectedParameterName);
                Redraw(skipHlrCompute: true);
            }
        }

        /// <summary>
        /// 应用后台线程已构建完成（含简化与消隐）的线框结果，仅在 UI 线程替换引用并重绘，不触发几何重建。
        /// </summary>
        public void ApplyPreparedWireframe(
            ModelingExecutionPlan plan,
            WireframeModel wireframe,
            AssemblyParameterRecipe recipe = null,
            IReadOnlyDictionary<string, string> parameterValues = null,
            string selectedParameterName = null,
            string title = null,
            ISet<string> highlightNodeIds = null,
            Func<AssemblyParameterDefinition, string> labelFormatter = null)
        {
            _hlrDebounceTimer.Stop();
            _lastPlan = plan;
            _lastRecipe = recipe;
            _lastParamValues = parameterValues;
            _lastLabelFormatter = labelFormatter;
            _lastFallbackDims = null;
            _lastTitle = title;
            string effectiveSelected = selectedParameterName != null
                ? (string.IsNullOrWhiteSpace(selectedParameterName) ? null : selectedParameterName.Trim())
                : _selectedParameterName;
            _selectedParameterName = effectiveSelected;
            _fallbackHighlightNodeIds = highlightNodeIds != null && highlightNodeIds.Count > 0 ? highlightNodeIds : null;
            _currentWireframe = wireframe;

            if (_currentWireframe != null && recipe != null)
            {
                DslSchematicWireframe.ApplySelectionOverlay(_currentWireframe, _lastRecipe, _lastParamValues, _selectedParameterName);
            }

            bool hlrReady = !_enableHlr || (
                _currentWireframe != null &&
                _currentWireframe.HlrApplied &&
                !double.IsNaN(_currentWireframe.HlrYawRad) &&
                !double.IsNaN(_currentWireframe.HlrPitchRad) &&
                Math.Abs(_currentWireframe.HlrYawRad - _yawRad) <= 1e-6 &&
                Math.Abs(_currentWireframe.HlrPitchRad - _pitchRad) <= 1e-6);
            Redraw(skipHlrCompute: hlrReady);
        }

        /// <summary>
        /// 仅按当前缓存线框与消隐状态重绘（窗口缩放等场景使用，不重建几何也不重算 HLR）。
        /// </summary>
        public void RedrawOnly()
        {
            Redraw(skipHlrCompute: true);
        }

        /// <summary>
        /// 统一内置参数化构件渲染入口（通过 DslSchematicWireframe.ToExecutionPlan 适配后复用同一条单线简化 + 消隐管线）。
        /// </summary>
        public void RenderStructure(SteelStructureParams p, bool showBadge = true, bool focusOnColumnBase = false)
        {
            _showFrameAndTitle = showBadge;
            _showToolbar = showBadge || focusOnColumnBase;
            if (_toolbar != null)
                _toolbar.Visibility = _showToolbar ? Visibility.Visible : Visibility.Collapsed;

            if (p == null)
            {
                _lastPlan = null;
                _lastRecipe = null;
                _lastParamValues = null;
                _lastLabelFormatter = null;
                _lastFallbackDims = null;
                _lastTitle = null;
                _selectedParameterName = null;
                _fallbackHighlightNodeIds = null;
                _currentWireframe = null;
                Redraw();
                return;
            }

            _lastPlan = DslSchematicWireframe.ToExecutionPlan(p, focusOnColumnBase);
            _lastRecipe = null;
            _lastParamValues = null;
            _lastLabelFormatter = null;
            _lastFallbackDims = null;
            _lastTitle = focusOnColumnBase ? "柱脚细部示意" : p.StructureType.ToString();
            _selectedParameterName = null;
            _fallbackHighlightNodeIds = null;
            RebuildWireframeAndRedraw();
        }

        private void RebuildWireframeAndRedraw()
        {
            if (_lastPlan != null)
            {
                var wf = DslSchematicWireframe.Build(
                    _lastPlan,
                    _lastRecipe,
                    _lastParamValues,
                    _selectedParameterName,
                    _lastTitle,
                    _lastLabelFormatter);
                if (wf != null && _singleLineMode)
                    wf = DslSchematicWireframe.SimplifyToSingleLine(wf);
                _currentWireframe = wf;
            }
            else
            {
                _currentWireframe = null;
            }
            Redraw();
        }

        private HashSet<string> ResolveActiveHighlightNodes()
        {
            if (_currentWireframe != null &&
                !string.IsNullOrWhiteSpace(_selectedParameterName) &&
                _currentWireframe.ParameterBindings != null &&
                _currentWireframe.ParameterBindings.TryGetValue(_selectedParameterName, out var info) &&
                info.NodeIds != null && info.NodeIds.Count > 0)
            {
                return new HashSet<string>(info.NodeIds, StringComparer.Ordinal);
            }
            if (_fallbackHighlightNodeIds != null && _fallbackHighlightNodeIds.Count > 0)
            {
                return new HashSet<string>(_fallbackHighlightNodeIds, StringComparer.Ordinal);
            }
            return null;
        }

        private static Brush BrushForKind(WireSegmentKind kind)
        {
            switch (kind)
            {
                case WireSegmentKind.Primary:
                    return PrimaryLineBrush;
                case WireSegmentKind.Secondary:
                case WireSegmentKind.Brace:
                    return SecondaryLineBrush;
                case WireSegmentKind.Connection:
                case WireSegmentKind.Bolt:
                case WireSegmentKind.CutPlane:
                    return AccentBrush;
                case WireSegmentKind.Plate:
                case WireSegmentKind.Grating:
                    return PlateLineBrush;
                case WireSegmentKind.AxisGrid:
                case WireSegmentKind.GroupBounds:
                case WireSegmentKind.Reference:
                default:
                    return RefLineBrush;
            }
        }

        private void Redraw(bool skipHlrCompute = false)
        {
            double toolbarH = (_toolbar != null && _toolbar.Visibility == Visibility.Visible) ? 26 : 0;
            double w = _canvas.ActualWidth > 0 ? _canvas.ActualWidth : (!double.IsNaN(Width) && Width > 0 ? Width : ActualWidth);
            double h = _canvas.ActualHeight > 0 ? _canvas.ActualHeight : (!double.IsNaN(Height) && Height > 0 ? Height - toolbarH : ActualHeight - toolbarH);
            if (w < 30 || h < 30) return;

            var visuals = new List<UIElement>();

            if (_lastPlan == null || _lastPlan.Operations == null || _lastPlan.Operations.Count == 0)
            {
                AddCenteredMessage(visuals, "暂无可预览几何", w, h);
                CommitCanvas(visuals);
                return;
            }

            if (_currentWireframe == null || _currentWireframe.Segments == null || _currentWireframe.Segments.Count == 0 || !_currentWireframe.Bounds.IsValid)
            {
                AddCenteredMessage(visuals, "已解析参数，等待几何实体", w, h);
                CommitCanvas(visuals);
                return;
            }

            if (_twoDimMode)
            {
                // 与 3D 模式保持一致：优先高亮当前选中参数绑定的节点集合，无绑定时回退到 _fallbackHighlightNodeIds。
                var hiIds = ResolveActiveHighlightNodes();
                _hitTargets2D.Clear();
                DslSchematic2DRenderer.Render(visuals, _currentWireframe, w, h, hiIds, _lastTitle, _selectedParameterName, _hitTargets2D);
                CommitCanvas(visuals);
                return;
            }

            var bounds = _currentWireframe.Bounds;
            double minX = bounds.Min.X, minY = bounds.Min.Y, minZ = bounds.Min.Z;
            double maxX = bounds.Max.X, maxY = bounds.Max.Y, maxZ = bounds.Max.Z;
            double dx = Math.Max(1.0, maxX - minX);
            double dy = Math.Max(1.0, maxY - minY);
            double dz = Math.Max(1.0, maxZ - minZ);
            double cx = (minX + maxX) * 0.5;
            double cy = (minY + maxY) * 0.5;
            double cz = (minZ + maxZ) * 0.5;
            double diag = Math.Max(dx, Math.Max(dy, dz));

            double cyaw = Math.Cos(_yawRad), syaw = Math.Sin(_yawRad);
            double cp = Math.Cos(_pitchRad), sp = Math.Sin(_pitchRad);

            Func<WirePoint3, Point> projectRaw = delegate (WirePoint3 p)
            {
                double rx = p.X - cx, ry = p.Y - cy, rz = p.Z - cz;
                double x1 = rx * cyaw - ry * syaw;
                double y1 = rx * syaw + ry * cyaw;
                double y2 = y1 * sp - rz * cp;
                return new Point(x1, y2);
            };

            double dimOff = diag * 0.18;
            var fitPts = new List<WirePoint3>
            {
                new WirePoint3(minX, minY, minZ), new WirePoint3(maxX, minY, minZ),
                new WirePoint3(maxX, maxY, minZ), new WirePoint3(minX, maxY, minZ),
                new WirePoint3(minX, minY, maxZ), new WirePoint3(maxX, minY, maxZ),
                new WirePoint3(maxX, maxY, maxZ), new WirePoint3(minX, maxY, maxZ),
                new WirePoint3(minX - dimOff, minY - dimOff, minZ),
                new WirePoint3(maxX + dimOff, maxY + dimOff, maxZ)
            };
            if (_currentWireframe.Callouts != null)
            {
                foreach (var c in _currentWireframe.Callouts)
                {
                    if (c == null) continue;
                    if (c.OffsetPoint != null && c.OffsetPoint.IsFinite()) fitPts.Add(c.OffsetPoint);
                    if (c.IsDimensionSpan && c.OffsetEndPoint != null && c.OffsetEndPoint.IsFinite()) fitPts.Add(c.OffsetEndPoint);
                }
            }

            double pMinX = double.PositiveInfinity, pMaxX = double.NegativeInfinity;
            double pMinY = double.PositiveInfinity, pMaxY = double.NegativeInfinity;
            foreach (var bp in fitPts)
            {
                var pt = projectRaw(bp);
                if (pt.X < pMinX) pMinX = pt.X;
                if (pt.X > pMaxX) pMaxX = pt.X;
                if (pt.Y < pMinY) pMinY = pt.Y;
                if (pt.Y > pMaxY) pMaxY = pt.Y;
            }

            bool compactCard = !_showFrameAndTitle && (w < 200 || h < 160);
            double padLeft = compactCard ? 10 : 26;
            double padRight = compactCard ? 10 : 26;
            double padTop = compactCard ? 10 : (_showFrameAndTitle ? 30 : 16);
            double padBottom = compactCard ? 10 : (_showFrameAndTitle ? 34 : 18);
            double availW = Math.Max(40, w - padLeft - padRight);
            double availH = Math.Max(40, h - padTop - padBottom);
            double scale = Math.Min(availW / Math.Max(1.0, pMaxX - pMinX), availH / Math.Max(1.0, pMaxY - pMinY)) * _zoom;
            double pMidX = (pMinX + pMaxX) * 0.5;
            double pMidY = (pMinY + pMaxY) * 0.5;
            double offX = padLeft + availW * 0.5;
            double offY = padTop + availH * 0.5;

            Func<WirePoint3, Point> proj = delegate (WirePoint3 p)
            {
                var raw = projectRaw(p);
                return new Point(offX + (raw.X - pMidX) * scale, offY + (raw.Y - pMidY) * scale);
            };

            // 1. 纯 C# 确定性消隐（拖拽/缩放/悬停期间跳过重算，空闲防抖或后台构建时计算）
            if (_enableHlr)
            {
                if (!skipHlrCompute)
                {
                    DslSchematicWireframe.ApplyHlr(_currentWireframe, _yawRad, _pitchRad);
                }
            }
            else if (_currentWireframe.HlrApplied)
            {
                DslSchematicWireframe.ResetHlrState(_currentWireframe);
            }

            // 2. 绘制全部三维线段（遮挡消隐线在底层淡化虚线，可见线与高亮线在上层）
            var activeHighlight = ResolveActiveHighlightNodes();
            bool hasHighlight = activeHighlight != null && activeHighlight.Count > 0;
            var orderedSegs = _currentWireframe.Segments
                .OrderBy(x => (_enableHlr && x.IsHidden) ? 0 : 1)
                .ThenBy(x => x.Layer)
                .ThenBy(x => (hasHighlight && !string.IsNullOrEmpty(x.NodeId) && activeHighlight.Contains(x.NodeId)) ? 1 : 0);

            foreach (var s in orderedSegs)
            {
                bool isHi = hasHighlight && !string.IsNullOrEmpty(s.NodeId) && activeHighlight.Contains(s.NodeId);
                bool isHidden = _enableHlr && s.IsHidden && !isHi;
                Brush brush;
                double thick;
                if (isHidden)
                {
                    brush = DimmedBrush;
                    thick = Math.Max(0.7, s.Thickness * 0.65);
                }
                else
                {
                    brush = hasHighlight ? (isHi ? AccentBrush : DimmedBrush) : BrushForKind(s.Kind);
                    thick = hasHighlight
                        ? (isHi ? Math.Max(2.2, s.Thickness + 0.8) : Math.Max(0.75, s.Thickness * 0.65))
                        : s.Thickness;
                }
                var pa = proj(s.P0);
                var pb = proj(s.P1);
                var line = new Line
                {
                    X1 = pa.X,
                    Y1 = pa.Y,
                    X2 = pb.X,
                    Y2 = pb.Y,
                    Stroke = brush,
                    StrokeThickness = thick,
                    StrokeStartLineCap = PenLineCap.Round,
                    StrokeEndLineCap = PenLineCap.Round
                };
                if (isHidden) line.StrokeDashArray = new DoubleCollection { 3, 3 };
                else if (s.Dashed) line.StrokeDashArray = new DoubleCollection { 4, 3 };
                visuals.Add(line);
            }

            // 2. 绘制参数驱动引线/尺寸标注（优先 recipe 绑定标注；无绑定时回退到几何标注或传统三向包络）
            bool drewCallouts = false;
            if (_currentWireframe.Callouts != null && _currentWireframe.Callouts.Count > 0)
            {
                foreach (var c in _currentWireframe.Callouts)
                {
                    if (c == null) continue;
                    DrawCallout(visuals, c, proj, w, h);
                    drewCallouts = true;
                }
            }
            else if (_lastFallbackDims != null && _lastFallbackDims.Count > 0)
            {
                if (dx >= 10) DrawStaticSpanDim(visuals, proj(new WirePoint3(minX, minY, minZ)), proj(new WirePoint3(maxX, minY, minZ)), proj(new WirePoint3(minX, minY - dimOff * 0.6, minZ)), proj(new WirePoint3(maxX, minY - dimOff * 0.6, minZ)), BuildFallbackAxisLabel("X", "长/跨", dx, _lastFallbackDims));
                if (dy >= 10) DrawStaticSpanDim(visuals, proj(new WirePoint3(maxX, minY, minZ)), proj(new WirePoint3(maxX, maxY, minZ)), proj(new WirePoint3(maxX + dimOff * 0.6, minY, minZ)), proj(new WirePoint3(maxX + dimOff * 0.6, maxY, minZ)), BuildFallbackAxisLabel("Y", "宽/深", dy, _lastFallbackDims));
                if (dz >= 10) DrawStaticSpanDim(visuals, proj(new WirePoint3(maxX, maxY, minZ)), proj(new WirePoint3(maxX, maxY, maxZ)), proj(new WirePoint3(maxX + dimOff * 0.6, maxY + dimOff * 0.2, minZ)), proj(new WirePoint3(maxX + dimOff * 0.6, maxY + dimOff * 0.2, maxZ)), BuildFallbackAxisLabel("Z", "高", dz, _lastFallbackDims));
                drewCallouts = true;
            }

            if (!drewCallouts && !compactCard)
            {
                if (dx >= 10) DrawStaticSpanDim(visuals, proj(new WirePoint3(minX, minY, minZ)), proj(new WirePoint3(maxX, minY, minZ)), proj(new WirePoint3(minX, minY - dimOff * 0.6, minZ)), proj(new WirePoint3(maxX, minY - dimOff * 0.6, minZ)), "X " + dx.ToString("0") + " mm");
                if (dy >= 10) DrawStaticSpanDim(visuals, proj(new WirePoint3(maxX, minY, minZ)), proj(new WirePoint3(maxX, maxY, minZ)), proj(new WirePoint3(maxX + dimOff * 0.6, minY, minZ)), proj(new WirePoint3(maxX + dimOff * 0.6, maxY, minZ)), "Y " + dy.ToString("0") + " mm");
                if (dz >= 10) DrawStaticSpanDim(visuals, proj(new WirePoint3(maxX, maxY, minZ)), proj(new WirePoint3(maxX, maxY, maxZ)), proj(new WirePoint3(maxX + dimOff * 0.6, maxY + dimOff * 0.2, minZ)), proj(new WirePoint3(maxX + dimOff * 0.6, maxY + dimOff * 0.2, maxZ)), "Z " + dz.ToString("0") + " mm");
            }

            // 3. 图框 + 标题栏 + 三元轴（工业制图风格；缩略图或 ShowFrameAndTitle=false 时省略）
            if (_showFrameAndTitle && w >= 180 && h >= 160)
            {
                string viewName = "等轴测";
                if (Math.Abs(_pitchRad) > 1.2 && Math.Abs(_yawRad) < 0.25) viewName = "俯视";
                else if (Math.Abs(_pitchRad) < 0.2 && Math.Abs(_yawRad) < 0.25) viewName = "正视";
                else if (Math.Abs(_pitchRad) < 0.2 && Math.Abs(Math.Abs(_yawRad) - Math.PI * 0.5) < 0.2) viewName = "侧视";
                DrawDrawingFrame(visuals, w, h);
                DrawTitleBlock(visuals, w, h,
                    string.IsNullOrWhiteSpace(_lastTitle) ? "DSL 参数化示意图" : _lastTitle,
                    _currentWireframe.MemberCount,
                    dx, dy, dz,
                    viewName,
                    _selectedParameterName);
                AddTriad(visuals, 30, h - 26, cyaw, syaw, cp, sp);
            }

            // 一次性替换子元素，避免增量清屏闪烁
            CommitCanvas(visuals);
        }

        private void CommitCanvas(List<UIElement> visuals)
        {
            _canvas.Children.Clear();
            for (int i = 0; i < visuals.Count; i++)
            {
                _canvas.Children.Add(visuals[i]);
            }
        }

        private void DrawCallout(List<UIElement> visuals, DimCallout c, Func<WirePoint3, Point> proj, double canvasW, double canvasH)
        {
            Brush ink = c.IsHighlighted ? AccentBrush : InkBrush;
            Brush thinInk = c.IsHighlighted ? AccentBrush : DimensionBrush;
            double lineThick = c.IsHighlighted ? 1.4 : 0.9;

            Point labelCenter;
            if (c.IsDimensionSpan)
            {
                Point a = proj(c.AnchorPoint);
                Point b = proj(c.AnchorEndPoint);
                Point da = proj(c.OffsetPoint);
                Point db = proj(c.OffsetEndPoint);

                // 尺寸界线：从几何引出，略微超出尺寸线（工程制图 2~3mm 超出量）
                DrawExtensionLine(visuals, a, da, thinInk);
                DrawExtensionLine(visuals, b, db, thinInk);
                // 尺寸线 + 两端箭头
                visuals.Add(new Line { X1 = da.X, Y1 = da.Y, X2 = db.X, Y2 = db.Y, Stroke = ink, StrokeThickness = lineThick });
                DrawArrowHead(visuals, da, db, ink);
                DrawArrowHead(visuals, db, da, ink);
                // 尺寸文字置于尺寸线上方（工程制图惯例），避免压线
                labelCenter = new Point((da.X + db.X) * 0.5, (da.Y + db.Y) * 0.5 - 12);
            }
            else
            {
                Point a = proj(c.AnchorPoint);
                Point o = proj(c.OffsetPoint);
                // 引线（细实线）+ 指向几何的箭头
                visuals.Add(new Line { X1 = a.X, Y1 = a.Y, X2 = o.X, Y2 = o.Y, Stroke = ink, StrokeThickness = lineThick });
                DrawArrowHead(visuals, a, o, ink);
                // 引线末端水平基准线
                double shelfDir = o.X >= a.X ? 1.0 : -1.0;
                double shelfLen = Math.Min(46.0, Math.Max(20.0, Math.Abs(o.X - a.X) * 0.35));
                visuals.Add(new Line { X1 = o.X, Y1 = o.Y, X2 = o.X + shelfDir * shelfLen, Y2 = o.Y, Stroke = ink, StrokeThickness = lineThick });
                labelCenter = new Point(o.X + shelfDir * shelfLen * 0.5, o.Y);
            }

            string text = c.BuildDisplayText();
            string rangeText = c.BuildRangeDisplayText();
            if (string.IsNullOrWhiteSpace(text) && string.IsNullOrWhiteSpace(rangeText)) return;

            bool clickable = !string.IsNullOrWhiteSpace(c.ParameterName);
            var panel = new StackPanel { Orientation = Orientation.Vertical };
            if (!string.IsNullOrWhiteSpace(text))
            {
                panel.Children.Add(new TextBlock
                {
                    Text = text,
                    FontSize = 10.5,
                    FontWeight = c.IsHighlighted ? FontWeights.SemiBold : FontWeights.Normal,
                    Foreground = c.IsOutOfRange ? AccentBrush : ink,
                    HorizontalAlignment = HorizontalAlignment.Center
                });
            }
            if (!string.IsNullOrWhiteSpace(rangeText))
            {
                panel.Children.Add(new TextBlock
                {
                    Text = c.IsOutOfRange ? (rangeText + "  超范围") : rangeText,
                    FontSize = 8.5,
                    Foreground = c.IsOutOfRange ? AccentBrush : MutedBrush,
                    HorizontalAlignment = HorizontalAlignment.Center
                });
            }

            var border = new Border
            {
                Background = CalloutBgBrush,
                BorderBrush = c.IsHighlighted ? AccentBrush : Brushes.Transparent,
                BorderThickness = new Thickness(c.IsHighlighted ? 1 : 0),
                CornerRadius = new CornerRadius(0),
                Padding = new Thickness(3, 1, 3, 1),
                Cursor = clickable ? Cursors.Hand : Cursors.Arrow,
                ToolTip = clickable ? ("点击定位参数：" + text + (string.IsNullOrEmpty(rangeText) ? string.Empty : "（" + rangeText + "）")) : text,
                Child = panel
            };

            if (clickable)
            {
                string paramKey = c.ParameterName;
                border.MouseLeftButtonDown += (_, e) =>
                {
                    e.Handled = true;
                    CalloutClicked?.Invoke(paramKey);
                };
            }

            border.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            double bw = border.DesiredSize.Width;
            double bh = border.DesiredSize.Height;
            double left = Math.Max(4, Math.Min(canvasW - bw - 4, labelCenter.X - bw * 0.5));
            double top = Math.Max(22, Math.Min(canvasH - bh - 4, labelCenter.Y - bh * 0.5));
            Canvas.SetLeft(border, left);
            Canvas.SetTop(border, top);
            visuals.Add(border);
        }

        /// <summary>尺寸界线：起点留 2px 间隙，终点超出尺寸线 3px（工程制图规范）。</summary>
        private static void DrawExtensionLine(List<UIElement> visuals, Point from, Point to, Brush brush)
        {
            double dx = to.X - from.X, dy = to.Y - from.Y;
            double len = Math.Sqrt(dx * dx + dy * dy);
            if (len < 2.0) return;
            double ux = dx / len, uy = dy / len;
            double gap = Math.Min(3.0, len * 0.2);
            double over = Math.Min(4.0, len * 0.15);
            visuals.Add(new Line
            {
                X1 = from.X + ux * gap, Y1 = from.Y + uy * gap,
                X2 = to.X + ux * over, Y2 = to.Y + uy * over,
                Stroke = brush, StrokeThickness = 0.7
            });
        }

        /// <summary>尺寸线箭头：tip 为尖端，base 方向指向尺寸线另一端。</summary>
        private static void DrawArrowHead(List<UIElement> visuals, Point tip, Point other, Brush brush)
        {
            double dx = other.X - tip.X, dy = other.Y - tip.Y;
            double len = Math.Sqrt(dx * dx + dy * dy);
            if (len < 1e-6) return;
            double ux = dx / len, uy = dy / len;
            const double arrowLen = 8.0;
            const double halfW = 2.4;
            double bx = tip.X + ux * arrowLen, by = tip.Y + uy * arrowLen;
            var poly = new Polygon
            {
                Points = new PointCollection
                {
                    new Point(tip.X, tip.Y),
                    new Point(bx - uy * halfW, by + ux * halfW),
                    new Point(bx + uy * halfW, by - ux * halfW)
                },
                Fill = brush,
                Stroke = brush,
                StrokeThickness = 0.4
            };
            visuals.Add(poly);
        }

        /// <summary>图框：内缩 6px 的细实线矩形，工业图纸边界。</summary>
        private void DrawDrawingFrame(List<UIElement> visuals, double w, double h)
        {
            const double m = 6.0;
            var frame = new Rectangle
            {
                Width = Math.Max(10, w - m * 2),
                Height = Math.Max(10, h - m * 2),
                Stroke = FrameBrush,
                StrokeThickness = 1.0,
                Fill = Brushes.Transparent
            };
            Canvas.SetLeft(frame, m);
            Canvas.SetTop(frame, m);
            visuals.Add(frame);
        }

        /// <summary>标题栏：右下角表格（图名 / 构件数 / 单位 / 视图 / 当前参数）。</summary>
        private void DrawTitleBlock(List<UIElement> visuals, double w, double h, string title, int memberCount,
            double dx, double dy, double dz, string viewName, string selectedParam)
        {
            const double rowH = 16.0;
            const double blockW = 218.0;
            double blockH = rowH * 3;
            double left = Math.Max(8, w - blockW - 10);
            double top = Math.Max(24, h - blockH - 10);

            var tbBg = new Rectangle
            {
                Width = blockW, Height = blockH,
                Stroke = FrameBrush, StrokeThickness = 1.0, Fill = CalloutBgBrush
            };
            Canvas.SetLeft(tbBg, left);
            Canvas.SetTop(tbBg, top);
            visuals.Add(tbBg);
            // 行分隔线
            for (int i = 1; i < 3; i++)
            {
                visuals.Add(new Line
                {
                    X1 = left, Y1 = top + rowH * i, X2 = left + blockW, Y2 = top + rowH * i,
                    Stroke = FrameBrush, StrokeThickness = 0.6
                });
            }
            // 列分隔线（第 2 行起左右两栏）
            visuals.Add(new Line
            {
                X1 = left + 110, Y1 = top + rowH, X2 = left + 110, Y2 = top + blockH,
                Stroke = FrameBrush, StrokeThickness = 0.6
            });

            Action<string, double, double, double, FontWeight> cell = delegate (string txt, double cx, double cy, double fs, FontWeight fw)
            {
                var tb = new TextBlock
                {
                    Text = txt ?? string.Empty,
                    FontSize = fs,
                    FontWeight = fw,
                    Foreground = InkBrush,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    MaxWidth = 100
                };
                Canvas.SetLeft(tb, cx);
                Canvas.SetTop(tb, cy);
                visuals.Add(tb);
            };

            cell(title, left + 5, top + 2, 10, FontWeights.SemiBold);
            cell("构件 " + memberCount.ToString() + " | 单位 mm", left + 5, top + rowH + 2, 9, FontWeights.Normal);
            cell(string.IsNullOrEmpty(selectedParam) ? "参数指引" : ("参数 " + selectedParam),
                left + 114, top + rowH + 2, 9, FontWeights.Normal);
            cell(dx.ToString("0") + "×" + dy.ToString("0") + "×" + dz.ToString("0"), left + 5, top + rowH * 2 + 2, 9, FontWeights.Normal);
            cell("视图 " + viewName, left + 114, top + rowH * 2 + 2, 9, FontWeights.Normal);
        }

        private static string BuildFallbackAxisLabel(string axis, string fallbackName, double actualMm, IReadOnlyList<DimLabel> dims)
        {
            var matched = dims != null ? dims.FirstOrDefault(d => string.Equals(d.AxisHint, axis, StringComparison.OrdinalIgnoreCase)) : null;
            return matched != null ? (matched.Label + " " + matched.ValueText) : (fallbackName + " " + actualMm.ToString("0"));
        }

        private static void DrawStaticSpanDim(List<UIElement> visuals, Point a, Point b, Point da, Point db, string text)
        {
            DrawExtensionLine(visuals, a, da, DimensionBrush);
            DrawExtensionLine(visuals, b, db, DimensionBrush);
            visuals.Add(new Line { X1 = da.X, Y1 = da.Y, X2 = db.X, Y2 = db.Y, Stroke = InkBrush, StrokeThickness = 1.0 });
            DrawArrowHead(visuals, da, db, InkBrush);
            DrawArrowHead(visuals, db, da, InkBrush);
            var tb = new TextBlock { Text = text, FontSize = 10, Foreground = InkBrush, Background = Brushes.White, Padding = new Thickness(2, 0, 2, 0) };
            tb.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Canvas.SetLeft(tb, (da.X + db.X) * 0.5 - tb.DesiredSize.Width * 0.5);
            Canvas.SetTop(tb, (da.Y + db.Y) * 0.5 - tb.DesiredSize.Height * 0.5);
            visuals.Add(tb);
        }

        private static void AddTriad(List<UIElement> visuals, double ox, double oy, double cyaw, double syaw, double cp, double sp)
        {
            const double len = 18;
            Action<double, double, double, Brush, string> axis = delegate (double x, double y, double z, Brush brush, string name)
            {
                double x1 = x * cyaw - y * syaw;
                double y1 = x * syaw + y * cyaw;
                double y2 = y1 * sp - z * cp;
                visuals.Add(new Line { X1 = ox, Y1 = oy, X2 = ox + x1 * len, Y2 = oy + y2 * len, Stroke = brush, StrokeThickness = 1.4 });
                var tb = new TextBlock { Text = name, FontSize = 9.5, Foreground = brush, FontWeight = FontWeights.SemiBold };
                Canvas.SetLeft(tb, ox + x1 * (len + 5) - 3);
                Canvas.SetTop(tb, oy + y2 * (len + 5) - 6);
                visuals.Add(tb);
            };
            axis(1, 0, 0, InkBrush, "X");
            axis(0, 1, 0, DimensionBrush, "Y");
            axis(0, 0, 1, AccentBrush, "Z");
        }

        private static void AddCenteredMessage(List<UIElement> visuals, string message, double w, double h)
        {
            var tb = new TextBlock { Text = message, FontSize = 12, Foreground = MutedBrush };
            tb.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Canvas.SetLeft(tb, (w - tb.DesiredSize.Width) * 0.5);
            Canvas.SetTop(tb, (h - tb.DesiredSize.Height) * 0.5);
            visuals.Add(tb);
        }
    }
}

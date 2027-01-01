using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Services.Dsl;

namespace SteelStructureSuite.Views.Controls
{
    /// <summary>
    /// 内置参数化构件实时三维轴测示意图控件（薄包装层）。
    /// 全部几何构建、单线简化与纯 C# 确定性消隐统一委托给 DslSchematicControl + DslSchematicWireframe，
    /// 消除与 DSL 示意图的两套独立实现。
    /// </summary>
    public class StructureSchematicControl : Border
    {
        private readonly DslSchematicControl _inner;
        private SteelStructureParams _lastParams;
        private bool _showBadge = true;
        private bool _focusOnColumnBase;

        private static readonly Brush BorderLineBrush = Freeze(new SolidColorBrush(Color.FromRgb(203, 213, 225)));
        private static readonly Brush BgBrush = Freeze(new SolidColorBrush(Color.FromRgb(255, 255, 255)));

        private static Brush Freeze(SolidColorBrush b)
        {
            if (b.CanFreeze) b.Freeze();
            return b;
        }

        /// <summary>
        /// 是否显示工业制图图框、标题栏与工具栏（目录缩略图卡片设为 false）。
        /// </summary>
        public bool ShowBadge
        {
            get { return _showBadge; }
            set
            {
                if (_showBadge == value) return;
                _showBadge = value;
                _inner.ShowFrameAndTitle = value;
                _inner.ShowToolbar = value || _focusOnColumnBase;
                if (_lastParams != null)
                    _inner.RenderStructure(_lastParams, _showBadge, _focusOnColumnBase);
            }
        }

        /// <summary>
        /// 是否聚焦渲染柱脚细部（用于柱脚编辑器等专用窗口）。
        /// </summary>
        public bool FocusOnColumnBase
        {
            get { return _focusOnColumnBase; }
            set
            {
                if (_focusOnColumnBase == value) return;
                _focusOnColumnBase = value;
                _inner.ShowToolbar = _showBadge || value;
                if (_lastParams != null)
                    _inner.RenderStructure(_lastParams, _showBadge, _focusOnColumnBase);
            }
        }

        /// <summary>
        /// 内部统一示意图控件（默认启用单线简化 + 纯 C# 确定性消隐）。
        /// </summary>
        public DslSchematicControl InnerControl
        {
            get { return _inner; }
        }

        public StructureSchematicControl()
        {
            HorizontalAlignment = HorizontalAlignment.Stretch;
            VerticalAlignment = VerticalAlignment.Stretch;
            Background = BgBrush;
            BorderBrush = BorderLineBrush;
            BorderThickness = new Thickness(1);
            CornerRadius = new CornerRadius(3);
            ClipToBounds = true;

            _inner = new DslSchematicControl
            {
                MinWidth = 0,
                MinHeight = 0,
                BorderThickness = new Thickness(0),
                CornerRadius = new CornerRadius(0),
                SingleLineMode = true,
                EnableHlr = true,
                ShowFrameAndTitle = _showBadge,
                ShowToolbar = _showBadge || _focusOnColumnBase
            };
            Child = _inner;
        }

        /// <summary>
        /// 按当前参数化构件实时渲染统一单线简化轴测 + 消隐示意图。
        /// </summary>
        public void RenderSchematic(SteelStructureParams p)
        {
            _lastParams = p;
            _inner.RenderStructure(p, _showBadge, _focusOnColumnBase);
        }

        /// <summary>
        /// 应用后台线程构建完成的线框结果（供防抖异步预览管线使用，避免 UI 线程阻塞）。
        /// </summary>
        public void ApplyPreparedWireframe(SteelStructureParams p, ModelingExecutionPlan plan, WireframeModel wireframe, string title = null)
        {
            _lastParams = p;
            _inner.ShowFrameAndTitle = _showBadge;
            _inner.ShowToolbar = _showBadge || _focusOnColumnBase;
            string resolvedTitle = !string.IsNullOrWhiteSpace(title)
                ? title
                : (_focusOnColumnBase ? "柱脚细部示意" : (p != null ? p.StructureType.ToString() : null));
            _inner.ApplyPreparedWireframe(plan, wireframe, title: resolvedTitle);
        }

        /// <summary>
        /// 仅重绘当前缓存线框（用于 SizeChanged，不重建几何也不重算 HLR）。
        /// </summary>
        public void RedrawOnly()
        {
            _inner.RedrawOnly();
        }
    }
}

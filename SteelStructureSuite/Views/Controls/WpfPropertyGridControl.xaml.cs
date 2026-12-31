using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Services.Catalog;

namespace SteelStructureSuite.Views.Controls
{
    /// <summary>
    /// 原生 WPF 可折叠分组属性网格：
    /// 1. 按 Category 生成可折叠 Expander 并记忆展开/收起状态；
    /// 2. 选型不超过 10 项的枚举/材质/布尔字段自动渲染为 RadioButton 组（一点即选）；
    /// 3. 截面字段（>10 项）复用两级 SectionTypePickerControl + SectionPickerControl 横向并排下拉。
    /// </summary>
    public partial class WpfPropertyGridControl : UserControl
    {
        private readonly Dictionary<string, bool> _groupExpanded = new Dictionary<string, bool>(StringComparer.Ordinal);
        private bool _isBinding;

        public event Action<string> PropertyValueChanged;

        public WpfPropertyGridControl()
        {
            InitializeComponent();
        }

        public void SetDefaultGroupExpanded(string category, bool expanded)
        {
            if (string.IsNullOrWhiteSpace(category)) return;
            if (!_groupExpanded.ContainsKey(category.Trim()))
                _groupExpanded[category.Trim()] = expanded;
        }

        public void BindFields(IEnumerable<StructureParameterModel.FieldSpec> fields)
        {
            _isBinding = true;
            try
            {
                RootCategoriesPanel.Children.Clear();
                if (fields == null) return;

                var visibleFields = fields
                    .Where(f => f != null && f.Visible && f.Get != null && (f.Set != null || f.ReadOnly))
                    .ToList();

                var categoryOrder = new List<string>();
                var grouped = new Dictionary<string, List<StructureParameterModel.FieldSpec>>(StringComparer.Ordinal);
                foreach (var f in visibleFields)
                {
                    string cat = string.IsNullOrWhiteSpace(f.Category) ? "参数" : f.Category.Trim();
                    if (!grouped.TryGetValue(cat, out var list))
                    {
                        list = new List<StructureParameterModel.FieldSpec>();
                        grouped[cat] = list;
                        categoryOrder.Add(cat);
                    }
                    list.Add(f);
                }

                double labelWidth = MeasureLabelColumnWidth(visibleFields);

                foreach (string cat in categoryOrder)
                {
                    bool isExpanded = !_groupExpanded.TryGetValue(cat, out bool saved) || saved;
                    var expander = new Expander
                    {
                        IsExpanded = isExpanded,
                        Margin = new Thickness(0, 0, 0, 4)
                    };
                    expander.Expanded += (_, __) => _groupExpanded[cat] = true;
                    expander.Collapsed += (_, __) => _groupExpanded[cat] = false;

                    var headerText = new TextBlock
                    {
                        Text = cat,
                        FontWeight = FontWeights.SemiBold,
                        Foreground = SystemColors.ControlTextBrush
                    };
                    expander.Header = headerText;

                    var rowsPanel = new StackPanel
                    {
                        Margin = new Thickness(8, 3, 8, 4)
                    };

                    var catFields = grouped[cat];
                    for (int i = 0; i < catFields.Count; i++)
                    {
                        UIElement rowEl = BuildFieldRow(catFields[i], labelWidth: labelWidth);
                        rowsPanel.Children.Add(rowEl);
                    }

                    expander.Content = rowsPanel;
                    RootCategoriesPanel.Children.Add(expander);
                }
            }
            finally
            {
                _isBinding = false;
            }
        }

        /// <summary>以系统消息字体测量最宽标签，作为所有行共享的标签列宽，保证左侧对齐且不换行。</summary>
        private static double MeasureLabelColumnWidth(IEnumerable<StructureParameterModel.FieldSpec> fields)
        {
            double dpi = 1.0;
            try { dpi = VisualTreeHelper.GetDpi(new DrawingVisual()).PixelsPerDip; }
            catch (System.Exception exSilent1) { System.Diagnostics.Trace.TraceWarning("[WpfPropertyGridControl.xaml] " + exSilent1.Message); }

            var typeface = new Typeface(SystemFonts.MessageFontFamily, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
            double width = 0;
            foreach (var f in fields)
            {
                string text = f.Label ?? string.Empty;
                if (text.Length == 0) continue;
                var ft = new FormattedText(
                    text,
                    CultureInfo.CurrentUICulture,
                    FlowDirection.LeftToRight,
                    typeface,
                    SystemFonts.MessageFontSize,
                    Brushes.Black,
                    dpi);
                if (ft.WidthIncludingTrailingWhitespace > width)
                    width = ft.WidthIncludingTrailingWhitespace;
            }

            // 左右留一点边距，并限制范围避免极长标签把参数区挤窄。
            return Math.Max(64, Math.Min(120, width + 8));
        }

        private UIElement BuildFieldRow(StructureParameterModel.FieldSpec spec, double labelWidth)
        {
            // 行与行之间只用留白分隔，不画横线：属性网格保持“表单”观感，
            // 避免密集横线把面板切成表格。
            var rowBorder = new Border
            {
                Padding = new Thickness(0, 3, 0, 3),
                Background = Brushes.Transparent
            };

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(labelWidth) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            bool hasUnit = !string.IsNullOrWhiteSpace(spec.Unit);
            if (hasUnit)
            {
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto, MinWidth = 28 });
            }

            var lbl = new TextBlock
            {
                Text = spec.Label ?? string.Empty,
                VerticalAlignment = VerticalAlignment.Center,
                TextWrapping = TextWrapping.Wrap,
                Foreground = spec.ReadOnly ? SystemColors.GrayTextBrush : SystemColors.ControlTextBrush
            };
            Grid.SetColumn(lbl, 0);
            grid.Children.Add(lbl);

            UIElement editor = CreateEditorForField(spec);
            Grid.SetColumn(editor, 2);
            grid.Children.Add(editor);

            if (hasUnit)
            {
                var unitTxt = new TextBlock
                {
                    Text = spec.Unit,
                    VerticalAlignment = VerticalAlignment.Center,
                    HorizontalAlignment = HorizontalAlignment.Left,
                    Foreground = SystemColors.GrayTextBrush
                };
                Grid.SetColumn(unitTxt, 4);
                grid.Children.Add(unitTxt);
            }

            rowBorder.Child = grid;
            return rowBorder;
        }

        private UIElement CreateEditorForField(StructureParameterModel.FieldSpec spec)
        {
            // 1. 截面选择（~176 项 > 10）：两级分类+规格下拉并排
            if (spec.IsSection)
            {
                return BuildSectionEditor(spec);
            }

            // 2. 材质（动态来源 = 材质库）：统一渲染为可搜索下拉框（SearchableComboBox）
            if (spec.IsMaterial)
            {
                var matNames = MaterialCatalogService.GetMaterialNames();
                var options = matNames.Select(m => ((object)m, m)).ToList();
                return BuildSearchableComboEditor(spec, options, null);
            }

            // 3. 固定枚举（<= 6 项直接用横向 RadioButton 组，单击即选；> 6 项用可搜索下拉框）
            if (spec.ConverterType != null)
            {
                TypeConverter conv = (TypeConverter)Activator.CreateInstance(spec.ConverterType);
                if (conv != null && conv.GetStandardValuesSupported(null))
                {
                    var std = conv.GetStandardValues(null);
                    if (std != null)
                    {
                        var options = new List<(object Val, string Display)>();
                        foreach (object item in std)
                        {
                            string disp = conv.ConvertToString(null, CultureInfo.CurrentCulture, item)
                                          ?? item?.ToString()
                                          ?? string.Empty;
                            options.Add((item, disp));
                        }

                        if (options.Count > 0 && options.Count <= 6)
                        {
                            return BuildRadioGroupEditor(spec, options, conv);
                        }
                        if (options.Count > 6)
                        {
                            return BuildSearchableComboEditor(spec, options, conv);
                        }
                    }
                }
            }

            // 3. 布尔字段：横向「是 / 否」两个 RadioButton
            if (spec.ValueType == typeof(bool))
            {
                return BuildBoolRadioEditor(spec);
            }

            // 4. 数值或文本字段
            return BuildTextEditor(spec);
        }

        private UIElement BuildSectionEditor(StructureParameterModel.FieldSpec spec)
        {
            var panel = new Grid { IsEnabled = !spec.ReadOnly };
            panel.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(0.92, GridUnitType.Star) });
            panel.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
            panel.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.08, GridUnitType.Star) });

            var typePicker = new SectionTypePickerControl();
            var specPicker = new SectionPickerControl();

            string currentSec = spec.Get() as string;
            SectionProfile prof = SectionCatalogService.TryFindByName(currentSec);
            if (prof != null)
            {
                typePicker.SelectedCategory = prof.Category;
                typePicker.SelectedShapeType = prof.Shape;
                specPicker.FilterCategory = prof.Category;
                specPicker.FilterShapeType = prof.Shape;
            }
            specPicker.SelectedSectionName = currentSec;

            bool syncingLocal = false;
            typePicker.SelectionChanged += (_, __) =>
            {
                if (_isBinding || syncingLocal) return;
                syncingLocal = true;
                try
                {
                    specPicker.FilterCategory = typePicker.SelectedCategory;
                    specPicker.FilterShapeType = typePicker.SelectedShapeType;
                    specPicker.EnsureSelectionInFilteredList();
                    if (!string.IsNullOrWhiteSpace(specPicker.SelectedSectionName))
                    {
                        spec.Set(specPicker.SelectedSectionName);
                        NotifyChanged(spec);
                    }
                }
                finally
                {
                    syncingLocal = false;
                }
            };

            specPicker.SelectionChanged += (_, __) =>
            {
                if (_isBinding || syncingLocal) return;
                if (!string.IsNullOrWhiteSpace(specPicker.SelectedSectionName))
                {
                    spec.Set(specPicker.SelectedSectionName);
                    NotifyChanged(spec);
                }
            };

            Grid.SetColumn(typePicker, 0);
            Grid.SetColumn(specPicker, 2);
            panel.Children.Add(typePicker);
            panel.Children.Add(specPicker);
            return panel;
        }

        private UIElement BuildRadioGroupEditor(
            StructureParameterModel.FieldSpec spec,
            List<(object Val, string Display)> options,
            TypeConverter conv)
        {
            // 单选项按内容自适应宽度：每项只占文字本身的宽度，放不下时整项换行，
            // 不会出现「文字被折成两行」的尴尬排版。
            var panel = new WrapPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center,
                IsEnabled = !spec.ReadOnly
            };

            object currentVal = spec.Get();
            string currentStr = conv?.ConvertToString(null, CultureInfo.CurrentCulture, currentVal)
                                ?? currentVal?.ToString()
                                ?? string.Empty;
            string groupName = "PG_" + Guid.NewGuid().ToString("N");

            foreach (var opt in options)
            {
                bool isChecked = Equals(opt.Val, currentVal) ||
                                 string.Equals(opt.Display, currentStr, StringComparison.OrdinalIgnoreCase);

                var content = new TextBlock
                {
                    Text = opt.Display ?? string.Empty,
                    TextWrapping = TextWrapping.NoWrap
                };

                var rb = new RadioButton
                {
                    Content = content,
                    GroupName = groupName,
                    IsChecked = isChecked,
                    // 项与项之间留一点间距：宽度仍按文字自适应，放不下时整项换行
                    Margin = new Thickness(0, 3, 8, 3),
                    HorizontalAlignment = HorizontalAlignment.Left,
                    HorizontalContentAlignment = HorizontalAlignment.Left,
                    VerticalContentAlignment = VerticalAlignment.Center,
                    ToolTip = opt.Display
                };
                rb.Checked += (_, __) =>
                {
                    if (_isBinding || spec.ReadOnly) return;
                    spec.Set(opt.Val);
                    NotifyChanged(spec);
                };
                panel.Children.Add(rb);
            }

            return panel;
        }

        private UIElement BuildBoolRadioEditor(StructureParameterModel.FieldSpec spec)
        {
            var stack = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center,
                IsEnabled = !spec.ReadOnly
            };

            bool current = false;
            try { current = Convert.ToBoolean(spec.Get()); } catch (System.Exception exSilent2) { System.Diagnostics.Trace.TraceWarning("[WpfPropertyGridControl.xaml] " + exSilent2.Message); }
            string groupName = "PG_BOOL_" + Guid.NewGuid().ToString("N");

            var rbYes = new RadioButton
            {
                Content = "是",
                GroupName = groupName,
                IsChecked = current,
                Margin = new Thickness(0, 2, 16, 2),
                VerticalContentAlignment = VerticalAlignment.Center
            };
            var rbNo = new RadioButton
            {
                Content = "否",
                GroupName = groupName,
                IsChecked = !current,
                Margin = new Thickness(0, 2, 4, 2),
                VerticalContentAlignment = VerticalAlignment.Center
            };

            rbYes.Checked += (_, __) =>
            {
                if (_isBinding || spec.ReadOnly) return;
                spec.Set(true);
                NotifyChanged(spec);
            };
            rbNo.Checked += (_, __) =>
            {
                if (_isBinding || spec.ReadOnly) return;
                spec.Set(false);
                NotifyChanged(spec);
            };

            stack.Children.Add(rbYes);
            stack.Children.Add(rbNo);
            return stack;
        }

        private sealed class OptionDisplayItem
        {
            public object Value { get; set; }
            public string Display { get; set; }
            public override string ToString() => Display ?? string.Empty;
        }

        private UIElement BuildSearchableComboEditor(
            StructureParameterModel.FieldSpec spec,
            List<(object Val, string Display)> options,
            TypeConverter conv)
        {
            var items = options.Select(o => new OptionDisplayItem { Value = o.Val, Display = o.Display }).ToList();
            var cmb = new SearchableComboBox
            {
                MinHeight = 24,
                IsEnabled = !spec.ReadOnly,
                DisplayMemberPath = nameof(OptionDisplayItem.Display),
                ItemsSource = items
            };

            object currentVal = spec.Get();
            string currentStr = conv?.ConvertToString(null, CultureInfo.CurrentCulture, currentVal)
                                ?? currentVal?.ToString()
                                ?? string.Empty;
            if (spec.IsMaterial)
            {
                currentStr = MaterialCatalogService.ResolveOrDefault(currentStr).Name;
            }

            OptionDisplayItem matched = items.FirstOrDefault(x =>
                Equals(x.Value, currentVal) ||
                string.Equals(x.Display, currentStr, StringComparison.OrdinalIgnoreCase));
            if (matched != null)
                cmb.SelectedItem = matched;

            cmb.SelectionChanged += (_, __) =>
            {
                if (_isBinding || spec.ReadOnly) return;
                if (cmb.SelectedItem is OptionDisplayItem chosen)
                {
                    spec.Set(chosen.Value);
                    NotifyChanged(spec);
                }
            };
            return cmb;
        }

        private UIElement BuildTextEditor(StructureParameterModel.FieldSpec spec)
        {
            string FormatVal(object v)
            {
                if (v is double d) return d.ToString("0.###", CultureInfo.InvariantCulture);
                if (v is int n) return n.ToString(CultureInfo.InvariantCulture);
                return v?.ToString() ?? string.Empty;
            }

            var tb = new TextBox
            {
                Text = FormatVal(spec.Get()),
                // 不写死 Height：写死高度会让系统 TextBox 模板的下边框被裁掉，
                // 只给 MinHeight，让控件按模板计算真实高度。
                MinHeight = 24,
                VerticalContentAlignment = VerticalAlignment.Center,
                Padding = new Thickness(5, 1, 5, 1),
                IsReadOnly = spec.ReadOnly
            };

            void Commit()
            {
                if (_isBinding || spec.ReadOnly) return;
                string raw = tb.Text?.Trim() ?? string.Empty;
                try
                {
                    object parsed;
                    if (spec.ValueType == typeof(double))
                    {
                        if (!double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out double dv))
                        {
                            tb.Text = FormatVal(spec.Get());
                            return;
                        }
                        parsed = dv;
                    }
                    else if (spec.ValueType == typeof(int))
                    {
                        if (!int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out int iv))
                        {
                            tb.Text = FormatVal(spec.Get());
                            return;
                        }
                        parsed = iv;
                    }
                    else
                    {
                        parsed = raw;
                    }

                    object oldVal = spec.Get();
                    if (!Equals(oldVal, parsed))
                    {
                        spec.Set(parsed);
                        tb.Text = FormatVal(spec.Get());
                        NotifyChanged(spec);
                    }
                }
                catch
                {
                    tb.Text = FormatVal(spec.Get());
                }
            }

            tb.LostFocus += (_, __) => Commit();
            tb.KeyDown += (_, e) =>
            {
                if (e.Key == Key.Enter)
                {
                    Commit();
                    e.Handled = true;
                }
            };

            return tb;
        }

        private void NotifyChanged(StructureParameterModel.FieldSpec spec)
        {
            PropertyValueChanged?.Invoke(spec?.Label);
        }
    }
}

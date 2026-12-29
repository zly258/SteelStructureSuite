using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using SteelStructureSuite.Services.Dsl;

namespace SteelStructureSuite.Views
{
    /// <summary>
    /// 参数化 DSL 参数输入对话框：依据 .parameters.json 动态生成截面下拉与数值输入框，
    /// 提交前执行 DslAssemblyParameters.Resolve 校验约束与范围。
    /// </summary>
    public partial class DslParameterDialog : Window
    {
        private readonly string _sourceJson;
        private readonly string _recipeJson;
        private readonly AssemblyParameterRecipe _recipe;
        private readonly Dictionary<string, Control> _inputs = new Dictionary<string, Control>(StringComparer.Ordinal);
        private readonly Dictionary<string, AssemblyParameterDefinition> _defs = new Dictionary<string, AssemblyParameterDefinition>(StringComparer.Ordinal);

        public Dictionary<string, string> SelectedValues { get; private set; }
        public string ResolvedJson { get; private set; }

        public DslParameterDialog(
            string modelName,
            string sourceJson,
            string recipeJson,
            IReadOnlyDictionary<string, string> initialValues = null,
            bool isEditMode = false)
        {
            InitializeComponent();
            _sourceJson = sourceJson ?? throw new ArgumentNullException(nameof(sourceJson));
            _recipeJson = recipeJson ?? throw new ArgumentNullException(nameof(recipeJson));
            _recipe = DslAssemblyParameters.ReadRecipe(_recipeJson);

            Title = isEditMode ? "编辑总成参数" : "参数设置";
            TxtModelName.Text = string.IsNullOrWhiteSpace(modelName) ? "参数化 DSL 总成" : modelName;
            if (isEditMode)
            {
                TxtSubtitle.Text = "修改参数后点击确定执行整体事务重建（未经工程校核）。";
                BtnOk.Content = "确定重建";
            }

            BuildParameterRows(initialValues);
        }

        private void BuildParameterRows(IReadOnlyDictionary<string, string> initialValues)
        {
            ParamsPanel.Children.Clear();
            _inputs.Clear();
            _defs.Clear();

            var parameters = _recipe.Parameters ?? new List<AssemblyParameterDefinition>();
            for (int i = 0; i < parameters.Count; i++)
            {
                AssemblyParameterDefinition def = parameters[i];
                if (def == null || string.IsNullOrWhiteSpace(def.Name)) continue;
                _defs[def.Name] = def;

                string current = initialValues != null && initialValues.TryGetValue(def.Name, out var oldVal) && !string.IsNullOrWhiteSpace(oldVal)
                    ? oldVal
                    : def.DefaultValue;

                var row = new Grid { Margin = new Thickness(0, 0, 0, 8) };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(160) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                string hint = def.Type == "section"
                    ? "型钢截面"
                    : $"{def.Min}~{def.Max}" + (def.Type == "length" ? " mm" : def.Type == "angle" ? " °" : "");

                var labelStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
                labelStack.Children.Add(new TextBlock
                {
                    Text = def.Name,
                    FontWeight = FontWeights.Medium,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    ToolTip = def.Name
                });
                labelStack.Children.Add(new TextBlock
                {
                    Text = hint,
                    FontSize = 11,
                    Foreground = SystemColors.GrayTextBrush
                });
                Grid.SetColumn(labelStack, 0);
                row.Children.Add(labelStack);

                Control input;
                if (string.Equals(def.Type, "section", StringComparison.OrdinalIgnoreCase) && def.Choices != null && def.Choices.Count > 0)
                {
                    var combo = new ComboBox
                    {
                        ItemsSource = def.Choices,
                        SelectedItem = def.Choices.FirstOrDefault(c => string.Equals(c, current, StringComparison.OrdinalIgnoreCase)) ?? def.Choices[0],
                        VerticalAlignment = VerticalAlignment.Center
                    };
                    input = combo;
                }
                else
                {
                    var tb = new TextBox
                    {
                        Text = current ?? string.Empty,
                        VerticalAlignment = VerticalAlignment.Center
                    };
                    input = tb;
                }

                Grid.SetColumn(input, 1);
                row.Children.Add(input);
                _inputs[def.Name] = input;
                ParamsPanel.Children.Add(row);
            }
        }

        private Dictionary<string, string> CollectValues()
        {
            var result = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var pair in _inputs)
            {
                if (pair.Value is ComboBox cb)
                    result[pair.Key] = (cb.SelectedItem as string ?? string.Empty).Trim();
                else if (pair.Value is TextBox tb)
                    result[pair.Key] = (tb.Text ?? string.Empty).Trim();
            }
            return result;
        }

        private void OnResetClick(object sender, RoutedEventArgs e)
        {
            TxtError.Visibility = Visibility.Collapsed;
            BuildParameterRows(null);
        }

        private void OnConfirmClick(object sender, RoutedEventArgs e)
        {
            try
            {
                var values = CollectValues();
                string resolved = DslAssemblyParameters.Resolve(_sourceJson, _recipeJson, values);
                var report = DslGeometryGate.DryRun(resolved, out _);
                if (!report.CanExecuteGeometry)
                {
                    ShowError(DslDisplayText.FailureSummary(report, true));
                    return;
                }

                SelectedValues = values;
                ResolvedJson = resolved;
                DialogResult = true;
                Close();
            }
            catch (Exception ex)
            {
                ShowError(DslDisplayText.OneLine(ex.Message));
            }
        }

        private void OnCancelClick(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }

        private void ShowError(string message)
        {
            TxtError.Text = message;
            TxtError.Visibility = Visibility.Visible;
        }
    }
}

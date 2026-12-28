using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Microsoft.Win32;
using SteelStructureSuite.Services.Connection;
using SteelStructureSuite.Services.Modeling;
using SteelStructureSuite.Services.Settings;
using Application = Autodesk.AutoCAD.ApplicationServices.Application;

namespace SteelStructureSuite.Views
{
    public partial class ConnectionReportWindow : Window
    {
        public sealed class ConnectionReportRow : INotifyPropertyChanged
        {
            private bool _isSelected = true;
            public StoredConnectionRecord Record { get; set; }
            public string ConnectionId => Record.Input.ConnectionId;
            public string NodeLabel => Record.Input.NodeLabel;
            public string SectionsSummary => $"{Record.Input.MainSection?.Name ?? "-"} / {Record.Input.SecondarySection?.Name ?? "-"}";
            public string MaxEtaText { get; set; } = "-";
            public string VerdictText { get; set; } = "-";

            public bool IsSelected
            {
                get => _isSelected;
                set
                {
                    if (_isSelected == value) return;
                    _isSelected = value;
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsSelected)));
                }
            }

            public event PropertyChangedEventHandler PropertyChanged;
        }

        private readonly List<ConnectionReportRow> _rows = new List<ConnectionReportRow>();

        public List<StoredConnectionRecord> SelectedRecords =>
            _rows.Where(r => r.IsSelected).Select(r => r.Record).ToList();

        public bool ExportHtml => ChkExportHtml.IsChecked == true;
        public string HtmlFilePath => (TxtHtmlPath.Text ?? string.Empty).Trim();
        public bool OpenHtmlAfterExport => ChkOpenHtml.IsChecked == true;
        public bool InsertCadTable => ChkInsertCadTable.IsChecked == true;

        public ConnectionReportWindow(IList<StoredConnectionRecord> allConnections, IList<StoredConnectionRecord> initialPicked = null)
        {
            InitializeComponent();

            var pickedKeys = new HashSet<string>(
                (initialPicked ?? Array.Empty<StoredConnectionRecord>()).Select(KeyOf),
                StringComparer.OrdinalIgnoreCase);
            bool hasInitialPick = pickedKeys.Count > 0;

            foreach (var rec in (allConnections ?? Array.Empty<StoredConnectionRecord>()).OrderBy(c => c.Input.ConnectionId))
            {
                var calc = ConnectionCalculationService.Calculate(rec.Input);
                var rev = ConnectionReviewService.Review(rec.Input, calc);
                var row = new ConnectionReportRow
                {
                    Record = rec,
                    MaxEtaText = calc.MaxUtilizationRatio.ToString("F3"),
                    VerdictText = rev.FailCount == 0 ? "通过" : $"不通过({rev.FailCount})",
                    IsSelected = !hasInitialPick || pickedKeys.Contains(KeyOf(rec))
                };
                row.PropertyChanged += (_, __) => UpdateCount();
                _rows.Add(row);
            }

            DgConnections.ItemsSource = _rows;
            TxtHtmlPath.Text = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                "SteelStructureSuite",
                "钢结构节点计算与规范复核报告.html");

            UpdateCount();
            UserSettings.AlignWindowToAutoCadScreen(this);
        }

        private static string KeyOf(StoredConnectionRecord r)
            => !string.IsNullOrWhiteSpace(r.GroupName) ? r.GroupName : r.Input.ConnectionId;

        private void UpdateCount()
        {
            int sel = _rows.Count(r => r.IsSelected);
            TxtSelectionCount.Text = $"已选 {sel} / {_rows.Count}";
        }

        private void OnSelectAllClick(object sender, RoutedEventArgs e)
        {
            foreach (var r in _rows) r.IsSelected = true;
            UpdateCount();
        }

        private void OnSelectNoneClick(object sender, RoutedEventArgs e)
        {
            foreach (var r in _rows) r.IsSelected = false;
            UpdateCount();
        }

        private void OnApplyRangeClick(object sender, RoutedEventArgs e)
        {
            string from = (TxtRangeFrom.Text ?? string.Empty).Trim();
            string to = (TxtRangeTo.Text ?? string.Empty).Trim();
            foreach (var r in _rows)
            {
                string id = r.ConnectionId ?? string.Empty;
                bool geFrom = string.IsNullOrEmpty(from) || string.Compare(id, from, StringComparison.OrdinalIgnoreCase) >= 0;
                bool leTo = string.IsNullOrEmpty(to) || string.Compare(id, to, StringComparison.OrdinalIgnoreCase) <= 0;
                r.IsSelected = geFrom && leTo;
            }
            UpdateCount();
        }

        private void OnPickFromDrawingClick(object sender, RoutedEventArgs e)
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return;

            Hide();
            try
            {
                var pso = new PromptSelectionOptions
                {
                    MessageForAdding = "\n请框选或点选图纸中的参数化节点: ",
                    AllowDuplicates = false
                };
                PromptSelectionResult psr = doc.Editor.GetSelection(pso);
                if (psr.Status == PromptStatus.OK && psr.Value != null && psr.Value.Count > 0)
                {
                    var picked = ConnectionDataStorage.CollectConnections(doc.Database, psr.Value.GetObjectIds());
                    var keys = new HashSet<string>(picked.Select(KeyOf), StringComparer.OrdinalIgnoreCase);
                    foreach (var r in _rows)
                    {
                        r.IsSelected = keys.Contains(KeyOf(r.Record));
                    }
                    UpdateCount();
                }
            }
            finally
            {
                Show();
                Activate();
            }
        }

        private void OnBrowseHtmlClick(object sender, RoutedEventArgs e)
        {
            var dlg = new SaveFileDialog
            {
                Title = "选择 HTML 报告保存路径",
                Filter = "HTML 报告 (*.html)|*.html",
                FileName = Path.GetFileName(string.IsNullOrWhiteSpace(TxtHtmlPath.Text)
                    ? "钢结构节点计算与规范复核报告.html"
                    : TxtHtmlPath.Text)
            };
            if (dlg.ShowDialog(this) == true)
            {
                TxtHtmlPath.Text = dlg.FileName;
            }
        }

        private void SetBusyState(bool busy, string message = "正在计算，请稍候…")
        {
            if (BtnConfirm != null) BtnConfirm.IsEnabled = !busy;
            if (BtnCancel != null) BtnCancel.IsEnabled = !busy;
            if (TxtBusyStatus != null) TxtBusyStatus.Text = message;
            if (PnlBusy != null) PnlBusy.Visibility = busy ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
            Mouse.OverrideCursor = busy ? Cursors.Wait : null;
        }

        private void OnConfirmClick(object sender, RoutedEventArgs e)
        {
            if (SelectedRecords.Count == 0)
            {
                MessageBox.Show(this, "请至少选择一个节点。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            if (ExportHtml && string.IsNullOrWhiteSpace(HtmlFilePath))
            {
                MessageBox.Show(this, "请指定 HTML 报告保存路径。", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            SetBusyState(true, $"正在准备 {SelectedRecords.Count} 个节点计算书，请稍候…");
            try
            {
                DialogResult = true;
                Close();
            }
            finally
            {
                SetBusyState(false);
            }
        }

        private void OnCancelClick(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }
}

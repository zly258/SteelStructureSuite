using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using Autodesk.AutoCAD.EditorInput;
using SteelStructureSuite.Commands;

namespace SteelStructureSuite.Views
{
    /// <summary>
    /// DSL 手动批量测试窗口：选择源目录与结果保存目录，实时展示进度、统计与错误日志，
    /// 并将全部 PNG 预览图与测试报告（reports / summary / errors.log）保存到结果目录。
    /// </summary>
    public partial class DslBatchTestWindow : Window
    {
        private readonly Editor _editor;
        private bool _isRunning;
        private bool _cancelRequested;
        private string _lastOutputDir;

        public DslBatchTestWindow(Editor editor)
        {
            InitializeComponent();
            _editor = editor;
        }

        private void OnBrowseSourceClick(object sender, RoutedEventArgs e)
        {
            using (var folder = new System.Windows.Forms.FolderBrowserDialog
            {
                Description = "选择包含 DSL 模型（.dsl.json）的目录（含子目录）",
                ShowNewFolderButton = false
            })
            {
                if (folder.ShowDialog(SteelStructureSuite.Services.Settings.UserSettings.GetWin32Owner()) != System.Windows.Forms.DialogResult.OK)
                    return;
                TxtSourceDir.Text = Path.GetFullPath(folder.SelectedPath);
                if (string.IsNullOrWhiteSpace(TxtOutputDir.Text))
                {
                    string parent = Path.GetDirectoryName(TxtSourceDir.Text.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
                    if (!string.IsNullOrEmpty(parent))
                    {
                        TxtOutputDir.Text = Path.Combine(
                            parent,
                            "DslManualTest_" + DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture));
                    }
                }
            }
        }

        private void OnBrowseOutputClick(object sender, RoutedEventArgs e)
        {
            using (var folder = new System.Windows.Forms.FolderBrowserDialog
            {
                Description = "选择测试结果保存目录（存放报告、错误日志与 PNG）",
                ShowNewFolderButton = true
            })
            {
                if (folder.ShowDialog(SteelStructureSuite.Services.Settings.UserSettings.GetWin32Owner()) != System.Windows.Forms.DialogResult.OK)
                    return;
                TxtOutputDir.Text = Path.GetFullPath(folder.SelectedPath);
            }
        }

        private void OnStartClick(object sender, RoutedEventArgs e)
        {
            if (_isRunning) return;
            string source = (TxtSourceDir.Text ?? string.Empty).Trim();
            string output = (TxtOutputDir.Text ?? string.Empty).Trim();

            if (string.IsNullOrEmpty(source) || !Directory.Exists(source))
            {
                MessageBox.Show(this, "请先选择有效的 DSL 目录。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            if (string.IsNullOrEmpty(output))
            {
                MessageBox.Show(this, "请先选择测试结果保存目录。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            bool geometryOnly = RbGeometryOnly.IsChecked == true;
            bool savePng = ChkSavePng.IsChecked == true;

            _isRunning = true;
            _cancelRequested = false;
            _lastOutputDir = output;
            LstLogs.Items.Clear();
            ProgressBar.Value = 0;
            TxtProgressText.Text = "正在扫描 DSL 文件...";
            TxtStats.Text = "总数 0  |  通过 0  |  待核实 0  |  失败 0";
            SetRunningState(true);
            PumpEvents();

            int passCount = 0, reviewCount = 0, failCount = 0;
            try
            {
                DslBatchTestCommands.RunTests(
                    _editor,
                    source,
                    output,
                    geometryOnly,
                    progressCallback: (done, total, relPath, status, detail) =>
                    {
                        if (string.Equals(status, "pass", StringComparison.OrdinalIgnoreCase)) passCount++;
                        else if (string.Equals(status, "review", StringComparison.OrdinalIgnoreCase)) reviewCount++;
                        else failCount++;

                        ProgressBar.Maximum = Math.Max(1, total);
                        ProgressBar.Value = done;
                        TxtProgressText.Text = $"[{done}/{total}] {relPath}";
                        TxtStats.Text = $"总数 {total}  |  通过 {passCount}  |  待核实 {reviewCount}  |  失败 {failCount}";

                        string line = $"[{done}/{total}] [{status}] {relPath}";
                        if (!string.IsNullOrWhiteSpace(detail)) line += " | " + detail;
                        LstLogs.Items.Add(line);
                        LstLogs.ScrollIntoView(line);
                        PumpEvents();
                    },
                    savePng: savePng,
                    cancelRequested: () => _cancelRequested);

                BtnOpenOutput.IsEnabled = Directory.Exists(output);
                TxtProgressText.Text = _cancelRequested
                    ? $"已取消（已完成 {passCount + reviewCount + failCount} 项），报告已保存至 {output}"
                    : $"测试完成：通过 {passCount}，待核实 {reviewCount}，失败 {failCount}";
            }
            catch (Exception ex)
            {
                LstLogs.Items.Add("[错误] " + ex.Message);
                TxtProgressText.Text = "测试异常中断：" + ex.Message;
            }
            finally
            {
                _isRunning = false;
                SetRunningState(false);
            }
        }

        private void OnCancelClick(object sender, RoutedEventArgs e)
        {
            if (!_isRunning) return;
            _cancelRequested = true;
            BtnCancel.IsEnabled = false;
            TxtProgressText.Text = "正在等待当前文件完成后停止...";
        }

        private void OnOpenOutputClick(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(_lastOutputDir) || !Directory.Exists(_lastOutputDir)) return;
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = _lastOutputDir,
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "打开目录失败：" + ex.Message, "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void OnCloseClick(object sender, RoutedEventArgs e)
        {
            if (_isRunning)
            {
                _cancelRequested = true;
                return;
            }
            Close();
        }

        private void SetRunningState(bool running)
        {
            BtnStart.IsEnabled = !running;
            BtnBrowseSource.IsEnabled = !running;
            BtnBrowseOutput.IsEnabled = !running;
            RbGeometryOnly.IsEnabled = !running;
            RbEngineering.IsEnabled = !running;
            ChkSavePng.IsEnabled = !running;
            BtnCancel.IsEnabled = running;
            BtnClose.IsEnabled = !running;
        }

        private static void PumpEvents()
        {
            var frame = new DispatcherFrame();
            Dispatcher.CurrentDispatcher.BeginInvoke(
                DispatcherPriority.Background,
                new DispatcherOperationCallback(_ => { frame.Continue = false; return null; }),
                null);
            Dispatcher.PushFrame(frame);
        }
    }
}

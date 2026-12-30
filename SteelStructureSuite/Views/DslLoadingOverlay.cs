using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace SteelStructureSuite.Views
{
    /// <summary>
    /// DSL 打开/校验/建模期间的轻量加载遮罩：白底、单一强调色 #2F6F9F、纯文字，
    /// 在主线程执行耗时读取/门禁/建模时持续刷新提示与进度，避免 AutoCAD 界面看起来卡死。
    /// </summary>
    public sealed class DslLoadingOverlay : IDisposable
    {
        private readonly Window _window;
        private readonly TextBlock _text;
        private readonly ProgressBar _bar;
        private readonly Stopwatch _pumpWatch = Stopwatch.StartNew();
        private bool _closed;

        public DslLoadingOverlay(string initialText)
        {
            _text = new TextBlock
            {
                Text = string.IsNullOrWhiteSpace(initialText) ? "正在加载 DSL…" : initialText,
                FontSize = 13,
                Foreground = new SolidColorBrush(Color.FromRgb(0x1E, 0x29, 0x3B)),
                TextWrapping = TextWrapping.Wrap,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 10)
            };
            _bar = new ProgressBar
            {
                Height = 6,
                IsIndeterminate = true,
                Foreground = new SolidColorBrush(Color.FromRgb(0x2F, 0x6F, 0x9F)),
                Background = new SolidColorBrush(Color.FromRgb(0xE2, 0xE8, 0xF0)),
                BorderThickness = new Thickness(0)
            };
            var panel = new StackPanel { Margin = new Thickness(22, 16, 22, 16) };
            panel.Children.Add(_text);
            panel.Children.Add(_bar);
            _window = new Window
            {
                Title = "SteelStructureSuite",
                Width = 420,
                Height = 112,
                ResizeMode = ResizeMode.NoResize,
                WindowStyle = WindowStyle.SingleBorderWindow,
                ShowInTaskbar = false,
                ShowActivated = false,
                Topmost = true,
                WindowStartupLocation = WindowStartupLocation.CenterScreen,
                Background = Brushes.White,
                Content = panel
            };
            try
            {
                IntPtr main = Autodesk.AutoCAD.ApplicationServices.Application.MainWindow.Handle;
                if (main != IntPtr.Zero)
                    new WindowInteropHelper(_window).Owner = main;
            }
            catch
            {
                // 宿主窗口不可用时仍以 Topmost 独立显示。
            }
        }

        public static DslLoadingOverlay ShowFor(string initialText)
        {
            var overlay = new DslLoadingOverlay(initialText);
            overlay.Show();
            return overlay;
        }

        public void Show()
        {
            if (_closed) return;
            try
            {
                _window.Show();
                Pump(true);
            }
            catch
            {
                // 界面异常不得阻断建模命令。
            }
        }

        public void Report(string text, int done = -1, int total = -1)
        {
            if (_closed) return;
            try
            {
                if (!string.IsNullOrWhiteSpace(text)) _text.Text = text;
                if (total > 0)
                {
                    _bar.IsIndeterminate = false;
                    _bar.Maximum = total;
                    _bar.Value = Math.Max(0, Math.Min(done < 0 ? 0 : done, total));
                }
                else
                {
                    _bar.IsIndeterminate = true;
                }
                if (_pumpWatch.ElapsedMilliseconds >= 40) Pump(false);
            }
            catch
            {
                // 刷新失败不影响主流程。
            }
        }

        private void Pump(bool force)
        {
            if (_closed) return;
            try
            {
                _window.Dispatcher.Invoke(DispatcherPriority.Render, new Action(() => { }));
            }
            catch
            {
                // 忽略调度器关闭时的异常。
            }
            _pumpWatch.Restart();
        }

        public void Dispose()
        {
            if (_closed) return;
            _closed = true;
            try { _window.Close(); } catch { }
        }
    }
}

using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Windows;
using Microsoft.Win32;
using SteelStructureSuite.Domain.Standards;
using SteelStructureSuite.Services.Settings;

namespace SteelStructureSuite.Views
{
    /// <summary>
    /// 帮助与规范速查窗口（单一入口，HTML 目录视图）：
    /// 直接由 <see cref="ComponentStandardRegistry.GenerateStandardsReferenceHtml"/> 生成带目录的 HTML 手册，
    /// 窗口内可阅读，也可一键用默认浏览器打开或导出为独立 HTML 文件。不再提供 Markdown / 结构化表格视图。
    /// </summary>
    public partial class HelpManualWindow : Window
    {
        private readonly string _html;
        private readonly string _exportHtml;

        public HelpManualWindow()
        {
            InitializeComponent();

            string imageDir = ResolveImagesDirectory();
            string fileUri = string.IsNullOrEmpty(imageDir)
                ? "images/components/"
                : new Uri(imageDir.TrimEnd('\\', '/') + "/").AbsoluteUri;

            _html = ComponentStandardRegistry.GenerateStandardsReferenceHtml(fileUri);
            _exportHtml = ComponentStandardRegistry.GenerateStandardsReferenceHtml("images/components/");
            BrowserHandbook.NavigateToString(_html);

            UserSettings.AlignWindowToAutoCadScreen(this);
        }

        private static string ResolveImagesDirectory()
        {
            string asmDir = Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location) ?? string.Empty;
            string[] candidates =
            {
                Path.Combine(asmDir, "images", "components"),
                Path.Combine(asmDir, "docs", "images", "components"),
                Path.GetFullPath(Path.Combine(asmDir, "..", "..", "docs", "images", "components")),
                Path.GetFullPath(Path.Combine(asmDir, "..", "..", "..", "docs", "images", "components")),
                @"D:\workspace\inventor\SteelStructureSuite\docs\images\components"
            };
            foreach (string dir in candidates)
            {
                if (Directory.Exists(dir)) return dir;
            }
            return null;
        }

        private void OnOpenInBrowserClick(object sender, RoutedEventArgs e)
        {
            try
            {
                string path = Path.Combine(Path.GetTempPath(), "SteelStructureSuite_帮助与规范速查.html");
                File.WriteAllText(path, _html, new UTF8Encoding(true));
                Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "打开默认浏览器失败：" + ex.Message, "打开失败", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void OnExportHtmlClick(object sender, RoutedEventArgs e)
        {
            var dlg = new SaveFileDialog
            {
                Filter = "HTML 网页文件 (*.html)|*.html",
                FileName = "SteelStructureSuite_帮助与规范速查.html"
            };
            if (dlg.ShowDialog(this) == true)
            {
                File.WriteAllText(dlg.FileName, _exportHtml, new UTF8Encoding(true));
                MessageBox.Show(this, "已导出 HTML：\n" + dlg.FileName, "导出成功", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        private void OnCloseClick(object sender, RoutedEventArgs e) => Close();
    }
}

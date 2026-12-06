using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Services.Settings;
using SteelStructureSuite.Services.Takeoff;
using SteelStructureSuite.Services.Templates;
using SteelStructureSuite.Views;
using Bitmap = System.Drawing.Bitmap;
using Graphics = System.Drawing.Graphics;
using ImageFormat = System.Drawing.Imaging.ImageFormat;
using PixelFormat = System.Drawing.Imaging.PixelFormat;

namespace VideoCapture
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            string outputDir = args.Length > 0
                ? args[0]
                : Path.Combine(AppContext.BaseDirectory, "shots");
            Directory.CreateDirectory(outputDir);

            var app = new Application
            {
                ShutdownMode = ShutdownMode.OnExplicitShutdown
            };
            AddFallbackBrushes(app);

            CaptureBrace(outputDir);
            CaptureJointTrim(outputDir);
            CaptureTemplates(outputDir);
            CaptureAssemblyBom(outputDir);
            CaptureCuttingStock(outputDir);
            CapturePropertyGrid(outputDir);
            CreatePropertyGridCloseup(outputDir);
            CaptureDrawingConfig(outputDir);
            CaptureUpdateWindow(outputDir);
            CaptureCadSettings(outputDir);

            app.Shutdown();
        }

        private static void CaptureBrace(string outputDir)
        {
            Capture("v15_brace", outputDir, () =>
            {
                var window = new BracePlacementWindow();
                SetComboIndex(window, "CmbBracePattern", 4);
                SetComboText(window, "CmbSection", "L75x75x6");
                return window;
            });
        }

        private static void CaptureJointTrim(string outputDir)
        {
            Capture("v15_trim", outputDir, () =>
            {
                var window = new JointTrimWindow();
                if (window.FindName("RbMiter") is RadioButton miter)
                {
                    miter.IsChecked = true;
                }
                return window;
            });
        }

        private static void CaptureTemplates(string outputDir)
        {
            var seeded = SeedAssemblyTemplates();
            try
            {
                Capture("v15_templates", outputDir, () =>
                {
                    var window = new TemplateManagerWindow();
                    window.Width = 1120;
                    window.Height = 680;
                    window.Loaded += (s, e) =>
                    {
                        if (window.FindName("TreeCategories") is TreeView tree &&
                            tree.Items.Count > 0 &&
                            tree.Items[0] is TreeViewItem root &&
                            root.Items.Count > 1 &&
                            root.Items[1] is TreeViewItem assemblyNode)
                        {
                            assemblyNode.IsSelected = true;
                        }
                    };
                    return window;
                });
            }
            finally
            {
                foreach (string id in seeded)
                {
                    AssemblyTemplateStore.Delete(id);
                }
            }
        }

        private static void CaptureAssemblyBom(string outputDir)
        {
            Capture("v15_assembly_bom", outputDir, () =>
            {
                var window = CreateTakeoffWindow();
                window.Width = 1180;
                window.Height = 700;
                if (window.FindName("TxtBanner") is TextBlock banner)
                {
                    banner.Text = "共 18 座构件，9 个组合体  |  总重: 24,860.40 kg (24.860 t)  |  面积: 612.35 m²";
                }
                if (window.FindName("DgAssemblySummary") is DataGrid grid)
                {
                    grid.ItemsSource = BuildAssemblyRows();
                }
                SelectTab(window, 2);
                return window;
            });
        }

        private static void CaptureCuttingStock(string outputDir)
        {
            Capture("v16_cutting", outputDir, () =>
            {
                var window = CreateTakeoffWindow();
                window.Width = 1180;
                window.Height = 700;
                if (window.FindName("TxtBanner") is TextBlock banner)
                {
                    banner.Text = "已按定尺 6000 mm 完成套材计算：共需采购 68 根原材  |  综合利用率 91.6%";
                }
                if (window.FindName("CmbStockLength") is ComboBox stock)
                {
                    stock.Text = "6000";
                }
                if (window.FindName("TxtKerfMm") is TextBox kerf)
                {
                    kerf.Text = "3";
                }
                if (window.FindName("DgCuttingStock") is DataGrid grid)
                {
                    grid.ItemsSource = BuildCuttingRows();
                }
                SelectTab(window, 3);
                return window;
            });
        }

        private static void CapturePropertyGrid(string outputDir)
        {
            Capture("v16_property_grid", outputDir, () =>
            {
                var parameters = new SteelStructureParams
                {
                    Tag = "GJ-101",
                    StructureType = ParametricStructureType.PortalFrame,
                    Span = 12000,
                    Length = 30000,
                    Height = 8000,
                    SubHeight = 2000,
                    BayCount = 4,
                    ColumnSection = "HW300x300x10x15",
                    BeamSection = "HN400x200x8x13",
                    BraceSection = "L100x100x8",
                    Material = "Q355B"
                };
                var window = new StructureEditWindow(parameters, true, true, false);
                window.Width = 1240;
                window.Height = 780;
                return window;
            });
        }

        private static void CaptureDrawingConfig(string outputDir)
        {
            Capture("v16_drawing_config", outputDir, () =>
            {
                var parameters = new SteelStructureParams
                {
                    Tag = "GJ-101",
                    StructureType = ParametricStructureType.PortalFrame,
                    AssemblyGroupName = "ZH-001"
                };
                var window = new DrawingConfigWindow(parameters);
                window.Width = 620;
                SetText(window, "TxtProjectName", "某石化装置钢结构工程");
                SetText(window, "TxtDrawingPrefix", "SS-2026-");
                SetText(window, "TxtDesigner", "张工");
                SetText(window, "TxtReviewer", "李工");
                SetText(window, "TxtApprover", "王工");
                SetText(window, "TxtNewDwgPath", @"D:\项目\某石化装置\施工详图\GJ-101_单跨门式刚架.dwg");
                return window;
            });
        }

        private static void CreatePropertyGridCloseup(string outputDir)
        {
            string sourcePath = Path.Combine(outputDir, "v16_property_grid.png");
            string targetPath = Path.Combine(outputDir, "v17_property_grid.png");
            using (var source = new Bitmap(sourcePath))
            using (var cropped = source.Clone(
                new System.Drawing.Rectangle(915, 235, 930, 900),
                source.PixelFormat))
            {
                cropped.Save(targetPath, ImageFormat.Png);
            }
        }

        private static void CaptureUpdateWindow(string outputDir)
        {
            Capture("v17_update", outputDir, () =>
            {
                var info = new GitHubUpdateService.ReleaseUpdateInfo
                {
                    CurrentVersion = "1.6.0",
                    LatestTag = "v1.7.0",
                    Title = "SteelStructureSuite v1.7.0 已发布",
                    ReleaseNotes =
                        "新增\n" +
                        "• ZWCAD 2026 支持：同一套代码支持 AutoCAD 2019–2026 与 ZWCAD 2026 (x64)\n" +
                        "• 77 个 SS_* 命令与 Ribbon 功能保持一致\n" +
                        "• 新增 ZWCAD 2026 安装包，可自动写入注册表加载项\n\n" +
                        "变更\n" +
                        "• 属性网格去掉行横线，单选项自适应宽度\n" +
                        "• 33 个硬编码色值统一为 Brush token\n" +
                        "• 输入框下边框不再被裁剪\n" +
                        "• 更新说明改为纯文本显示，不再出现 Markdown 语法"
                };
                var window = new UpdateAvailableWindow(info);
                window.SizeToContent = SizeToContent.Manual;
                window.Width = 900;
                window.Height = 520;
                return window;
            });
        }

        private static void CaptureCadSettings(string outputDir)
        {
            Capture("v17_ui", outputDir, () =>
            {
                var window = new CadSettingsWindow();
                window.Width = 680;
                return window;
            });
        }

        private static void Capture(string name, string outputDir, Func<Window> factory)
        {
            string path = Path.Combine(outputDir, name + ".png");
            try
            {
                var window = factory();
                CaptureWindow(window, path);
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"[FAIL] {name}: {ex}");
            }
        }

        private static void AddFallbackBrushes(Application app)
        {
            app.Resources["Brush.Accent"] = new SolidColorBrush(System.Windows.Media.Color.FromRgb(0x1E, 0x5C, 0xB3));
            app.Resources["Brush.AccentDark"] = new SolidColorBrush(System.Windows.Media.Color.FromRgb(0x16, 0x4A, 0x94));
            app.Resources["Brush.Danger"] = new SolidColorBrush(System.Windows.Media.Color.FromRgb(0xB4, 0x23, 0x18));
            app.Resources["Brush.AccentHighlight"] = new SolidColorBrush(System.Windows.Media.Color.FromRgb(0x2B, 0x6C, 0xB0));
        }

        private static void CaptureWindow(Window window, string path)
        {
            window.WindowStartupLocation = WindowStartupLocation.Manual;
            window.Left = 40;
            window.Top = 40;
            window.ShowInTaskbar = false;
            window.Icon = CreateAppIcon();
            window.Show();
            window.Activate();
            window.UpdateLayout();

            window.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            System.Threading.Thread.Sleep(350);
            window.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);

            var root = (FrameworkElement)window.Content;
            if (root is System.Windows.Controls.Panel panel && panel.Background == null)
            {
                panel.Background = System.Windows.SystemColors.ControlBrush;
            }

            var hwnd = new WindowInteropHelper(window).Handle;
            if (!GetWindowRect(hwnd, out RECT rect))
            {
                throw new InvalidOperationException("GetWindowRect failed.");
            }

            int width = Math.Max(1, rect.Right - rect.Left);
            int height = Math.Max(1, rect.Bottom - rect.Top);
            using (var bitmap = new Bitmap(width, height, PixelFormat.Format32bppArgb))
            using (var graphics = Graphics.FromImage(bitmap))
            {
                IntPtr hdc = graphics.GetHdc();
                try
                {
                    if (!PrintWindow(hwnd, hdc, 2))
                    {
                        throw new InvalidOperationException("PrintWindow failed.");
                    }
                }
                finally
                {
                    graphics.ReleaseHdc(hdc);
                }
                bitmap.Save(path, ImageFormat.Png);
            }

            Console.WriteLine($"{path}\t{width}x{height}\twindow={window.ActualWidth}x{window.ActualHeight}\troot={root.ActualWidth}x{root.ActualHeight}");
            window.Close();
        }

        private static Window CreateTakeoffWindow()
        {
            string xamlPath = Path.Combine(FindRepoRoot(), "SteelStructureSuite", "Views", "MaterialTakeoffWindow.xaml");
            string xaml = File.ReadAllText(xamlPath);
            xaml = Regex.Replace(xaml, @"\s+x:Class=""[^""]+""", string.Empty);
            xaml = Regex.Replace(
                xaml,
                @"\s+(Click|SelectionChanged|TextChanged|Checked|Unchecked|CellEditEnding)=""[^""]*""",
                string.Empty);

            var window = (Window)XamlReader.Parse(xaml);
            window.Title = "钢结构材料统计";
            window.Width = 1180;
            window.Height = 700;
            window.MinWidth = 880;
            window.MinHeight = 420;
            window.WindowStartupLocation = WindowStartupLocation.CenterScreen;
            window.ResizeMode = ResizeMode.CanResize;
            return window;
        }

        private static string FindRepoRoot()
        {
            var directory = new DirectoryInfo(AppContext.BaseDirectory);
            while (directory != null)
            {
                if (File.Exists(Path.Combine(directory.FullName, "SteelStructureSuite.sln")))
                {
                    return directory.FullName;
                }
                directory = directory.Parent;
            }
            return Environment.CurrentDirectory;
        }

        private static ImageSource CreateAppIcon()
        {
            var visual = new DrawingVisual();
            using (DrawingContext dc = visual.RenderOpen())
            {
                dc.DrawRoundedRectangle(
                    new SolidColorBrush(System.Windows.Media.Color.FromRgb(0x1E, 0x5C, 0xB3)),
                    null,
                    new Rect(0, 0, 64, 64),
                    12,
                    12);
                var text = new FormattedText(
                    "SS",
                    CultureInfo.InvariantCulture,
                    FlowDirection.LeftToRight,
                    new Typeface("Segoe UI Semibold"),
                    28,
                    System.Windows.Media.Brushes.White,
                    1.0);
                dc.DrawText(text, new Point((64 - text.Width) / 2, (64 - text.Height) / 2));
            }

            var bitmap = new RenderTargetBitmap(64, 64, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(visual);
            bitmap.Freeze();
            return bitmap;
        }

        private static List<string> SeedAssemblyTemplates()
        {
            var seeded = new List<string>();
            var templates = new[]
            {
                new AssemblyTemplate
                {
                    Id = "promo-assembly-piperack",
                    Name = "双层管廊标准段",
                    Note = "立柱 + 横梁 + X 撑，整体出详图",
                    ApproxSpan = 6000,
                    ApproxHeight = 4500,
                    MainSectionSummary = "HW300x300x10x15 / HN400x200x8x13",
                    Members = new List<AssemblyTemplateMember>
                    {
                        new AssemblyTemplateMember { StructureType = ParametricStructureType.SteelColumn, RelX = 0, RelZ = 0, Height = 4500, ColumnSection = "HW300x300x10x15", Material = "Q355B" },
                        new AssemblyTemplateMember { StructureType = ParametricStructureType.SteelColumn, RelX = 6000, RelZ = 0, Height = 4500, ColumnSection = "HW300x300x10x15", Material = "Q355B" },
                        new AssemblyTemplateMember { StructureType = ParametricStructureType.LinearSteelMember, RelX = 0, RelZ = 4200, Span = 6000, EndPointOffsetZ = 4200, ColumnSection = "HN400x200x8x13", Material = "Q355B" }
                    }
                },
                new AssemblyTemplate
                {
                    Id = "promo-assembly-platform",
                    Name = "设备检修平台组合体",
                    Note = "平台梁、栏杆与斜撑一次复用",
                    ApproxSpan = 4800,
                    ApproxHeight = 3200,
                    MainSectionSummary = "HW250x250x9x14 / HN300x150x6.5x9",
                    Members = new List<AssemblyTemplateMember>
                    {
                        new AssemblyTemplateMember { StructureType = ParametricStructureType.SteelColumn, RelX = 0, RelZ = 0, Height = 3200, ColumnSection = "HW250x250x9x14", Material = "Q355B" },
                        new AssemblyTemplateMember { StructureType = ParametricStructureType.LinearSteelMember, RelX = 0, RelZ = 3000, Span = 4800, EndPointOffsetZ = 3000, ColumnSection = "HN300x150x6.5x9", Material = "Q355B" },
                        new AssemblyTemplateMember { StructureType = ParametricStructureType.LinearSteelMember, RelX = 0, RelZ = 0, Span = 3200, EndPointOffsetZ = 3200, RotationRad = 1.5707963267948966, ColumnSection = "L75x75x6", Material = "Q355B" }
                    }
                }
            };

            foreach (var template in templates)
            {
                AssemblyTemplateStore.SaveOrUpdate(template);
                seeded.Add(template.Id);
            }
            return seeded;
        }

        private static List<AssemblySummaryRow> BuildAssemblyRows()
        {
            return new List<AssemblySummaryRow>
            {
                new AssemblySummaryRow { Index = 1, GroupId = "ZH-001", GroupName = "管廊双层标准段", StructureCount = 3, MainSpecs = "HW300x300x10x15 / HN400x200x8x13", TotalPartCount = 18, TotalLengthM = 86.4, TotalWeightKg = 7420.5, TotalSurfaceAreaM2 = 182.6 },
                new AssemblySummaryRow { Index = 2, GroupId = "ZH-002", GroupName = "设备检修平台", StructureCount = 4, MainSpecs = "HW250x250x9x14 / HN300x150x6.5x9", TotalPartCount = 24, TotalLengthM = 112.8, TotalWeightKg = 9360.8, TotalSurfaceAreaM2 = 228.4 },
                new AssemblySummaryRow { Index = 3, GroupId = "ZH-003", GroupName = "立面交叉支撑", StructureCount = 3, MainSpecs = "L100x100x8 / HW200x200x8x12", TotalPartCount = 14, TotalLengthM = 54.2, TotalWeightKg = 3120.6, TotalSurfaceAreaM2 = 78.9 },
                new AssemblySummaryRow { Index = 4, GroupId = "ZH-004", GroupName = "储罐环形检修平台", StructureCount = 5, MainSpecs = "C12.6 / L75x75x6", TotalPartCount = 32, TotalLengthM = 146.5, TotalWeightKg = 4958.5, TotalSurfaceAreaM2 = 122.5 }
            };
        }

        private static List<CuttingStockSummaryRow> BuildCuttingRows()
        {
            return new List<CuttingStockSummaryRow>
            {
                new CuttingStockSummaryRow { Index = 1, SectionName = "HW300x300x10x15", Material = "Q355B", PieceCount = 24, NetLengthM = 144.0, StockLengthMm = 6000, StockBarCount = 26, StockTotalLengthM = 156.0, UtilizationPercent = 92.3, CuttingPlanSummary = "6000 = 2300 + 2300 + 1394；余料 6 mm × 12 根" },
                new CuttingStockSummaryRow { Index = 2, SectionName = "HN400x200x8x13", Material = "Q355B", PieceCount = 18, NetLengthM = 108.0, StockLengthMm = 6000, StockBarCount = 20, StockTotalLengthM = 120.0, UtilizationPercent = 90.0, CuttingPlanSummary = "6000 = 3000 + 2994；余料 6 mm × 10 根" },
                new CuttingStockSummaryRow { Index = 3, SectionName = "L100x100x8", Material = "Q355B", PieceCount = 36, NetLengthM = 128.4, StockLengthMm = 6000, StockBarCount = 24, StockTotalLengthM = 144.0, UtilizationPercent = 89.2, CuttingPlanSummary = "6000 = 3567 + 2427；余料 6 mm × 12 根" },
                new CuttingStockSummaryRow { Index = 4, SectionName = "HN250x125x6x9", Material = "Q355B", PieceCount = 20, NetLengthM = 96.0, StockLengthMm = 6000, StockBarCount = 18, StockTotalLengthM = 108.0, UtilizationPercent = 88.9, CuttingPlanSummary = "6000 = 4800 + 1194；余料 6 mm × 8 根" },
                new CuttingStockSummaryRow { Index = 5, SectionName = "HW200x200x8x12", Material = "Q355B", PieceCount = 16, NetLengthM = 72.0, StockLengthMm = 6000, StockBarCount = 13, StockTotalLengthM = 78.0, UtilizationPercent = 92.3, CuttingPlanSummary = "6000 = 4500 + 1494；余料 6 mm × 5 根" },
                new CuttingStockSummaryRow { Index = 6, SectionName = "C12.6", Material = "Q235B", PieceCount = 12, NetLengthM = 42.0, StockLengthMm = 6000, StockBarCount = 8, StockTotalLengthM = 48.0, UtilizationPercent = 87.5, CuttingPlanSummary = "6000 = 3500 + 2494；余料 6 mm × 4 根" }
            };
        }

        private static void SelectTab(Window window, int index)
        {
            void Apply()
            {
                var tab = FindVisualChild<TabControl>(window);
                if (tab != null && index >= 0 && index < tab.Items.Count)
                {
                    tab.SelectedIndex = index;
                    tab.UpdateLayout();
                }
            }

            if (window.IsLoaded)
            {
                Apply();
            }
            else
            {
                window.Loaded += (s, e) => Apply();
            }
        }

        private static void SetText(Window window, string name, string text)
        {
            if (window.FindName(name) is TextBox textBox)
            {
                textBox.Text = text;
            }
        }

        private static void SetComboIndex(Window window, string name, int index)
        {
            if (window.FindName(name) is ComboBox combo && index >= 0 && index < combo.Items.Count)
            {
                combo.SelectedIndex = index;
            }
        }

        private static void SetComboText(Window window, string name, string text)
        {
            if (window.FindName(name) is ComboBox combo)
            {
                combo.Text = text;
            }
        }

        private static T FindVisualChild<T>(DependencyObject parent) where T : DependencyObject
        {
            if (parent == null) return null;
            int count = System.Windows.Media.VisualTreeHelper.GetChildrenCount(parent);
            for (int i = 0; i < count; i++)
            {
                DependencyObject child = System.Windows.Media.VisualTreeHelper.GetChild(parent, i);
                if (child is T typed) return typed;
                T nested = FindVisualChild<T>(child);
                if (nested != null) return nested;
            }
            return null;
        }

        [DllImport("user32.dll")]
        private static extern bool PrintWindow(IntPtr hwnd, IntPtr hdcBlt, uint flags);

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hwnd, out RECT rect);

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }
    }
}

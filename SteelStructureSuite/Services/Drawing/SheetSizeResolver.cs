using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace SteelStructureSuite.Services.Drawing
{
    /// <summary>
    /// 出图图幅单一事实来源（纯 C# 实现，不依赖 AutoCAD/WPF，便于全项目与单元测试共享）。
    /// 支持 A1 / A2 / A3 / A4 标准图幅尺寸解析、规范化与默认配置读取。
    /// </summary>
    public static class SheetSizeResolver
    {
        private static string _settingsDirectoryOverride;

        /// <summary>
        /// 仅限单元测试隔离使用：覆盖 settings.json 所在目录。传入 null 恢复默认路径。
        /// </summary>
        internal static void SetSettingsDirectoryOverrideForTesting(string directoryPath)
        {
            _settingsDirectoryOverride = directoryPath;
        }

        /// <summary>
        /// 规范化图幅名称（支持大小写与首尾空白容错，非法值回退至 fallback，默认 A2）。
        /// </summary>
        public static string NormalizeSheetSizeName(string name, string fallback = "A2")
        {
            string safeFallback = NormalizeKnownOrA2(fallback);
            if (string.IsNullOrWhiteSpace(name))
                return safeFallback;

            string trimmed = name.Trim().ToUpperInvariant();
            switch (trimmed)
            {
                case "A1":
                case "A2":
                case "A3":
                case "A4":
                    return trimmed;
                default:
                    return safeFallback;
            }
        }

        private static string NormalizeKnownOrA2(string fallback)
        {
            if (string.IsNullOrWhiteSpace(fallback))
                return "A2";

            string trimmed = fallback.Trim().ToUpperInvariant();
            switch (trimmed)
            {
                case "A1":
                case "A2":
                case "A3":
                case "A4":
                    return trimmed;
                default:
                    return "A2";
            }
        }

        /// <summary>
        /// 返回标准图幅的横向纸张尺寸 (mm)。非法名称自动回退至 A2 (594×420)。
        /// </summary>
        public static void GetStandardSheetPaperMm(string sheetName, out double paperW, out double paperH)
        {
            switch (NormalizeSheetSizeName(sheetName, "A2"))
            {
                case "A1": paperW = 841.0; paperH = 594.0; break;
                case "A3": paperW = 420.0; paperH = 297.0; break;
                case "A4": paperW = 297.0; paperH = 210.0; break;
                case "A2":
                default:
                    paperW = 594.0; paperH = 420.0; break;
            }
        }

        /// <summary>
        /// 将 Drawing.SheetSizeIndex（0/1/2/3）映射为标准图幅名称（A1/A2/A3/A4，默认 A2）。
        /// </summary>
        public static string SheetSizeIndexToName(int index)
        {
            switch (index)
            {
                case 0: return "A1";
                case 2: return "A3";
                case 3: return "A4";
                case 1:
                default:
                    return "A2";
            }
        }

        /// <summary>
        /// 解析当前默认出图图幅名称。
        /// 优先通过 <paramref name="intReader"/> 读取配置项 Drawing.SheetSizeIndex；
        /// 若未提供读取委托，则直接从 settings.json 文件读取。
        /// </summary>
        public static string ResolvePreferredSheetSizeName(Func<string, int, int> intReader = null)
        {
            try
            {
                int idx = intReader != null
                    ? intReader("Drawing.SheetSizeIndex", 1)
                    : ReadIntFromSettingsFile("Drawing.SheetSizeIndex", 1);
                return SheetSizeIndexToName(idx);
            }
            catch
            {
                return "A2";
            }
        }

        private static int ReadIntFromSettingsFile(string key, int defaultValue)
        {
            string dir = !string.IsNullOrEmpty(_settingsDirectoryOverride)
                ? _settingsDirectoryOverride
                : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SteelStructureSuite");

            string path = Path.Combine(dir, "settings.json");
            if (!File.Exists(path))
                return defaultValue;

            string json = File.ReadAllText(path, Encoding.UTF8);
            if (string.IsNullOrWhiteSpace(json))
                return defaultValue;

            string pattern = "\"" + Regex.Escape(key) + "\"\\s*:\\s*\"?(-?\\d+)\"?";
            Match m = Regex.Match(json, pattern, RegexOptions.IgnoreCase);
            if (m.Success && int.TryParse(m.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed))
                return parsed;

            return defaultValue;
        }
    }
}

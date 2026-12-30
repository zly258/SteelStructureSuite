using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace SteelStructureSuite.Services.Diagnostics
{
    /// <summary>
    /// 插件诊断与异常日志服务：
    /// 将运行时异常与关键诊断信息写入 %APPDATA%\SteelStructureSuite\logs\ 按日滚动日志文件。
    /// 所有写入均带完整异常吞吐保护，绝不向 AutoCAD 宿主抛出二次异常。
    /// </summary>
    public static class PluginDiagnosticsLog
    {
        private static readonly object SyncRoot = new object();

        /// <summary>日志目录（默认 %APPDATA%\SteelStructureSuite\logs）。</summary>
        public static string LogDirectory
        {
            get
            {
                try
                {
                    string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                    if (!string.IsNullOrWhiteSpace(appData))
                    {
                        return Path.Combine(appData, "SteelStructureSuite", "logs");
                    }
                }
                catch (System.Exception exSilent1) { System.Diagnostics.Trace.TraceWarning("[PluginDiagnosticsLog] " + exSilent1.Message); }

                try
                {
                    return Path.Combine(Path.GetTempPath(), "SteelStructureSuite", "logs");
                }
                catch
                {
                    return string.Empty;
                }
            }
        }

        /// <summary>当日日志文件路径。</summary>
        public static string CurrentLogFilePath
        {
            get
            {
                string dir = LogDirectory;
                if (string.IsNullOrWhiteSpace(dir)) return string.Empty;
                string fileName = string.Format(
                    CultureInfo.InvariantCulture,
                    "SteelStructureSuite-{0:yyyyMMdd}.log",
                    DateTime.Now);
                return Path.Combine(dir, fileName);
            }
        }

        public static void LogInfo(string area, string message)
        {
            WriteEntry("INFO", area, message, null);
        }

        public static void LogWarning(string area, string message)
        {
            WriteEntry("WARN", area, message, null);
        }

        public static void LogException(string area, Exception ex, string extra = null)
        {
            WriteEntry("ERROR", area, extra, ex);
        }

        private static void WriteEntry(string level, string area, string message, Exception ex)
        {
            try
            {
                string dir = LogDirectory;
                if (string.IsNullOrWhiteSpace(dir)) return;

                string path = CurrentLogFilePath;
                if (string.IsNullOrWhiteSpace(path)) return;

                var sb = new StringBuilder(256);
                sb.Append('[')
                  .Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture))
                  .Append("] [")
                  .Append(level ?? "INFO")
                  .Append("] [")
                  .Append(string.IsNullOrWhiteSpace(area) ? "General" : area)
                  .Append(']');

                if (!string.IsNullOrWhiteSpace(message))
                {
                    sb.Append(' ').Append(message);
                }
                sb.AppendLine();

                if (ex != null)
                {
                    sb.AppendLine(ex.ToString());
                }

                lock (SyncRoot)
                {
                    if (!Directory.Exists(dir))
                    {
                        Directory.CreateDirectory(dir);
                    }
                    File.AppendAllText(path, sb.ToString(), Encoding.UTF8);
                }
            }
            catch
            {
                // 日志写入失败绝不允许影响宿主进程
            }
        }
    }
}

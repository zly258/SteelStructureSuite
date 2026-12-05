using System;
using System.IO;
using ZwSoft.ZwCAD.DatabaseServices;

namespace SteelStructureSuite.Services.Drawing
{
    /// <summary>
    /// DWG → DXF 导出（ZWCAD 版）。
    ///
    /// ZWCAD 2026 没有 AutoCAD 那种 accoreconsole.exe 核心控制台，
    /// 无法像 AutoCAD 版那样在独立子进程里跑 DXFOUT 脚本，
    /// 因此改为在 CAD 主线程上用边库（side database）读入 DWG 再写出 DXF。
    ///
    /// 边库与当前打开的文档完全独立：写出失败只会让本文件失败，
    /// 不会破坏用户正在编辑的图面；但数据库对象只能在 CAD 主线程上创建与释放，
    /// 调用方必须保证自己跑在主线程（见 MainThreadDispatcher）。
    /// </summary>
    public static class DxfOutConverter
    {
        /// <summary>把 DWG 版本号映射成 DXF 版本关键字。</summary>
        public static string GetVersionToken(string versionKey)
        {
            switch (versionKey)
            {
                case "AC1009": return "R12";
                case "AC1015": return "2000";
                case "AC1018": return "2004";
                case "AC1800": return "2004";
                case "AC1021": return "2007";
                case "AC1024": return "2010";
                case "AC1027": return "2013";
                case "AC1032": return "2018";
                default: return "2018";
            }
        }

        /// <summary>把版本关键字映射回 DwgVersion 枚举。</summary>
        public static DwgVersion GetVersion(string versionToken)
        {
            switch (versionToken)
            {
                case "R12": return DwgVersion.AC1009;
                case "2000": return DwgVersion.AC1015;
                // ZWCAD 的 DwgVersion 枚举没有 AC1018（AutoCAD 2004），回落到 2000。
                case "2004": return DwgVersion.AC1015;
                case "2007": return DwgVersion.AC1021;
                case "2010": return DwgVersion.AC1024;
                case "2013": return DwgVersion.AC1027;
                case "2018": return DwgVersion.AC1032;
                default: return DwgVersion.AC1032;
            }
        }

        /// <summary>
        /// 把一张图纸导出成 DXF。必须在 CAD 主线程上调用。
        /// </summary>
        /// <returns>null 表示成功，否则返回失败原因。</returns>
        public static string Convert(string sourcePath, string outputPath, string versionToken)
        {
            if (string.IsNullOrWhiteSpace(sourcePath)) return "源文件路径为空。";
            if (!File.Exists(sourcePath)) return "源文件不存在：" + sourcePath;

            try
            {
                using (Database db = new Database(true, true))
                {
                    db.ReadDwgFile(sourcePath, FileOpenMode.OpenForReadAndReadShare, false, string.Empty);
                    return ConvertDatabase(db, outputPath, versionToken);
                }
            }
            catch (Exception ex)
            {
                return ex.GetType().Name + ": " + ex.Message;
            }
        }

        /// <summary>
        /// 把一个已经打开的数据库写成 DXF。必须在 CAD 主线程上调用。
        /// </summary>
        /// <returns>null 表示成功，否则返回失败原因。</returns>
        public static string ConvertDatabase(Database db, string outputPath, string versionToken)
        {
            if (db == null) return "数据库为空。";
            if (string.IsNullOrWhiteSpace(outputPath)) return "输出路径为空。";

            string outDir = Path.GetDirectoryName(Path.GetFullPath(outputPath));
            if (string.IsNullOrEmpty(outDir)) outDir = ".";
            Directory.CreateDirectory(outDir);

            // 先写到临时文件，成功后再替换目标，避免留下半截 DXF。
            string tempOut = Path.Combine(outDir, Path.GetFileNameWithoutExtension(outputPath) + ".sstmp.dxf");
            try
            {
                // 精度 16 = 16 位小数，与 DXFOUT 命令的最大精度一致。
                db.DxfOut(tempOut, 16, GetVersion(versionToken));

                if (!File.Exists(tempOut)) return "未生成 DXF 文件。";
                var info = new FileInfo(tempOut);
                if (info.Length == 0) return "生成的 DXF 文件为空。";
                if (File.Exists(outputPath)) File.Delete(outputPath);
                File.Move(tempOut, outputPath);
                return null;
            }
            catch (Exception ex)
            {
                return ex.GetType().Name + ": " + ex.Message;
            }
            finally
            {
                try { if (File.Exists(tempOut)) File.Delete(tempOut); }
                catch (Exception) { }
            }
        }
    }
}

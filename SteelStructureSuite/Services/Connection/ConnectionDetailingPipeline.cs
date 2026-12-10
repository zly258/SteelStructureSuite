using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using SteelStructureSuite.Domain.Connection;
using SteelStructureSuite.Services.Drawing;

namespace SteelStructureSuite.Services.Connection
{
    /// <summary>单节点深化全流程输出结果（计算 + 复核 + 详图 + DXF + 报告）</summary>
    public sealed class ConnectionDetailingPackage
    {
        public ConnectionDesignInput Input { get; set; }
        public ConnectionCalculationResult Calculation { get; set; }
        public ConnectionReviewResult Review { get; set; }
        public ConnectionDrawingSheet DrawingSheet { get; set; }
        public string DxfContent { get; set; } = string.Empty;
        public string MarkdownReport { get; set; } = string.Empty;
        public string HtmlReport { get; set; } = string.Empty;
    }

    /// <summary>
    /// 节点深化一体化流水线：一键串联力学计算、规范复核、二维详图生成、DXF 导出与计算书报告生成。
    /// </summary>
    public static class ConnectionDetailingPipeline
    {
        public static ConnectionDetailingPackage Execute(ConnectionDesignInput input)
        {
            if (input == null) throw new ArgumentNullException(nameof(input));

            var calc = ConnectionCalculationService.Calculate(input);
            var review = ConnectionReviewService.Review(input, calc);
            var sheet = ConnectionDetailDrawingBuilder.BuildSheet(input, calc, review);
            var dxf = ConnectionDxfExporter.ExportToDxfString(sheet);
            var md = ConnectionReportService.GenerateMarkdownReport(input, calc, review);
            var html = ConnectionReportService.GenerateHtmlReport(input, calc, review);

            return new ConnectionDetailingPackage
            {
                Input = input,
                Calculation = calc,
                Review = review,
                DrawingSheet = sheet,
                DxfContent = dxf,
                MarkdownReport = md,
                HtmlReport = html
            };
        }

        /// <summary>将单节点深化全套成果落盘到指定输出目录（仅导出详图与 HTML，不生成 MD）</summary>
        public static (string DxfPath, string HtmlPath, string MarkdownPath) ExportPackageToDirectory(
            ConnectionDetailingPackage package,
            string outputDirectory)
        {
            if (package == null) throw new ArgumentNullException(nameof(package));
            Directory.CreateDirectory(outputDirectory);

            string safeId = SanitizeFileName(package.Input?.ConnectionId ?? "JD-01");
            string dxfPath = Path.Combine(outputDirectory, $"{safeId}_节点深化详图.dxf");
            string htmlPath = Path.Combine(outputDirectory, $"{safeId}_计算书与复核报告.html");

            File.WriteAllText(dxfPath, package.DxfContent, new UTF8Encoding(false));
            File.WriteAllText(htmlPath, package.HtmlReport, new UTF8Encoding(true));

            return (dxfPath, htmlPath, string.Empty);
        }

        /// <summary>批量执行多个节点并导出汇总 HTML 报告（不生成 MD）</summary>
        public static (string BatchHtmlPath, string BatchMdPath, List<string> DxfPaths) ExecuteBatchAndExport(
            string projectTitle,
            IList<ConnectionDesignInput> inputs,
            string outputDirectory)
        {
            if (inputs == null || inputs.Count == 0)
                throw new ArgumentException("节点输入列表不能为空。", nameof(inputs));

            Directory.CreateDirectory(outputDirectory);
            var batchItems = new List<(ConnectionDesignInput Input, ConnectionCalculationResult Calc, ConnectionReviewResult Review)>();
            var dxfPaths = new List<string>();

            foreach (var input in inputs)
            {
                var pkg = Execute(input);
                batchItems.Add((pkg.Input, pkg.Calculation, pkg.Review));
                string safeId = string.IsNullOrWhiteSpace(pkg.Input.ConnectionId) ? $"JD-{dxfPaths.Count + 1:00}" : pkg.Input.ConnectionId.Trim();
                string dxfPath = Path.Combine(outputDirectory, $"{safeId}_节点深化详图.dxf");
                File.WriteAllText(dxfPath, pkg.DxfContent ?? string.Empty, new UTF8Encoding(false));
                dxfPaths.Add(dxfPath);
            }

            string batchHtml = ConnectionReportService.GenerateBatchHtmlReport(projectTitle, batchItems);
            string batchHtmlPath = Path.Combine(outputDirectory, "节点深化汇总计算书与复核报告.html");
            File.WriteAllText(batchHtmlPath, batchHtml, new UTF8Encoding(true));

            string batchMd = ConnectionReportService.GenerateBatchMarkdownReport(projectTitle, batchItems);
            string batchMdPath = Path.Combine(outputDirectory, "节点深化汇总计算书与复核报告.md");
            File.WriteAllText(batchMdPath, batchMd, new UTF8Encoding(true));

            return (batchHtmlPath, batchMdPath, dxfPaths);
        }

        /// <summary>按用户指定完整文件路径导出单个汇总 HTML 计算书（不生成 MD）。</summary>
        public static string ExportBatchHtmlToFile(
            string projectTitle,
            IList<ConnectionDesignInput> inputs,
            string htmlFilePath)
        {
            if (inputs == null || inputs.Count == 0)
                throw new ArgumentException("节点输入列表不能为空。", nameof(inputs));
            if (string.IsNullOrWhiteSpace(htmlFilePath))
                throw new ArgumentException("HTML 保存路径不能为空。", nameof(htmlFilePath));

            string dir = Path.GetDirectoryName(htmlFilePath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            var batchItems = new List<(ConnectionDesignInput Input, ConnectionCalculationResult Calc, ConnectionReviewResult Review)>();
            foreach (var input in inputs)
            {
                var calc = ConnectionCalculationService.Calculate(input);
                var review = ConnectionReviewService.Review(input, calc);
                batchItems.Add((input, calc, review));
            }

            string batchHtml = ConnectionReportService.GenerateBatchHtmlReport(projectTitle, batchItems);
            File.WriteAllText(htmlFilePath, batchHtml, new UTF8Encoding(true));
            return htmlFilePath;
        }

        private static string SanitizeFileName(string name)
        {
            foreach (char c in Path.GetInvalidFileNameChars())
                name = name.Replace(c, '_');
            return string.IsNullOrWhiteSpace(name) ? "JD-01" : name.Trim();
        }
    }
}

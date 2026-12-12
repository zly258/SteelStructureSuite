using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using SteelStructureSuite.Domain.Connection;
using SteelStructureSuite.Services.Drawing;

namespace SteelStructureSuite.Services.Connection
{
    /// <summary>单节点深化全流程输出结果（计算 + 复核 + 详图数据 + 报告）</summary>
    public sealed class ConnectionDetailingPackage
    {
        public ConnectionDesignInput Input { get; set; }
        public ConnectionCalculationResult Calculation { get; set; }
        public ConnectionReviewResult Review { get; set; }
        public ConnectionDrawingSheet DrawingSheet { get; set; }
        public string DxfContent { get; set; } = string.Empty;
        /// <summary>Legacy 内部 Markdown 文本，仅用于兼容旧调用；用户入口统一输出 HTML 与原生 DWG 详图。</summary>
        public string MarkdownReport { get; set; } = string.Empty;
        public string HtmlReport { get; set; } = string.Empty;
    }

    /// <summary>
    /// 节点深化一体化流水线：一键串联力学计算、规范复核、二维详图与计算书报告生成。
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

    }
}

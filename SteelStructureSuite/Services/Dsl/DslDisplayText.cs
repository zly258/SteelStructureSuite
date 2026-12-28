using System;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using SteelStructureSuite.Domain.Connection;

namespace SteelStructureSuite.Services.Dsl
{
    /// <summary>Concise interactive feedback; full validation remains available separately.</summary>
    public static class DslDisplayText
    {
        public static string OneLine(string text)
        {
            string line = Regex.Replace(text ?? string.Empty, @"\s+", " ").Trim();
            return line.Length <= 220 ? line : line.Substring(0, 219) + "…";
        }

        public static string FailureSummary(DslValidationReport report, bool geometryOnly)
        {
            string prefix = geometryOnly ? "几何预检未通过" : "工程门禁未通过";
            var diagnostic = report.Diagnostics.FirstOrDefault(d => d.Severity == CheckSeverity.Fail);
            if (diagnostic != null)
            {
                string where = string.IsNullOrWhiteSpace(diagnostic.NodeId) ? diagnostic.Path : diagnostic.NodeId;
                return OneLine($"{prefix}（{diagnostic.Code}）：{where} {diagnostic.Message} {diagnostic.Suggestion}");
            }
            foreach (var node in report.NodeResults)
            {
                var finding = node.Findings.FirstOrDefault(f => f.Severity == CheckSeverity.Fail);
                if (finding == null) continue;
                return OneLine($"{prefix}：{node.NodeId} {finding.Title}；{finding.ActualValue}（要求：{finding.RequiredValue}）{finding.Recommendation}");
            }
            return prefix + "；请运行专门预检查看详情。";
        }

        public static bool HasActionableWarning(DslValidationReport report) =>
            report.Diagnostics.Any(d => d.Severity != CheckSeverity.Pass && d.Code != "DSL-GEOM-NOT-EVALUATED") ||
            report.NodeResults.Any(n => n.Findings.Any(f => f.Severity != CheckSeverity.Pass));

        public static string ValidationDetails(string filePath, DslValidationReport report, ModelingExecutionPlan plan)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"[SteelStructureSuite] DSL 文件：{filePath}");
            sb.AppendLine($"  策略模式：{report.PolicyMode} | 工程门禁可执行：{(report.CanExecute ? "是" : "否")} | 几何入口可执行：{(report.CanExecuteGeometry ? "是" : "否")} | 工程审查：{report.EngineeringReviewStatus} | Pass={report.PassCount}, Warning={report.WarningCount}, Fail={report.FailCount} | IR 指令数={(plan?.Operations.Count ?? 0)}");
            foreach (var d in report.Diagnostics)
                sb.AppendLine($"  [{d.Severity}] {d.Code} ({d.Path}): {d.Message} {d.Suggestion}");
            foreach (var node in report.NodeResults)
            {
                var findings = node.Findings.Where(f => f.Severity != CheckSeverity.Pass).ToList();
                if (findings.Count == 0) continue;
                sb.AppendLine($"  节点 {node.NodeId}（{node.TypeName}）状态={node.Status}：");
                foreach (var f in findings)
                    sb.AppendLine($"    - [{f.Severity}] {f.FindingId} {f.Title}：{f.ActualValue}（要求：{f.RequiredValue}）{f.Recommendation}");
            }
            return sb.ToString();
        }

        public static string ExecutionSummary(DslExecutionResult result, string action, bool geometryOnly)
        {
            if (result.Success)
                return $"{action}完成（{result.CreatedEntityCount} 个图元；{(geometryOnly ? "未经工程校核" : "已执行工程门禁")}）。";
            string rollback = result.RolledBack ? "已回滚" : "回滚异常";
            string cause = string.IsNullOrWhiteSpace(result.ErrorMessage) ? "请检查操作 " + result.FailedOpId + "，详见诊断日志。" : OneLine(result.ErrorMessage);
            return $"{action}失败（{rollback}）：{cause}";
        }
    }
}

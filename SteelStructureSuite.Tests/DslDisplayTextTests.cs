using System;
using SteelStructureSuite.Domain.Connection;
using SteelStructureSuite.Domain.Dsl;
using SteelStructureSuite.Services.Dsl;
using Xunit;

namespace SteelStructureSuite.Tests
{
    public class DslDisplayTextTests
    {
        [Fact]
        public void GeometryNoticeDoesNotCreateAnActionableWarning()
        {
            var report = new DslValidationReport();
            report.Diagnostics.Add(new DslDiagnostic
            {
                Code = "DSL-GEOM-NOT-EVALUATED",
                Severity = CheckSeverity.Warning,
                Message = "未计算工程承载力。"
            });
            Assert.False(DslDisplayText.HasActionableWarning(report));
            report.Diagnostics.Add(new DslDiagnostic { Code = "REAL-WARNING", Severity = CheckSeverity.Warning });
            Assert.True(DslDisplayText.HasActionableWarning(report));
        }

        [Fact]
        public void FailureSummaryReturnsFirstActionableDiagnosticNotExpectedGeometryNotice()
        {
            var report = new DslValidationReport();
            report.Diagnostics.Add(new DslDiagnostic { Code = "NOTICE", Severity = CheckSeverity.Warning, Message = "未校核" });
            report.Diagnostics.Add(new DslDiagnostic { Code = "INVALID-SPEC", Severity = CheckSeverity.Fail,
                NodeId = "Post-A", Message = "截面不存在\r\n", Suggestion = "请导入真实截面。" });
            report.Diagnostics.Add(new DslDiagnostic { Code = "SECOND", Severity = CheckSeverity.Fail, Message = "第二条" });
            string summary = DslDisplayText.FailureSummary(report, true);
            Assert.Contains("Post-A", summary);
            Assert.Contains("INVALID-SPEC", summary);
            Assert.Contains("请导入真实截面", summary);
            Assert.DoesNotContain("NOTICE", summary);
            Assert.DoesNotContain("SECOND", summary);
            Assert.DoesNotContain("\n", summary);
            string detail = DslDisplayText.ValidationDetails("case.dsl.json", report, null);
            Assert.Contains("NOTICE", detail);
            Assert.Contains("SECOND", detail);
        }

        [Fact]
        public void EngineeringFailureUsesNodeFindingWhenNoTopLevelDiagnostic()
        {
            var report = new DslValidationReport();
            var node = new DslGateNodeResult { NodeId = "Beam-B" };
            node.Findings.Add(new ReviewFinding { Severity = CheckSeverity.Fail, Title = "承载力", ActualValue = "200", RequiredValue = "<100", Recommendation = "修改截面" });
            report.NodeResults.Add(node);
            Assert.Contains("Beam-B", DslDisplayText.FailureSummary(report, false));
            Assert.Contains("承载力", DslDisplayText.FailureSummary(report, false));
            Assert.Contains("修改截面", DslDisplayText.FailureSummary(report, false));
            Assert.True(DslDisplayText.HasActionableWarning(report));
        }

        [Fact]
        public void ExecutionSummaryPreservesReviewStatusAndRollback()
        {
            var ok = new DslExecutionResult { Success = true, CreatedEntityCount = 17 };
            string success = DslDisplayText.ExecutionSummary(ok, "创建", true);
            Assert.Contains("17", success);
            Assert.Contains("未经工程校核", success);
            Assert.DoesNotContain("\n", success);
            var failure = new DslExecutionResult { Success = false, RolledBack = true, ErrorMessage = "失败\n请修正" };
            Assert.Contains("已回滚", DslDisplayText.ExecutionSummary(failure, "创建", true));
            failure.RolledBack = false;
            Assert.Contains("回滚异常", DslDisplayText.ExecutionSummary(failure, "创建", true));
            Assert.DoesNotContain("\n", DslDisplayText.ExecutionSummary(failure, "创建", true));
        }

        [Fact]
        public void GalleryTooltipPreservesMetadataAndParseError()
        {
            var entry = new DslLibraryEntry { Name = "复杂钢架", Category = "厂房", Description = "图纸尺寸", Source = "用户", Complexity = "复杂", LoadError = "缺参数" };
            entry.Tags.Add("geometry-reference");
            entry.Tags.Add("nominal-interface-review");
            string text = entry.BrowseToolTip;
            Assert.Contains("复杂钢架", text);
            Assert.Contains("厂房", text);
            Assert.Contains("图纸尺寸", text);
            Assert.Contains("用户", text);
            Assert.Contains("接口待复核", text);
            Assert.Contains("缺参数", text);
        }
    }
}

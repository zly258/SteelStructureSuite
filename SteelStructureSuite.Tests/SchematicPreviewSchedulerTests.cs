using System;
using System.Collections.Generic;
using System.Linq;
using SteelStructureSuite.Domain.Dsl;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Services.Dsl;
using Xunit;

namespace SteelStructureSuite.Tests
{
    public sealed class SchematicPreviewSchedulerTests
    {
        [Fact]
        public void RapidFiftyRequests_CoalesceIntoSingleExecutionWithLatestInput()
        {
            long now = 1000;
            var events = new List<SchematicPreviewEvent<string>>();
            using (var scheduler = new SchematicPreviewScheduler<int, string>(debounceMs: 120, clockMs: () => now))
            {
                scheduler.StateChanged += e => events.Add(e);

                for (int i = 1; i <= 50; i++)
                {
                    now += 10; // 每次输入间隔 10ms，远小于 120ms 防抖窗口
                    scheduler.Request(i, "sig-" + i);
                    SchematicPreviewWorkItem<int> premature;
                    Assert.False(scheduler.TryTakeDueWork(out premature));
                }

                Assert.Equal(0, scheduler.ExecutionCount);
                Assert.True(scheduler.HasPending);
                Assert.Equal(now + 120, scheduler.NextDueTimeMs);

                // 防抖窗口未满 1ms 前仍不触发
                now += 119;
                SchematicPreviewWorkItem<int> notYet;
                Assert.False(scheduler.TryTakeDueWork(out notYet));

                // 到达防抖到期时间：仅取出最后一次输入 50
                now += 1;
                SchematicPreviewWorkItem<int> work;
                Assert.True(scheduler.TryTakeDueWork(out work));
                Assert.Equal(50, work.Input);
                Assert.Equal("sig-50", work.Signature);
                Assert.Equal(1, scheduler.ExecutionCount);
                Assert.True(scheduler.IsRunning);

                Assert.True(scheduler.CompleteWork(work.Version, "wf-50"));
                Assert.Equal(SchematicPreviewState.Applied, scheduler.State);
                Assert.Equal("wf-50", scheduler.LastAppliedResult);
                Assert.Equal("sig-50", scheduler.LastAppliedSignature);
                Assert.Equal(49, scheduler.SupersededCount);
                Assert.Contains(events, e => e.State == SchematicPreviewState.Applied && e.Result == "wf-50");
            }
        }

        [Fact]
        public void IdenticalSignature_IsDeduplicatedAcrossPendingRunningAndApplied()
        {
            long now = 0;
            using (var scheduler = new SchematicPreviewScheduler<string, string>(debounceMs: 100, clockMs: () => now))
            {
                long v1 = scheduler.Request("a", "same-sig");
                long v2 = scheduler.Request("a", "same-sig");
                Assert.Equal(v1, v2);
                Assert.Equal(1, scheduler.DedupSkipCount);

                now = 100;
                SchematicPreviewWorkItem<string> work;
                Assert.True(scheduler.TryTakeDueWork(out work));

                // 运行中再次收到相同签名：去重跳过
                long v3 = scheduler.Request("a", "same-sig");
                Assert.Equal(work.Version, v3);
                Assert.False(scheduler.HasPending);
                Assert.Equal(2, scheduler.DedupSkipCount);

                Assert.True(scheduler.CompleteWork(work.Version, "result-a"));

                // 已应用后再收到相同签名：去重跳过
                long v4 = scheduler.Request("a", "same-sig");
                Assert.Equal(work.Version, v4);
                Assert.False(scheduler.HasPending);
                Assert.Equal(1, scheduler.ExecutionCount);
                Assert.Equal(3, scheduler.DedupSkipCount);

                // InvalidateSignature 后允许重新构建
                scheduler.InvalidateSignature();
                long v5 = scheduler.Request("a", "same-sig", immediate: true);
                Assert.True(v5 > work.Version);
                Assert.True(scheduler.TryTakeDueWork(out work));
                Assert.Equal(2, scheduler.ExecutionCount);
            }
        }

        [Fact]
        public void InFlightSupersededByNewerRequest_DiscardsStaleResultAndSerializesWorker()
        {
            long now = 0;
            using (var scheduler = new SchematicPreviewScheduler<string, string>(debounceMs: 100, clockMs: () => now))
            {
                scheduler.Request("v1", "sig-1", immediate: true);
                SchematicPreviewWorkItem<string> work1;
                Assert.True(scheduler.TryTakeDueWork(out work1));
                Assert.False(work1.Token.IsCancellationRequested);

                // 运行期间新请求到达：取消旧 token，但单并发队列不允许同时启动 work2
                now = 20;
                long v2 = scheduler.Request("v2", "sig-2");
                Assert.True(work1.Token.IsCancellationRequested);
                Assert.True(scheduler.HasPending);

                now = 200;
                SchematicPreviewWorkItem<string> blocked;
                Assert.False(scheduler.TryTakeDueWork(out blocked));

                // 旧任务迟到完成：必须被丢弃，不得写入 LastAppliedResult
                Assert.False(scheduler.CompleteWork(work1.Version, "stale-1"));
                Assert.False(scheduler.HasAppliedResult);

                // 释放工作槽后立即取出最新任务 work2
                SchematicPreviewWorkItem<string> work2;
                Assert.True(scheduler.TryTakeDueWork(out work2));
                Assert.Equal(v2, work2.Version);
                Assert.Equal("v2", work2.Input);

                Assert.True(scheduler.CompleteWork(work2.Version, "fresh-2"));
                Assert.True(scheduler.HasAppliedResult);
                Assert.Equal("fresh-2", scheduler.LastAppliedResult);
                Assert.Equal("sig-2", scheduler.LastAppliedSignature);
            }
        }

        [Fact]
        public void FailedExecution_PreservesLastSuccessfulResult()
        {
            long now = 0;
            using (var scheduler = new SchematicPreviewScheduler<string, string>(debounceMs: 50, clockMs: () => now))
            {
                scheduler.Request("ok", "sig-ok", immediate: true);
                SchematicPreviewWorkItem<string> w1;
                Assert.True(scheduler.TryTakeDueWork(out w1));
                Assert.True(scheduler.CompleteWork(w1.Version, "good-wireframe"));

                scheduler.Request("bad", "sig-bad", immediate: true);
                SchematicPreviewWorkItem<string> w2;
                Assert.True(scheduler.TryTakeDueWork(out w2));
                Assert.True(scheduler.FailWork(w2.Version, new InvalidOperationException("invalid param")));

                Assert.Equal(SchematicPreviewState.Failed, scheduler.State);
                Assert.True(scheduler.HasAppliedResult);
                Assert.Equal("good-wireframe", scheduler.LastAppliedResult);
                Assert.Equal("sig-ok", scheduler.LastAppliedSignature);
            }
        }

        [Fact]
        public void CancelPending_InvalidatesInFlightWorkWhileKeepingLastApplied()
        {
            long now = 0;
            using (var scheduler = new SchematicPreviewScheduler<string, string>(debounceMs: 50, clockMs: () => now))
            {
                scheduler.Request("ok", "sig-ok", immediate: true);
                SchematicPreviewWorkItem<string> w1;
                Assert.True(scheduler.TryTakeDueWork(out w1));
                Assert.True(scheduler.CompleteWork(w1.Version, "good"));

                scheduler.Request("next", "sig-next", immediate: true);
                SchematicPreviewWorkItem<string> w2;
                Assert.True(scheduler.TryTakeDueWork(out w2));

                scheduler.CancelPending();
                Assert.True(w2.Token.IsCancellationRequested);
                Assert.False(scheduler.CompleteWork(w2.Version, "should-ignore"));
                Assert.Equal("good", scheduler.LastAppliedResult);
            }
        }

        [Fact]
        public void SelectionOverlay_OneHundredHovers_NeverRebuildsGeometryOrRecomputesHlr()
        {
            var plan = new ModelingExecutionPlan();
            plan.Operations.Add(new CreateStructureOp
            {
                SourceNodeId = "col_main",
                BuildSpec = new DslStructureBuildSpec
                {
                    StructureType = ParametricStructureType.SteelColumn,
                    Origin = new DslWorldPoint { X = 0, Y = 0, Z = 0 },
                    Height = 3600,
                    ColumnSection = "HW250x250x9x14"
                }
            });
            plan.Operations.Add(new CreateStructureOp
            {
                SourceNodeId = "beam_top",
                BuildSpec = new DslStructureBuildSpec
                {
                    StructureType = ParametricStructureType.LinearSteelMember,
                    Origin = new DslWorldPoint { X = 0, Y = 0, Z = 3600 },
                    Span = 4800,
                    ColumnSection = "HN300x150x6.5x9"
                }
            });

            var recipe = new AssemblyParameterRecipe
            {
                Parameters = new List<AssemblyParameterDefinition>
                {
                    new AssemblyParameterDefinition { Name = "ColHeight", Label = "柱高", Type = "length", Unit = "mm", DefaultValue = "3600" },
                    new AssemblyParameterDefinition { Name = "BeamSpan", Label = "梁跨", Type = "length", Unit = "mm", DefaultValue = "4800" }
                },
                Bindings = new List<AssemblyParameterBinding>
                {
                    new AssemblyParameterBinding { Parameter = "ColHeight", NodeId = "col_main", Target = "height" },
                    new AssemblyParameterBinding { Parameter = "BeamSpan", NodeId = "beam_top", Target = "span" }
                }
            };
            var values = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                { "ColHeight", "3600" },
                { "BeamSpan", "4800" }
            };

            // 验证 Build 传不同 selectedParameterName 时几何线段与包围盒完全一致
            var wfA = DslSchematicWireframe.Build(plan, recipe, values, "ColHeight");
            var wfB = DslSchematicWireframe.Build(plan, recipe, values, "BeamSpan");
            Assert.Equal(wfA.Segments.Count, wfB.Segments.Count);
            Assert.Equal(wfA.Bounds.Min.X, wfB.Bounds.Min.X, 6);
            Assert.Equal(wfA.Bounds.Max.Z, wfB.Bounds.Max.Z, 6);

            // 后台一次性准备线框（含单线简化 + HLR）
            var prepared = DslSchematicWireframe.BuildPrepared(
                plan, recipe, values, null, "测试门架", null,
                singleLineMode: true, enableHlr: true,
                yawRad: Math.PI * 0.25, pitchRad: Math.PI * 0.196);
            Assert.NotNull(prepared);
            Assert.True(prepared.HlrApplied);
            Assert.Equal(1, prepared.HlrComputeCount);

            var origSegmentsRef = prepared.Segments;
            int origSegCount = prepared.Segments.Count;
            var origHiddenMask = prepared.Segments.Select(s => s.IsHidden).ToArray();

            // 模拟鼠标在属性行上连续悬停/切换选中 100 次
            string[] hoverSeq = new[] { "ColHeight", "BeamSpan", null, "ColHeight" };
            for (int i = 0; i < 100; i++)
            {
                string sel = hoverSeq[i % hoverSeq.Length];
                DslSchematicWireframe.ApplySelectionOverlay(prepared, recipe, values, sel);
                if (sel != null)
                {
                    Assert.NotEmpty(prepared.Callouts);
                    Assert.All(prepared.Callouts, c =>
                    {
                        Assert.Equal(sel, c.ParameterName);
                        Assert.True(c.IsHighlighted);
                    });
                }
                else
                {
                    Assert.NotEmpty(prepared.Callouts);
                    Assert.All(prepared.Callouts, c => Assert.False(c.IsHighlighted));
                }
            }

            // 几何线段引用、数量、HLR 掩码与 HLR 计算次数完全不变
            Assert.Same(origSegmentsRef, prepared.Segments);
            Assert.Equal(origSegCount, prepared.Segments.Count);
            Assert.Equal(origHiddenMask, prepared.Segments.Select(s => s.IsHidden).ToArray());
            Assert.Equal(1, prepared.HlrComputeCount);
        }

        [Fact]
        public void ApplyHlr_ReusesCachedResultForSameCameraAndRecomputesOnViewChange()
        {
            var hall = new SteelStructureParams
            {
                StructureType = ParametricStructureType.PortalHallAssembly,
                Span = 12000,
                Height = 5000,
                Length = 12000,
                BayCount = 2,
                ColumnSection = "HW300x300x10x15",
                BeamSection = "HN400x200x8x13"
            };
            var plan = DslSchematicWireframe.ToExecutionPlan(hall);
            var wf = DslSchematicWireframe.SimplifyToSingleLine(DslSchematicWireframe.Build(plan));

            DslSchematicWireframe.ApplyHlr(wf, Math.PI * 0.25, Math.PI * 0.196);
            Assert.True(wf.HlrApplied);
            Assert.Equal(1, wf.HlrComputeCount);
            var mask1 = wf.Segments.Select(s => s.IsHidden).ToArray();

            // 相同视角重复调用：直接命中缓存，不重复计算
            DslSchematicWireframe.ApplyHlr(wf, Math.PI * 0.25, Math.PI * 0.196);
            Assert.Equal(1, wf.HlrComputeCount);
            Assert.Equal(mask1, wf.Segments.Select(s => s.IsHidden).ToArray());

            // 切换视角后重新计算 HLR
            DslSchematicWireframe.ApplyHlr(wf, Math.PI * 0.65, Math.PI * 0.30);
            Assert.Equal(2, wf.HlrComputeCount);

            // 重置消隐状态后全部线段恢复可见
            DslSchematicWireframe.ResetHlrState(wf);
            Assert.False(wf.HlrApplied);
            Assert.All(wf.Segments, s => Assert.False(s.IsHidden));
        }

        [Fact]
        public void SchematicInputSignature_IsDeterministicAndSensitiveToParameterChanges()
        {
            var m1 = new Dictionary<string, string> { { "B", "200" }, { "A", "100" } };
            var m2 = new Dictionary<string, string> { { "A", "100" }, { "B", "200" } };
            var m3 = new Dictionary<string, string> { { "A", "120" }, { "B", "200" } };

            Assert.Equal(
                SchematicInputSignature.ForParameterMap(m1),
                SchematicInputSignature.ForParameterMap(m2));
            Assert.NotEqual(
                SchematicInputSignature.ForParameterMap(m1),
                SchematicInputSignature.ForParameterMap(m3));

            var p1 = new SteelStructureParams { StructureType = ParametricStructureType.SteelColumn, Height = 3000, BaseType = ColumnBaseType.HingedBasePlate };
            var p2 = p1.Clone();
            Assert.Equal(
                SchematicInputSignature.ForStructureParams(p1),
                SchematicInputSignature.ForStructureParams(p2));

            p2.BasePlateThickness += 4.0;
            Assert.NotEqual(
                SchematicInputSignature.ForStructureParams(p1),
                SchematicInputSignature.ForStructureParams(p2));
        }
    }
}

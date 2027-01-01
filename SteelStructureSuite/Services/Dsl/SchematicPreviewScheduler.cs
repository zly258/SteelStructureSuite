using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading;
using SteelStructureSuite.Domain.Models;

namespace SteelStructureSuite.Services.Dsl
{
    /// <summary>
    /// 参数化示意图异步预览调度状态。
    /// </summary>
    public enum SchematicPreviewState
    {
        Idle,
        Pending,
        Running,
        Applied,
        Failed,
        Superseded,
        Cancelled
    }

    /// <summary>
    /// 调度器状态变更事件载荷（纯逻辑，零 WPF 依赖）。
    /// </summary>
    public sealed class SchematicPreviewEvent<TResult>
    {
        public long Version { get; }
        public string Signature { get; }
        public SchematicPreviewState State { get; }
        public TResult Result { get; }
        public Exception Error { get; }
        public bool IsApplied { get; }

        public SchematicPreviewEvent(
            long version,
            string signature,
            SchematicPreviewState state,
            TResult result = default(TResult),
            Exception error = null,
            bool isApplied = false)
        {
            Version = version;
            Signature = signature ?? string.Empty;
            State = state;
            Result = result;
            Error = error;
            IsApplied = isApplied;
        }
    }

    /// <summary>
    /// 已到期、可交给后台单工作队列执行的预览构建任务。
    /// </summary>
    public sealed class SchematicPreviewWorkItem<TInput>
    {
        public long Version { get; }
        public string Signature { get; }
        public TInput Input { get; }
        public CancellationToken Token { get; }

        public SchematicPreviewWorkItem(long version, string signature, TInput input, CancellationToken token)
        {
            Version = version;
            Signature = signature ?? string.Empty;
            Input = input;
            Token = token;
        }
    }

    /// <summary>
    /// 统一参数化示意图预览调度内核（纯 C#、无 WPF/AutoCAD 依赖，双目标兼容 net48 与 net8.0）：
    /// 1. 防抖合并（DebounceMs，可注入单调时钟用于无 Sleep 单元测试）；
    /// 2. 相同输入签名去重（与待执行/执行中/已应用签名一致时跳过）；
    /// 3. 单并发工作队列（同一时刻最多一个 Running 任务，新请求排队覆盖 pending 并取消旧运行）；
    /// 4. Latest-wins 版本门控（过期结果丢弃，错误不覆盖上次成功结果）。
    /// </summary>
    public sealed class SchematicPreviewScheduler<TInput, TResult> : IDisposable
    {
        private readonly object _gate = new object();
        private readonly Func<long> _clockMs;

        private int _debounceMs;
        private long _latestVersion;
        private SchematicPreviewState _state = SchematicPreviewState.Idle;

        private bool _hasPending;
        private long _pendingVersion;
        private string _pendingSignature = string.Empty;
        private TInput _pendingInput;
        private long _pendingDueMs;

        private bool _isRunning;
        private long _runningVersion;
        private string _runningSignature = string.Empty;
        private CancellationTokenSource _runningCts;

        private bool _hasAppliedResult;
        private TResult _lastAppliedResult;
        private string _lastAppliedSignature = string.Empty;

        private int _executionCount;
        private int _supersededCount;
        private int _dedupSkipCount;
        private bool _disposed;

        public event Action<SchematicPreviewEvent<TResult>> StateChanged;

        public SchematicPreviewScheduler(int debounceMs = 120, Func<long> clockMs = null)
        {
            _debounceMs = Math.Max(0, debounceMs);
            _clockMs = clockMs ?? CreateDefaultClock();
        }

        private static Func<long> CreateDefaultClock()
        {
            var sw = Stopwatch.StartNew();
            return () => sw.ElapsedMilliseconds;
        }

        public int DebounceMs
        {
            get { lock (_gate) { return _debounceMs; } }
            set { lock (_gate) { _debounceMs = Math.Max(0, value); } }
        }

        public SchematicPreviewState State
        {
            get { lock (_gate) { return _state; } }
        }

        public long LatestVersion
        {
            get { lock (_gate) { return _latestVersion; } }
        }

        public bool HasPending
        {
            get { lock (_gate) { return _hasPending; } }
        }

        public bool IsRunning
        {
            get { lock (_gate) { return _isRunning; } }
        }

        public bool HasAppliedResult
        {
            get { lock (_gate) { return _hasAppliedResult; } }
        }

        public TResult LastAppliedResult
        {
            get { lock (_gate) { return _lastAppliedResult; } }
        }

        public string LastAppliedSignature
        {
            get { lock (_gate) { return _lastAppliedSignature; } }
        }

        public int ExecutionCount
        {
            get { lock (_gate) { return _executionCount; } }
        }

        public int SupersededCount
        {
            get { lock (_gate) { return _supersededCount; } }
        }

        public int DedupSkipCount
        {
            get { lock (_gate) { return _dedupSkipCount; } }
        }

        /// <summary>
        /// 当前若有待防抖触发的请求且无正在运行的任务，返回其到期时间戳（ms）；否则返回 null。
        /// </summary>
        public long? NextDueTimeMs
        {
            get
            {
                lock (_gate)
                {
                    if (_disposed || _isRunning || !_hasPending) return null;
                    return _pendingDueMs;
                }
            }
        }

        /// <summary>
        /// 返回距离下一次到期触发还需等待的毫秒数；若无待执行项或正在运行返回 null。
        /// </summary>
        public int? GetRemainingDelayMs()
        {
            lock (_gate)
            {
                if (_disposed || _isRunning || !_hasPending) return null;
                long diff = _pendingDueMs - _clockMs();
                if (diff <= 0) return 0;
                return diff > int.MaxValue ? int.MaxValue : (int)diff;
            }
        }

        /// <summary>
        /// 提交一次新的参数预览请求。返回分配的请求版本号；若被去重跳过则返回已有版本号。
        /// </summary>
        public long Request(TInput input, string signature, bool immediate = false)
        {
            string sig = signature ?? string.Empty;
            SchematicPreviewEvent<TResult> supersededEvt = null;
            SchematicPreviewEvent<TResult> pendingEvt = null;
            CancellationTokenSource ctsToCancel = null;
            long resultVersion;

            lock (_gate)
            {
                if (_disposed) return _latestVersion;

                long now = _clockMs();

                if (sig.Length > 0)
                {
                    if (_hasPending && string.Equals(_pendingSignature, sig, StringComparison.Ordinal))
                    {
                        if (immediate && _pendingDueMs > now)
                            _pendingDueMs = now;
                        _dedupSkipCount++;
                        return _pendingVersion;
                    }
                    if (!_hasPending && _isRunning && string.Equals(_runningSignature, sig, StringComparison.Ordinal))
                    {
                        _dedupSkipCount++;
                        return _runningVersion;
                    }
                    if (!_hasPending && !_isRunning && _hasAppliedResult &&
                        string.Equals(_lastAppliedSignature, sig, StringComparison.Ordinal))
                    {
                        _dedupSkipCount++;
                        return _latestVersion;
                    }
                }

                if (_hasPending)
                {
                    _supersededCount++;
                    supersededEvt = new SchematicPreviewEvent<TResult>(
                        _pendingVersion,
                        _pendingSignature,
                        SchematicPreviewState.Superseded);
                }

                if (_isRunning && _runningCts != null && !_runningCts.IsCancellationRequested)
                {
                    ctsToCancel = _runningCts;
                }

                _latestVersion++;
                _hasPending = true;
                _pendingVersion = _latestVersion;
                _pendingSignature = sig;
                _pendingInput = input;
                _pendingDueMs = immediate ? now : now + _debounceMs;
                _state = SchematicPreviewState.Pending;
                resultVersion = _pendingVersion;

                pendingEvt = new SchematicPreviewEvent<TResult>(
                    _pendingVersion,
                    _pendingSignature,
                    SchematicPreviewState.Pending);
            }

            if (ctsToCancel != null)
            {
                try { ctsToCancel.Cancel(); }
                catch (ObjectDisposedException) { }
            }

            RaiseStateChanged(supersededEvt);
            RaiseStateChanged(pendingEvt);
            return resultVersion;
        }

        /// <summary>
        /// 若无运行中任务且待执行请求已到防抖时间，则取出一个任务并切入 Running 状态。
        /// </summary>
        public bool TryTakeDueWork(out SchematicPreviewWorkItem<TInput> work)
        {
            work = null;
            SchematicPreviewEvent<TResult> runningEvt = null;

            lock (_gate)
            {
                if (_disposed || _isRunning || !_hasPending)
                    return false;

                long now = _clockMs();
                if (now < _pendingDueMs)
                    return false;

                _isRunning = true;
                _runningVersion = _pendingVersion;
                _runningSignature = _pendingSignature;
                _runningCts = new CancellationTokenSource();
                _executionCount++;

                work = new SchematicPreviewWorkItem<TInput>(
                    _pendingVersion,
                    _pendingSignature,
                    _pendingInput,
                    _runningCts.Token);

                _hasPending = false;
                _pendingInput = default(TInput);
                _pendingSignature = string.Empty;
                _state = SchematicPreviewState.Running;

                runningEvt = new SchematicPreviewEvent<TResult>(
                    _runningVersion,
                    _runningSignature,
                    SchematicPreviewState.Running);
            }

            RaiseStateChanged(runningEvt);
            return true;
        }

        /// <summary>
        /// 上报后台任务成功完成。仅当 version 为最新且未释放时返回 true 并更新 LastAppliedResult。
        /// </summary>
        public bool CompleteWork(long version, TResult result)
        {
            SchematicPreviewEvent<TResult> evt = null;
            bool applied = false;

            lock (_gate)
            {
                string completedSig = string.Empty;
                if (_isRunning && _runningVersion == version)
                {
                    completedSig = _runningSignature;
                    ReleaseRunningCtsLocked();
                    _isRunning = false;
                }

                if (_disposed)
                {
                    evt = new SchematicPreviewEvent<TResult>(version, completedSig, SchematicPreviewState.Cancelled);
                    applied = false;
                }
                else if (version != _latestVersion)
                {
                    _supersededCount++;
                    _state = _hasPending ? SchematicPreviewState.Pending : _state;
                    evt = new SchematicPreviewEvent<TResult>(version, completedSig, SchematicPreviewState.Superseded);
                    applied = false;
                }
                else
                {
                    _hasAppliedResult = true;
                    _lastAppliedResult = result;
                    _lastAppliedSignature = completedSig;
                    _state = SchematicPreviewState.Applied;
                    evt = new SchematicPreviewEvent<TResult>(
                        version,
                        completedSig,
                        SchematicPreviewState.Applied,
                        result: result,
                        isApplied: true);
                    applied = true;
                }
            }

            RaiseStateChanged(evt);
            return applied;
        }

        /// <summary>
        /// 上报后台任务失败。失败绝不覆盖 LastAppliedResult / LastAppliedSignature；
        /// 仅当 version 为最新且未释放时返回 true 以便界面展示错误提示。
        /// </summary>
        public bool FailWork(long version, Exception error)
        {
            SchematicPreviewEvent<TResult> evt = null;
            bool isLatestFailure = false;

            lock (_gate)
            {
                string failedSig = string.Empty;
                if (_isRunning && _runningVersion == version)
                {
                    failedSig = _runningSignature;
                    ReleaseRunningCtsLocked();
                    _isRunning = false;
                }

                if (_disposed)
                {
                    evt = new SchematicPreviewEvent<TResult>(version, failedSig, SchematicPreviewState.Cancelled, error: error);
                    isLatestFailure = false;
                }
                else if (version != _latestVersion)
                {
                    _supersededCount++;
                    _state = _hasPending ? SchematicPreviewState.Pending : _state;
                    evt = new SchematicPreviewEvent<TResult>(version, failedSig, SchematicPreviewState.Superseded, error: error);
                    isLatestFailure = false;
                }
                else
                {
                    _state = SchematicPreviewState.Failed;
                    evt = new SchematicPreviewEvent<TResult>(
                        version,
                        failedSig,
                        SchematicPreviewState.Failed,
                        result: _hasAppliedResult ? _lastAppliedResult : default(TResult),
                        error: error,
                        isApplied: false);
                    isLatestFailure = true;
                }
            }

            RaiseStateChanged(evt);
            return isLatestFailure;
        }

        /// <summary>
        /// 取消当前待执行及运行中的请求（使正在执行的旧请求结果失效，但保留上次已应用的成功结果）。
        /// </summary>
        public void CancelPending()
        {
            CancellationTokenSource ctsToCancel = null;
            SchematicPreviewEvent<TResult> evt = null;

            lock (_gate)
            {
                if (_disposed) return;

                bool hadWork = _hasPending || _isRunning;
                long cancelledVer = _hasPending ? _pendingVersion : _runningVersion;
                string cancelledSig = _hasPending ? _pendingSignature : _runningSignature;

                _hasPending = false;
                _pendingInput = default(TInput);
                _pendingSignature = string.Empty;

                if (_isRunning && _runningCts != null && !_runningCts.IsCancellationRequested)
                {
                    ctsToCancel = _runningCts;
                }

                if (hadWork)
                {
                    _latestVersion++;
                    _state = SchematicPreviewState.Cancelled;
                    evt = new SchematicPreviewEvent<TResult>(cancelledVer, cancelledSig, SchematicPreviewState.Cancelled);
                }
            }

            if (ctsToCancel != null)
            {
                try { ctsToCancel.Cancel(); }
                catch (ObjectDisposedException) { }
            }

            RaiseStateChanged(evt);
        }

        /// <summary>
        /// 清除已应用签名缓存，使下一次同参数请求仍强制重新计算（不影响 LastAppliedResult）。
        /// </summary>
        public void InvalidateSignature()
        {
            lock (_gate)
            {
                _lastAppliedSignature = string.Empty;
            }
        }

        public void Dispose()
        {
            CancellationTokenSource ctsToCancel = null;
            lock (_gate)
            {
                if (_disposed) return;
                _disposed = true;
                _hasPending = false;
                _pendingInput = default(TInput);
                _pendingSignature = string.Empty;
                _latestVersion++;
                if (_runningCts != null)
                {
                    ctsToCancel = _runningCts;
                    _runningCts = null;
                }
                _state = SchematicPreviewState.Cancelled;
            }

            if (ctsToCancel != null)
            {
                try { ctsToCancel.Cancel(); } catch { }
                try { ctsToCancel.Dispose(); } catch { }
            }
        }

        private void ReleaseRunningCtsLocked()
        {
            if (_runningCts != null)
            {
                try { _runningCts.Dispose(); } catch { }
                _runningCts = null;
            }
        }

        private void RaiseStateChanged(SchematicPreviewEvent<TResult> evt)
        {
            if (evt == null) return;
            var handler = StateChanged;
            if (handler != null) handler(evt);
        }
    }

    /// <summary>
    /// 参数化示意图输入签名生成器（确定性、文化无关，用于去重判断是否需重建几何）。
    /// </summary>
    public static class SchematicInputSignature
    {
        public static string ForParameterMap(
            IReadOnlyDictionary<string, string> values,
            bool singleLineMode = true,
            bool enableHlr = true)
        {
            var sb = new StringBuilder(256);
            sb.Append(singleLineMode ? "SL1|" : "SL0|");
            sb.Append(enableHlr ? "HLR1|" : "HLR0|");
            if (values != null && values.Count > 0)
            {
                var keys = values.Keys.OrderBy(k => k ?? string.Empty, StringComparer.Ordinal).ToList();
                for (int i = 0; i < keys.Count; i++)
                {
                    string k = keys[i];
                    string v = values[k] ?? string.Empty;
                    sb.Append(k).Append('=').Append(v.Trim()).Append(';');
                }
            }
            return sb.ToString();
        }

        public static string ForStructureParams(
            SteelStructureParams p,
            bool showBadge = true,
            bool focusOnColumnBase = false,
            bool singleLineMode = true,
            bool enableHlr = true)
        {
            if (p == null) return "NULL";
            var sb = new StringBuilder(384);
            Append(sb, "T", (int)p.StructureType);
            Append(sb, "B", showBadge ? 1 : 0);
            Append(sb, "FB", focusOnColumnBase ? 1 : 0);
            Append(sb, "SL", singleLineMode ? 1 : 0);
            Append(sb, "HL", enableHlr ? 1 : 0);
            Append(sb, "SP", p.Span);
            Append(sb, "LN", p.Length);
            Append(sb, "HT", p.Height);
            Append(sb, "SH", p.SubHeight);
            Append(sb, "BC", p.BayCount);
            Append(sb, "ROT", p.RotationDeg);
            Append(sb, "DZ", p.EndPointOffsetZ);
            Append(sb, "OZ", p.OriginZ);
            Append(sb, "CS", p.ColumnSection);
            Append(sb, "BS", p.BeamSection);
            Append(sb, "RS", p.BraceSection);
            Append(sb, "SA", (int)p.SectionAlign);
            Append(sb, "SO", (int)p.SectionOrientation);
            Append(sb, "PA", (int)p.PlanAlign);
            Append(sb, "SR", p.SectionRollDeg.HasValue ? p.SectionRollDeg.Value.ToString("R", CultureInfo.InvariantCulture) : "");
            Append(sb, "TD", p.MemberTaperEndDiameterMm.HasValue ? p.MemberTaperEndDiameterMm.Value.ToString("R", CultureInfo.InvariantCulture) : "");
            Append(sb, "CY0", p.StartCutYawDeg);
            Append(sb, "CP0", p.StartCutPitchDeg);
            Append(sb, "CY1", p.EndCutYawDeg);
            Append(sb, "CP1", p.EndCutPitchDeg);
            Append(sb, "MM", p.MemberMachining);
            Append(sb, "BT", (int)p.BaseType);
            Append(sb, "BPT", p.BasePlateThickness);
            Append(sb, "BPM", p.BasePlateMargin);
            Append(sb, "BSH", p.BaseStiffenerHeight);
            Append(sb, "ABD", p.AnchorBoltDia);
            Append(sb, "ABC", p.AnchorBoltCount);
            Append(sb, "PL", p.PedestalLength);
            Append(sb, "PW", p.PedestalWidth);
            Append(sb, "PD", p.PedestalDepth);
            Append(sb, "PSM", (int)p.PlateShapeMode);
            Append(sb, "PO", (int)p.PlateOrientation);
            Append(sb, "PST", (int)p.PlateSurfaceType);
            Append(sb, "PT", p.PlateThickness);
            Append(sb, "PWH", p.PlateWaveHeight);
            Append(sb, "PWL", p.PlateWaveLength);
            Append(sb, "PWNW", p.PlateWeirNotchWidth);
            Append(sb, "PWND", p.PlateWeirNotchDepth);
            Append(sb, "PWNC", p.PlateWeirNotchCount);
            Append(sb, "PBL", p.PlateBottomLength);
            Append(sb, "PBW", p.PlateBottomWidth);
            Append(sb, "PBE", p.PlateBoltEnabled ? 1 : 0);
            Append(sb, "PBD", p.PlateBoltDiameter);
            Append(sb, "PBR", p.PlateBoltRows);
            Append(sb, "PBC", p.PlateBoltColumns);
            Append(sb, "PC", p.PlateContourSerialized);
            Append(sb, "SLM", (int)p.StairLayout);
            Append(sb, "STL", p.StairTurnLeft ? 1 : 0);
            Append(sb, "SWG", p.StairWellGap);
            Append(sb, "SSC", p.SpiralStepCount);
            Append(sb, "STM", p.SpiralTreadMode);
            Append(sb, "STD", p.SpiralTreadDepth);
            Append(sb, "STT", p.SpiralTreadThickness);
            Append(sb, "STLH", p.SpiralTreadLipHeight);
            Append(sb, "SAL", p.SpiralAngleLeg);
            Append(sb, "SAT", p.SpiralAngleThickness);
            Append(sb, "PND", p.PipeNominalDia);
            Append(sb, "PCN", p.PipeCount);
            Append(sb, "PSP", p.PipeSpacing);
            Append(sb, "PCT", (int)p.PipeClamp);
            Append(sb, "SRT", (int)p.SupportRoot);
            Append(sb, "PSTX", p.PipeSpecsText);
            Append(sb, "PSPT", p.PipeSpacingsText);
            Append(sb, "ZA", p.IsZoneAssembly ? 1 : 0);
            Append(sb, "ZBX", p.ZoneBaysXText);
            Append(sb, "ZBY", p.ZoneBaysYText);
            Append(sb, "MAT", p.Material);
            return sb.ToString();
        }

        private static void Append(StringBuilder sb, string key, double value)
        {
            sb.Append(key).Append('=').Append(value.ToString("G15", CultureInfo.InvariantCulture)).Append(';');
        }

        private static void Append(StringBuilder sb, string key, int value)
        {
            sb.Append(key).Append('=').Append(value.ToString(CultureInfo.InvariantCulture)).Append(';');
        }

        private static void Append(StringBuilder sb, string key, string value)
        {
            sb.Append(key).Append('=').Append(value ?? string.Empty).Append(';');
        }
    }
}

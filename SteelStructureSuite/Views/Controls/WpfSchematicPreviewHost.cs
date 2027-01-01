using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;
using SteelStructureSuite.Services.Dsl;

namespace SteelStructureSuite.Views.Controls
{
    /// <summary>
    /// WPF 示意图异步预览薄适配器：
    /// 复用纯逻辑 <see cref="SchematicPreviewScheduler{TInput, TResult}"/>，
    /// 统一管理 DispatcherTimer 防抖、后台单队列构建（串行化保护线框生成）与 Dispatcher 主线程应用，
    /// 供 StructureEditWindow、DslParameterDialog、ColumnBaseEditWindow 共享。
    /// </summary>
    internal sealed class WpfSchematicPreviewHost<TInput, TResult> : IDisposable
    {
        private static readonly object WireframeBuildGate = new object();

        private readonly Dispatcher _dispatcher;
        private readonly SchematicPreviewScheduler<TInput, TResult> _scheduler;
        private readonly Func<TInput, CancellationToken, TResult> _buildFunc;
        private readonly Action<TResult> _onApplied;
        private readonly Action<Exception> _onFailed;
        private readonly DispatcherTimer _debounceTimer;
        private bool _disposed;

        public SchematicPreviewScheduler<TInput, TResult> Scheduler
        {
            get { return _scheduler; }
        }

        public WpfSchematicPreviewHost(
            Dispatcher dispatcher,
            int debounceMs,
            Func<TInput, CancellationToken, TResult> buildFunc,
            Action<TResult> onApplied,
            Action<Exception> onFailed = null)
        {
            _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
            _buildFunc = buildFunc ?? throw new ArgumentNullException(nameof(buildFunc));
            _onApplied = onApplied ?? throw new ArgumentNullException(nameof(onApplied));
            _onFailed = onFailed;

            _scheduler = new SchematicPreviewScheduler<TInput, TResult>(debounceMs);
            _debounceTimer = new DispatcherTimer(DispatcherPriority.Normal, _dispatcher);
            _debounceTimer.Tick += OnDebounceTick;
        }

        /// <summary>
        /// 提交预览请求（自动防抖、去重、单并发排队、latest-wins）。
        /// </summary>
        public long Request(TInput input, string signature, bool immediate = false)
        {
            if (_disposed) return _scheduler.LatestVersion;
            long version = _scheduler.Request(input, signature, immediate);
            Pump();
            return version;
        }

        /// <summary>
        /// 取消尚未应用或正在执行的旧预览请求（保留上次已应用的有效结果）。
        /// </summary>
        public void CancelPending()
        {
            if (_disposed) return;
            _debounceTimer.Stop();
            _scheduler.CancelPending();
        }

        /// <summary>
        /// 清除签名去重缓存，允许下次相同参数强制重算。
        /// </summary>
        public void InvalidateSignature()
        {
            if (_disposed) return;
            _scheduler.InvalidateSignature();
        }

        private void OnDebounceTick(object sender, EventArgs e)
        {
            _debounceTimer.Stop();
            Pump();
        }

        private void Pump()
        {
            if (_disposed || _dispatcher.HasShutdownStarted || _dispatcher.HasShutdownFinished)
                return;

            SchematicPreviewWorkItem<TInput> work;
            if (_scheduler.TryTakeDueWork(out work))
            {
                _debounceTimer.Stop();
                StartWorker(work);
                return;
            }

            int? remaining = _scheduler.GetRemainingDelayMs();
            if (remaining.HasValue)
            {
                _debounceTimer.Stop();
                _debounceTimer.Interval = TimeSpan.FromMilliseconds(Math.Max(15, remaining.Value));
                _debounceTimer.Start();
            }
        }

        private void StartWorker(SchematicPreviewWorkItem<TInput> work)
        {
            Task.Run(() =>
            {
                TResult result = default(TResult);
                Exception failure = null;
                bool cancelled = false;

                try
                {
                    if (work.Token.IsCancellationRequested)
                    {
                        cancelled = true;
                    }
                    else
                    {
                        lock (WireframeBuildGate)
                        {
                            if (work.Token.IsCancellationRequested)
                            {
                                cancelled = true;
                            }
                            else
                            {
                                result = _buildFunc(work.Input, work.Token);
                            }
                        }
                    }
                }
                catch (OperationCanceledException)
                {
                    cancelled = true;
                }
                catch (Exception ex)
                {
                    failure = ex;
                }

                if (_disposed || _dispatcher.HasShutdownStarted || _dispatcher.HasShutdownFinished)
                {
                    _scheduler.FailWork(work.Version, failure ?? new OperationCanceledException());
                    return;
                }

                _dispatcher.BeginInvoke(DispatcherPriority.Normal, new Action(() =>
                {
                    if (_disposed) return;

                    if (cancelled)
                    {
                        _scheduler.FailWork(work.Version, new OperationCanceledException());
                    }
                    else if (failure != null)
                    {
                        if (_scheduler.FailWork(work.Version, failure))
                        {
                            _onFailed?.Invoke(failure);
                        }
                    }
                    else
                    {
                        if (_scheduler.CompleteWork(work.Version, result))
                        {
                            _onApplied(result);
                        }
                    }

                    // 若后台执行期间有更新的请求排队，立即推进下一次防抖或执行
                    Pump();
                }));
            });
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            try { _debounceTimer.Stop(); } catch { }
            _debounceTimer.Tick -= OnDebounceTick;
            _scheduler.Dispose();
        }
    }
}

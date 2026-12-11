using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace JChart
{
    /// <summary>
    ///  合并图表的刷新请求，并在 Unity 主线程提交最新画面。
    /// </summary>
    internal sealed class ChartRefreshScheduler
    {
        /// <summary>每次提交读取的目标频率。</summary>
        private readonly Func<int> _getFrameRate;

        /// <summary>到达刷新时间时调用，用于更新图表画面。</summary>
        private readonly Action _submit;

        /// <summary>可选的全局刷新周期内错峰位置。</summary>
        private readonly double? _phase;

        /// <summary>当前启用周期内的刷新取消来源。</summary>
        private CancellationTokenSource _renderLifetime;

        /// <summary>是否已有一次刷新在等待提交。</summary>
        private bool _renderQueued;

        /// <summary>下一次允许刷新画面的实时秒数。</summary>
        private double _nextRenderAt;

        /// <summary>最近一次提交使用的目标刷新率。</summary>
        private int _scheduledFrameRate;

        /// <summary>
        ///  绑定图表的目标频率和画面提交操作。
        /// </summary>
        /// <param name="getFrameRate">读取当前有效的正整数刷新频率。</param>
        /// <param name="submit">在主线程刷新图表画面。</param>
        /// <param name="phase">相对于全局刷新周期的可选小数偏移。</param>
        internal ChartRefreshScheduler(Func<int> getFrameRate, Action submit, double? phase = null)
        {
            // 每个图表保留自己的调度状态和提交委托。
            _getFrameRate = getFrameRate;
            _submit = submit;
            _phase = phase;
        }

        /// <summary>开启运行时的刷新周期。</summary>
        internal void Enable()
        {
            // 重复启用时共用仍然有效的生命周期。
            if (_renderLifetime != null) return;
            _renderLifetime = new CancellationTokenSource();
            _nextRenderAt = 0d;
            _scheduledFrameRate = 0;
        }

        /// <summary>取消当前启用周期里的待提交刷新。</summary>
        internal void Disable()
        {
            // 旧请求结束后不会消费新周期的刷新标记。
            _renderLifetime?.Cancel();
            _renderLifetime?.Dispose();
            _renderLifetime = null;
            _renderQueued = false;
        }

        /// <summary>请求根据最新数据更新图表画面。</summary>
        internal void Request()
        {
            // 编辑器预览继续同步提交。
            if (!Application.isPlaying)
            {
                _submit();
                return;
            }

            // 同一周期只排一个请求，由它读取最新的图表状态。
            if (_renderLifetime == null || _renderQueued) return;
            _renderQueued = true;
            RunAsync(_renderLifetime.Token).Forget();
        }

        /// <summary>
        ///  等待符合目标帧率的 PreLateUpdate 并刷新同一批数据。
        /// </summary>
        /// <param name="cancellationToken">随启用周期取消的令牌。</param>
        /// <returns>刷新已提交或被取消时完成的任务。</returns>
        private async UniTask RunAsync(CancellationToken cancellationToken)
        {
            // 在绘制阶段读取时钟和最新的 Inspector 刷新率。
            double now;
            int frameRate;
            do
            {
                // 等待 Update 结束，先让本帧的输入进入数据容器。
                if (await UniTask.Yield(PlayerLoopTiming.PreLateUpdate, cancellationToken).SuppressCancellationThrow())
                    return;

                // 错峰模式使用整个 Unity 帧统一的时标，以保持确定的周期位置。
                now = _phase.HasValue ? ChartRuntimeCompatibility.UnscaledFrameTime : ChartRuntimeCompatibility.Realtime;
                frameRate = _getFrameRate();
            } while (frameRate == _scheduledFrameRate && now < _nextRenderAt);

            // 空闲过久或修改刷新率后，从本次提交重新安排时钟。
            double interval = 1d / frameRate;
            if (frameRate != _scheduledFrameRate || now >= _nextRenderAt + interval)
            {
                // 首帧和空闲恢复立即绘制，之后回到当前图表分配到的错峰位置。
                _nextRenderAt = _phase.HasValue
                    ? (Math.Floor(now * frameRate - _phase.Value) + 2d + _phase.Value) * interval
                    : now + interval;
            }
            else
            {
                // 保留稳定周期并等待下一帧实际提交。
                _nextRenderAt += interval;
            }

            // 保留时钟的小数余量，同一帧只消费一次绘制请求。
            _scheduledFrameRate = frameRate;
            _renderQueued = false;

            // 在 Canvas 重建之前刷新全部渲染器。
            _submit();
        }
    }
}

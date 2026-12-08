using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace JH
{
    /// <summary>
    ///  折线图数据类,数据点类型为 Vector2
    /// </summary>
    public class Vector2LineChart : FixedBasicChart<Vector2>, IChartRectProvider
    {
        /// <summary>
        ///  为旧折线图保留原先由渲染器提供的坐标矩形。
        /// </summary>
        /// <returns>旧实例的折线矩形，尚未创建时返回 null。</returns>
        RectTransform IChartRectProvider.GetDefaultChartRect()
        {
            // 旧预制体可能还处于禁用状态，仍能用原有层级解析引用。
            var renderer = this.GetChartComp<Vector2LineRender, Vector2>(true);
            return renderer ? renderer.rectTransform : null;
        }

        /// <summary>
        ///  去重比较器,X值相等即认为是相同点
        /// </summary>
        protected override IEqualityComparer<Vector2> Comparer => Vector2ComparerByX.Comparer;

        /// <summary>
        ///  编辑器和运行时共用的默认图表刷新率。
        /// </summary>
        private const int DefaultRenderFrameRate = 30;

        /// <summary>
        ///  图表每秒提交画面的目标次数。
        /// </summary>
        [SerializeField] [Min(1)]
        private int targetRenderFrameRate = DefaultRenderFrameRate;

        /// <summary>
        ///  当前图表的目标刷新率。
        /// </summary>
        public int TargetRenderFrameRate
        {
            // 旧预制体缺少该字段时，使用默认值。
            get => targetRenderFrameRate > 0 ? targetRenderFrameRate : DefaultRenderFrameRate;

            // 运行时设置保持为正数。
            set => targetRenderFrameRate = Mathf.Max(1, value);
        }

        /// <summary>
        ///  当前启用周期内的刷新取消来源。
        /// </summary>
        private CancellationTokenSource _renderLifetime;

        /// <summary>
        ///  是否已有一次刷新在等待提交。
        /// </summary>
        private bool _renderQueued;

        /// <summary>
        ///  下一次允许刷新画面的实时秒数。
        /// </summary>
        private double _nextRenderAt;

        /// <summary>
        ///  最近一次提交使用的目标刷新率。
        /// </summary>
        private int _scheduledFrameRate;

        /// <summary>
        ///  为一次渲染器刷新提供共享投影的绘图区。
        /// </summary>
        private BoundaryHandler _plotBoundary;

        /// <summary>
        ///  为当前启用周期启用图表刷新。
        /// </summary>
        protected virtual void OnEnable()
        {
            // 编辑器预览使用同步刷新。
            if (!Application.isPlaying) return;

            // 重新启用后的首次刷新尽快显示当前数据。
            _renderLifetime = new CancellationTokenSource();
            _nextRenderAt = 0d;
            _scheduledFrameRate = 0;
            Refresh();
        }

        /// <summary>
        ///  取消当前启用周期中尚未提交的刷新。
        /// </summary>
        protected virtual void OnDisable()
        {
            // 取消旧任务，确保旧周期不能更新重新启用后的图表。
            _renderLifetime?.Cancel();
            _renderLifetime?.Dispose();
            _renderLifetime = null;
            _renderQueued = false;
        }

        /// <summary>
        ///  延迟内置排序的实际计算，同时保持外部处理器的同步调用。
        /// </summary>
        protected override void ProcessData()
        {
            // 依旧按既有优先级处理，便于自定义组件读取最新结果。
            foreach (var processor in Processors)
            {
                // 只延迟两个内置处理器，派生处理器保留自己的 Process 实现。
                var type = processor.GetType();
                if (type == typeof(SortByX) || type == typeof(SortByY))
                    ((BasicSort<Vector2>)processor).Invalidate();
                else
                    processor.Process();
            }
        }

        /// <summary>
        ///  合并绘制请求并在目标刷新时刻提交。
        /// </summary>
        protected override void RefreshRenderers()
        {
            // 编辑器预览仍同步生成网格。
            if (!Application.isPlaying)
            {
                RefreshWithProjection();
                return;
            }

            // 当前周期已经有一项请求时，直接由它读取最新数据。
            if (_renderLifetime == null || _renderQueued) return;

            // 在 Unity 的绘制准备阶段提交图表。
            _renderQueued = true;
            RefreshRenderersAsync(_renderLifetime.Token).Forget();
        }

        /// <summary>
        ///  等待符合目标帧率的 PreLateUpdate 并刷新同一批数据。
        /// </summary>
        /// <param name="cancellationToken">随启用周期取消的令牌。</param>
        /// <returns>刷新已提交或被取消时完成的任务。</returns>
        private async UniTask RefreshRenderersAsync(CancellationToken cancellationToken)
        {
            double now;
            int frameRate;
            do
            {
                // 等待 Update 结束，先让本帧的输入进入数据容器。
                if (await UniTask.Yield(PlayerLoopTiming.PreLateUpdate, cancellationToken).SuppressCancellationThrow())
                    return;

                // 使用实时钟，让 timeScale 和短帧抖动不改变图表目标频率。
                now = Time.realtimeSinceStartupAsDouble;
                frameRate = TargetRenderFrameRate;
            } while (frameRate == _scheduledFrameRate && now < _nextRenderAt);

            // 空闲过久或修改刷新率后，从本次提交重新安排时钟。
            double interval = 1d / frameRate;
            if (frameRate != _scheduledFrameRate || now >= _nextRenderAt + interval)
                _nextRenderAt = now + interval;
            else
                _nextRenderAt += interval;

            // 保留时钟的小数余量，同一帧只消费一次绘制请求。
            _scheduledFrameRate = frameRate;
            _renderQueued = false;

            // 在 Canvas 重建之前刷新全部渲染器。
            RefreshWithProjection();
        }

        /// <summary>
        ///  用一次坐标采样刷新曲线和坐标轴。
        /// </summary>
        private void RefreshWithProjection()
        {
            // 从图表层级解析绘图区，已绑定时避免重复查找。
            if (!_plotBoundary) _plotBoundary = this.GetChartComp<BoundaryHandler, Vector2>(true);

            // 离开渲染器循环后释放当前投影，悬停仍使用折线保存的显示映射。
            using var scope = _plotBoundary ? _plotBoundary.BeginProjectionScope() : default;
            base.RefreshRenderers();
        }
    }
}

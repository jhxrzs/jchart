using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace JH
{
    /// <summary>
    ///  定长笛卡尔图表，负责刷新调度和单次绘制的投影作用域。
    /// </summary>
    /// <typeparam name="TPoint">图表保留的原始数据类型。</typeparam>
    public abstract class CartesianChart<TPoint> : FixedBasicChart<TPoint> where TPoint : struct
    {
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
            // 在绘制阶段读取时钟和最新的 Inspector 刷新率。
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
            if (!_plotBoundary) _plotBoundary = this.FindChartComponent<BoundaryHandler>(true);

            // 在渲染器读取投影以前准备图表数据。
            PreparePlot();

            // 本轮的网格和坐标轴共享投影，离开刷新后释放作用域。
            using var scope = _plotBoundary ? _plotBoundary.BeginProjectionScope() : default;
            base.RefreshRenderers();
        }

        /// <summary>
        ///  为即将开始的刷新准备当前图表需要的数据。
        /// </summary>
        protected virtual void PreparePlot()
        {
        }
    }
}

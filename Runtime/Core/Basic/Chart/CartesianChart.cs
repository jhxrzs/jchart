using UnityEngine;

namespace JChart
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
        ///  当前图表复用的限帧调度器。
        /// </summary>
        private ChartRefreshScheduler _scheduler;

        /// <summary>
        ///  为一次渲染器刷新提供共享投影的绘图区。
        /// </summary>
        private BoundaryHandler _plotBoundary;

        /// <summary>
        ///  获取当前图表的调度器，并保留既有序列化刷新率字段。
        /// </summary>
        private ChartRefreshScheduler Scheduler => _scheduler ?? (_scheduler = new ChartRefreshScheduler(() => TargetRenderFrameRate, RefreshWithProjection));

        /// <summary>
        ///  为当前启用周期启用图表刷新。
        /// </summary>
        protected virtual void OnEnable()
        {
            // 编辑器预览由校验和绘制请求触发。
            if (!Application.isPlaying) return;

            // 重新启用后先按当前图表状态提交一帧。
            Scheduler.Enable();
            Refresh();
        }

        /// <summary>
        ///  取消当前启用周期中尚未提交的刷新。
        /// </summary>
        protected virtual void OnDisable()
        {
            // 调度器负责取消旧请求和清理生命周期。
            _scheduler?.Disable();
        }

        /// <summary>
        ///  合并绘制请求并在目标刷新时刻提交。
        /// </summary>
        protected override void RefreshRenderers()
        {
            // 数据准备与 Canvas 提交仍由当前图表完成。
            Scheduler.Request();
        }

        /// <summary>
        ///  组件重新绑定后清除旧绘图区。
        /// </summary>
        protected override void InvalidateComponents()
        {
            // 基础容器与绘图区在同一轮重新解析所属组件。
            base.InvalidateComponents();
            _plotBoundary = null;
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
            using (var scope = _plotBoundary ? _plotBoundary.BeginProjectionScope() : default)
            {
                // 所有渲染器完成后才释放本轮投影。
                base.RefreshRenderers();
            }
        }

        /// <summary>
        ///  为即将开始的刷新准备当前图表需要的数据。
        /// </summary>
        protected virtual void PreparePlot()
        {
        }
    }
}

using UnityEngine;
using UnityEngine.UI;

namespace JH
{
    /// <summary>将一个系列或坐标轴的布局交给自己的独立 Unity 绘制对象。</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class ChartGeometryGraphic : MaskableGraphic
    {
        /// <summary>当前绘制层拥有的逐图元投影及视图。</summary>
        private ChartElementFrames _frames;

        /// <summary>向此图层写入和读取已提交画面的入口。</summary>
        private ChartElementFrames Frames => _frames ?? (_frames = new ChartElementFrames(this));

        /// <summary>最近提交给实际绘制对象的投影。</summary>
        internal ChartGeometry DisplayedGeometry => Frames.Displayed;

        /// <summary>绑定组合图及系列提供的图元样式与编辑对象。</summary>
        /// <param name="chart">拥有当前 UI 图层的组合图。</param>
        /// <param name="series">提供原始数据和外观的系列，坐标轴层为空。</param>
        internal void Bind(PlotChart chart, ChartSeries series = null)
        {
            // 已经独立使用的绘制层在重新归属时先收回自己的真实图元。
            _frames?.Presenter.Release();
            _frames = new ChartElementFrames(this, chart, series);
        }

        /// <summary>开始写入下一次的投影几何。</summary>
        /// <returns>由该图层复用的几何写入缓冲。</returns>
        public ChartGeometry BeginFrame() => Frames.Begin();

        /// <summary>让该图层内的每个 Unity 图元绘制刚提交的布局。</summary>
        public void CommitFrame()
        {
            // 提交发生在 Canvas 收集顶点之前，图元可以按绘制顺序加入层级。
            Frames.Commit();
        }

        /// <summary>按图元身份查找当前真正绘制它的原生组件。</summary>
        /// <param name="key">这次布局中要寻找的图元。</param>
        /// <returns>对应的原生组件，找不到时返回空值。</returns>
        public Graphic FindElementGraphic(ChartElementKey key) => _frames?.Presenter.Find(key);

        /// <summary>判断单个布局图元是否可以被绘制和选取。</summary>
        /// <param name="key">当前需要核对的图元。</param>
        /// <returns>没有对应覆盖或对象处于启用状态时返回 true。</returns>
        internal bool IsElementEnabled(ChartElementKey key)
        {
            // 业务拾取遵循实际绘制组件的可见状态。
            var graphic = FindElementGraphic(key);
            return !graphic || graphic.isActiveAndEnabled;
        }

        /// <summary>核对数据拾取结果对应的图元可见性。</summary>
        /// <param name="hit">图种计算的原始命中结果。</param>
        /// <param name="point">指针在图层内的位置。</param>
        /// <param name="radius">指针允许的命中距离。</param>
        /// <returns>与活动图元相符或图种未提供独立身份时返回 true。</returns>
        internal bool IsHitVisible(ChartHit hit, Vector2 point, float radius)
        {
            // 原生对象的 enabled 可以在两个数据帧之间变化。
            return _frames == null || _frames.Presenter.IsHitVisible(hit, point, radius);
        }

        /// <summary>同步当前图层为图元提供的默认材质。</summary>
        public override void SetMaterialDirty()
        {
            // 已分配独立材质的图元继续由自身组件控制。
            base.SetMaterialDirty();
            _frames?.Presenter.RefreshDefaultMaterial();
        }

        /// <summary>启用此前已创建的图元容器。</summary>
        protected override void OnEnable()
        {
            // 图层的射线和遮罩先加入 Unity，再恢复成员的显示。
            base.OnEnable();
            _frames?.Presenter.SetVisible(true);
        }

        /// <summary>暂停此层成员的绘制。</summary>
        protected override void OnDisable()
        {
            // 保留各原生组件上由作者设置的启用状态。
            _frames?.Presenter.SetVisible(false);
            base.OnDisable();
        }

        /// <summary>收回所有当前占用的绘制区域。</summary>
        internal void ReleaseElementViews()
        {
            // 编辑场景中的作者对象保留自身材质和样式。
            _frames?.Presenter.Release();
        }

        /// <summary>销毁图层时解除对实际绘制对象的持有。</summary>
        protected override void OnDestroy()
        {
            // 所属场景对象继续由 Unity 管理。
            ReleaseElementViews();
            base.OnDestroy();
        }

        /// <summary>图层在 uGUI 中提供交互和遮罩范围。</summary>
        /// <param name="vertices">由 Unity 提供的图层顶点缓冲。</param>
        protected override void OnPopulateMesh(VertexHelper vertices)
        {
            // 可见图形由每个真实 Image 和 Graphic 的 CanvasRenderer 分别提交。
            vertices.Clear();
        }
    }
}

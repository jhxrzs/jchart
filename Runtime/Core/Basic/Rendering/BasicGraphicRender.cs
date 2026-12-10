#if ODIN_INSPECTOR
using Sirenix.OdinInspector;
#endif
using UnityEngine;
using UnityEngine.UI;

namespace JH
{
    /// <summary>从图表投影更新一组实际可见的 Unity UI 图元。</summary>
    /// <typeparam name="TPoint">渲染器所用的图表数据点类型。</typeparam>
    public abstract class BasicGraphicRender<TPoint> : BasicGraphic<TPoint>, IChartRender
        where TPoint : struct
    {
        /// <summary>该图层用于发布独立图元的统一几何流程。</summary>
        private ChartElementFrames _frames;

        /// <summary>是否需要在 Canvas 收集顶点前提交新布局。</summary>
        private bool _pending;

        /// <summary>渲染准备的优先级，数值较小的先完成布局。</summary>
        [field: SerializeField]
#if ODIN_INSPECTOR
        [field: LabelText("渲染优先级")]
#endif
        public int Priority { get; set; }

        /// <summary>使所属图表的新数据能够更新实际图元。</summary>
        public void Render()
        {
            // 先准备数据和轴值，随后统一提交给 Canvas 的各个可见对象。
            OnUpdateRender();
            SetVerticesDirty();
        }

        /// <summary>取得这一层当前投影使用的实际绘制对象。</summary>
        /// <param name="key">图元的业务身份。</param>
        /// <returns>负责显示图元的 Unity 组件，未发现时返回空值。</returns>
        public Graphic FindElementGraphic(ChartElementKey key) => _frames?.Presenter.Find(key);

        /// <summary>为新的投影读取所需的数据和范围。</summary>
        protected virtual void OnUpdateRender()
        {
        }

        /// <summary>将已准备好的布局逐项写成实际可见的图元。</summary>
        /// <param name="geometry">接受各个图元位置、颜色和形状的几何。</param>
        protected abstract void WriteElements(ChartGeometry geometry);

        /// <summary>在 Unity 收集 UI 顶点前提交可独立控制的图元。</summary>
        private void FlushElements()
        {
            // Canvas 重建中不能再新建其他待登记的真实 Graphic。
            if (!_pending || !isActiveAndEnabled || CanvasUpdateRegistry.IsRebuildingGraphics() ||
                CanvasUpdateRegistry.IsRebuildingLayout()) return;
#if UNITY_EDITOR
            // Project 视图中的资产等到进入实际场景或预制体舞台再生成图元。
            if (!gameObject.scene.IsValid() || UnityEditor.EditorUtility.IsPersistent(this)) return;
#endif

            // 同一绘图区内先完成所有数据读入，再把几何交给各自的实际组件。
            _pending = false;
            if (_frames == null) _frames = new ChartElementFrames(this);
            var geometry = _frames.Begin();
            WriteElements(geometry);
            _frames.Commit();
        }

        /// <summary>登记一次由各图元分别处理的布局刷新。</summary>
        public override void SetVerticesDirty()
        {
            // 在编辑器的校验回调中只排队，避免当场改变层级。
            _pending = true;
            base.SetVerticesDirty();
        }

        /// <summary>把图层材质提供给尚未单独换材质的图元。</summary>
        public override void SetMaterialDirty()
        {
            // 用户可在每个实际图元的绘制组件上单独分配材质。
            base.SetMaterialDirty();
            _frames?.Presenter.RefreshDefaultMaterial();
        }

        /// <summary>使该绘制层重新向 Canvas 发布当前图元。</summary>
        protected override void OnEnable()
        {
            // 先恢复原生 Graphic 的生命周期，再订阅安全的提交时机。
            base.OnEnable();
            Canvas.preWillRenderCanvases += FlushElements;
            _frames?.Presenter.SetVisible(true);
            _pending = true;
        }

        /// <summary>暂停此绘制层而保留各原生对象的独立设置。</summary>
        protected override void OnDisable()
        {
            // 图层组件停用时只暂停所属容器，不改写成员的 enabled。
            Canvas.preWillRenderCanvases -= FlushElements;
            _frames?.Presenter.SetVisible(false);
            base.OnDisable();
        }

        /// <summary>释放当前绘制层持有的几何对象。</summary>
        protected override void OnDestroy()
        {
            // 编辑源保留自身组件，运行时对象由所属图层回收。
            _frames?.Presenter.Release();
            base.OnDestroy();
        }

        /// <summary>使原图表在尺寸变化后重新计算坐标投影。</summary>
        protected override void OnRectTransformDimensionsChange()
        {
            // 几何提交延迟到 Canvas 队列开始之前。
            base.OnRectTransformDimensionsChange();
            SetVerticesDirty();
        }

        /// <summary>提供图层自身的 uGUI 布局和交互范围。</summary>
        /// <param name="vertices">Unity 提供的图层顶点缓冲。</param>
        protected sealed override void OnPopulateMesh(VertexHelper vertices)
        {
            // 可见轮廓由各图元自己的 CanvasRenderer 提交。
            vertices.Clear();
        }
    }
}

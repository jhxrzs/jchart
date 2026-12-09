using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace JH
{
    /// <summary>
    ///  鼠标悬停在折线图上的组件
    /// </summary>
    public class LineChartMouseHover : BasicGraphicRender<Vector2>, IPointerEnterHandler, IPointerExitHandler
#if UNITY_2021_3_OR_NEWER
        , IPointerMoveHandler
#endif
    {
#if !UNITY_2021_3_OR_NEWER
        /// <summary>旧版 uGUI 在悬停期间持续更新的事件对象。</summary>
        private PointerEventData _activePointer;
#endif

        [SerializeField] private float sampleTolerance = 0.02f;
        [SerializeField] [HideInInspector] private Vector2LineRender lineRender;
        [SerializeField] [HideInInspector] private BoundaryHandler boundaryHandler;

        private bool _isEnter;
        private bool _hasSample;
        private Camera _eventCamera;
        private Vector2 _pointerPosition;
        /// <summary>当前图表中实际接收悬停结果的组件。</summary>
        private IMouseHoverSample[] _samples;

        /// <summary>已缓存的悬停组件所属的图表根。</summary>
        private IChartRoot _sampleOwner;

        /// <summary>最近一次发现悬停组件时读取的层级版本。</summary>
        private int _sampleVersion;

        /// <summary>获取由当前图表根拥有的悬停组件。</summary>
        private IMouseHoverSample[] Samples => ResolveSamples(this.FindChartRoot());

        /// <summary>在切换图表或刷新层级后同步悬停组件。</summary>
        /// <param name="owner">当前悬停组件所在的图表。</param>
        /// <returns>已经过滤嵌套图表的直属接收者。</returns>
        private IMouseHoverSample[] ResolveSamples(IChartRoot owner)
        {
            // 静止在同一图表中时复用已经发现的接收者。
            int version = (owner as IChartComponentVersion)?.ComponentVersion ?? 0;
            if (_samples != null && ReferenceEquals(_sampleOwner, owner) && _sampleVersion == version) return _samples;

            // 先收回旧图表仍拥有的可见标记，再给新图保留自己的悬停状态。
            if (_hasSample && _samples != null)
            {
                // 已移动到其他图表或销毁的监听器不接收旧图表通知。
                foreach (var sample in _samples)
                    if (IsOwnedSample(sample, _sampleOwner)) sample.OnHoverStateChanged(false);
            }

            // 层级缓存与当前归属一并替换，下一次取样重新发布悬停状态。
            _hasSample = false;
            _sampleOwner = owner;
            _sampleVersion = version;
            return _samples = owner.FindOwnedChartComponents<IMouseHoverSample>(true);
        }

        /// <summary>确认监听组件仍然存在并由当前图表拥有。</summary>
        /// <param name="sample">先前发现的悬停监听组件。</param>
        /// <param name="owner">发出通知的图表根。</param>
        /// <returns>组件仍属于当前图表时返回 true。</returns>
        private static bool IsOwnedSample(IMouseHoverSample sample, IChartRoot owner)
        {
            // Unity 对象销毁后，接口引用仍可能存在到下一帧。
            return sample is Component component && component &&
                component.FindParentChart() == owner;
        }

        /// <summary>
        ///  按当前显示的折线位置更新悬停读数和交点。
        /// </summary>
        private void LateUpdate()
        {
            // 未进入绘图区时无需解析折线组件。
            if (!_isEnter)
            {
                // 未悬停时不需要搜索图表或监听器。
                if (_hasSample) ShowSample(false);
                return;
            }

#if !UNITY_2021_3_OR_NEWER
            // 旧版事件系统没有移动回调，读取输入模块在同一对象上更新的指针状态。
            if (_activePointer != null) OnPointerMove(_activePointer);
#endif

            // 支持在运行时安装到采用任意原始记录类型的折线图上。
            var owner = this.FindChartRoot();
            lineRender = owner.ResolveOwnedComponent(lineRender);
            boundaryHandler = owner.ResolveOwnedComponent(boundaryHandler);
            var samples = ResolveSamples(owner);

            // 图表重绘可能仍在等待，指针和可见曲线必须使用同一份投影。
            if (!boundaryHandler || !lineRender ||
                !boundaryHandler.TryGetUVByScreenPosition(_pointerPosition, _eventCamera, out var uv,
                    lineRender.DisplayProjection))
            {
                ShowSample(false);
                return;
            }

            // 在显示折线上取样，只有命中时才向各悬停组件发布数据。
            var samplePoint = Sample(uv.x);
            ShowSample(samplePoint.HasValue);
            if (!samplePoint.HasValue) return;

            // 每次通知时确认此前发现的监听器仍然属于本图。
            foreach (var sample in samples)
                if (IsOwnedSample(sample, owner)) sample.OnSample(samplePoint.Value);
        }

        /// <summary>
        ///  在当前显示的折线上查找悬停采样点。
        /// </summary>
        /// <param name="x">指针在绘图区中的归一化 X 坐标。</param>
        /// <returns>折线上的插值点，指针超出采样范围时返回 null。</returns>
        private LineVertexInfo? Sample(float x)
        {
            // 至少有两个可见点时才可以沿折线取样。
            var vertices = lineRender ? lineRender.NoWidthVertexList : null;
            if (vertices == null || vertices.Count < 2) return null;

            // 指针落在线段范围外时，只在容差内返回端点。
            var first = vertices[0];
            var last = vertices[vertices.Count - 1];
            float direction = first.UV.x <= last.UV.x ? 1f : -1f;
            float orderedX = x * direction;
            if (orderedX <= first.UV.x * direction)
                return first.UV.x * direction - orderedX <= sampleTolerance ? first : (LineVertexInfo?)null;
            if (orderedX >= last.UV.x * direction)
                return orderedX - last.UV.x * direction <= sampleTolerance ? last : (LineVertexInfo?)null;

            // 用二分查找定位指针所在的线段。
            int left = 0;
            int right = vertices.Count - 1;
            while (right - left > 1)
            {
                int middle = left + (right - left) / 2;
                if (vertices[middle].UV.x * direction < orderedX) left = middle;
                else right = middle;
            }

            // 用同一个插值系数计算原始数据、局部位置和显示属性。
            var a = vertices[left];
            var b = vertices[right];
            float t = Mathf.InverseLerp(a.UV.x, b.UV.x, x);
            return new LineVertexInfo
            {
                BoundaryHandler = a.BoundaryHandler,
                OriginPoint = Vector2.Lerp(a.OriginPoint, b.OriginPoint, t),
                DisplayUV = Vector2.Lerp(a.UV, b.UV, t),
                DisplayPosition = Vector2.Lerp(a.OSPosition, b.OSPosition, t),
                Color = Color.Lerp(a.Color, b.Color, t),
                LeftDir = a.LeftDir.HasValue && b.LeftDir.HasValue
                    ? Vector2.Lerp(a.LeftDir.Value, b.LeftDir.Value, t)
                    : (Vector2?)null,
                RightDir = a.RightDir.HasValue && b.RightDir.HasValue
                    ? Vector2.Lerp(a.RightDir.Value, b.RightDir.Value, t)
                    : (Vector2?)null
            };
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
        }

        /// <summary>开始跟踪进入绘图区的指针。</summary>
        /// <param name="eventData">事件系统分派的指针状态。</param>
        public void OnPointerEnter(PointerEventData eventData)
        {
            // 指针对象可由同一输入模块持续更新。
            if (eventData == null) return;
#if !UNITY_2021_3_OR_NEWER
            _activePointer = eventData;
#endif

            // 进入时立即保存已经可读的位置。
            _isEnter = true;
            OnPointerMove(eventData);
        }

        /// <summary>保存当前指针对应的屏幕位置和事件相机。</summary>
        /// <param name="eventData">输入模块当前更新的指针状态。</param>
        public void OnPointerMove(PointerEventData eventData)
        {
            // 本帧的采样与同一组坐标和相机匹配。
            _pointerPosition = eventData.position;
            _eventCamera = eventData.enterEventCamera;
        }

        /// <summary>停止采样并隐藏已显示的悬停指示。</summary>
        /// <param name="eventData">离开事件或禁用时传入的空值。</param>
        public void OnPointerExit(PointerEventData eventData)
        {
            // 清理当前输入对象与上次命中。
            _isEnter = false;
            _eventCamera = null;
#if !UNITY_2021_3_OR_NEWER
            _activePointer = null;
#endif
            ShowSample(false);
        }

        protected override void OnDisable()
        {
            OnPointerExit(null);
            base.OnDisable();
        }

        /// <summary>同步各接收者是否应当展示当前折线的悬停标记。</summary>
        /// <param name="visible">是否已有实际可见采样点。</param>
        private void ShowSample(bool visible)
        {
            // 先同步所属图表，再判断状态是否仍和上次相同。
            var samples = Samples;
            if (_hasSample == visible) return;

            // 监听器可能在上次取样后移动或销毁，因此发布时重新确认归属。
            _hasSample = visible;
            foreach (var sample in samples)
                if (IsOwnedSample(sample, _sampleOwner)) sample.OnHoverStateChanged(visible);
        }

#if UNITY_EDITOR
        /// <summary>
        ///  将悬停组件绑定到当前图表的几何与坐标轴。
        /// </summary>
        protected override void OnValidate()
        {
            // 在触发图表刷新前关联当前绘图区，清除旧的接收者缓存。
            color = Color.clear;
            Priority = 1;
            _samples = null;
            var owner = this.FindChartRoot();
            lineRender = owner.ResolveOwnedComponent(lineRender);
            boundaryHandler = owner.ResolveOwnedComponent(boundaryHandler);
            base.OnValidate();
        }
#endif
    }
}

using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace JH
{
    /// <summary>
    ///  鼠标悬停在折线图上的组件
    /// </summary>
    public class LineChartMouseHover : BasicGraphicRender<Vector2>, IPointerEnterHandler, IPointerMoveHandler, IPointerExitHandler
    {
        [SerializeField] private float sampleTolerance = 0.02f;
        [SerializeField] [HideInInspector] private Vector2LineRender lineRender;
        [SerializeField] [HideInInspector] private BoundaryHandler boundaryHandler;

        private bool _isEnter;
        private bool _hasSample;
        private Camera _eventCamera;
        private Vector2 _pointerPosition;
        private IMouseHoverSample[] _samples;

        /// <summary>
        ///  获取所属图表中接收悬停结果的组件。
        /// </summary>
        private IMouseHoverSample[] Samples => _samples ??= this.FindChartRoot() is Component root && root
            ? root.GetComponentsInChildren<IMouseHoverSample>(true)
            : System.Array.Empty<IMouseHoverSample>();

        /// <summary>
        ///  按当前显示的折线位置更新悬停读数和交点。
        /// </summary>
        private void LateUpdate()
        {
            // 未进入绘图区时无需解析折线组件。
            if (!_isEnter)
            {
                ShowSample(false);
                return;
            }

            // 支持在运行时安装到采用任意原始记录类型的折线图上。
            if (!lineRender) lineRender = this.FindChartComponent<Vector2LineRender>(true);
            if (!boundaryHandler) boundaryHandler = this.FindChartComponent<BoundaryHandler>(true);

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

            foreach (var sample in Samples)
                sample.OnSample(samplePoint.Value);
        }

        /// <summary>
        ///  在当前显示的折线上查找悬停采样点。
        /// </summary>
        /// <param name="x">指针在绘图区中的归一化 X 坐标。</param>
        /// <returns>折线上的插值点，指针超出采样范围时返回 null。</returns>
        private LineVertexInfo? Sample(float x)
        {
            // 至少有两个可见点时才可以沿折线取样。
            if (!lineRender || lineRender.NoWidthVertexList is not { Count: >= 2 } vertices) return null;

            // 指针落在线段范围外时，只在容差内返回端点。
            var first = vertices[0];
            if (x <= first.UV.x) return first.UV.x - x <= sampleTolerance ? first : null;

            var last = vertices[^1];
            if (x >= last.UV.x) return x - last.UV.x <= sampleTolerance ? last : null;

            // 用二分查找定位指针所在的线段。
            int left = 0;
            int right = vertices.Count - 1;
            while (right - left > 1)
            {
                int middle = left + (right - left) / 2;
                if (vertices[middle].UV.x < x) left = middle;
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
                    : null,
                RightDir = a.RightDir.HasValue && b.RightDir.HasValue
                    ? Vector2.Lerp(a.RightDir.Value, b.RightDir.Value, t)
                    : null
            };
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (eventData == null) return;

            _isEnter = true;
            OnPointerMove(eventData);
        }

        public void OnPointerMove(PointerEventData eventData)
        {
            _pointerPosition = eventData.position;
            _eventCamera = eventData.enterEventCamera;
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            _isEnter = false;
            _eventCamera = null;
            ShowSample(false);
        }

        protected override void OnDisable()
        {
            OnPointerExit(null);
            base.OnDisable();
        }

        private void ShowSample(bool visible)
        {
            if (_hasSample == visible) return;

            _hasSample = visible;
            foreach (var sample in Samples)
                sample.OnHoverStateChanged(visible);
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
            lineRender = this.FindChartComponent<Vector2LineRender>(true);
            boundaryHandler = this.FindChartComponent<BoundaryHandler>(true);
            base.OnValidate();
        }
#endif
    }
}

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

        private IMouseHoverSample[] Samples => _samples ??= this.GetChartComps<IMouseHoverSample, Vector2>(true);

        private void LateUpdate()
        {
            if (!_isEnter || !boundaryHandler ||
                !boundaryHandler.TryGetUVByScreenPosition(_pointerPosition, _eventCamera, out var uv))
            {
                ShowSample(false);
                return;
            }

            var samplePoint = Sample(uv.x);
            ShowSample(samplePoint.HasValue);
            if (!samplePoint.HasValue) return;

            foreach (var sample in Samples)
                sample.OnSample(samplePoint.Value);
        }

        private LineVertexInfo? Sample(float x)
        {
            if (!lineRender || lineRender.NoWidthVertexList is not { Count: >= 2 } vertices) return null;

            var first = vertices[0];
            if (x <= first.UV.x) return first.UV.x - x <= sampleTolerance ? first : null;

            var last = vertices[^1];
            if (x >= last.UV.x) return x - last.UV.x <= sampleTolerance ? last : null;

            int left = 0;
            int right = vertices.Count - 1;
            while (right - left > 1)
            {
                int middle = left + (right - left) / 2;
                if (vertices[middle].UV.x < x) left = middle;
                else right = middle;
            }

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
        protected override void OnValidate()
        {
            base.OnValidate();
            color = Color.clear;
            Priority = 1;
            _samples = null;
            lineRender = this.GetChartComp<Vector2LineRender, Vector2>(true);
            boundaryHandler = this.GetChartComp<BoundaryHandler, Vector2>();
        }
#endif
    }
}

#if ODIN_INSPECTOR
using Sirenix.OdinInspector;
#endif
using System;
using UnityEngine;

namespace JH
{
    /// <summary>
    ///  处理数值边界的类
    /// </summary>
    public class BoundaryHandler : BasicMono<Vector2>
    {
        #region 数据范围

        /// <summary>
        ///  按照X值排序的处理器
        /// </summary>
        [SerializeField] [HideInInspector] private SortByX sortByX;

        /// <summary>
        ///  按照X值排序的处理器
        /// </summary>
        public SortByX SortByX => sortByX;

        /// <summary>
        ///  按照Y值排序的处理器
        /// </summary>
        [SerializeField] [HideInInspector] private SortByY sortByY;

        /// <summary>
        ///  按照Y值排序的处理器
        /// </summary>
        public SortByY SortByY => sortByY;

        /// <summary>
        ///  原始数据的X范围
        /// </summary>
        private Vector2 XDataRange => SortByX ? new Vector2(SortByX.Min.x, SortByX.Max.x) : Vector2.zero;

        /// <summary>
        ///  原始数据的Y范围
        /// </summary>
        private Vector2 YDataRange => SortByY ? new Vector2(SortByY.Min.y, SortByY.Max.y) : Vector2.zero;

        #endregion

        #region 自定义范围

        /// <summary>
        ///  自定义X轴范围
        /// </summary>
        [SerializeField]
#if ODIN_INSPECTOR
        [LabelText("自定义X轴范围")]
#endif
        private bool customXRange;

        /// <summary>
        ///  自定义的X轴范围
        /// </summary>
#if ODIN_INSPECTOR
        [LabelText("X:最小值,最大值")]
        [ShowIf("customXRange")]
#endif
        [SerializeField]
        private Vector2 xCustomRange;

        /// <summary>
        ///  自定义Y轴范围
        /// </summary>
        [SerializeField]
#if ODIN_INSPECTOR
        [LabelText("自定义Y轴范围")]
#endif
        public bool customYRange;

        /// <summary>
        ///  自定义的Y轴范围
        /// </summary>
        [SerializeField]
#if ODIN_INSPECTOR
        [LabelText("Y:最小值,最大值")]
        [ShowIf("customYRange")]
#endif
        public Vector2 yCustomRange;

        #endregion

        #region 边界偏移量

        /// <summary>
        ///  顶部边界偏移，单位像素
        /// </summary>
        [SerializeField]
#if ODIN_INSPECTOR
        [LabelText("顶部边界偏移")]
        [FoldoutGroup("设置偏移量")]
#endif
        private float top;

        /// <summary>
        ///  底部边界偏移，单位像素
        /// </summary>
        [SerializeField]
#if ODIN_INSPECTOR
        [LabelText("底部边界偏移")]
        [FoldoutGroup("设置偏移量")]
#endif
        private float bottom;

        /// <summary>
        ///  左侧边界偏移，单位像素
        /// </summary>
        [SerializeField]
#if ODIN_INSPECTOR
        [LabelText("左侧边界偏移")]
        [FoldoutGroup("设置偏移量")]
#endif
        private float left;

        /// <summary>
        ///  右侧边界偏移，单位像素
        /// </summary>
        [SerializeField]
#if ODIN_INSPECTOR
        [LabelText("右侧边界偏移")]
        [FoldoutGroup("设置偏移量")]
#endif
        private float right;

        #endregion

        #region Rect宽高

        /// <summary>
        ///  线渲染器
        /// </summary>
        private Vector2LineRender _lineRender;

        /// <summary>
        ///  获取线渲染器组件
        /// </summary>
        private Vector2LineRender LineRender => _lineRender ??= this.GetChartComp<Vector2LineRender, Vector2>(true);

        /// <summary>
        ///  RectTransform的宽度
        /// </summary>
        public float Width => LineRender ? LineRender.rectTransform.rect.width : 0f;

        /// <summary>
        ///  RectTransform的高度
        /// </summary>
        public float Height => LineRender ? LineRender.rectTransform.rect.height : 0f;

        #endregion

        /// <summary>
        ///  获取X轴的范围
        /// </summary>
        public Vector2 XRange => customXRange ? xCustomRange : XDataRange;

        /// <summary>
        ///  获取Y轴的范围
        /// </summary>
        public Vector2 YRange => customYRange ? yCustomRange : YDataRange;


        protected override void OnValidate()
        {
            sortByX = this.GetChart<Vector2>().GetProcessor<SortByX>();
            sortByY = this.GetChart<Vector2>().GetProcessor<SortByY>();
            base.OnValidate();
#if UNITY_EDITOR
            if (xCustomRange == Vector2.zero) xCustomRange = XDataRange;
            if (yCustomRange == Vector2.zero) yCustomRange = YDataRange;
            xRangeCache = XRange;
            yRangeCache = YRange;
#endif
        }

#if UNITY_EDITOR
        private void Update()
        {
            xRangeCache = XRange;
            yRangeCache = YRange;
        }
#endif

        #region 编辑器下用于展示数据的序列化字段

#if UNITY_EDITOR
        /// <summary>
        /// 编辑器下展示X轴范围
        /// </summary>
        [SerializeField]
#if ODIN_INSPECTOR
        [LabelText("X轴范围")]
        [ReadOnly]
#endif
        private Vector2 xRangeCache;

        /// <summary>
        ///  编辑器下展示Y轴范围
        /// </summary>
        [SerializeField]
#if ODIN_INSPECTOR
        [LabelText("Y轴范围")]
        [ReadOnly]
#endif
        private Vector2 yRangeCache;
#endif

        #endregion


        /// <summary>
        ///  传入一个数据点，计算UV坐标
        /// </summary>
        /// <param name="origin">数据点的原始 X、Y 坐标。</param>
        /// <returns>应用坐标轴范围和边距后的图表 UV。</returns>
        public Vector2 GetUVByOriginPoint(Vector2 origin)
        {
            // 单次查询也使用与折线快照相同的计算方式。
            return CaptureProjection().GetUVByOriginPoint(origin);
        }

        /// <summary>
        ///  读取一次绘图区尺寸和轴范围，生成同一帧的坐标映射。
        /// </summary>
        /// <returns>本次刷新使用的映射参数。</returns>
        internal Projection CaptureProjection()
        {
            // 将 Unity 对象读取移出顶点循环。
            var lineRender = LineRender;
            var size = lineRender ? lineRender.rectTransform.rect.size : Vector2.zero;

            // 保存绘图区的起点、有效大小以及当前数据范围。
            var offset = new Vector2(left, bottom);
            var plotSize = new Vector2(Mathf.Max(0f, size.x - left - right), Mathf.Max(0f, size.y - bottom - top));
            return new Projection(size, offset, plotSize, XRange, YRange);
        }

        /// <summary>
        ///  供一帧折线、区域与悬停共用的坐标变换。
        /// </summary>
        internal readonly struct Projection
        {
            /// <summary>
            ///  当前本地绘图矩形的尺寸。
            /// </summary>
            private readonly Vector2 _size;

            /// <summary>
            ///  绘图区相对左下角的偏移。
            /// </summary>
            private readonly Vector2 _offset;

            /// <summary>
            ///  扣除边距后的绘图区尺寸。
            /// </summary>
            private readonly Vector2 _plotSize;

            /// <summary>
            ///  本次刷新使用的 X 轴范围。
            /// </summary>
            private readonly Vector2 _xRange;

            /// <summary>
            ///  本次刷新使用的 Y 轴范围。
            /// </summary>
            private readonly Vector2 _yRange;

            /// <summary>
            ///  创建一次可在整个顶点循环中复用的坐标映射。
            /// </summary>
            /// <param name="size">图表显示尺寸。</param>
            /// <param name="offset">绘图区左下角偏移。</param>
            /// <param name="plotSize">有效绘图区尺寸。</param>
            /// <param name="xRange">X 轴的最小值和最大值。</param>
            /// <param name="yRange">Y 轴的最小值和最大值。</param>
            internal Projection(Vector2 size, Vector2 offset, Vector2 plotSize, Vector2 xRange, Vector2 yRange)
            {
                // 保存数值而不是 Unity 组件引用。
                _size = size;
                _offset = offset;
                _plotSize = plotSize;
                _xRange = xRange;
                _yRange = yRange;
            }

            /// <summary>
            ///  将原数据点转换为图表 UV。
            /// </summary>
            /// <param name="point">需要定位的原数据点。</param>
            /// <returns>数据点在图表内的 UV。</returns>
            internal Vector2 GetUVByOriginPoint(Vector2 point)
            {
                // 将两轴独立归一化，再把坐标映射到带边距的区域。
                var normalized = new Vector2(Normalize(point.x, _xRange), Normalize(point.y, _yRange));
                return GetUVByOsPosition(_offset + Vector2.Scale(normalized, _plotSize));
            }

            /// <summary>
            ///  将局部位置转换为 UV。
            /// </summary>
            /// <param name="position">以左下角为原点的图表局部位置。</param>
            /// <returns>对应当前显示尺寸的 UV。</returns>
            internal Vector2 GetUVByOsPosition(Vector2 position)
            {
                // 空尺寸的图表保留有限坐标。
                return new Vector2(_size.x > 0f ? position.x / _size.x : 0f,
                    _size.y > 0f ? position.y / _size.y : 0f);
            }

            /// <summary>
            ///  从 UV 取得本次刷新下的局部位置。
            /// </summary>
            /// <param name="uv">图表 UV。</param>
            /// <returns>图表里的局部位置。</returns>
            internal Vector2 GetOsPositionByUV(Vector2 uv)
            {
                // 使用同一次采集的宽高。
                return Vector2.Scale(uv, _size);
            }

            /// <summary>
            ///  将轴上的值约束到单位范围。
            /// </summary>
            /// <param name="value">原始数据值。</param>
            /// <param name="range">轴的最小值和最大值。</param>
            /// <returns>约束在单位范围内的值。</returns>
            private static float Normalize(float value, Vector2 range)
            {
                // 恒定数据仍显示在相应轴的中间。
                return range.x == range.y ? 0.5f : Mathf.Clamp01((value - range.x) / (range.y - range.x));
            }
        }

        /// <summary>
        ///  获取UV坐标
        /// </summary>
        public Vector2 GetUVByOsPosition(Vector2 osPosition)
        {
            var width = Width;
            var height = Height;
            return new Vector2(width > 0f ? osPosition.x / width : 0f, height > 0f ? osPosition.y / height : 0f);
        }

        /// <summary>
        ///  获取模型空间位置
        /// </summary>
        public Vector2 GetOSPositionByUV(Vector2 uv)
        {
            return new Vector2(uv.x * Width, uv.y * Height);
        }

        internal Vector3 GetWorldPosition(Vector2 plotPosition)
        {
            var rect = LineRender.rectTransform;
            return rect.TransformPoint(rect.rect.min + plotPosition);
        }

        /// <summary>
        ///  根据屏幕位置获取UV坐标
        /// </summary>
        public Vector2 GetUVByScreenPosition(Vector2 screenPosition)
        {
            var canvas = LineRender ? LineRender.canvas : null;
            var camera = canvas && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            TryGetUVByScreenPosition(screenPosition, camera, out var uv);
            return new Vector2(Mathf.Clamp01(uv.x), Mathf.Clamp01(uv.y));
        }

        internal bool TryGetUVByScreenPosition(Vector2 screenPosition, Camera camera, out Vector2 uv)
        {
            uv = default;
            if (!LineRender) return false;

            var rect = LineRender.rectTransform;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, screenPosition, camera, out var local))
                return false;

            var point = local - rect.rect.min;
            uv = GetUVByOsPosition(point);
            return point.x >= left && point.x <= Width - right && point.y >= bottom && point.y <= Height - top;
        }
    }
}

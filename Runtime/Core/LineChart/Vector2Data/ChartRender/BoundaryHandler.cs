#if ODIN_INSPECTOR
using Sirenix.OdinInspector;
#endif
using System;
using System.Collections.Generic;
using UnityEngine;

namespace JH
{
    /// <summary>
    ///  为尚未显式绑定绘图区的旧图表提供原有坐标基准。
    /// </summary>
    internal interface IChartRectProvider
    {
        /// <summary>
        ///  获取当前图表原先使用的布局矩形。
        /// </summary>
        /// <returns>已有绘图区，尚未创建时返回 null。</returns>
        RectTransform GetDefaultChartRect();
    }

    /// <summary>
    ///  所属图表的绘图区和坐标映射组件。
    /// </summary>
    public class BoundaryHandler : BasicMono<Vector2>, IChartChildComponent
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
        ///  缓存所属图表的 Unity 组件引用。
        /// </summary>
        private Component _owningChartComponent;

        /// <summary>
        ///  当前边界组件所属的图表。
        /// </summary>
        private IChartRoot OwningChart =>
            (_owningChartComponent ? _owningChartComponent : _owningChartComponent = this.FindOwningChart() as Component) as IChartRoot;

        /// <summary>
        ///  获取折线准备层给出的 X 轴范围，旧图表仍可使用已有的范围组件。
        /// </summary>
        protected virtual Vector2 XDataRange => OwningChart is ILinePlotSource line && line.Plot.Points != null
            ? line.Plot.XRange
            : SortByX ? new Vector2(SortByX.Min.x, SortByX.Max.x) : Vector2.zero;

        /// <summary>
        ///  获取折线准备层给出的 Y 轴范围，旧图表仍可使用已有的范围组件。
        /// </summary>
        protected virtual Vector2 YDataRange => OwningChart is ILinePlotSource line && line.Plot.Points != null
            ? line.Plot.YRange
            : SortByY ? new Vector2(SortByY.Min.y, SortByY.Max.y) : Vector2.zero;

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
        ///  四侧边距应用前的坐标基准矩形。
        /// </summary>
        [SerializeField] private RectTransform chartRect;

        /// <summary>
        ///  旧图表在运行时解析出的坐标基准。
        /// </summary>
        private RectTransform _defaultChartRect;

        /// <summary>
        ///  获取或设置图表使用的坐标基准矩形。
        /// </summary>
        public RectTransform ChartRect
        {
            get
            {
                // 显式绑定由预制体或调用方提供，旧实例由所属图表提供原基准。
                if (chartRect) return chartRect;
                if (_defaultChartRect) return _defaultChartRect;
                return _defaultChartRect = OwningChart is IChartRectProvider provider
                    ? provider.GetDefaultChartRect()
                    : transform as RectTransform;
            }

            // 预制体和运行时重绑都通过显式矩形提供坐标基准。
            set => chartRect = value;
        }

        /// <summary>
        ///  当前坐标基准矩形的局部尺寸。
        /// </summary>
        private Vector2 ChartSize
        {
            get
            {
                // 缺少绘图区时使用空尺寸，直到图表完成布局。
                var rect = ChartRect;
                return rect ? rect.rect.size : Vector2.zero;
            }
        }

        /// <summary>
        ///  坐标基准矩形的局部宽度。
        /// </summary>
        public float Width => ChartSize.x;

        /// <summary>
        ///  坐标基准矩形的局部高度。
        /// </summary>
        public float Height => ChartSize.y;

        #endregion

        /// <summary>
        ///  获取X轴的范围
        /// </summary>
        public Vector2 XRange => customXRange ? xCustomRange : XDataRange;

        /// <summary>
        ///  获取Y轴的范围
        /// </summary>
        public Vector2 YRange => customYRange ? yCustomRange : YDataRange;

        /// <summary>如果图表使用类别轴，提供该轴的类别位置。</summary>
        /// <param name="horizontalLine">是否是横向分割线，即 Y 轴。</param>
        /// <returns>类别位置，数值轴返回 null。</returns>
        internal virtual IReadOnlyList<float> GetCategoryTicks(bool horizontalLine) => null;

        /// <summary>获取对应类别的显示文本。</summary>
        /// <param name="value">类别的数值位置。</param>
        /// <returns>自定义文本，默认返回 null。</returns>
        internal virtual string GetCategoryLabel(float value) => null;


        /// <summary>
        ///  清除跟随旧父物体解析的布局与图表引用。
        /// </summary>
        private void OnTransformParentChanged()
        {
            // 显式设置的绘图区引用继续由调用方管理。
            _owningChartComponent = null;
            _defaultChartRect = null;
        }

        /// <summary>
        ///  把编辑器中的范围处理器和布局重新绑定到当前图表。
        /// </summary>
        protected override void OnValidate()
        {
            // 重新定位当前图表，继续为旧组件保存原有处理器引用。
            _owningChartComponent = null;
            var chart = OwningChart as IChart<Vector2>;
            sortByX = chart?.GetProcessor<SortByX>();
            sortByY = chart?.GetProcessor<SortByY>();
            _defaultChartRect = null;
            base.OnValidate();
#if UNITY_EDITOR
            if (xCustomRange == Vector2.zero) xCustomRange = XDataRange;
            if (yCustomRange == Vector2.zero) yCustomRange = YDataRange;
            xRangeCache = XRange;
            yRangeCache = YRange;
#endif
        }

#if UNITY_EDITOR
        /// <summary>同步 Inspector 显示的当前双轴范围。</summary>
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
        ///  图表是否正在执行一次渲染器刷新。
        /// </summary>
        private bool _isRefreshing;

        /// <summary>
        ///  本次刷新已经读取的坐标映射。
        /// </summary>
        private Projection? _refreshProjection;

        /// <summary>
        ///  让一次刷新中的所有渲染器共用首次读取的坐标映射。
        /// </summary>
        /// <returns>离开刷新时恢复前一个状态的作用域。</returns>
        internal ProjectionScope BeginProjectionScope() => new ProjectionScope(this);

        /// <summary>
        ///  读取绘图区尺寸和轴范围，取得当前用于渲染的坐标映射。
        /// </summary>
        /// <returns>本次刷新使用的映射参数，或独立查询时的当前映射。</returns>
        internal Projection CaptureProjection()
        {
            // 刷新期间只由第一个使用坐标的渲染器读取布局和范围。
            if (_refreshProjection.HasValue) return _refreshProjection.Value;

            // 保存绘图区的起点、有效大小以及当前数据范围。
            var size = ChartSize;
            var offset = new Vector2(left, bottom);
            var plotSize = new Vector2(Mathf.Max(0f, size.x - left - right), Mathf.Max(0f, size.y - bottom - top));
            var projection = new Projection(size, offset, plotSize, XRange, YRange);

            // 独立查询使用当前布局，渲染器之间才共享已经准备好的映射。
            if (_isRefreshing) _refreshProjection = projection;
            return projection;
        }

        /// <summary>
        ///  将投影缓存限制在一次渲染器刷新期间。
        /// </summary>
        internal readonly struct ProjectionScope : IDisposable
        {
            /// <summary>
            ///  持有本次投影缓存的绘图区。
            /// </summary>
            private readonly BoundaryHandler _owner;

            /// <summary>
            ///  进入前是否处于另一次刷新中。
            /// </summary>
            private readonly bool _previousRefreshing;

            /// <summary>
            ///  外层刷新已经读取的投影，供同步重入时恢复。
            /// </summary>
            private readonly Projection? _previousProjection;

            /// <summary>
            ///  为当前刷新留出独立的投影缓存。
            /// </summary>
            /// <param name="owner">提供坐标映射的绘图区。</param>
            internal ProjectionScope(BoundaryHandler owner)
            {
                // 保存同步重入时的外层投影，然后开启当前作用域。
                _owner = owner;
                _previousRefreshing = owner._isRefreshing;
                _previousProjection = owner._refreshProjection;
                owner._isRefreshing = true;
                owner._refreshProjection = null;
            }

            /// <summary>
            ///  结束本次刷新并恢复外层查询状态。
            /// </summary>
            public void Dispose()
            {
                // 没有绘图区的图表使用默认作用域。
                if (!_owner) return;

                // 当前映射不会被下一次刷新或刷新之外的独立查询使用。
                _owner._refreshProjection = _previousProjection;
                _owner._isRefreshing = _previousRefreshing;
            }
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
            ///  本次投影采用的 X 轴范围。
            /// </summary>
            internal Vector2 XRange => _xRange;

            /// <summary>
            ///  本次投影采用的 Y 轴范围。
            /// </summary>
            internal Vector2 YRange => _yRange;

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
            ///  将数据点映射到当前绘图区内的局部位置。
            /// </summary>
            /// <param name="point">数据坐标。</param>
            /// <returns>相对于坐标基准矩形左下角的局部位置。</returns>
            internal Vector2 GetOsPositionByOriginPoint(Vector2 point)
            {
                // 用同一份尺寸和范围完成两步换算。
                return GetOsPositionByUV(GetUVByOriginPoint(point));
            }

            /// <summary>直接投影可处于两个 float 轴值之间的横坐标。</summary>
            /// <param name="value">已经位于可见范围内的双精度横坐标。</param>
            /// <returns>图层中的局部横坐标。</returns>
            internal float ProjectPlotX(double value)
            {
                // 时间戳等量级上，先归一化再转回实际 UI 精度。
                double fraction = _xRange.x == _xRange.y
                    ? 0.5d : (value - _xRange.x) / ((double)_xRange.y - _xRange.x);
                return _offset.x + (float)fraction * _plotSize.x;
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
            ///  判断局部位置是否在这次绘制的有效区域内。
            /// </summary>
            /// <param name="position">以图表矩形左下角为原点的局部位置。</param>
            /// <returns>位置位于本次绘制区域内时返回 true。</returns>
            internal bool ContainsPlotPosition(Vector2 position)
            {
                // 用快照中的边距和尺寸判断，防止扩容期间采样到尚未绘制的区域。
                var end = _offset + _plotSize;
                return position.x >= _offset.x && position.x <= end.x &&
                    position.y >= _offset.y && position.y <= end.y;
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
                if (range.x == range.y) return 0.5f;

                // 极宽的有限值范围可能超过单精度，把该区间的归一化改用双精度计算。
                float span = range.y - range.x;
                if (float.IsInfinity(span))
                    return Mathf.Clamp01((float)(((double)value - range.x) / ((double)range.y - range.x)));

                // 常规范围保留现有的单精度投影路径。
                return Mathf.Clamp01((value - range.x) / span);
            }
        }

        /// <summary>
        ///  将图表局部位置换算为 UV。
        /// </summary>
        /// <param name="osPosition">相对于坐标基准矩形左下角的位置。</param>
        /// <returns>相对于完整基准矩形的归一化位置。</returns>
        public Vector2 GetUVByOsPosition(Vector2 osPosition)
        {
            // 一次读取矩形尺寸，用于两个轴的归一化。
            var size = ChartSize;
            return new Vector2(size.x > 0f ? osPosition.x / size.x : 0f, size.y > 0f ? osPosition.y / size.y : 0f);
        }

        /// <summary>
        ///  将图表 UV 换算为局部位置。
        /// </summary>
        /// <param name="uv">相对于完整基准矩形的归一化位置。</param>
        /// <returns>相对于坐标基准矩形左下角的位置。</returns>
        public Vector2 GetOSPositionByUV(Vector2 uv)
        {
            // 两个轴从同一次读取的尺寸恢复为局部位置。
            return Vector2.Scale(uv, ChartSize);
        }

        /// <summary>
        ///  将以图表左下角为基准的位置换算到世界坐标。
        /// </summary>
        /// <param name="plotPosition">来自当前可见网格的局部位置。</param>
        /// <returns>世界坐标，未找到坐标基准时返回零向量。</returns>
        internal Vector3 GetWorldPosition(Vector2 plotPosition)
        {
            // RectTransform 的枢轴决定局部原点，先恢复左下角偏移。
            var rect = ChartRect;
            return rect ? rect.TransformPoint(rect.rect.min + plotPosition) : Vector3.zero;
        }

        /// <summary>
        ///  将屏幕位置换算为图表 UV。
        /// </summary>
        /// <param name="screenPosition">以屏幕像素为单位的位置。</param>
        /// <returns>限制到零至一范围内的坐标，无法投影时返回零向量。</returns>
        public Vector2 GetUVByScreenPosition(Vector2 screenPosition)
        {
            // 从坐标基准所在的 Canvas 选择屏幕坐标转换使用的摄像机。
            var rect = ChartRect;
            var canvas = rect ? rect.GetComponentInParent<Canvas>() : null;
            var camera = canvas && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            TryGetUVByScreenPosition(screenPosition, camera, out var uv);
            return new Vector2(Mathf.Clamp01(uv.x), Mathf.Clamp01(uv.y));
        }

        /// <summary>
        ///  将指针位置换算为当前绘图区或指定显示快照的 UV。
        /// </summary>
        /// <param name="screenPosition">指针在屏幕中的位置。</param>
        /// <param name="camera">用于转换坐标的事件摄像机，叠加模式可以为空。</param>
        /// <param name="uv">转换得到的图表 UV。</param>
        /// <param name="displayProjection">悬停取样需要使用的折线显示快照。</param>
        /// <returns>指针位于当前绘图区及指定快照的绘图区时返回 true。</returns>
        internal bool TryGetUVByScreenPosition(Vector2 screenPosition, Camera camera, out Vector2 uv,
            Projection? displayProjection = null)
        {
            // 有坐标基准并且指针可以投影到图表平面时，才能继续检查绘图区。
            uv = default;
            var rect = ChartRect;
            if (!rect || !RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, screenPosition, camera, out var local))
                return false;

            // 悬停按实际显示的折线换算，其他调用仍使用当前矩形。
            var currentRect = rect.rect;
            var point = local - currentRect.min;
            uv = displayProjection?.GetUVByOsPosition(point) ?? GetUVByOsPosition(point);

            // 保持当前绘图区的命中限制，并排除显示快照尚未覆盖的位置。
            return point.x >= left && point.x <= currentRect.width - right &&
                point.y >= bottom && point.y <= currentRect.height - top &&
                (!displayProjection.HasValue || displayProjection.Value.ContainsPlotPosition(point));
        }
    }
}

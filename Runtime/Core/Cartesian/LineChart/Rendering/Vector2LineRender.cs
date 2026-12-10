#if ODIN_INSPECTOR
using Sirenix.OdinInspector;
#endif
using System.Collections.Generic;
using UnityEngine;

namespace JH
{
    /// <summary>
    ///  将二维轴坐标绘制成折线的组件。
    /// </summary>
    public class Vector2LineRender : BasicGraphicRender<Vector2>
    {
        /// <summary>
        ///  线宽，单位为图表矩形的局部 UI 单位。
        /// </summary>
        [SerializeField]
#if ODIN_INSPECTOR
        [LabelText("线宽")]
#endif
        private float lineWidth = 3f;

        /// <summary>
        ///  此折线使用的绘图区和坐标范围。
        /// </summary>
        [SerializeField] [HideInInspector] private BoundaryHandler boundaryHandler;

        /// <summary>
        ///  当前绑定的边界组件。
        /// </summary>
        private BoundaryHandler BoundaryHandler => boundaryHandler;

        /// <summary>由所有可见顶点共享的当前折线颜色。</summary>
        public override Color color
        {
            // 保留 uGUI 序列化的 Graphic 颜色字段。
            get => base.color;
            set
            {
                // 直接换肤时更新现有快照，网格与悬停仍读同一份顶点。
                if (base.color.Equals(value)) return;
                if (noWidthVertexList != null)
                {
                    // 沿用现有位置及连接方向，只修改已经准备好的颜色。
                    for (int index = 0; index < noWidthVertexList.Count; index++)
                    {
                        // 顶点是值类型，修改后写回同一个槽位。
                        var point = noWidthVertexList[index];
                        point.Color = value;
                        noWidthVertexList[index] = point;
                    }
                }

                // 颜色写回后由 Graphic 安排重建。
                base.color = value;
            }
        }

        /// <summary>
        ///  用于直接读取有序轴值的排序处理器。
        /// </summary>
        private SortByX _sortByX;

        /// <summary>上次使用排序组件时所属的图表。</summary>
        private IChart _sortingChart;

        /// <summary>
        ///  是否全量渲染
        /// </summary>
        [SerializeField]
#if ODIN_INSPECTOR
        [LabelText("全量渲染")]
        [Tooltip("如果开启全量渲染，则不进行降采样，直接渲染所有数据点。")]
#endif
        private bool isFullRendering = false;

        /// <summary>
        ///  降采样的目标数量
        /// </summary>
        [SerializeField]
#if ODIN_INSPECTOR
        [LabelText("降采样目标数量")]
#endif
        private int targetVertexCount = 500;

        /// <summary>
        ///  没有线宽的顶点列表
        /// </summary>
        [SerializeField]
#if ODIN_INSPECTOR
        [ReadOnly]
        [LabelText("没有线宽的顶点列表")]
#endif
        private List<LineVertexInfo> noWidthVertexList;

        /// <summary>
        ///  获取没有线宽的顶点列表
        /// </summary>
        public IReadOnlyList<LineVertexInfo> NoWidthVertexList => noWidthVertexList;

        /// <summary>
        ///  降采样后的数据点列表
        /// </summary>
        private List<Vector2> _sampledPoints;

        /// <summary>
        ///  最近一次刷新中使用的坐标映射。
        /// </summary>
        private BoundaryHandler.Projection _displayProjection;

        /// <summary>
        ///  当前折线顶点和网格共用的坐标映射。
        /// </summary>
        internal BoundaryHandler.Projection DisplayProjection => _displayProjection;

        /// <summary>
        ///  取得本次绘制所需的轴坐标，并按需要降采样。
        /// </summary>
        /// <param name="chart">渲染器当前所属的图表。</param>
        /// <returns>按 X 有序且与当前渲染设置匹配的数据点。</returns>
        private IReadOnlyList<Vector2> GetPointsForDrawing(IChart chart)
        {
            // 优先读取准备好的轴值，需要时直接读取排序组件。
            var origin = (chart as ILinePlotSource)?.Plot.Points ?? GetSortedAxisPoints(chart);
            if (origin == null) return System.Array.Empty<Vector2>();
            if (isFullRendering || targetVertexCount < 3 || origin.Count <= targetVertexCount) return origin;

            // 复用采样缓冲，只保留绘制所需的点。
            if (_sampledPoints is null) _sampledPoints = new List<Vector2>(targetVertexCount);
            LttbUtility.LttbDownSample(origin, targetVertexCount, _sampledPoints);
            return _sampledPoints;
        }

        /// <summary>
        ///  从排序组件读取 X 坐标有序的绘制点。
        /// </summary>
        /// <param name="chart">渲染器当前所属的图表。</param>
        /// <returns>按 X 坐标排序的点，没有可用排序组件时返回 null。</returns>
        private IReadOnlyList<Vector2> GetSortedAxisPoints(IChart chart)
        {
            // 从接受 Vector2 点的图表中查找排序组件。
            if (!_sortByX && chart is IChart<Vector2> vectorChart) _sortByX = vectorChart.GetProcessor<SortByX>();
            return _sortByX ? _sortByX.OrderedData : null;
        }

        /// <summary>
        ///  渲染线条
        /// </summary>
        protected override void OnUpdateRender()
        {
            base.OnUpdateRender();

            // 移到另一个图表后不再保留原图的坐标轴和排序器。
            var owner = this.FindOwningChart();
            if (!ReferenceEquals(_sortingChart, owner)) _sortByX = null;
            _sortingChart = owner;
            boundaryHandler = owner.ResolveChildComponent(boundaryHandler);

            // 使用同一张图表的轴范围和折线数据生成顶点。
            _displayProjection = BoundaryHandler ? BoundaryHandler.CaptureProjection() : default;
            InitNoWidthVertexList(BoundaryHandler ? GetPointsForDrawing(owner) : System.Array.Empty<Vector2>());
        }

        /// <summary>把折线的每一段及其接头写给独立绘制对象。</summary>
        /// <param name="geometry">接收各线段独立投影的缓冲。</param>
        protected override void WriteElements(ChartGeometry geometry)
        {
            // 无效线宽、重合点或没有足够的数据时仍让提交过程清理旧画面。
            int count = noWidthVertexList?.Count ?? 0;
            if (lineWidth <= 0f || count < 2) return;
            float halfWidth = lineWidth * 0.5f;
            var textureSpace = _displayProjection.GetOsPositionByUV(Vector2.one);

            // 一个接头计算一次，线段交界不会因独立绘制而产生缝隙。
            int previous = 0;
            int current = NextDistinct(0);
            if (current >= count) return;
            var from = noWidthVertexList[0].OSPosition;
            var direction = noWidthVertexList[current].OSPosition - from;
            var startJoin = ChartStrokeJoin.Create(Vector2.zero, direction, halfWidth);

            // 同一横坐标的连续记录仍各有一段可独立编辑的线。
            var previousInterval = default(ChartElementKey);
            int occurrence = 0;

            // 一个业务区间对应一个真正绘制线段和接头补面的 Graphic。
            while (current < count)
            {
                // 当前点左右的方向决定它承担的转角轮廓。
                int following = NextDistinct(current);
                var to = noWidthVertexList[current].OSPosition;
                var outgoing = following < count ? noWidthVertexList[following].OSPosition - to : Vector2.zero;
                var endJoin = ChartStrokeJoin.Create(direction, outgoing, halfWidth);
                var start = noWidthVertexList[previous];
                var end = noWidthVertexList[current];

                // 以原始横坐标绑定真实对象，重复的竖直区间按段区分。
                var interval = ChartCartesianElementKeys.Segment(start.OriginPoint.x, end.OriginPoint.x);
                occurrence = interval.Equals(previousInterval) ? occurrence + 1 : 0;
                previousInterval = interval;
                if (occurrence != 0)
                    interval = ChartCartesianElementKeys.Segment(start.OriginPoint.x, end.OriginPoint.x, occurrence);

                // 层级显示原始的横坐标，重复区间补上能区分的序号。
                string name = $"线段 {start.OriginPoint.x:G} → {end.OriginPoint.x:G}";
                if (occurrence != 0) name += $" · {occurrence + 1}";

                // 接头与线身由同一个组件绘制。
                using (geometry.BeginElement(interval, name))
                {
                    // 覆盖临接点的补面归属于入射线段，共用原图的纹理坐标。
                    geometry.AddStrokePiece(from, to, startJoin, endJoin, start.Color, textureSpace);
                    geometry.AddStrokeBevel(to, endJoin, end.Color, textureSpace);
                }

                // 下一段直接使用当前接头的出射边缘。
                previous = current;
                current = following;
                from = to;
                direction = outgoing;
                startJoin = endJoin;
            }
        }

        /// <summary>在投影后找出下一个实际占用可见位置的点。</summary>
        /// <param name="index">当前折线顶点在画面中的索引。</param>
        /// <returns>下一个不同位置的索引，到末尾时返回点数量。</returns>
        private int NextDistinct(int index)
        {
            // 跳过相同屏幕位置的点，避免生成零面积线段或无效接头。
            var position = noWidthVertexList[index].OSPosition;
            int next = index + 1;
            while (next < noWidthVertexList.Count && noWidthVertexList[next].OSPosition.Equals(position)) next++;
            return next;
        }

        /// <summary>
        ///  初始化没有宽度的顶点列表
        /// </summary>
        /// <param name="origin">原始数据点</param>
        private void InitNoWidthVertexList(IReadOnlyList<Vector2> origin)
        {
            // 以实际绘制点数量准备缓冲，并保留上一次分配的容量。
            if (noWidthVertexList is null) noWidthVertexList = new List<LineVertexInfo>(origin.Count);
            noWidthVertexList.Clear();
            if (origin.Count == 0) return;

            // 每次刷新只读取一次 Graphic 颜色。
            var lineColor = color;
            var current = CreateSnapshotVertex(origin[0], lineColor);

            // 沿折线顺序补齐连接方向并保存每个顶点。
            for (int index = 1; index < origin.Count; index++)
            {
                // 两个相邻点共享同一条线段的方向。
                var next = CreateSnapshotVertex(origin[index], lineColor);
                var direction = (next.OSPosition - current.OSPosition).normalized;
                current.RightDir = direction;
                next.LeftDir = -direction;

                // 等右侧方向就绪后再写入，每个顶点只写入一次。
                noWidthVertexList.Add(current);
                current = next;
            }

            // 尾点没有右侧方向，可直接写入快照。
            noWidthVertexList.Add(current);
        }

        /// <summary>
        ///  将单个采样点转换为折线和悬停共用的顶点。
        /// </summary>
        /// <param name="point">采样点的原始坐标。</param>
        /// <param name="lineColor">本次刷新对应的折线颜色。</param>
        /// <returns>保存了本次投影坐标的顶点。</returns>
        private LineVertexInfo CreateSnapshotVertex(Vector2 point, Color lineColor)
        {
            // 由同一份投影得到 UV 和局部坐标。
            var uv = _displayProjection.GetUVByOriginPoint(point);
            return new LineVertexInfo
            {
                BoundaryHandler = BoundaryHandler,
                Color = lineColor,
                OriginPoint = point,
                DisplayUV = uv,
                DisplayPosition = _displayProjection.GetOsPositionByUV(uv)
            };
        }

        /// <summary>
        ///  布局变化时让图表在下一次刷新中使用新尺寸。
        /// </summary>
        protected override void OnRectTransformDimensionsChange()
        {
            // 保留 uGUI 自己的布局失效行为。
            base.OnRectTransformDimensionsChange();

            // 图表没有新数据时也能按新尺寸重绘。
            if (Application.isPlaying && isActiveAndEnabled)
                this.FindOwningChart()?.Refresh();
        }

#if UNITY_EDITOR
        /// <summary>
        ///  在场景布局变化时重新关联数据处理器和绘图区配置。
        /// </summary>
        protected override void OnValidate()
        {
            // 重新查找当前绘图区，并释放排序组件缓存。
            boundaryHandler = this.FindOwningChart().ResolveChildComponent(boundaryHandler);
            _sortByX = null;

            // 以当前宽度和布局更新编辑器预览。
            lineWidth = Mathf.Max(0, lineWidth);
            base.OnValidate();
        }
#endif
    }
}

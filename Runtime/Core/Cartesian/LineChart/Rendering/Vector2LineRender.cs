#if ODIN_INSPECTOR
using Sirenix.OdinInspector;
#endif
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace JH
{
    /// <summary>
    ///  将二维轴坐标绘制成折线的组件。
    /// </summary>
    public class Vector2LineRender : BasicGraphicRender<Vector2>
    {
        /// <summary>识别能够解释折线边缘顶点参数的材质属性。</summary>
        private static readonly int EdgeCoverageProperty = Shader.PropertyToID("_JChartStrokeEdgeCoverage");

        /// <summary>
        ///  线宽，单位为图表矩形的局部 UI 单位。
        /// </summary>
        [SerializeField]
#if ODIN_INSPECTOR
        [LabelText("线宽")]
#endif
        private float lineWidth = 3f;

        /// <summary>
        ///  四边形顶点按折线前进方向排列。
        /// </summary>
        private readonly UIVertex[] _quadCache = new UIVertex[4];

        /// <summary>
        ///  运行时直接提交给 Canvas 的折线网格。
        /// </summary>
        private readonly ChartMesh _lineMesh = new ChartMesh();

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

        /// <summary>
        ///  在 uGUI 重建阶段提交折线网格。
        /// </summary>
        protected override void UpdateGeometry()
        {
            // 派生组件和网格特效继续由 uGUI 调用原有绘制入口。
            int count = noWidthVertexList?.Count ?? 0;
            if (!Application.isPlaying || GetType() != typeof(Vector2LineRender) ||
                count > ChartMesh.MaxPointCount || !_lineMesh.CanSubmit(this))
            {
                // 保留现有 VertexHelper、阴影和描边的处理顺序。
                base.UpdateGeometry();
                return;
            }

            // 与 uGUI 对无效矩形的处理保持一致。
            var rect = rectTransform.rect;
            if (lineWidth <= 0f || count < 2 || rect.width < 0f || rect.height < 0f)
            {
                // 空数据和不可绘制状态清除之前的可见网格。
                _lineMesh.Submit(canvasRenderer, 0, false);
                return;
            }

            // 准备顶点缓冲、半线宽和首段法线。
            _lineMesh.Begin(count);
            bool usesEdgeCoverage = UsesStockEdgeCoverage();
            float halfWidth = lineWidth * 0.5f;
            var normal = GetNormalFromDirection(noWidthVertexList[0].RightDir);

            // 为每个点写入相邻线段共用的一对边缘顶点。
            for (int index = 0; index < count; index++)
            {
                // 端点使用相邻线段的法线，中间点计算连接位置。
                var point = noWidthVertexList[index];
                var nextNormal = index + 1 < count ? GetNormalFromDirection(point.RightDir) : normal;
                var offset = GetJoinOffset(normal, nextNormal, halfWidth);

                // 相邻线段使用同一对顶点和材质坐标。
                var position = point.OSPosition;
                var lower = position - offset;
                var upper = position + offset;
                Color32 vertexColor = point.Color;
                _lineMesh.SetVertex(index * 2, lower, vertexColor, GetStrokeUv(lower, offset, -1f, usesEdgeCoverage));
                _lineMesh.SetVertex(index * 2 + 1, upper, vertexColor, GetStrokeUv(upper, offset, 1f, usesEdgeCoverage));

                // 当前出射方向是下一个点的入射方向。
                normal = nextNormal;
            }

            // 所有顶点完成后，再一次性提交给 Canvas。
            _lineMesh.Submit(canvasRenderer, count, false, usesEdgeCoverage);
        }

        /// <summary>
        ///  将已经归一化的线段方向旋转为垂直方向。
        /// </summary>
        /// <param name="direction">折线向下一个点的方向。</param>
        /// <returns>线段的单位法线。</returns>
        private static Vector2 GetNormalFromDirection(Vector2? direction)
        {
            // 重合的端点沿用零方向。
            var value = direction.GetValueOrDefault();
            return new Vector2(-value.y, value.x);
        }

        /// <summary>
        ///  释放本组件持有的运行时网格。
        /// </summary>
        protected override void OnDestroy()
        {
            // 先移除 Graphic 的 Canvas 注册，再释放资源。
            base.OnDestroy();
            _lineMesh.Destroy();
        }

        /// <summary>
        ///  使用 uGUI 的顶点辅助器构建折线，以支持网格特效。
        /// </summary>
        /// <param name="vh">接收折线四边形的顶点辅助器。</param>
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            // 清除上一轮几何，有至少两个可见点时才构建描边。
            vh.Clear();
            if (lineWidth <= 0f || noWidthVertexList == null || noWidthVertexList.Count < 2) return;

            // 根据首条线段的法线计算起点的两侧顶点。
            float halfWidth = lineWidth * 0.5f;
            var start = noWidthVertexList[0].OSPosition;
            var end = noWidthVertexList[1].OSPosition;
            var normal = GetNormal(end - start);
            var startOffset = normal * halfWidth;
            bool usesEdgeCoverage = GetType() == typeof(Vector2LineRender) && _lineMesh.CanSubmit(this) &&
                UsesStockEdgeCoverage();
            var lower = CreateVertex(start - startOffset, noWidthVertexList[0].Color, startOffset, -1f, usesEdgeCoverage);
            var upper = CreateVertex(start + startOffset, noWidthVertexList[0].Color, startOffset, 1f, usesEdgeCoverage);

            for (int i = 1; i < noWidthVertexList.Count; i++)
            {
                // 由相邻段的法线计算当前连接点。
                var next = i + 1 < noWidthVertexList.Count ? noWidthVertexList[i + 1].OSPosition : end;
                var outgoingNormal = i + 1 < noWidthVertexList.Count ? GetNormal(next - end) : normal;
                var offset = GetJoinOffset(normal, outgoingNormal, halfWidth);

                // 以上一对边缘和当前边缘组成线段四边形。
                _quadCache[0] = lower;
                _quadCache[1] = upper;
                _quadCache[2] = upper = CreateVertex(end + offset, noWidthVertexList[i].Color, offset, 1f, usesEdgeCoverage);
                _quadCache[3] = lower = CreateVertex(end - offset, noWidthVertexList[i].Color, offset, -1f, usesEdgeCoverage);
                vh.AddUIVertexQuad(_quadCache);

                // 将当前出射方向交给下一段使用。
                end = next;
                normal = outgoingNormal;
            }
        }

        /// <summary>
        ///  创建带有图表坐标和颜色的 uGUI 顶点。
        /// </summary>
        /// <param name="position">以图表矩形左下角为原点的局部坐标。</param>
        /// <param name="vertexColor">顶点颜色。</param>
        /// <param name="offset">与中心线相隔一个半线宽的向量。</param>
        /// <param name="side">顶点处于中心线的哪一侧。</param>
        /// <param name="usesEdgeCoverage">当前材质是否接收抗锯齿参数。</param>
        /// <returns>使用当前刷新投影计算 UV 的顶点。</returns>
        private UIVertex CreateVertex(Vector2 position, Color vertexColor, Vector2 offset, float side,
            bool usesEdgeCoverage)
        {
            // 保留 uGUI 默认通道，只填入描边需要的属性。
            var vertex = UIVertex.simpleVert;
            vertex.position = position;
            vertex.color = vertexColor;
            vertex.uv0 = GetStrokeUv(position, offset, side, usesEdgeCoverage);
            return vertex;
        }

        /// <summary>读取当前描边材质是否支持按屏幕像素柔化边缘。</summary>
        /// <returns>材质声明了折线边缘参数时返回 true。</returns>
        private bool UsesStockEdgeCoverage()
        {
            // 由显式属性区分内置描边材质和用户提供的材质。
            var strokeMaterial = material;
            return strokeMaterial && strokeMaterial.HasProperty(EdgeCoverageProperty) && strokeMaterial.shader.isSupported;
        }

        /// <summary>保留材质坐标，并按需要记录描边边缘方向。</summary>
        /// <param name="position">顶点的局部坐标。</param>
        /// <param name="offset">连接点到一侧轮廓的向量。</param>
        /// <param name="side">顶点处于轮廓的正侧或负侧。</param>
        /// <param name="usesEdgeCoverage">当前是否启用折线的覆盖率材质。</param>
        /// <returns>供描边使用的完整 UV0。</returns>
        private Vector4 GetStrokeUv(Vector2 position, Vector2 offset, float side, bool usesEdgeCoverage)
        {
            // 原来的两个坐标仍控制描边效果，自定义材质沿用已有顶点通道。
            var uv = _displayProjection.GetUVByOsPosition(position);
            if (!usesEdgeCoverage || offset == Vector2.zero) return uv;

            // 通过互不重叠的取值范围把正负边缘和法线写入剩余的两个分量。
            var normal = offset.normalized;
            return new Vector4(uv.x, uv.y, normal.x + side * 3f, normal.y);
        }

        /// <summary>
        ///  计算线段方向对应的单位法线。
        /// </summary>
        /// <param name="direction">由线段终点减去起点得到的方向。</param>
        /// <returns>垂直于线段的单位向量，重合点返回零向量。</returns>
        private static Vector2 GetNormal(Vector2 direction)
        {
            // 将方向逆时针旋转 90 度后归一化。
            return new Vector2(-direction.y, direction.x).normalized;
        }

        /// <summary>
        ///  计算折线连接处单侧边缘相对于数据点的偏移。
        /// </summary>
        /// <param name="incoming">入射线段的单位法线。</param>
        /// <param name="outgoing">出射线段的单位法线。</param>
        /// <param name="halfWidth">线宽的一半。</param>
        /// <returns>用于生成描边两侧顶点的局部偏移量。</returns>
        private static Vector2 GetJoinOffset(Vector2 incoming, Vector2 outgoing, float halfWidth)
        {
            // 某侧线段退化为一个点时，沿另一侧的法线偏移。
            if (incoming == Vector2.zero) return outgoing * halfWidth;
            if (outgoing == Vector2.zero) return incoming * halfWidth;

            // 正常拐角使用角平分方向，折返时使用出射法线。
            var bisector = (incoming + outgoing).normalized;
            if (bisector == Vector2.zero) return outgoing * halfWidth;

            // 限制尖角处的延伸，让描边保持在数据点两侧。
            float alignment = Mathf.Max(0.5f, Vector2.Dot(bisector, outgoing));
            return bisector * (halfWidth / alignment);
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

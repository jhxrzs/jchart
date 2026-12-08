#if ODIN_INSPECTOR
using Sirenix.OdinInspector;
#endif
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace JH
{
    /// <summary>
    ///  曲线图表渲染接口
    /// </summary>
    public class Vector2LineRender : BasicGraphicRender<Vector2>
    {
        /// <summary>
        ///  线宽，单位像素
        /// </summary>
        [SerializeField]
#if ODIN_INSPECTOR
        [LabelText("线宽")]
#endif
        private float lineWidth;

        /// <summary>
        ///  四边形顶点按折线前进方向排列。
        /// </summary>
        private readonly UIVertex[] _quadCache = new UIVertex[4];

        /// <summary>
        ///  运行时直接提交给 Canvas 的折线网格。
        /// </summary>
        private readonly ChartMesh _lineMesh = new();

        /// <summary>
        ///  边界处理器
        /// </summary>
        [SerializeField] [HideInInspector] private BoundaryHandler boundaryHandler;

        /// <summary>
        ///  获取边界处理器
        /// </summary>
        private BoundaryHandler BoundaryHandler => boundaryHandler;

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
        private List<Vector2> _downSampleData;

        /// <summary>
        ///  最近一次刷新中使用的坐标映射。
        /// </summary>
        private BoundaryHandler.Projection _projection;
        
        /// <summary>
        ///  获取要渲染的原始数据
        /// </summary>
        private IReadOnlyList<Vector2> GetRenderData()
        {
            // 绘制阶段只请求一次连续排序数据。
            var origin = BoundaryHandler?.SortByX?.OrderedData;
            if (origin == null) return System.Array.Empty<Vector2>();
            if (isFullRendering || targetVertexCount < 3 || origin.Count <= targetVertexCount) return origin;

            _downSampleData ??= new List<Vector2>(targetVertexCount);
            LttbUtility.LttbDownSample(origin, targetVertexCount, _downSampleData);
            return _downSampleData;
        }

        /// <summary>
        ///  渲染线条
        /// </summary>
        protected override void OnUpdateRender()
        {
            base.OnUpdateRender();

            // 获取需要渲染的数据
            var data = GetRenderData();

            // 在转换全部顶点前冻结这次的布局和坐标范围。
            _projection = BoundaryHandler ? BoundaryHandler.CaptureProjection() : default;

            // 转换为与本次显示匹配的折线顶点。
            InitNoWidthVertexList(data);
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

            // 计算每个数据点的两侧顶点，并复用相邻线段的连接点。
            _lineMesh.Begin(count);
            float halfWidth = lineWidth * 0.5f;
            var normal = GetNormalFromDirection(noWidthVertexList[0].RightDir);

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
                _lineMesh.SetVertex(index * 2, lower, vertexColor, _projection.GetUVByOsPosition(lower));
                _lineMesh.SetVertex(index * 2 + 1, upper, vertexColor, _projection.GetUVByOsPosition(upper));

                // 当前出射方向是下一个点的入射方向。
                normal = nextNormal;
            }

            // 所有顶点完成后，再一次性提交给 Canvas。
            _lineMesh.Submit(canvasRenderer, count, false);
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

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (lineWidth <= 0f || noWidthVertexList == null || noWidthVertexList.Count < 2) return;

            float halfWidth = lineWidth * 0.5f;
            var start = noWidthVertexList[0].OSPosition;
            var end = noWidthVertexList[1].OSPosition;
            var normal = GetNormal(end - start);
            var lower = CreateVertex(start - normal * halfWidth, noWidthVertexList[0].Color);
            var upper = CreateVertex(start + normal * halfWidth, noWidthVertexList[0].Color);

            for (int i = 1; i < noWidthVertexList.Count; i++)
            {
                var next = i + 1 < noWidthVertexList.Count ? noWidthVertexList[i + 1].OSPosition : end;
                var outgoingNormal = i + 1 < noWidthVertexList.Count ? GetNormal(next - end) : normal;
                var offset = GetJoinOffset(normal, outgoingNormal, halfWidth);

                _quadCache[0] = lower;
                _quadCache[1] = upper;
                _quadCache[2] = upper = CreateVertex(end + offset, noWidthVertexList[i].Color);
                _quadCache[3] = lower = CreateVertex(end - offset, noWidthVertexList[i].Color);
                vh.AddUIVertexQuad(_quadCache);

                end = next;
                normal = outgoingNormal;
            }
        }

        private UIVertex CreateVertex(Vector2 position, Color vertexColor)
        {
            var vertex = UIVertex.simpleVert;
            vertex.position = position;
            vertex.color = vertexColor;
            vertex.uv0 = _projection.GetUVByOsPosition(position);
            return vertex;
        }

        private static Vector2 GetNormal(Vector2 direction)
        {
            return new Vector2(-direction.y, direction.x).normalized;
        }

        private static Vector2 GetJoinOffset(Vector2 incoming, Vector2 outgoing, float halfWidth)
        {
            if (incoming == Vector2.zero) return outgoing * halfWidth;
            if (outgoing == Vector2.zero) return incoming * halfWidth;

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
            noWidthVertexList ??= new List<LineVertexInfo>(origin.Count);
            noWidthVertexList.Clear();
            if (origin.Count == 0) return;

            // 每次刷新只读取一次 Graphic 颜色。
            var lineColor = color;
            var current = CreateSnapshotVertex(origin[0], lineColor);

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
            var uv = _projection.GetUVByOriginPoint(point);
            return new LineVertexInfo
            {
                BoundaryHandler = BoundaryHandler,
                Color = lineColor,
                OriginPoint = point,
                DisplayUV = uv,
                DisplayPosition = _projection.GetOsPositionByUV(uv)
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
                Chart?.Refresh();
        }

#if UNITY_EDITOR
        protected override void OnValidate()
        {
            boundaryHandler = this.GetChart<Vector2>().GetChartComp<BoundaryHandler, Vector2>();
            lineWidth = Mathf.Max(0, lineWidth);
            base.OnValidate();
        }
#endif
    }
}

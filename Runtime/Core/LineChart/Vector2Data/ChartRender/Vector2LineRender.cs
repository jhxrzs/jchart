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
        ///  获取要渲染的原始数据
        /// </summary>
        private IReadOnlyList<Vector2> GetRenderData()
        {
            var origin = BoundaryHandler?.SortByX?.SortedData;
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

            // 转换为数据点
            InitNoWidthVertexList(data);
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
            vertex.uv0 = BoundaryHandler.GetUVByOsPosition(position);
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
            // 清空之前的数据
            noWidthVertexList ??= new List<LineVertexInfo>(((FixedBasicChart<Vector2>)Chart).MaxSize);
            noWidthVertexList.Clear();

            // 逐个处理原始数据点
            for (int i = 0; i < origin.Count; i++)
            {
                //实例化一个顶点信息
                var vertex = new LineVertexInfo
                {
                    BoundaryHandler = BoundaryHandler,
                    Color = color,
                    OriginPoint = origin[i],
                };

                if (i > 0)
                {
                    // 拿到前一个副本
                    var prev = noWidthVertexList[i - 1];

                    // 修改前一个的右向量
                    prev.RightDir = (vertex.OSPosition - prev.OSPosition).normalized;

                    // 写回List
                    noWidthVertexList[i - 1] = prev;

                    // 计算左向量
                    vertex.LeftDir = (prev.OSPosition - vertex.OSPosition).normalized;
                }
                else
                {
                    vertex.LeftDir = null;
                }

                // 把当前顶点添加到列表中
                noWidthVertexList.Add(vertex);
            }

            // 如果没有数据，直接返回
            if (noWidthVertexList.Count == 0) return;

            // 获取最后一个顶点的副本
            var lastVertex = noWidthVertexList[^1];

            // 设置最后一个顶点的右向量为null
            lastVertex.RightDir = null;

            // 写回最后一个顶点
            noWidthVertexList[^1] = lastVertex;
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

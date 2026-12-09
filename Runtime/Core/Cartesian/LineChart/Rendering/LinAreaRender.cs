using UnityEngine;
using UnityEngine.UI;

namespace JH
{
    /// <summary>
    ///  折线图区域渲染器
    /// </summary>
    public class LinAreaRender : BasicGraphicRender<Vector2>
    {
        /// <summary>
        ///  线渲染器
        /// </summary>
        private Vector2LineRender _lineRender;

        /// <summary>
        ///  运行时直接提交给 Canvas 的填充网格。
        /// </summary>
        private readonly ChartMesh _areaMesh = new ChartMesh();

        /// <summary>
        ///  获取线渲染器
        /// </summary>
        private Vector2LineRender LineRender =>
            _lineRender = this.FindOwningChart().ResolveChildComponent(_lineRender);

        /// <summary>
        ///  在 uGUI 重建阶段提交折线的填充区域。
        /// </summary>
        protected override void UpdateGeometry()
        {
            // 派生组件和网格特效沿用 uGUI 的处理流程。
            var lineRender = LineRender;
            var vertices = lineRender ? lineRender.NoWidthVertexList : null;
            int count = vertices?.Count ?? 0;
            if (!Application.isPlaying || GetType() != typeof(LinAreaRender) ||
                count > ChartMesh.MaxPointCount || !_areaMesh.CanSubmit(this))
            {
                // 保留现有 VertexHelper 和装饰组件入口。
                base.UpdateGeometry();
                return;
            }

            // 无数据或矩形无效时不提交面积。
            var rect = rectTransform.rect;
            if (count < 2 || rect.width < 0f || rect.height < 0f)
            {
                // 清除上一轮提交的填充网格。
                _areaMesh.Submit(canvasRenderer, 0, true);
                return;
            }

            // 与折线共享同一个坐标快照，保留渐变所需的上下 UV。
#if UNITY_2020_1_OR_NEWER
            try
            {
#endif
                _areaMesh.Begin(count);
                Color32 vertexColor = color;
                for (int index = 0; index < count; index++)
                {
                    // 每个点生成折线位置和 Y 为零的两个填充顶点。
                    var point = vertices[index];
                    var top = point.OSPosition;
                    var bottom = new Vector2(top.x, 0f);
                    float u = point.UV.x;
                    _areaMesh.SetVertex(index * 2, top, vertexColor, new Vector2(u, 1f));
                    _areaMesh.SetVertex(index * 2 + 1, bottom, vertexColor, new Vector2(u, 0f));
                }

                // 填充顶点沿用原有三角形的绕序。
                _areaMesh.Submit(canvasRenderer, count, true);
#if UNITY_2020_1_OR_NEWER
            }
            finally
            {
                // 几何生成中断时也交还当前 MeshData 视图。
                _areaMesh.End();
            }
#endif
        }

        /// <summary>
        ///  释放填充组件持有的运行时网格。
        /// </summary>
        protected override void OnDestroy()
        {
            // 先移除 Graphic 的 Canvas 注册，再释放资源。
            base.OnDestroy();
            _areaMesh.Destroy();
        }

        /// <summary>
        ///  使用 uGUI 的顶点辅助器构建折线填充区域。
        /// </summary>
        /// <param name="vh">接收填充顶点和三角形索引的顶点辅助器。</param>
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            // 清除旧几何，至少有两个可见点时才构建填充区域。
            vh.Clear();
            var lineRender = LineRender;
            var vertices = lineRender ? lineRender.NoWidthVertexList : null;
            if (vertices == null || vertices.Count < 2) return;

            // 逐个数据点处理
            for (var i = 0; i < vertices.Count; i++)
            {
                // 当前数据点
                var each = vertices[i];

                // 原始顶点
                UIVertex vertex = UIVertex.simpleVert;
                vertex.position = each.OSPosition;
                vertex.color = color;
                vertex.uv0 = new Vector2(each.UV.x, 1);

                // 添加原始顶点到顶点列表
                vh.AddVert(vertex);

                // 沿用折线点的 X 坐标，将填充底部落在局部 Y 为零的位置。
                var offsetVert = vertex;
                offsetVert.uv0 = new Vector2(vertex.uv0.x, 0);
                offsetVert.position = new Vector3(vertex.position.x, 0f, vertex.position.z);

                // 添加偏移顶点到顶点列表
                vh.AddVert(offsetVert);

                // 添加索引
                if (i > 0)
                {
                    var a = (i - 1) * 2;
                    var b = (i - 1) * 2 + 1;
                    var c = i * 2;
                    var d = i * 2 + 1;

                    // 添加三角形索引
                    vh.AddTriangle(b, a, c);
                    vh.AddTriangle(c, b, d);
                }
            }
        }

#if UNITY_EDITOR
        /// <summary>校验填充组件并设置其绘制优先级。</summary>
        protected override void OnValidate()
        {
            base.OnValidate();
            Priority = 1;
        }
#endif
    }
}

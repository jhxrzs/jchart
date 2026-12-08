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
        ///  获取线渲染器
        /// </summary>
        private Vector2LineRender LineRender =>
            _lineRender ? _lineRender : _lineRender = this.GetChartComp<Vector2LineRender, Vector2>(true);


        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var lineRender = LineRender;
            if (!lineRender || lineRender.NoWidthVertexList is not { Count: >= 2 } vertices) return;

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

                // 偏移顶点
                var offsetVert = vertex;
                offsetVert.uv0 = new Vector2(vertex.uv0.x, 0);
                // 直接复用折线点的 X，保证填充和折线使用同一帧的坐标。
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
        protected override void OnValidate()
        {
            base.OnValidate();
            Priority = 1;
        }
#endif
    }
}

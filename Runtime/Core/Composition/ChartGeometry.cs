using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace JH
{
    /// <summary>
    ///  在一个绘图区图层内构造可重复使用的 UI 几何。
    /// </summary>
    public sealed class ChartGeometry
    {
        /// <summary>每块网格留给 uGUI 的安全顶点余量。</summary>
        private const int MaxVerticesPerBatch = 60000;

        /// <summary>按写入顺序复用的几何批次。</summary>
        private readonly List<Batch> _batches = new();

        /// <summary>本轮已写入的批次数。</summary>
        internal int BatchCount { get; private set; }

        /// <summary>重置本轮的数据并复用已经分配的批次。</summary>
        internal void Clear()
        {
            // 每个批次在下次实际使用前清空自身缓冲。
            BatchCount = 0;
        }

        /// <summary>向图层添加三角形。</summary>
        /// <param name="a">第一个顶点。</param>
        /// <param name="b">第二个顶点。</param>
        /// <param name="c">第三个顶点。</param>
        /// <param name="color">三角形填充色。</param>
        public void AddTriangle(Vector2 a, Vector2 b, Vector2 c, Color32 color)
        {
            // 每个图元连续写入一个可被 Canvas 提交的批次。
            var batch = GetBatch(3);
            int first = batch.Vertices.Count;
            batch.AddVertex(a, color, Vector2.zero);
            batch.AddVertex(b, color, Vector2.right);
            batch.AddVertex(c, color, Vector2.up);
            batch.AddTriangle(first, first + 1, first + 2);
        }

        /// <summary>向图层添加一个由两个三角形构成的四边形。</summary>
        /// <param name="a">第一角。</param>
        /// <param name="b">第二角。</param>
        /// <param name="c">第三角。</param>
        /// <param name="d">第四角。</param>
        /// <param name="color">四边形填充色。</param>
        public void AddQuad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color32 color)
        {
            // 两个三角形共享同一批次中的四个顶点。
            var batch = GetBatch(4);
            int first = batch.Vertices.Count;
            batch.AddVertex(a, color, Vector2.zero);
            batch.AddVertex(b, color, Vector2.up);
            batch.AddVertex(c, color, Vector2.one);
            batch.AddVertex(d, color, Vector2.right);
            batch.AddTriangle(first, first + 1, first + 2);
            batch.AddTriangle(first, first + 2, first + 3);
        }

        /// <summary>在图层中添加一条独立的线段。</summary>
        /// <param name="start">线段起点。</param>
        /// <param name="end">线段终点。</param>
        /// <param name="width">图层局部单位表示的线宽。</param>
        /// <param name="color">线条颜色。</param>
        public void AddLine(Vector2 start, Vector2 end, float width, Color32 color)
        {
            // 按端点方向展开描边，重合点不写入退化几何。
            var direction = end - start;
            if (width <= 0f || direction.sqrMagnitude < 0.000001f) return;
            var normal = new Vector2(-direction.y, direction.x).normalized * (width * 0.5f);
            AddQuad(start - normal, start + normal, end + normal, end - normal, color);
        }

        /// <summary>在图层中添加实心矩形。</summary>
        /// <param name="rect">图层局部矩形。</param>
        /// <param name="color">矩形填充色。</param>
        public void AddRect(Rect rect, Color32 color)
        {
            // 空矩形无需分配网格空间。
            if (rect.width <= 0f || rect.height <= 0f) return;
            AddQuad(rect.min, new Vector2(rect.xMin, rect.yMax), rect.max,
                new Vector2(rect.xMax, rect.yMin), color);
        }

        /// <summary>将一个几何批次交给对应的 uGUI Graphic。</summary>
        /// <param name="index">图层内的批次位置。</param>
        /// <param name="vertices">当前 uGUI 重建的缓冲。</param>
        internal void CopyBatch(int index, VertexHelper vertices)
        {
            // 每个 Graphic 只接收自己的批次。
            vertices.Clear();
            if (index >= BatchCount) return;
            var batch = _batches[index];
            vertices.AddUIVertexStream(batch.Vertices, batch.Indices);
        }

        /// <summary>为当前图元取得还有足够空间的连续批次。</summary>
        /// <param name="vertices">当前图元使用的顶点数量。</param>
        /// <returns>能够容纳当前图元的批次。</returns>
        private Batch GetBatch(int vertices)
        {
            // 常见的小图在同一个 Graphic 内提交。
            var current = BatchCount > 0 ? _batches[BatchCount - 1] : null;
            if (current != null && current.Vertices.Count + vertices <= MaxVerticesPerBatch) return current;

            // 超过单 Graphic 限制时分批，同时保留之前创建的缓冲容量。
            if (BatchCount == _batches.Count) _batches.Add(new Batch());
            current = _batches[BatchCount++];
            current.Vertices.Clear();
            current.Indices.Clear();
            return current;
        }

        /// <summary>一个独立 uGUI Graphic 的几何缓冲。</summary>
        private sealed class Batch
        {
            /// <summary>按图元写入顺序排列的顶点。</summary>
            internal readonly List<UIVertex> Vertices = new();

            /// <summary>用三角形表示的批次本地索引。</summary>
            internal readonly List<int> Indices = new();

            /// <summary>按常规 UI 材质格式保存顶点。</summary>
            /// <param name="position">图层上的局部位置。</param>
            /// <param name="color">当前顶点颜色。</param>
            /// <param name="uv">当前顶点的纹理坐标。</param>
            internal void AddVertex(Vector2 position, Color32 color, Vector2 uv)
            {
                // 使用 Unity 默认法线和切线，具体图元只提供自身数据。
                var vertex = UIVertex.simpleVert;
                vertex.position = position;
                vertex.color = color;
                vertex.uv0 = uv;
                Vertices.Add(vertex);
            }

            /// <summary>写入一个三角形的顶点索引。</summary>
            /// <param name="a">第一个顶点下标。</param>
            /// <param name="b">第二个顶点下标。</param>
            /// <param name="c">第三个顶点下标。</param>
            internal void AddTriangle(int a, int b, int c)
            {
                // 索引在当前批次内连续追加。
                Indices.Add(a);
                Indices.Add(b);
                Indices.Add(c);
            }
        }
    }
}

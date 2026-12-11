using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace JChart
{
    /// <summary>
    ///  为折线或面积填充持有可重复提交的 uGUI 网格。
    /// </summary>
    internal sealed class ChartMesh
    {
        /// <summary>
        ///  普通描边截面每点使用两个顶点时可容纳的最大点数。
        /// </summary>
        internal const int MaxPointCount = ushort.MaxValue / 2;

        /// <summary>
        ///  与 VertexHelper 对齐的顶点通道，供 Canvas 和自定义材质读取。
        /// </summary>
        internal static readonly VertexAttributeDescriptor[] Layout =
        {
            new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
            new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.Float32, 3),
            new VertexAttributeDescriptor(VertexAttribute.Tangent, VertexAttributeFormat.Float32, 4),
            new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.Float32, 4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord2, VertexAttributeFormat.Float32, 4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord3, VertexAttributeFormat.Float32, 4),
        };

        /// <summary>
        ///  网格索引由绘制拓扑生成，包围盒由写入的顶点计算。
        /// </summary>
        internal const MeshUpdateFlags UploadFlags =
            MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontRecalculateBounds;

        /// <summary>
        ///  查找 uGUI 网格特效时重用的组件列表。
        /// </summary>
        private readonly List<Component> _modifiers = new List<Component>();

        /// <summary>
        ///  当前渲染器拥有的动态网格。
        /// </summary>
        private Mesh _mesh;

        /// <summary>已经完成上传的原始 UI 网格。</summary>
        internal Mesh UploadedMesh => _mesh;

        /// <summary>
        ///  跨帧保留的顶点缓冲。
        /// </summary>
        private Vertex[] _vertices = System.Array.Empty<Vertex>();

        /// <summary>
        ///  跨帧保留的三角形索引缓冲。
        /// </summary>
        private ushort[] _indices = System.Array.Empty<ushort>();

        /// <summary>
        ///  网格已经配置的点数。
        /// </summary>
        private int _pointCount;

        /// <summary>本次折线写入的索引数。</summary>
        private int _strokeIndexCount;

        /// <summary>当前运行时网格已经提交的索引数。</summary>
        private int _meshIndexCount;

        /// <summary>本轮折线索引是否与原缓冲内容不同。</summary>
        private bool _strokeIndicesChanged;

        /// <summary>
        ///  本批顶点在局部坐标中的左下边界。
        /// </summary>
        private Vector2 _min;

        /// <summary>
        ///  本批顶点在局部坐标中的右上边界。
        /// </summary>
        private Vector2 _max;

        /// <summary>
        ///  判断组件上是否有需要由 uGUI 处理的网格特效。
        /// </summary>
        /// <param name="graphic">拥有网格的 UI 组件。</param>
        /// <returns>可以直接向 Canvas 提交网格时返回 true。</returns>
        internal bool CanSubmit(Graphic graphic)
        {
            // 与 Graphic 的默认实现使用相同的组件查询。
            graphic.GetComponents(typeof(IMeshModifier), _modifiers);
            return _modifiers.Count == 0;
        }

        /// <summary>
        ///  为本次绘制保留空间，初始化本批几何边界。
        /// </summary>
        /// <param name="pointCount">本次绘制的数据点数。</param>
        internal void Begin(int pointCount)
        {
            // 容量按需增长，滚动窗口稳定后不会跨帧扩容。
            EnsureVertexCapacity(pointCount * 2);

            // 第一批顶点写入后得到有效边界。
            _min = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
            _max = new Vector2(float.NegativeInfinity, float.NegativeInfinity);

            // 每次从头记录本轮描边的索引，使用同一片缓冲比较旧内容。
            _strokeIndexCount = 0;
            _strokeIndicesChanged = false;
        }

        /// <summary>
        ///  写入顶点坐标、颜色和 UV，并更新局部边界。
        /// </summary>
        /// <param name="index">顶点位置。</param>
        /// <param name="position">顶点的局部坐标。</param>
        /// <param name="color">顶点颜色。</param>
        /// <param name="uv">材质使用的第一个 UV 通道。</param>
        internal void SetVertex(int index, Vector2 position, Color32 color, Vector4 uv)
        {
            // 尖角可能超出常规的每点两个顶点，缓冲随实际需要增长。
            if (index >= _vertices.Length) EnsureVertexCapacity(index + 1);

            // 每次只修改参与图表绘制的通道。
            ref var vertex = ref _vertices[index];
            vertex.Position = position;
            vertex.Color = color;
            vertex.Uv0 = uv;

            // 在写入时维护边界，避免提交时重新遍历。
            _min = Vector2.Min(_min, position);
            _max = Vector2.Max(_max, position);
        }

        /// <summary>扩大顶点缓冲，并初始化新顶点的 uGUI 默认通道。</summary>
        /// <param name="vertexCount">当前绘制需要容纳的顶点数。</param>
        private void EnsureVertexCapacity(int vertexCount)
        {
            // 未超出现有容量时继续重用所有顶点。
            int oldCapacity = _vertices.Length;
            if (vertexCount <= oldCapacity) return;
            System.Array.Resize(ref _vertices, Mathf.NextPowerOfTwo(vertexCount));

            // 只为新容量写一次默认法线和切线。
            for (int index = oldCapacity; index < _vertices.Length; index++)
            {
                // 两个通道与 VertexHelper 的默认顶点一致。
                _vertices[index].Normal = Vector3.back;
                _vertices[index].Tangent = new Vector4(1f, 0f, 0f, -1f);
            }
        }

        /// <summary>记录描边中的一个三角形并检查索引是否需要重传。</summary>
        /// <param name="a">第一个顶点。</param>
        /// <param name="b">第二个顶点。</param>
        /// <param name="c">第三个顶点。</param>
        internal void AddStrokeTriangle(int a, int b, int c)
        {
            // 按实际出现的线段和补面数量预留索引。
            int index = _strokeIndexCount;
            if (_indices.Length < index + 3)
                System.Array.Resize(ref _indices, Mathf.NextPowerOfTwo(index + 3));

            // 点数相同时，补面的位置仍可能变化，逐组比较三角形。
            if (_indices[index] != a || _indices[index + 1] != b || _indices[index + 2] != c)
            {
                // 仅记录发生变化的索引，提交时统一上传。
                _strokeIndicesChanged = true;
                _indices[index] = (ushort)a;
                _indices[index + 1] = (ushort)b;
                _indices[index + 2] = (ushort)c;
            }
            _strokeIndexCount += 3;
        }

        /// <summary>向 Canvas 提交由线身和接头组成的描边。</summary>
        /// <param name="renderer">接收当前描边网格的 CanvasRenderer。</param>
        /// <param name="vertexCount">本轮实际写入的顶点数。</param>
        /// <param name="usesEdgeCoverage">描边着色器是否会外扩顶点。</param>
        internal void SubmitStroke(CanvasRenderer renderer, int vertexCount, bool usesEdgeCoverage)
        {
            // 没有完整三角形时清除旧画面，保留下轮复用的缓冲。
            if (_strokeIndexCount == 0)
            {
                // 清除 Canvas 中当前绑定的网格。
                renderer.SetMesh(null);
                return;
            }

            // 顶点数量或连接拓扑变化时刷新配置和索引。
            EnsureMesh();
            if (_mesh.vertexCount != vertexCount || _meshIndexCount != _strokeIndexCount)
                UploadTopology(vertexCount, _strokeIndexCount);
            else if (_strokeIndicesChanged)
                _mesh.SetIndexBufferData(_indices, 0, 0, _strokeIndexCount, UploadFlags);

            // 使用同一份网格重复提交新的顶点。
            UploadVertices(renderer, vertexCount, usesEdgeCoverage);
        }

        /// <summary>
        ///  在 uGUI 的几何重建阶段提交本批顶点。
        /// </summary>
        /// <param name="renderer">接收网格的 CanvasRenderer。</param>
        /// <param name="pointCount">本次绘制的数据点数。</param>
        /// <param name="area">是否使用面积填充的顶点顺序。</param>
        /// <param name="usesEdgeCoverage">描边着色器是否会外扩顶点。</param>
        internal void Submit(CanvasRenderer renderer, int pointCount, bool area, bool usesEdgeCoverage = false)
        {
            // 无几何时清理显示网格，同时保留已申请的缓冲。
            if (pointCount < 2)
            {
                renderer.SetMesh(null);
                return;
            }

            // 滚动窗口点数不变时，保留已经上传的索引和顶点格式。
            EnsureMesh();
            if (_pointCount != pointCount)
                Configure(pointCount, area);

            // 把面积或规则网格已准备的顶点提交给 Canvas。
            UploadVertices(renderer, pointCount * 2, usesEdgeCoverage);
        }

        /// <summary>在首次有效绘制时创建动态网格。</summary>
        private void EnsureMesh()
        {
            // 每个组件持有自己的网格，后续刷新复用该对象。
            if (_mesh) return;
            _mesh = new Mesh { name = "JChart UI Mesh", hideFlags = HideFlags.HideAndDontSave };
            _mesh.MarkDynamic();
        }

        /// <summary>上传顶点和包围盒，并将网格交给 Canvas。</summary>
        /// <param name="renderer">接收已更新网格的 CanvasRenderer。</param>
        /// <param name="vertexCount">有效顶点数。</param>
        /// <param name="usesEdgeCoverage">是否需要为着色器增加包围盒余量。</param>
        private void UploadVertices(CanvasRenderer renderer, int vertexCount, bool usesEdgeCoverage)
        {
            // 只上传本次用到的顶点。
            _mesh.SetVertexBufferData(_vertices, 0, 0, vertexCount, 0, UploadFlags);

            // 网格边界包含描边着色器外扩后仍可能写入的像素。
            var bounds = new Bounds((_min + _max) * 0.5f, _max - _min);
            if (usesEdgeCoverage)
            {
                // 包围盒尺寸等于两侧外扩量之和。
                const float padding = ChartEdgeCoverage.MaximumLocalExpansion * 2f;
                bounds.Expand(new Vector3(padding, padding, 0f));
            }
            _mesh.bounds = bounds;

            // 由 CanvasRenderer 接收已更新的网格。
            renderer.SetMesh(_mesh);
        }

        /// <summary>
        ///  释放由当前渲染器创建的 Unity 网格。
        /// </summary>
        internal void Destroy()
        {
            // 网格只由当前渲染器拥有，销毁时一并释放。
            if (!_mesh) return;
            Object.Destroy(_mesh);
            _mesh = null;
            _pointCount = 0;
        }

        /// <summary>
        ///  设置点数变化后的缓冲区和三角形索引。
        /// </summary>
        /// <param name="pointCount">本次绘制的数据点数。</param>
        /// <param name="area">是否保留面积填充的三角形顺序。</param>
        private void Configure(int pointCount, bool area)
        {
            // 缓冲可以容纳预留空间，提交的网格只包含有效数据。
            int vertexCount = pointCount * 2;
            int indexCount = (pointCount - 1) * 6;
            if (_indices.Length < indexCount)
                System.Array.Resize(ref _indices, Mathf.NextPowerOfTwo(indexCount));

            // 每段生成两个三角形，相邻段共享上一对边缘顶点。
            for (int point = 1, index = 0; point < pointCount; point++)
            {
                ushort a = (ushort)((point - 1) * 2);
                ushort b = (ushort)(a + 1);
                ushort c = (ushort)(a + 2);
                ushort d = (ushort)(a + 3);

                // 根据描边或填充的顶点排列选择原有的三角形绕序。
                _indices[index++] = area ? b : a;
                _indices[index++] = area ? a : b;
                _indices[index++] = area ? c : d;
                _indices[index++] = area ? c : d;
                _indices[index++] = area ? b : c;
                _indices[index++] = area ? d : a;
            }

            // 将完整的顶点格式和索引配置给同一份可复用网格。
            UploadTopology(vertexCount, indexCount);
            _pointCount = pointCount;
        }

        /// <summary>用当前有效顶点和索引数配置网格缓冲。</summary>
        /// <param name="vertexCount">缓冲中的有效顶点数。</param>
        /// <param name="indexCount">缓冲中的有效索引数。</param>
        private void UploadTopology(int vertexCount, int indexCount)
        {
            // 更新格式和唯一的三角形子网格。
            _mesh.SetVertexBufferParams(vertexCount, Layout);
            _mesh.SetIndexBufferParams(indexCount, IndexFormat.UInt16);
            _mesh.SetIndexBufferData(_indices, 0, 0, indexCount, UploadFlags);
            _mesh.subMeshCount = 1;
            _mesh.SetSubMesh(0, new SubMeshDescriptor(0, indexCount)
            {
                firstVertex = 0,
                vertexCount = vertexCount,
            }, UploadFlags);
            _meshIndexCount = indexCount;
        }

        /// <summary>
        ///  与 Mesh 顶点通道顺序对应的内存布局。
        /// </summary>
        [StructLayout(LayoutKind.Sequential)]
        private struct Vertex
        {
            /// <summary>局部坐标。</summary>
            public Vector3 Position;

            /// <summary>uGUI 默认法线。</summary>
            public Vector3 Normal;

            /// <summary>uGUI 默认切线。</summary>
            public Vector4 Tangent;

            /// <summary>归一化的四通道顶点颜色。</summary>
            public Color32 Color;

            /// <summary>图表材质采样坐标。</summary>
            public Vector4 Uv0;

            /// <summary>附加纹理通道一。</summary>
            public Vector4 Uv1;

            /// <summary>附加纹理通道二。</summary>
            public Vector4 Uv2;

            /// <summary>附加纹理通道三。</summary>
            public Vector4 Uv3;
        }
    }
}

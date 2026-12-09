#if UNITY_2020_1_OR_NEWER
using Unity.Collections;
#endif
using UnityEngine;
using UnityEngine.Rendering;

namespace JH
{
    /// <summary>直接上传图种生成的任意二维索引几何。</summary>
    internal sealed class ChartGeometryUpload
    {
        /// <summary>由当前 Graphic 拥有的动态网格。</summary>
        private Mesh _mesh;

        /// <summary>动态网格已经配置的顶点数量。</summary>
        private int _vertexCount;

        /// <summary>动态网格已经配置的索引数量。</summary>
        private int _indexCount;

        /// <summary>提交已经生成并分批的 UI 几何。</summary>
        /// <param name="vertices">与现有 Canvas 布局匹配的交错顶点。</param>
        /// <param name="indices">该绘制批次的三角形索引。</param>
        /// <param name="bounds">准备阶段已经计算的局部包围盒。</param>
        /// <param name="renderer">接收几何的 CanvasRenderer。</param>
        internal void Submit(ChartGeometryBuffer<ChartGeometry.PackedVertex> vertices,
            ChartGeometryBuffer<ushort> indices, Bounds bounds, CanvasRenderer renderer)
        {
            // 一个 Graphic 始终只管理自己创建的网格。
            if (!_mesh)
            {
                // 第一批可见几何到来时才向 Unity 申请资源。
                _mesh = new Mesh { name = "JChart geometry", hideFlags = HideFlags.HideAndDontSave };
                _mesh.MarkDynamic();
            }

            // 用批次的有效范围提交，容量预留不进入最终网格。
            int vertexCount = vertices.Count;
            int indexCount = indices.Count;
#if UNITY_2020_1_OR_NEWER
            if (vertices.Managed == null)
            {
                // 组合几何跨 Canvas 重建保留，提交时只复制有效的原生数据。
                SubmitMeshData(vertices.Native, indices.Native, vertexCount, indexCount, bounds);
                _mesh.bounds = bounds;
                renderer.SetMesh(_mesh);
                return;
            }
#endif

            // 顶点布局固定，批次尺寸不变时重用已经配置的 GPU 缓冲。
            bool resize = vertexCount != _vertexCount || indexCount != _indexCount;
            if (resize)
            {
                // 两个缓冲的实际长度由当前批次决定。
                _mesh.SetVertexBufferParams(vertexCount, ChartMesh.Layout);
                _mesh.SetIndexBufferParams(indexCount, IndexFormat.UInt16);
                _mesh.subMeshCount = 1;
            }

            // 顶点与索引已经校验在单个批次内，可直接写入网格缓冲。
            _mesh.SetVertexBufferData(vertices.Managed, 0, 0, vertexCount, 0, ChartMesh.UploadFlags);
            _mesh.SetIndexBufferData(indices.Managed, 0, 0, indexCount, ChartMesh.UploadFlags);
            if (resize)
            {
                // 配置只涵盖准备阶段实际写入的顶点和索引。
                var descriptor = new SubMeshDescriptor(0, indexCount) { firstVertex = 0, vertexCount = vertexCount };
                _mesh.SetSubMesh(0, descriptor, ChartMesh.UploadFlags);
                _vertexCount = vertexCount;
                _indexCount = indexCount;
            }

            // 直接提交填好的包围盒与动态网格。
            _mesh.bounds = bounds;
            renderer.SetMesh(_mesh);
        }

#if UNITY_2020_1_OR_NEWER
        /// <summary>将一个组合几何批次从原生缓冲写入可写 MeshData。</summary>
        /// <param name="vertices">准备阶段保留的原生顶点。</param>
        /// <param name="indices">准备阶段保留的原生索引。</param>
        /// <param name="vertexCount">本批有效顶点数。</param>
        /// <param name="indexCount">本批有效索引数。</param>
        /// <param name="bounds">当前批次的边界。</param>
        private void SubmitMeshData(NativeArray<ChartGeometry.PackedVertex> vertices, NativeArray<ushort> indices,
            int vertexCount, int indexCount, Bounds bounds)
        {
            // 每次应用使用独立的 MeshData 视图，几何源缓冲供后续重建复用。
            var writable = ChartMeshDataUpload.Allocate(vertexCount, indexCount);
            try
            {
                // 直接在原生内存之间复制本批有效数据。
                var data = writable[0];
                NativeArray<ChartGeometry.PackedVertex>.Copy(vertices, data.GetVertexData<ChartGeometry.PackedVertex>(), vertexCount);
                NativeArray<ushort>.Copy(indices, data.GetIndexData<ushort>(), indexCount);
                ChartMeshDataUpload.Apply(_mesh, writable, vertexCount, indexCount, bounds);
            }
            catch
            {
                // 复制或应用失败时归还尚未交给 Unity 的视图。
                writable.Dispose();
                throw;
            }
        }
#endif

        /// <summary>释放该图形组件拥有的动态网格。</summary>
        internal void Release()
        {
            // 编辑器特效预览的网格也跟随所属图层立即释放。
            if (!_mesh) return;
            if (Application.isPlaying) Object.Destroy(_mesh);
            else Object.DestroyImmediate(_mesh);
            _mesh = null;
        }
    }
}

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace JChart
{
    /// <summary>直接上传图种生成的任意二维索引几何。</summary>
    internal sealed class ChartGeometryUpload
    {
        /// <summary>由当前 Graphic 拥有的动态网格。</summary>
        private Mesh _mesh;

        /// <summary>最近一次从图层几何上传的原始网格。</summary>
        internal Mesh UploadedMesh => _mesh;

        /// <summary>动态网格已经配置的顶点数量。</summary>
        private int _vertexCount;

        /// <summary>动态网格已经配置的索引数量。</summary>
        private int _indexCount;

        /// <summary>提交已经生成并分批的 UI 几何。</summary>
        /// <param name="vertices">与现有 Canvas 布局匹配的交错顶点。</param>
        /// <param name="indices">该绘制批次的三角形索引。</param>
        /// <param name="bounds">准备阶段已经计算的局部包围盒。</param>
        /// <param name="renderer">接收几何的 CanvasRenderer。</param>
        internal void Submit(List<ChartGeometry.PackedVertex> vertices, List<ushort> indices, Bounds bounds,
            CanvasRenderer renderer)
        {
            // 一个 Graphic 始终只管理自己创建的网格。
            if (!_mesh)
            {
                // 第一批可见几何到来时才向 Unity 申请资源。
                _mesh = new Mesh { name = "JChart geometry", hideFlags = HideFlags.HideAndDontSave };
                _mesh.MarkDynamic();
            }

            // 顶点布局固定，批次尺寸不变时重用已经配置的 GPU 缓冲。
            int vertexCount = vertices.Count;
            int indexCount = indices.Count;
            bool resize = vertexCount != _vertexCount || indexCount != _indexCount;
            if (resize)
            {
                // 两个缓冲的实际长度由当前批次决定。
                _mesh.SetVertexBufferParams(vertexCount, ChartMesh.Layout);
                _mesh.SetIndexBufferParams(indexCount, IndexFormat.UInt16);
                _mesh.subMeshCount = 1;
            }

            // 顶点与索引已经校验在单个批次内，可直接写入网格缓冲。
            _mesh.SetVertexBufferData(vertices, 0, 0, vertexCount, 0, ChartMesh.UploadFlags);
            _mesh.SetIndexBufferData(indices, 0, 0, indexCount, ChartMesh.UploadFlags);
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

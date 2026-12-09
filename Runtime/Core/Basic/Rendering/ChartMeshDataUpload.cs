#if UNITY_2020_1_OR_NEWER
using System;
using UnityEngine;
using UnityEngine.Rendering;
#endif

namespace JH
{
    /// <summary>为 MeshData 网格路径配置并提交可写缓冲。</summary>
    internal static class ChartMeshDataUpload
    {
        /// <summary>是否为当前 Player 启用了 MeshData 网格路径。</summary>
#if UNITY_2020_1_OR_NEWER && !UNITY_WEBGL
        internal static bool Enabled { get; } =
            Array.IndexOf(Environment.GetCommandLineArgs(), "-jchart-mesh-data") >= 0;
#else
        internal static bool Enabled => false;
#endif

#if UNITY_2020_1_OR_NEWER
        /// <summary>申请一个批次的可写顶点和索引缓冲。</summary>
        /// <param name="vertexCount">当前批次的有效顶点数。</param>
        /// <param name="indexCount">当前批次的有效索引数。</param>
        /// <returns>由调用方提交或释放的可写网格数据。</returns>
        internal static Mesh.MeshDataArray Allocate(int vertexCount, int indexCount)
        {
            // 单批次使用和直接上传相同的顶点通道及索引类型。
            var writable = Mesh.AllocateWritableMeshData(1);
            try
            {
                // 配置完成后才将缓冲所有权交给调用方。
                var data = writable[0];
                data.SetVertexBufferParams(vertexCount, ChartMesh.Layout);
                data.SetIndexBufferParams(indexCount, IndexFormat.UInt16);
                return writable;
            }
            catch
            {
                // 配置失败时释放还没有交给调用方的缓冲。
                writable.Dispose();
                throw;
            }
        }

        /// <summary>把完整的可写批次应用到已有网格并交还原生缓冲。</summary>
        /// <param name="mesh">继续由当前图层使用的动态网格。</param>
        /// <param name="writable">等待应用的可写网格数据。</param>
        /// <param name="vertexCount">当前批次的有效顶点数。</param>
        /// <param name="indexCount">当前批次的有效索引数。</param>
        /// <param name="bounds">准备阶段计算的当前批次边界。</param>
        internal static void Apply(Mesh mesh, Mesh.MeshDataArray writable, int vertexCount, int indexCount, Bounds bounds)
        {
            // 子网格和网格都使用同一份边界，保留 UI 裁剪及自定义特效的深度。
            var data = writable[0];
            data.subMeshCount = 1;
            data.SetSubMesh(0, new SubMeshDescriptor(0, indexCount)
            {
                firstVertex = 0,
                vertexCount = vertexCount,
                bounds = bounds,
            }, ChartMesh.UploadFlags);
            Mesh.ApplyAndDisposeWritableMeshData(writable, mesh, ChartMesh.UploadFlags);
        }
#endif
    }
}

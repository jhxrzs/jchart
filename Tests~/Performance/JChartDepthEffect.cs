using UnityEngine;

/// <summary>将实际组合图层的部分顶点移出原始平面。</summary>
public sealed class JChartDepthEffect : UnityEngine.UI.BaseMeshEffect
{
    /// <summary>用两种深度验证重新分批后的顶点位置与包围盒。</summary>
    /// <param name="mesh">传入的 uGUI 原始顶点缓冲。</param>
    public override void ModifyMesh(UnityEngine.UI.VertexHelper mesh)
    {
        // 只修改局部 Z，保留原始三角形及其他通道。
        UIVertex vertex = default;
        for (int index = 0; index < mesh.currentVertCount; index++)
        {
            // 至少有一个顶点同其余顶点处于不同的局部深度。
            mesh.PopulateUIVertex(ref vertex, index);
            vertex.position.z = index == 0 ? 2f : 4f;
            mesh.SetUIVertex(vertex, index);
        }
    }
}

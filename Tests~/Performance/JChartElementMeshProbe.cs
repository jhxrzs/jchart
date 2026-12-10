using System.Collections.Generic;
using System.Linq;
using JH;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

/// <summary>读取正在实际显示的独立 CanvasRenderer 几何，供绘制验证使用。</summary>
public static class JChartElementMeshProbe
{
    /// <summary>取得一个图层中实际提交形状的所有独立 UI 组件。</summary>
    /// <param name="layer">待验证图元的所属层级。</param>
    /// <param name="role">当前验收针对的图元用途，空值读取全部形状。</param>
    /// <returns>当前启用且确实向 Canvas 提交形状的组件。</returns>
    public static Graphic[] Graphics(Transform layer, ChartElementRole? role = null)
    {
        // 文本由自己的 TextMeshPro 图形接口单独验证。
        return layer.GetComponentsInChildren<ChartElementView>()
            .Where(view => !role.HasValue || view.Key.Role == role)
            .Select(view => view.Graphic)
            .Where(graphic => graphic && graphic.isActiveAndEnabled && VertexCount(graphic) > 0 &&
                graphic.rectTransform.rect.width > 0f && graphic.rectTransform.rect.height > 0f &&
                (graphic is Image || graphic is ChartElementGraphic)).ToArray();
    }

    /// <summary>统计一个图层的实际 UI 图形顶点总量。</summary>
    /// <param name="layer">当前图形在场景中的父对象。</param>
    /// <param name="role">需要统计的图元用途，空值读取全部形状。</param>
    /// <returns>各原生组件已提交的有效顶点数量。</returns>
    public static int VertexCount(Transform layer, ChartElementRole? role = null)
    {
        // 逐个读取 Canvas 已经收到的网格。
        return Graphics(layer, role).Sum(VertexCount);
    }

    /// <summary>读取一个独立 Unity 图元实际提交的顶点数量。</summary>
    /// <param name="graphic">负责这一形状显示的原生组件。</param>
    /// <returns>能从该组件的 CanvasRenderer 读出的顶点数。</returns>
    public static int VertexCount(Graphic graphic)
    {
        // 空网格表示这个对象没有向 Canvas 绘制有效形状。
        var mesh = graphic ? graphic.canvasRenderer.GetMesh() : null;
        return mesh ? mesh.vertexCount : 0;
    }

    /// <summary>读取一个独立图元实际提交的三角形索引数量。</summary>
    /// <param name="graphic">带有自己的 CanvasRenderer 的绘制对象。</param>
    /// <returns>此图元提交的索引总数。</returns>
    public static int IndexCount(Graphic graphic)
    {
        // 保留实际顶点数量之外的另一项拓扑依据。
        var mesh = graphic ? graphic.canvasRenderer.GetMesh() : null;
        return mesh ? (int)mesh.GetIndexCount(0) : 0;
    }

    /// <summary>为验证坐标及轮廓，将真实组件提交的网格映射到同一个测试坐标系。</summary>
    /// <param name="layer">当前图层的检查原点。</param>
    /// <param name="role">纳入测量的图元用途，空值读取全部形状。</param>
    /// <returns>调用方负责归还的测量网格，空图层返回空值。</returns>
    public static Mesh Snapshot(Transform layer, ChartElementRole? role = null)
    {
        // 这份数据只用于检查，对运行时的 Canvas 和绘制对象没有写入。
        var snapshots = new List<CombineInstance>();
        var local = layer.worldToLocalMatrix;
        foreach (var graphic in Graphics(layer, role))
        {
            // 把各个对象自己提交的形状转换到检测坐标系。
            var mesh = graphic.canvasRenderer.GetMesh();
            if (!mesh || mesh.vertexCount == 0) continue;
            snapshots.Add(new CombineInstance { mesh = mesh, transform = local * graphic.transform.localToWorldMatrix });
        }

        // 完整形状可能来自多个真实 CanvasRenderer，保留每个对象实际提交的三角形。
        if (snapshots.Count == 0) return null;
        var result = new Mesh { name = "JChart 元素验证", indexFormat = IndexFormat.UInt32 };
        result.CombineMeshes(snapshots.ToArray());
        return result;
    }
}

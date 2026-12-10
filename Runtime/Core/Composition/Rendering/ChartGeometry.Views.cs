using UnityEngine;
using UnityEngine.UI;

namespace JH
{
    /// <summary>把投影后的独立几何区域交给实际显示它的 Unity 组件。</summary>
    public sealed partial class ChartGeometry
    {
        /// <summary>读取一个独立绘制区域的图元身份和投影尺寸。</summary>
        /// <param name="index">区域在本次绘画中的顺序。</param>
        /// <param name="element">几何所属的记录，辅助几何可能没有业务身份。</param>
        /// <param name="bounds">当前区域在系列图层上的包围盒。</param>
        /// <param name="imageColor">原生矩形图像使用的默认颜色。</param>
        /// <param name="usesImage">该区域是否是可以由 Image 完整表达的单个矩形。</param>
        internal void GetViewLayout(int index, out ChartElementKey? element, out Rect bounds,
            out Color32 imageColor, out bool usesImage)
        {
            // 复用布局阶段已经累计的边界，保持真实图形、布局和层级一致。
            var batch = _batches[index];
            element = batch.Element;
            imageColor = batch.ImageColor;
            // 矩形柱和色块有恒定的组件种类，可换形的图符始终保留同一自定义组件。
            var role = element?.Role;
            usesImage = (role == ChartElementRole.Column || role == ChartElementRole.Cell) &&
                batch.ImageRect.width > 0f && batch.Vertices.Count == 4 && batch.Indices.Count == 6;
            if (usesImage)
            {
                // 原生矩形使用真实完整柱槽，纹理由 Image 自己调整。
                bounds = batch.ImageRect;
                return;
            }

            // 网格按实际包围盒安置自己的 RectTransform。
            var box = batch.Bounds;
            bounds = Rect.MinMaxRect(box.min.x, box.min.y, box.max.x, box.max.y);
        }

        /// <summary>判断一个区域是否包含支持柔化边缘的顶点。</summary>
        /// <param name="index">当前绘制对象对应的几何区域。</param>
        /// <returns>存在图表着色器可读取的边缘参数时返回 true。</returns>
        internal bool HasViewEdgeCoverage(int index)
        {
            // 单个组件只根据自己绘制的轮廓选择默认材质。
            return index >= 0 && index < BatchCount && _batches[index].HasEdgeCoverage;
        }

        /// <summary>把同一份绘图区几何转换为当前真实绘制对象的局部顶点。</summary>
        /// <param name="index">独立绘制区域的顺序。</param>
        /// <param name="helper">原生 Graphic 的顶点接收器。</param>
        /// <param name="origin">当前图元在系列坐标中的中心。</param>
        /// <param name="tint">真实 Graphic 组件设置的叠加颜色。</param>
        /// <param name="useEdgeCoverage">材质是否读取图表的边缘参数。</param>
        internal void CopyView(int index, VertexHelper helper, Vector2 origin, Color32 tint, bool useEdgeCoverage)
        {
            // 每个对象始终只上传自己的几何，保留原三角形及纹理坐标。
            helper.Clear();
            if (index < 0 || index >= BatchCount) return;
            var batch = _batches[index];
            var size = (Vector2)batch.Bounds.size;
            foreach (var packed in batch.GetVertices(useEdgeCoverage))
            {
                // 原生 Graphic 的 Color 作为整体色调，图种内部的渐变与明暗继续保留。
                var vertex = packed.ToUiVertex();
                vertex.position -= (Vector3)origin;
                var color = vertex.color;
                vertex.color = new Color32(Multiply(color.r, tint.r), Multiply(color.g, tint.g),
                    Multiply(color.b, tint.b), Multiply(color.a, tint.a));
                // 无贴图的通用材质读取 0 到 1 的图元局部 UV，贴图和边缘材质保留来源坐标。
                if (!useEdgeCoverage && !batch.Texture)
                {
                    // 每个扇区、线段或图符都有独立的纹理空间。
                    vertex.uv0.x = size.x > 0f ? vertex.position.x / size.x + 0.5f : 0.5f;
                    vertex.uv0.y = size.y > 0f ? vertex.position.y / size.y + 0.5f : 0.5f;
                }
                helper.AddVert(vertex);
            }

            // 保持内部面片的连接关系、绕序和原有绘制顺序。
            for (int indexOfTriangle = 0; indexOfTriangle < batch.Indices.Count; indexOfTriangle += 3)
                helper.AddTriangle(batch.Indices[indexOfTriangle], batch.Indices[indexOfTriangle + 1],
                    batch.Indices[indexOfTriangle + 2]);
        }

        /// <summary>计算顶点颜色与组件色调的乘积。</summary>
        /// <param name="value">当前顶点的通道值。</param>
        /// <param name="tint">组件对这个颜色通道的调节值。</param>
        /// <returns>计算后的八位颜色通道。</returns>
        private static byte Multiply(byte value, byte tint) => (byte)((value * tint + 127) / 255);
    }
}

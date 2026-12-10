using UnityEngine;
using UnityEngine.UI;

namespace JH
{
    /// <summary>从绘图区的投影中读取一个实际 Unity 绘制对象所需的几何。</summary>
    public sealed partial class ChartGeometry
    {
        /// <summary>读取这一个独立绘制区域的身份、尺寸与组件类型。</summary>
        /// <param name="index">区域在本轮绘制中的顺序。</param>
        /// <param name="element">几何所属的业务图元。</param>
        /// <param name="bounds">图元在当前绘制层中的范围。</param>
        /// <param name="imageColor">原生矩形应使用的默认颜色。</param>
        /// <param name="usesImage">该区域能否由标准矩形 Image 直接绘制。</param>
        /// <param name="name">数据来源为此图元指定的可选层级名称。</param>
        internal void GetViewLayout(int index, out ChartElementKey? element, out Rect bounds,
            out Color32 imageColor, out bool usesImage, out string name)
        {
            // 数据身份和包围盒都在写入时确定。
            var region = _batches[index];
            element = region.Element;
            name = region.Name;
            imageColor = region.ImageColor;

            // 可换轮廓的图符继续使用同一个 Graphic，规则矩形交给原生 Image。
            var role = element?.Role;
            usesImage = (!role.HasValue || role == ChartElementRole.Column || role == ChartElementRole.Cell ||
                role == ChartElementRole.Axis || role == ChartElementRole.Grid || role == ChartElementRole.Tick) &&
                region.ImageRect.width > 0f && region.Vertices.Count == 4 && region.Indices.Count == 6;
            bounds = usesImage ? region.ImageRect : region.Bounds;
        }

        /// <summary>读取当前图元支持的边缘格式。</summary>
        /// <param name="index">独立绘制对象在当前系列中的区域编号。</param>
        /// <param name="coverage">轮廓是否含有支持柔化边缘的参数。</param>
        /// <param name="plotStroke">是否采用整张绘图区纹理坐标的描边格式。</param>
        internal void GetEdgeFormat(int index, out bool coverage, out bool plotStroke)
        {
            // 附加参数的格式由几何决定，接收它的材质由真实 UI 组件选择。
            var region = _batches[index];
            coverage = region.HasEdgeCoverage;
            plotStroke = region.UsesPlotStroke;
        }

        /// <summary>把一个图元的投影转换成实际绘制对象的本地坐标。</summary>
        /// <param name="index">独立图元所在的几何区域编号。</param>
        /// <param name="helper">当前 Graphic 的顶点接收器。</param>
        /// <param name="origin">图元在所属图层的布局中心。</param>
        /// <param name="tint">该图元自己的 UI 顶点色调。</param>
        /// <param name="useEdgeCoverage">当前材质是否能使用边缘参数。</param>
        internal void CopyView(int index, VertexHelper helper, Vector2 origin, Color32 tint, bool useEdgeCoverage)
        {
            // 每个 CanvasRenderer 只读取与其对应的那一块投影。
            helper.Clear();
            if (index < 0 || index >= RegionCount) return;
            var region = _batches[index];
            var size = region.Bounds.size;
            foreach (var original in region.Vertices)
            {
                // 按同一个偏移量把几何移到真实图元自己的矩形下。
                var vertex = original;
                vertex.position -= (Vector3)origin;
                var color = vertex.color;
                vertex.color = new Color32(Multiply(color.r, tint.r), Multiply(color.g, tint.g),
                    Multiply(color.b, tint.b), Multiply(color.a, tint.a));

                // 通用材质读每枚图元的局部纹理坐标，整图渐变和揭示动画读取投影 UV。
                if (!useEdgeCoverage)
                {
                    // 没有边缘语义的着色器只接收真实纹理坐标。
                    if (!region.UsesSourceUv)
                    {
                        // 当前矩形的两侧分别归一到零和一。
                        vertex.uv0.x = size.x > 0f ? vertex.position.x / size.x + 0.5f : 0.5f;
                        vertex.uv0.y = size.y > 0f ? vertex.position.y / size.y + 0.5f : 0.5f;
                    }
                    vertex.uv1 = Vector2.zero;
                }
                helper.AddVert(vertex);
            }

            // 使用原投影的绕序连接位于同一个绘制对象上的面片。
            for (int triangle = 0; triangle < region.Indices.Count; triangle += 3)
                helper.AddTriangle(region.Indices[triangle], region.Indices[triangle + 1], region.Indices[triangle + 2]);
        }

        /// <summary>计算顶点颜色和图元实际色调的通道乘积。</summary>
        /// <param name="value">图种给当前顶点的通道值。</param>
        /// <param name="tint">当前 Graphic 对这个通道的调节值。</param>
        /// <returns>计算后的八位颜色通道。</returns>
        private static byte Multiply(byte value, byte tint) => (byte)((value * tint + 127) / 255);
    }
}

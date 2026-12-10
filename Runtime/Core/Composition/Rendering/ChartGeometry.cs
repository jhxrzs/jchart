using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.UI;

namespace JH
{
    /// <summary>
    ///  在一个绘图区图层内构造可重复使用的 UI 几何。
    /// </summary>
    public sealed partial class ChartGeometry
    {
        /// <summary>每块网格留给 uGUI 的安全顶点余量。</summary>
        private const int MaxVerticesPerBatch = 60000;

        /// <summary>按写入顺序复用的几何批次。</summary>
        private readonly List<Batch> _batches = new List<Batch>();

        /// <summary>本轮已写入的批次数。</summary>
        internal int BatchCount { get; private set; }

        /// <summary>本轮是否有图元提供供着色器使用的边缘参数。</summary>
        internal bool HasEdgeCoverage { get; private set; }

        /// <summary>UV0.z 中标记实心扇区的固定值。</summary>
        private const float FilledSectorMarker = 10f;

        /// <summary>实心扇区起止边沿逆时针法线内缩时的标记基值。</summary>
        private const float FilledCounterclockwiseCut = 11f;

        /// <summary>实心扇区起止边沿顺时针法线内缩时的标记基值。</summary>
        private const float FilledClockwiseCut = 12f;

        /// <summary>实心扇区填充区与径向覆盖带共同使用的圆心标记。</summary>
        private const float FilledCutApex = 13f;

        /// <summary>覆盖带靠近填充区的圆心顶点标记。</summary>
        private const float GapCutApex = -14f;

        /// <summary>UV0.z 中将圆环弧角与线段法线区分开的偏移。</summary>
        private const float RingAngleBias = 6f;

        /// <summary>UV0.z 中圆环编码的下界。</summary>
        private const float MinimumRingMarker = 2f;

        /// <summary>圆环径向边编码的下界。</summary>
        private const float MinimumRingCutMarker = 16f;

        /// <summary>圆环径向边沿逆时针法线内缩时的弧角偏移。</summary>
        private const float RingCounterclockwiseCut = 20f;

        /// <summary>圆环径向边沿顺时针法线内缩时的弧角偏移。</summary>
        private const float RingClockwiseCut = 30f;

        /// <summary>将间隔边缘的法线角写入 UV0.z 的独立负值区间。</summary>
        private const float GapNormalAngleBias = 6f;

        /// <summary>重置本轮的数据并复用已经分配的批次。</summary>
        internal void Clear()
        {
            // 每个批次在下次实际使用前清空自身缓冲。
            BatchCount = 0;
            HasEdgeCoverage = false;
            HasBatchMaterials = false;
            HasBatchTextures = false;
            _elementAppearance = default;
            _effectTexture = null;
            _elementKey = null;
            _anonymousElement = 0;
        }

        /// <summary>向图层添加三角形。</summary>
        /// <param name="a">第一个顶点。</param>
        /// <param name="b">第二个顶点。</param>
        /// <param name="c">第三个顶点。</param>
        /// <param name="color">三角形填充色。</param>
        public void AddTriangle(Vector2 a, Vector2 b, Vector2 c, Color32 color)
        {
            // 同一图元的顶点复用一次解析后的颜色和连续批次。
            color = _elementAppearance.Color ?? color;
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
            // 没有指定独立精灵的四边形占用完整纹理坐标。
            AddQuad(a, b, c, d, color, new Vector4(0f, 0f, 1f, 1f));
        }

        /// <summary>写入带有指定纹理位置的四边形。</summary>
        /// <param name="a">左下角顶点。</param>
        /// <param name="b">左上角顶点。</param>
        /// <param name="c">右上角顶点。</param>
        /// <param name="d">右下角顶点。</param>
        /// <param name="color">四边形填充的默认颜色。</param>
        /// <param name="uv">由左下角和右上角组成的纹理区域。</param>
        /// <param name="texture">使用的精灵纹理，空值交给批次材质选择。</param>
        /// <returns>写入该四边形的几何区域。</returns>
        private Batch AddQuad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color32 color, Vector4 uv,
            Texture texture = null)
        {
            // 两个三角形共享同一颜色和纹理，以及同一批次中的四个顶点。
            color = _elementAppearance.Color ?? color;
            var batch = GetBatch(4, texture);
            int first = batch.Vertices.Count;
            batch.AddVertex(a, color, new Vector2(uv.x, uv.y));
            batch.AddVertex(b, color, new Vector2(uv.x, uv.w));
            batch.AddVertex(c, color, new Vector2(uv.z, uv.w));
            batch.AddVertex(d, color, new Vector2(uv.z, uv.y));
            batch.AddTriangle(first, first + 1, first + 2);
            batch.AddTriangle(first, first + 2, first + 3);
            return batch;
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
            var normal = new Vector2(-direction.y, direction.x).normalized;
            var offset = normal * (width * 0.5f);

            // 写入实际颜色和原有描边参数，UV0 的后两个分量记录外扩方向。
            color = _elementAppearance.Color ?? color;
            HasEdgeCoverage = true;
            var batch = GetBatch(4);
            int first = batch.Vertices.Count;
            batch.AddCoverageVertex(start - offset, color, Vector2.zero, normal);
            batch.AddCoverageVertex(start + offset, color, Vector2.up, normal);
            batch.AddCoverageVertex(end + offset, color, Vector2.one, normal);
            batch.AddCoverageVertex(end - offset, color, Vector2.right, normal);
            batch.AddTriangle(first, first + 1, first + 2);
            batch.AddTriangle(first, first + 2, first + 3);
        }

        /// <summary>写入使用已计算接头的折线线身。</summary>
        /// <param name="start">线段起点。</param>
        /// <param name="end">线段终点。</param>
        /// <param name="startJoin">起点接头的出射侧边缘。</param>
        /// <param name="endJoin">终点接头的入射侧边缘。</param>
        /// <param name="color">描边颜色。</param>
        internal void AddStrokePiece(Vector2 start, Vector2 end, in ChartStrokeJoin startJoin,
            in ChartStrokeJoin endJoin, Color32 color)
        {
            // 每个线身使用同一颜色，批次之间继续用相同接头拼接。
            color = _elementAppearance.Color ?? color;
            HasEdgeCoverage = true;
            var batch = GetBatch(4);
            int first = batch.Vertices.Count;
            AddStrokeVertex(batch, start, startJoin.OutgoingLower, in startJoin, color, 0f, -1);
            AddStrokeVertex(batch, start, startJoin.OutgoingUpper, in startJoin, color, 0f, 1);
            AddStrokeVertex(batch, end, endJoin.IncomingUpper, in endJoin, color, 1f, 1);
            AddStrokeVertex(batch, end, endJoin.IncomingLower, in endJoin, color, 1f, -1);
            batch.AddTriangle(first, first + 1, first + 2);
            batch.AddTriangle(first, first + 2, first + 3);
        }

        /// <summary>写入连接两条线身外边缘的斜切补面。</summary>
        /// <param name="center">两段相接的中心点。</param>
        /// <param name="join">由两段共用的描边接头。</param>
        /// <param name="color">补面的描边颜色。</param>
        internal void AddStrokeBevel(Vector2 center, in ChartStrokeJoin join, Color32 color)
        {
            // 普通斜接和路径端头已经由线身覆盖。
            if (join.BevelSide == 0) return;

            // 补面使用当前图元颜色，按线身原有边缘参数连接两侧外缘。
            color = _elementAppearance.Color ?? color;
            HasEdgeCoverage = true;
            var batch = GetBatch(3);
            int first = batch.Vertices.Count;
            AddStrokeVertex(batch, center, join.IncomingLower, in join, color, 1f, -1);
            AddStrokeVertex(batch, center, join.IncomingUpper, in join, color, 1f, 1);
            if (join.BevelSide < 0)
            {
                // 下侧为外角时按入射下、入射上、出射下排列。
                AddStrokeVertex(batch, center, join.OutgoingLower, in join, color, 0f, -1);
                batch.AddTriangle(first, first + 1, first + 2);
            }
            else
            {
                // 上侧为外角时交换绕序，使补面朝向与线身一致。
                AddStrokeVertex(batch, center, join.OutgoingUpper, in join, color, 0f, 1);
                batch.AddTriangle(first + 1, first + 2, first);
            }
        }

        /// <summary>用描边截面的统一约定写入一个边缘顶点。</summary>
        /// <param name="batch">接收顶点的几何批次。</param>
        /// <param name="center">当前截面的中心点。</param>
        /// <param name="offset">边缘相对于中心的偏移。</param>
        /// <param name="join">提供截面的描边接头。</param>
        /// <param name="color">顶点颜色。</param>
        /// <param name="along">线段起点为零，终点为一。</param>
        /// <param name="side">下侧为负，上侧为正。</param>
        private static void AddStrokeVertex(Batch batch, Vector2 center, Vector2 offset,
            in ChartStrokeJoin join, Color32 color, float along, int side)
        {
            // UV0.xy 保留线段方向和侧边，后两个分量继续传递抗锯齿方向。
            var uv = new Vector2(along, side < 0 ? 0f : 1f);
            batch.AddCoverageVertex(center + offset, color, uv, join.GetEdgeNormal(offset, side));
        }

        /// <summary>在图层中添加实心矩形。</summary>
        /// <param name="rect">图层局部矩形。</param>
        /// <param name="color">矩形填充色。</param>
        public void AddRect(Rect rect, Color32 color)
        {
            // 空矩形无需分配网格空间。
            if (rect.width <= 0f || rect.height <= 0f) return;
            var batch = AddQuad(rect.min, new Vector2(rect.xMin, rect.yMax), rect.max,
                new Vector2(rect.xMax, rect.yMin), color, new Vector4(0f, 0f, 1f, 1f));

            // 单独的纯色矩形能由原生 Image 直接绘制。
            if (SeparateElements && batch.Vertices.Count == 4)
            {
                // 原始系列颜色可以随数据变化，由实际 Image 自己管理外观。
                batch.ImageRect = rect;
                batch.ImageColor = _elementAppearance.Color ?? color;
            }
        }

        /// <summary>绘制实心扇区、圆环扇区或整圆。</summary>
        /// <param name="center">扇区在图层上的中心。</param>
        /// <param name="innerRadius">内半径，零表示实心扇区。</param>
        /// <param name="outerRadius">外半径。</param>
        /// <param name="start">从右向方向开始测量的起始角度。</param>
        /// <param name="sweep">逆时针为正的扇区角度。</param>
        /// <param name="color">扇区填充色。</param>
        public void AddSector(Vector2 center, float innerRadius, float outerRadius, float start, float sweep, Color32 color)
        {
            // 常规扇区保留原样，需要绘制真实间隔的系列会传入角度。
            AddSector(center, innerRadius, outerRadius, start, sweep, color, 0f);
        }

        /// <summary>绘制扇区，并按实际留缝为两条径向边添加覆盖区域。</summary>
        /// <param name="center">扇区在图层上的中心。</param>
        /// <param name="innerRadius">扇区的内半径。</param>
        /// <param name="outerRadius">扇区的外半径。</param>
        /// <param name="start">扇区开始角度。</param>
        /// <param name="sweep">扇区的可见角度和方向。</param>
        /// <param name="color">扇区填充色。</param>
        /// <param name="gapDegrees">从此扇区扣除的总间距角度。</param>
        internal void AddSector(Vector2 center, float innerRadius, float outerRadius, float start, float sweep,
            Color32 color, float gapDegrees)
        {
            // 畸形范围或不可见扇区不会进入 Canvas 网格。
            if (!ChartRuntimeCompatibility.IsFinite(innerRadius) || !ChartRuntimeCompatibility.IsFinite(outerRadius) || !ChartRuntimeCompatibility.IsFinite(start) ||
                !ChartRuntimeCompatibility.IsFinite(sweep) || innerRadius < 0f || outerRadius <= innerRadius || sweep == 0f) return;

            // 整个扇区和覆盖带共享当前图元颜色。
            color = _elementAppearance.Color ?? color;
            HasEdgeCoverage = true;

            // 曲线分段密度考虑半径和角度，并限制单个图元的最大成本。
            sweep = Mathf.Clamp(sweep, -360f, 360f);
            int maximum = Mathf.Clamp(Mathf.CeilToInt(outerRadius * 0.45f), 32, 144);
            int segments = Mathf.Max(2, Mathf.CeilToInt(Mathf.Abs(sweep) * maximum / 360f));
            float step = sweep / segments;

            // 两侧各留下独立的内缩与外扩余量，过窄的扇区和间隔也保持可见。
            bool separateEdges = gapDegrees > 0f && Mathf.Abs(sweep) < 360f;
            float trimRatio = separateEdges ? Mathf.Tan(Mathf.Min(Mathf.Abs(sweep), 90f) * Mathf.Deg2Rad * 0.5f) * 0.5f : 0f;
            float directionSign = Mathf.Sign(sweep);
            var apexAngles = Vector2.zero;
            if (separateEdges && innerRadius == 0f)
            {
                // 中心向两条边的内法线求交，两个覆盖带共享移动后的顶点。
                var firstRay = RadialMath.Direction(start);
                var lastRay = RadialMath.Direction(start + step * segments);
                apexAngles = new Vector2(GetSectorEdgeNormalAngle(firstRay, directionSign),
                    GetSectorEdgeNormalAngle(lastRay, -directionSign));
            }

            // 实心扇区与圆环分别保留原有的圆弧插值数据。
            if (innerRadius == 0f)
            {
                // 有缝扇区的中心记录两条内法线，无缝时继续共享原始圆心。
                var fill = GetBatch(segments + 2);
                fill.HasSectorCuts |= separateEdges;
                int first = fill.Vertices.Count;
                fill.AddCoverageVertex(center, color, separateEdges ? apexAngles : Vector2.one * 0.5f,
                    new Vector2(separateEdges ? FilledCutApex : FilledSectorMarker, outerRadius));
                for (int index = 0; index <= segments; index++)
                {
                    // 只给圆弧首尾顶点编码径向边方向，内部三角形继续共享顶点。
                    var direction = RadialMath.Direction(start + step * index);
                    float marker = FilledSectorMarker;
                    if (separateEdges && (index == 0 || index == segments))
                    {
                        // 起点与终点的内法线位于相反侧。
                        bool counterclockwise = (index == 0) == (directionSign > 0f);
                        marker = (counterclockwise ? FilledCounterclockwiseCut : FilledClockwiseCut) + trimRatio;
                    }

                    // 保留原来的扇区纹理坐标及三角形绕序。
                    fill.AddCoverageVertex(center + direction * outerRadius, color, (direction + Vector2.one) * 0.5f,
                        new Vector2(marker, outerRadius));
                    if (index > 0) fill.AddTriangle(first, first + index, first + index + 1);
                }
            }
            else
            {
                // 圆环扇区共享前后角度的内外顶点。
                var band = GetBatch((segments + 1) * 2);
                band.HasSectorCuts |= separateEdges;
                int corner = band.Vertices.Count;
                var radii = new Vector2(innerRadius, outerRadius);
                for (int index = 0; index <= segments; index++)
                {
                    // 内外弧共享方向。有缝的两端以有符号内缩上限代替有符号半径。
                    var direction = RadialMath.Direction(start + step * index);
                    float angle = Mathf.Atan2(direction.y, direction.x);
                    float bias = RingAngleBias;
                    float trim = 1f;
                    if (separateEdges && (index == 0 || index == segments))
                    {
                        // 选中当前端点的内法线，着色器按内外半径换算内缩上限。
                        bool counterclockwise = (index == 0) == (directionSign > 0f);
                        bias = counterclockwise ? RingCounterclockwiseCut : RingClockwiseCut;
                        trim = trimRatio;
                    }

                    // 标记和有符号距离仍位于 UV0 的后两个分量。
                    band.AddCoverageVertex(center + direction * innerRadius, color, radii,
                        new Vector2(angle + bias, -innerRadius * trim));
                    band.AddCoverageVertex(center + direction * outerRadius, color, radii,
                        new Vector2(angle + bias, outerRadius * trim));
                    if (index == 0) continue;

                    // 每个环形区段只使用两条新的三角形索引。
                    int last = corner + index * 2;
                    band.AddTriangle(last - 2, last - 1, last + 1);
                    band.AddTriangle(last - 2, last + 1, last);
                }
            }

            // 两条覆盖带都从填充区过渡到留缝，未留缝的共边仍直接拼接。
            if (!separateEdges) return;
            float gapLimit = Mathf.Tan(gapDegrees * Mathf.Deg2Rad * 0.5f) * 0.5f;
            AddSectorGapEdge(center, innerRadius, outerRadius, RadialMath.Direction(start), -directionSign,
                trimRatio, gapLimit, apexAngles, color);
            AddSectorGapEdge(center, innerRadius, outerRadius, RadialMath.Direction(start + step * segments),
                directionSign, trimRatio, gapLimit, apexAngles, color);
        }

        /// <summary>写入横跨扇区径向边的覆盖带。</summary>
        /// <param name="center">当前扇区中心。</param>
        /// <param name="innerRadius">径向边的起点半径。</param>
        /// <param name="outerRadius">径向边的终点半径。</param>
        /// <param name="direction">由圆心指向所用边缘的单位向量。</param>
        /// <param name="side">扩张法线应朝顺时针或逆时针的符号。</param>
        /// <param name="trimRatio">扇区内侧在各半径允许的内缩比例。</param>
        /// <param name="gapLimit">间隔内在各半径允许的外扩比例。</param>
        /// <param name="apexAngles">实心扇区两条内法线的弧度。</param>
        /// <param name="color">扇区填充色。</param>
        private void AddSectorGapEdge(Vector2 center, float innerRadius, float outerRadius, Vector2 direction,
            float side, float trimRatio, float gapLimit, Vector2 apexAngles, Color32 color)
        {
            // 保留径向边原有的位置和 UV，法线角由着色器还原。
            var inner = center + direction * innerRadius;
            var outer = center + direction * outerRadius;
            var innerUv = innerRadius == 0f ? Vector2.one * 0.5f : Vector2.zero;
            var outerUv = innerRadius == 0f ? (direction + Vector2.one) * 0.5f : Vector2.one;
            float marker = -GapNormalAngleBias - GetSectorEdgeNormalAngle(direction, side);

            // CPU 上两侧仍使用原始位置，着色器用有符号距离区分过渡的内侧和外侧。
            var batch = GetBatch(4);
            int first = batch.Vertices.Count;
            if (innerRadius == 0f)
            {
                // 圆心的内侧端点与实心填充共用同一套移动参数。
                batch.AddCoverageVertex(inner, color, apexAngles, new Vector2(GapCutApex, outerRadius));
            }
            else
            {
                // 圆环内孔的端点使用与外弧相同的法线编码。
                batch.AddCoverageVertex(inner, color, innerUv, new Vector2(marker, -innerRadius * trimRatio));
            }

            // 径向边的外侧在间隔内结束，两边保留各自的纹理坐标。
            batch.AddCoverageVertex(outer, color, outerUv, new Vector2(marker, -outerRadius * trimRatio));
            batch.AddCoverageVertex(outer, color, outerUv, new Vector2(marker, outerRadius * gapLimit));
            batch.AddCoverageVertex(inner, color, innerUv, new Vector2(marker, innerRadius * gapLimit));
            batch.AddTriangle(first, first + 1, first + 2);
            batch.AddTriangle(first, first + 2, first + 3);
        }

        /// <summary>取得扇区径向边指定一侧的单位法线角度。</summary>
        /// <param name="ray">由圆心指向该边的单位向量。</param>
        /// <param name="side">逆时针为正，顺时针为负。</param>
        /// <returns>法线与横轴的夹角，单位为弧度。</returns>
        private static float GetSectorEdgeNormalAngle(Vector2 ray, float side)
        {
            // 将径向单位向量旋转九十度，再取得法线的角度。
            return Mathf.Atan2(ray.x * side, -ray.y * side);
        }

        /// <summary>将一个几何批次交给对应的 uGUI Graphic。</summary>
        /// <param name="index">图层内的批次位置。</param>
        /// <param name="vertices">当前 uGUI 重建的缓冲。</param>
        /// <param name="useEdgeCoverage">是否保留默认抗锯齿材质需要的顶点参数。</param>
        internal void CopyBatch(int index, VertexHelper vertices, bool useEdgeCoverage = false)
        {
            // 每个 Graphic 只接收自己的批次。
            vertices.Clear();
            if (index >= BatchCount) return;
            var batch = _batches[index];
            batch.CopyTo(vertices, useEdgeCoverage);
        }

        /// <summary>按实际扩张后的三角形流写入符合 Canvas 限制的批次。</summary>
        /// <param name="stream">原有图层经过全部网格特效后的顶点。</param>
        internal void AppendTriangleStream(List<UIVertex> stream)
        {
            // 先处理完整的三角形，并保留网格特效设置的全部顶点通道。
            for (int index = 0; index + 2 < stream.Count; index += 3)
            {
                // 特效输出仍使用原来图元的纹理和材质。
                var batch = GetBatch(3, _effectTexture);
                int first = batch.Vertices.Count;
                batch.AddEffectVertex(stream[index]);
                batch.AddEffectVertex(stream[index + 1]);
                batch.AddEffectVertex(stream[index + 2]);
                batch.AddTriangle(first, first + 1, first + 2);
            }
        }

        /// <summary>将一个已准备的批次直接提交给 Canvas。</summary>
        /// <param name="index">图层内的批次位置。</param>
        /// <param name="mesh">对应图形持有的可复用动态网格。</param>
        /// <param name="renderer">接收当前 UI 网格的 CanvasRenderer。</param>
        /// <param name="useEdgeCoverage">是否由默认材质绘制柔化边缘。</param>
        internal void SubmitBatch(int index, ChartGeometryUpload mesh, CanvasRenderer renderer, bool useEdgeCoverage)
        {
            // 收缩后的图层清除之前的网格，同时保留后续使用的容量。
            if (index >= BatchCount)
            {
                // 空批次不提交过期几何。
                renderer.SetMesh(null);
                return;
            }

            // 选择当前材质需要的顶点格式，并为着色器外扩计入包围盒余量。
            var batch = _batches[index];
            var bounds = batch.Bounds;
            if (useEdgeCoverage && batch.HasEdgeCoverage)
            {
                // 有缝扇区的端点同时沿圆弧和径向边移动，为两个方向各预留外扩量。
                float padding = ChartEdgeCoverage.MaximumLocalExpansion * (batch.HasSectorCuts ? 4f : 2f);
                bounds.Expand(new Vector3(padding, padding, 0f));
            }
            mesh.Submit(batch.GetVertices(useEdgeCoverage), batch.Indices, bounds, renderer);
        }

        /// <summary>为当前图元取得还有足够空间的连续批次。</summary>
        /// <param name="vertices">当前图元使用的顶点数量。</param>
        /// <param name="texture">图元直接使用的纹理。</param>
        /// <returns>能够容纳当前图元的批次。</returns>
        private Batch GetBatch(int vertices, Texture texture = null)
        {
            // 连续图形在使用相同绘制资源并且剩余容量足够时复用批次。
            var current = BatchCount > 0 ? _batches[BatchCount - 1] : null;
            var material = _elementAppearance.Material;
            if (current != null && current.Vertices.Count + vertices <= MaxVerticesPerBatch &&
                ReferenceEquals(current.Material, material) && ReferenceEquals(current.Texture, texture) &&
                (!SeparateElements || (_elementKey.HasValue && System.Nullable.Equals(current.Element, _elementKey)))) return current;

            // 从连续批次缓存取出下一组，维持图形原有的覆盖顺序。
            if (BatchCount == _batches.Count) _batches.Add(new Batch());
            current = _batches[BatchCount++];
            current.Clear();
            current.Material = material;
            current.Texture = texture;
            current.Element = _elementKey;
            if (material) HasBatchMaterials = true;
            if (texture) HasBatchTextures = true;
            return current;
        }

        /// <summary>一个独立 uGUI Graphic 的几何缓冲。</summary>
        private sealed class Batch
        {
            /// <summary>Canvas 提交这个批次时使用的独立材质。</summary>
            internal Material Material { get; set; }

            /// <summary>该批次独立使用的精灵纹理。</summary>
            internal Texture Texture { get; set; }

            /// <summary>绘制本区域时所属的业务图元。</summary>
            internal ChartElementKey? Element { get; set; }

            /// <summary>单纯用 Image 绘制时使用的矩形尺寸。</summary>
            internal Rect ImageRect { get; set; }

            /// <summary>单纯用 Image 绘制时默认使用的数据颜色。</summary>
            internal Color32 ImageColor { get; set; }

            /// <summary>按图元写入顺序排列的顶点。</summary>
            internal readonly List<PackedVertex> Vertices = new List<PackedVertex>();

            /// <summary>用三角形表示的批次本地索引。</summary>
            internal readonly List<ushort> Indices = new List<ushort>();

            /// <summary>延迟分配的 uGUI 兼容顶点缓冲。</summary>
            private List<UIVertex> _fallbackVertices;

            /// <summary>延迟分配的 uGUI 兼容索引缓冲。</summary>
            private List<int> _fallbackIndices;

            /// <summary>由自定义材质读取的原始纹理坐标顶点。</summary>
            private List<PackedVertex> _verticesWithoutEdgeCoverage;

            /// <summary>这一批是否包含抗锯齿着色器使用的额外顶点信息。</summary>
            internal bool HasEdgeCoverage { get; private set; }

            /// <summary>这一批是否有同时沿圆弧和径向边移动的顶点。</summary>
            internal bool HasSectorCuts { get; set; }

            /// <summary>写入阶段累计的局部包围盒下界。</summary>
            private Vector2 _minimum;

            /// <summary>写入阶段累计的局部包围盒上界。</summary>
            private Vector2 _maximum;

            /// <summary>网格特效写入的局部深度下界。</summary>
            private float _depthMinimum;

            /// <summary>网格特效写入的局部深度上界。</summary>
            private float _depthMaximum;

            /// <summary>当前批次的局部包围盒，覆盖特效修改后的深度。</summary>
            internal Bounds Bounds => new Bounds(
                new Vector3((_minimum.x + _maximum.x) * 0.5f, (_minimum.y + _maximum.y) * 0.5f,
                    (_depthMinimum + _depthMaximum) * 0.5f),
                new Vector3(_maximum.x - _minimum.x, _maximum.y - _minimum.y, _depthMaximum - _depthMinimum));

            /// <summary>准备从原点归属相同的新一批几何。</summary>
            internal void Clear()
            {
                // 复用容量，首个顶点同时设置包围盒。
                Vertices.Clear();
                Indices.Clear();
                HasEdgeCoverage = false;
                HasSectorCuts = false;
                ImageRect = default;
                _verticesWithoutEdgeCoverage?.Clear();
                _depthMinimum = _depthMaximum = 0f;
            }

            /// <summary>使用 uGUI 的顶点辅助器提交兼容几何。</summary>
            /// <param name="helper">等待填充的 uGUI 顶点缓冲。</param>
            /// <param name="useEdgeCoverage">是否在 uGUI 顶点中保留边缘参数。</param>
            internal void CopyTo(VertexHelper helper, bool useEdgeCoverage)
            {
                // 只在编辑模式或存在网格特效时转换成 uGUI 的内存结构。
                if (_fallbackVertices is null) _fallbackVertices = new List<UIVertex>(Vertices.Count);
                if (_fallbackIndices is null) _fallbackIndices = new List<int>(Indices.Count);
                _fallbackVertices.Clear();
                _fallbackIndices.Clear();
                foreach (var vertex in GetVertices(useEdgeCoverage)) _fallbackVertices.Add(vertex.ToUiVertex());
                foreach (ushort index in Indices) _fallbackIndices.Add(index);

                // 标准 uGUI 仍可在已经转换的网格上应用遮罩和网格效果。
                helper.AddUIVertexStream(_fallbackVertices, _fallbackIndices);
            }

            /// <summary>按材质选择顶点通道，按需复用还原后的原始缓冲。</summary>
            /// <param name="useEdgeCoverage">是否需要传递着色器边缘参数。</param>
            /// <returns>当前材质可以直接使用的顶点列表。</returns>
            internal List<PackedVertex> GetVertices(bool useEdgeCoverage)
            {
                // 默认材质直接读原缓冲，自定义材质和网格特效沿用旧纹理坐标。
                if (useEdgeCoverage || !HasEdgeCoverage) return Vertices;
                if (_verticesWithoutEdgeCoverage is null)
                    _verticesWithoutEdgeCoverage = new List<PackedVertex>(Vertices.Count);
                if (_verticesWithoutEdgeCoverage.Count == Vertices.Count) return _verticesWithoutEdgeCoverage;

                // 图层内容更新时重建一次，编辑预览或材质重建可以继续复用。
                _verticesWithoutEdgeCoverage.Clear();
                foreach (var vertex in Vertices)
                    _verticesWithoutEdgeCoverage.Add(vertex.WithoutEdgeCoverage());
                return _verticesWithoutEdgeCoverage;
            }

            /// <summary>按常规 UI 材质格式保存顶点。</summary>
            /// <param name="position">图层上的局部位置。</param>
            /// <param name="color">当前顶点颜色。</param>
            /// <param name="uv">当前顶点的纹理坐标。</param>
            internal void AddVertex(Vector2 position, Color32 color, Vector2 uv)
            {
                // 基础图元与经过 uGUI 特效的顶点共用同一个批次入口。
                AddVertex(new PackedVertex(position, color, uv));
            }

            /// <summary>保存含有抗锯齿参数的原始图元顶点。</summary>
            /// <param name="position">轮廓上的原始局部位置。</param>
            /// <param name="color">当前顶点颜色。</param>
            /// <param name="uv">由图元定义的纹理坐标或径向参数。</param>
            /// <param name="edgeCoverage">着色器识别图元和外扩方向所需的数据。</param>
            internal void AddCoverageVertex(Vector2 position, Color32 color, Vector2 uv, Vector2 edgeCoverage)
            {
                // 保持位置及颜色，边缘参数与原有纹理坐标使用同一通道。
                HasEdgeCoverage = true;
                AddVertex(new PackedVertex(position, color, uv, edgeCoverage));
            }

            /// <summary>追加网格特效输出的顶点并记录实际深度。</summary>
            /// <param name="vertex">当前特效修改后生成的顶点。</param>
            internal void AddEffectVertex(UIVertex vertex)
            {
                // 普通二维图元仍使用局部平面，特效写入的深度随实际顶点确定。
                float depth = vertex.position.z;
                if (Vertices.Count == 0) _depthMinimum = _depthMaximum = depth;
                else
                {
                    // 批次边界覆盖同一特效输出的任意深度范围。
                    _depthMinimum = Mathf.Min(_depthMinimum, depth);
                    _depthMaximum = Mathf.Max(_depthMaximum, depth);
                }

                // 其他通道沿用普通图元的打包和 XY 边界计算。
                AddVertex(new PackedVertex(vertex));
            }

            /// <summary>追加一个已经确定所有通道的顶点。</summary>
            /// <param name="vertex">当前图层采用的顶点数据。</param>
            private void AddVertex(PackedVertex vertex)
            {
                // 在写入时累计包围盒，提交阶段无需再次访问全部顶点。
                Vector2 position = vertex.Position;
                if (Vertices.Count == 0) _minimum = _maximum = position;
                else
                {
                    // 直接使用局部坐标计算批次可见区域。
                    _minimum = Vector2.Min(_minimum, position);
                    _maximum = Vector2.Max(_maximum, position);
                }

                // 顶点布局与现有动态 Canvas 网格一致。
                Vertices.Add(vertex);
            }

            /// <summary>写入一个三角形的顶点索引。</summary>
            /// <param name="a">第一个顶点下标。</param>
            /// <param name="b">第二个顶点下标。</param>
            /// <param name="c">第三个顶点下标。</param>
            internal void AddTriangle(int a, int b, int c)
            {
                // 索引在当前批次内连续追加。
                Indices.Add((ushort)a);
                Indices.Add((ushort)b);
                Indices.Add((ushort)c);
            }
        }

        /// <summary>对应现有 uGUI 顶点通道的交错数据。</summary>
        [StructLayout(LayoutKind.Sequential)]
        internal readonly struct PackedVertex
        {
            /// <summary>图层局部位置。</summary>
            private readonly Vector3 _position;

            /// <summary>UI 平面的默认法线。</summary>
            private readonly Vector3 _normal;

            /// <summary>默认材质的切线方向。</summary>
            private readonly Vector4 _tangent;

            /// <summary>顶点的四通道颜色。</summary>
            private readonly Color32 _color;

            /// <summary>第一组纹理坐标。</summary>
            private readonly Vector4 _uv0;

            /// <summary>第二组纹理坐标。</summary>
            private readonly Vector4 _uv1;

            /// <summary>第三组纹理坐标。</summary>
            private readonly Vector4 _uv2;

            /// <summary>第四组纹理坐标。</summary>
            private readonly Vector4 _uv3;

            /// <summary>写入一个当前图层使用的 UI 顶点。</summary>
            /// <param name="position">局部坐标。</param>
            /// <param name="color">顶点颜色。</param>
            /// <param name="uv">用于基本材质的纹理坐标。</param>
            /// <param name="edgeCoverage">默认材质使用的边缘参数，普通顶点为零。</param>
            internal PackedVertex(Vector2 position, Color32 color, Vector2 uv, Vector2 edgeCoverage = default)
            {
                // 默认法线、切线和附加通道与 VertexHelper 使用的值一致。
                this = default;
                _position = position;
                _normal = Vector3.back;
                _tangent = new Vector4(1f, 0f, 0f, -1f);
                _color = color;
                _uv0 = new Vector4(uv.x, uv.y, edgeCoverage.x, edgeCoverage.y);
            }

            /// <summary>用于累计 Canvas 批次边界的局部平面坐标。</summary>
            internal Vector2 Position => _position;

            /// <summary>保存 uGUI 特效输出的各个顶点通道。</summary>
            /// <param name="vertex">待写入的扩张后顶点。</param>
            internal PackedVertex(UIVertex vertex)
            {
                // 兼容自定义网格效果写入的法线、颜色、切线和纹理分量。
                _position = vertex.position;
                _normal = vertex.normal;
                _tangent = vertex.tangent;
                _color = vertex.color;
                _uv0 = vertex.uv0;
                _uv1 = vertex.uv1;
                _uv2 = vertex.uv2;
                _uv3 = vertex.uv3;
            }

            /// <summary>还原原始图元交给普通材质的顶点格式。</summary>
            /// <returns>保留原位置、颜色和原先纹理坐标的顶点。</returns>
            internal PackedVertex WithoutEdgeCoverage()
            {
                // 只在抗锯齿参数覆盖了原始纹理坐标时还原。
                if (_uv0.z == 0f && _uv0.w == 0f) return this;
                var uv = new Vector2(_uv0.x, _uv0.y);
                if (_uv0.z == FilledCutApex || _uv0.z == GapCutApex)
                {
                    // 实心扇区的圆心位于纹理中心。
                    uv = Vector2.one * 0.5f;
                }
                else if (_uv0.z >= MinimumRingCutMarker || (_uv0.z >= MinimumRingMarker && _uv0.z < FilledSectorMarker))
                {
                    // 圆环的负值对应内弧，正值对应外弧。
                    uv = _uv0.w < 0f ? Vector2.zero : Vector2.one;
                }

                // 普通材质沿用未外扩的几何位置。
                return new PackedVertex(_position, _color, uv);
            }

            /// <summary>将交错数据转换为 uGUI 网格效果使用的格式。</summary>
            /// <returns>具有相同通道值的标准顶点。</returns>
            internal UIVertex ToUiVertex()
            {
                // 按字段复制，保留默认与自定义材质读取的所有通道。
                return new UIVertex
                {
                    position = _position,
                    normal = _normal,
                    tangent = _tangent,
                    color = _color,
                    uv0 = _uv0,
                    uv1 = _uv1,
                    uv2 = _uv2,
                    uv3 = _uv3
                };
            }
        }
    }
}

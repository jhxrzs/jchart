using System.Collections.Generic;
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
        private const int MaxVerticesPerRegion = 60000;

        /// <summary>按写入顺序复用的几何批次。</summary>
        private readonly List<Batch> _batches = new List<Batch>();

        /// <summary>本轮已写入的批次数。</summary>
        internal int RegionCount { get; private set; }

        /// <summary>UV1.x 中标记实心扇区的固定值。</summary>
        private const float FilledSectorMarker = 10f;

        /// <summary>实心扇区起止边沿逆时针法线内缩时的标记基值。</summary>
        private const float FilledCounterclockwiseCut = 11f;

        /// <summary>实心扇区起止边沿顺时针法线内缩时的标记基值。</summary>
        private const float FilledClockwiseCut = 12f;

        /// <summary>实心扇区填充区与径向覆盖带共同使用的圆心标记。</summary>
        private const float FilledCutApex = 13f;

        /// <summary>覆盖带靠近填充区的圆心顶点标记。</summary>
        private const float GapCutApex = -14f;

        /// <summary>UV1.x 中将圆环弧角与线段法线区分开的偏移。</summary>
        private const float RingAngleBias = 6f;

        /// <summary>UV1.x 中圆环编码的下界。</summary>
        private const float MinimumRingMarker = 2f;

        /// <summary>圆环径向边编码的下界。</summary>
        private const float MinimumRingCutMarker = 16f;

        /// <summary>圆环径向边沿逆时针法线内缩时的弧角偏移。</summary>
        private const float RingCounterclockwiseCut = 20f;

        /// <summary>圆环径向边沿顺时针法线内缩时的弧角偏移。</summary>
        private const float RingClockwiseCut = 30f;

        /// <summary>将间隔边缘的法线角写入 UV1.x 的独立负值区间。</summary>
        private const float GapNormalAngleBias = 6f;

        /// <summary>重置本轮的数据并复用已经分配的批次。</summary>
        internal void Clear()
        {
            // 每个批次在下次实际使用前清空自身缓冲。
            RegionCount = 0;
            _elementAppearance = default;
            _elementKey = null;
            _elementName = null;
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
        /// <returns>写入该四边形的几何区域。</returns>
        private Batch AddQuad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color32 color, Vector4 uv)
        {
            // 两个三角形共享同一颜色和纹理，以及同一批次中的四个顶点。
            color = _elementAppearance.Color ?? color;
            var batch = GetBatch(4);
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

            // 写入实际颜色并在 UV1 记录两侧共同采用的外扩方向。
            color = _elementAppearance.Color ?? color;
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
        /// <param name="textureSpace">若材质读取整张图表的 UV，提供用于换算的图表尺寸。</param>
        internal void AddStrokePiece(Vector2 start, Vector2 end, in ChartStrokeJoin startJoin,
            in ChartStrokeJoin endJoin, Color32 color, Vector2? textureSpace = null)
        {
            // 每个线身使用同一颜色，批次之间继续用相同接头拼接。
            color = _elementAppearance.Color ?? color;
            var batch = GetBatch(4);
            int first = batch.Vertices.Count;
            AddStrokeVertex(batch, start, startJoin.OutgoingLower, in startJoin, color, 0f, -1, textureSpace);
            AddStrokeVertex(batch, start, startJoin.OutgoingUpper, in startJoin, color, 0f, 1, textureSpace);
            AddStrokeVertex(batch, end, endJoin.IncomingUpper, in endJoin, color, 1f, 1, textureSpace);
            AddStrokeVertex(batch, end, endJoin.IncomingLower, in endJoin, color, 1f, -1, textureSpace);
            batch.AddTriangle(first, first + 1, first + 2);
            batch.AddTriangle(first, first + 2, first + 3);
        }

        /// <summary>写入连接两条线身外边缘的斜切补面。</summary>
        /// <param name="center">两段相接的中心点。</param>
        /// <param name="join">由两段共用的描边接头。</param>
        /// <param name="color">补面的描边颜色。</param>
        /// <param name="textureSpace">若材质读取整张图表的 UV，提供用于换算的图表尺寸。</param>
        internal void AddStrokeBevel(Vector2 center, in ChartStrokeJoin join, Color32 color, Vector2? textureSpace = null)
        {
            // 普通斜接和路径端头已经由线身覆盖。
            if (join.BevelSide == 0) return;

            // 补面使用当前图元颜色，按线身原有边缘参数连接两侧外缘。
            color = _elementAppearance.Color ?? color;
            var batch = GetBatch(3);
            int first = batch.Vertices.Count;
            AddStrokeVertex(batch, center, join.IncomingLower, in join, color, 1f, -1, textureSpace);
            AddStrokeVertex(batch, center, join.IncomingUpper, in join, color, 1f, 1, textureSpace);
            if (join.BevelSide < 0)
            {
                // 下侧为外角时按入射下、入射上、出射下排列。
                AddStrokeVertex(batch, center, join.OutgoingLower, in join, color, 0f, -1, textureSpace);
                batch.AddTriangle(first, first + 1, first + 2);
            }
            else
            {
                // 上侧为外角时交换绕序，使补面朝向与线身一致。
                AddStrokeVertex(batch, center, join.OutgoingUpper, in join, color, 0f, 1, textureSpace);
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
        /// <param name="textureSpace">需要整图纹理坐标时的显示尺寸。</param>
        private static void AddStrokeVertex(Batch batch, Vector2 center, Vector2 offset,
            in ChartStrokeJoin join, Color32 color, float along, int side, Vector2? textureSpace)
        {
            // 默认描边按线段和侧边取样，整图材质按绘图区内的原始坐标取样。
            var position = center + offset;
            var uv = new Vector2(along, side < 0 ? 0f : 1f);
            var normal = join.GetEdgeNormal(offset, side);
            if (textureSpace.HasValue)
            {
                // 描边材质需要保留沿整张图表变化的 UV 与边缘侧别。
                var size = textureSpace.Value;
                uv = new Vector2(size.x > 0f ? position.x / size.x : 0f,
                    size.y > 0f ? position.y / size.y : 0f);
                if (normal != Vector2.zero) normal.x += side * 3f;
                batch.UsesSourceUv = true;
                batch.UsesPlotStroke = true;
            }
            batch.AddCoverageVertex(position, color, uv, normal);
        }

        /// <summary>为两采样点之间的独立填充区域保留沿图表连续的渐变 UV。</summary>
        /// <param name="start">前一个采样点的图层坐标。</param>
        /// <param name="end">后一个采样点的图层坐标。</param>
        /// <param name="startU">前一点在整个图表的横向纹理位置。</param>
        /// <param name="endU">后一点在整个图表的横向纹理位置。</param>
        /// <param name="color">区域的默认填充颜色。</param>
        internal void AddAreaStrip(Vector2 start, Vector2 end, float startU, float endU, Color32 color)
        {
            // 保留原来的填充底边和三角形方向。
            var region = AddQuad(new Vector2(start.x, 0f), start, end, new Vector2(end.x, 0f),
                color, new Vector4(startU, 0f, endU, 1f));
            region.UsesSourceUv = true;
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
            if (batch.Vertices.Count == 4)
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

        /// <summary>找到当前独立图元仍可写入的几何区域。</summary>
        /// <param name="vertices">本次将添加的顶点数量。</param>
        /// <returns>与当前身份相同且有容量的区域，或刚开始的新区域。</returns>
        private Batch GetBatch(int vertices)
        {
            // 只允许同一个有身份的图元共用区域，独立绘制命令分别建立组件。
            var current = RegionCount > 0 ? _batches[RegionCount - 1] : null;
            if (current != null && _elementKey.HasValue && System.Nullable.Equals(current.Element, _elementKey) &&
                current.Vertices.Count + vertices <= MaxVerticesPerRegion) return current;

            // 新图元遵照写入的顺序取得自己的几何和 Canvas 层级位置。
            if (RegionCount == _batches.Count) _batches.Add(new Batch());
            current = _batches[RegionCount++];
            current.Clear();
            current.Element = _elementKey;
            current.Name = _elementName;
            return current;
        }

        /// <summary>单个绘制对象读取的顶点、索引和布局范围。</summary>
        private sealed class Batch
        {
            /// <summary>负责绘制本区域的业务图元身份。</summary>
            internal ChartElementKey? Element { get; set; }

            /// <summary>来源为图元提供的可选层级名称。</summary>
            internal string Name { get; set; }

            /// <summary>原生 Image 直接使用的矩形尺寸。</summary>
            internal Rect ImageRect { get; set; }

            /// <summary>原生 Image 跟随数据时使用的颜色。</summary>
            internal Color32 ImageColor { get; set; }

            /// <summary>几何是否使用来源指定的完整纹理空间。</summary>
            internal bool UsesSourceUv { get; set; }

            /// <summary>是否使用整张绘图区取样的描边边缘参数。</summary>
            internal bool UsesPlotStroke { get; set; }

            /// <summary>按该图元的内部顺序保存的顶点。</summary>
            internal readonly List<UIVertex> Vertices = new List<UIVertex>();

            /// <summary>组成当前图元完整轮廓的三角形索引。</summary>
            internal readonly List<ushort> Indices = new List<ushort>();

            /// <summary>是否有实际顶点包含可由着色器读取的轮廓信息。</summary>
            internal bool HasEdgeCoverage { get; private set; }

            /// <summary>写入时累计出的局部范围下界。</summary>
            private Vector2 _minimum;

            /// <summary>写入时累计出的局部范围上界。</summary>
            private Vector2 _maximum;

            /// <summary>用于放置此图元的局部矩形。</summary>
            internal Rect Bounds => Rect.MinMaxRect(_minimum.x, _minimum.y, _maximum.x, _maximum.y);

            /// <summary>重置该区域以写入下一个图元。</summary>
            internal void Clear()
            {
                // 复用顶点和索引容量，第一枚新顶点会重设边界。
                Vertices.Clear();
                Indices.Clear();
                HasEdgeCoverage = false;
                UsesSourceUv = UsesPlotStroke = false;
                ImageRect = default;
            }

            /// <summary>写入可以由标准 UI 材质读取的顶点。</summary>
            /// <param name="position">图元在该层的局部位置。</param>
            /// <param name="color">当前顶点颜色。</param>
            /// <param name="uv">材质使用的纹理坐标。</param>
            internal void AddVertex(Vector2 position, Color32 color, Vector2 uv)
            {
                // 常规形状使用 Unity 的默认法线、切线和附加通道。
                var vertex = UIVertex.simpleVert;
                vertex.position = position;
                vertex.color = color;
                vertex.uv0 = uv;
                AddVertex(vertex);
            }

            /// <summary>写入含有柔化轮廓参数的顶点。</summary>
            /// <param name="position">轮廓在绘图区的原始位置。</param>
            /// <param name="color">当前顶点颜色。</param>
            /// <param name="uv">材质使用的纹理坐标。</param>
            /// <param name="edgeCoverage">绘制边缘时使用的方向或区间参数。</param>
            internal void AddCoverageVertex(Vector2 position, Color32 color, Vector2 uv, Vector2 edgeCoverage)
            {
                // UV0 独立传纹理，UV1 只向图元的边缘材质提供轮廓方向。
                HasEdgeCoverage = true;
                var vertex = UIVertex.simpleVert;
                vertex.position = position;
                vertex.color = color;
                vertex.uv0 = uv;
                vertex.uv1 = edgeCoverage;
                AddVertex(vertex);
            }

            /// <summary>追加一个已经确定所有通道的顶点。</summary>
            /// <param name="vertex">当前图层采用的顶点数据。</param>
            private void AddVertex(UIVertex vertex)
            {
                // 在写入时累计包围盒，提交阶段无需再次访问全部顶点。
                Vector2 position = vertex.position;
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

    }
}

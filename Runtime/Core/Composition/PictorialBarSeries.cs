using System;
using System.Collections.Generic;
using UnityEngine;

namespace JH
{
    /// <summary>象形柱可以重复使用的几种原生矢量轮廓。</summary>
    public enum PictorialSymbol
    {
        /// <summary>独立的方块。</summary>
        Block,

        /// <summary>四角形钻石符号。</summary>
        Diamond,

        /// <summary>六边形单元。</summary>
        Hexagon
    }

    /// <summary>复用各类柱槽并在实际数值区间重复绘制可裁切的图形符号。</summary>
    /// <typeparam name="TPoint">业务原始记录类型。</typeparam>
    public sealed class PictorialBarSeries<TPoint> : BarLayoutSeries<TPoint> where TPoint : struct
    {
        /// <summary>每个柱段能够生成的符号数量上限。</summary>
        private const int MaxSymbols = 128;

        /// <summary>正方轮廓在符号坐标内的顶点。</summary>
        private static readonly Vector2[] Block = { Vector2.zero, Vector2.up, Vector2.one, Vector2.right };

        /// <summary>菱形轮廓在符号坐标内的顶点。</summary>
        private static readonly Vector2[] Diamond = { new(0.5f, 0f), new(0f, 0.5f), new(0.5f, 1f), new(1f, 0.5f) };

        /// <summary>六边形轮廓在符号坐标内的顶点。</summary>
        private static readonly Vector2[] Hexagon =
        {
            new(0.5f, 0f), new(0f, 0.25f), new(0f, 0.75f), new(0.5f, 1f), new(1f, 0.75f), new(1f, 0.25f)
        };

        /// <summary>仅覆盖实际可见符号的交互区域。</summary>
        private readonly ChartAreaHits _areas = new();

        /// <summary>一个完整符号希望代表的轴单位。</summary>
        private float _unit = 10f;

        /// <summary>相邻符号之间的轴向间隔比例。</summary>
        private float _gap = 0.15f;

        /// <summary>当前重复的符号形状。</summary>
        private PictorialSymbol _symbol;

        /// <summary>最后一次提交的可见画面实际采用的单位。</summary>
        public double EffectiveUnit { get; private set; } = 10d;

        /// <summary>创建能使用分组、横向、堆叠或归一化布局的象形柱。</summary>
        /// <param name="id">绘图区中的唯一系列身份。</param>
        /// <param name="name">系列的可读名称。</param>
        /// <param name="group">该系列共享的柱槽布局方式。</param>
        /// <param name="mapper">从原始数据取得类目和值的规则。</param>
        /// <param name="color">符号的填充颜色。</param>
        /// <param name="identify">可选稳定记录身份。</param>
        /// <param name="storage">可选源记录存储。</param>
        public PictorialBarSeries(string id, string name, BarSeriesGroup group, IBarPointMapper<TPoint> mapper,
            Color color, Func<TPoint, long> identify = null, IList<TPoint> storage = null)
            : base(id, name, group, mapper, color, identify, storage)
        {
        }

        /// <summary>配置符号轮廓、目标单位和相邻符号间隔。</summary>
        /// <param name="symbol">每个轴向间隔所绘制的形状。</param>
        /// <param name="unit">希望由一个完整符号代表的正数单位。</param>
        /// <param name="gap">在每个完整间隔尾部保留的空白比例。</param>
        public void SetSymbol(PictorialSymbol symbol, float unit, float gap = 0.15f)
        {
            // 每种轮廓均使用相同单位和间隔定义。
            if (!float.IsFinite(unit) || unit <= 0f) throw new ArgumentOutOfRangeException(nameof(unit));
            if (!float.IsFinite(gap) || gap < 0f || gap >= 1f) throw new ArgumentOutOfRangeException(nameof(gap));
            if (symbol < PictorialSymbol.Block || symbol > PictorialSymbol.Hexagon)
                throw new ArgumentOutOfRangeException(nameof(symbol));
            _symbol = symbol;
            _unit = unit;
            _gap = gap;
            RequestRefresh();
        }

        /// <summary>在各实际柱槽的覆盖区域输出完整或不足一个单位的符号。</summary>
        /// <param name="frame">当前绘图区与坐标跨度。</param>
        protected override void Present(ChartFrame frame)
        {
            // 单个巨大的轴向值不会导致重复次数失控。
            double unit = _unit;
            bool horizontal = Group.Orientation == BarChartOrientation.Horizontal;
            foreach (var column in Columns)
            {
                // 增大实际单位时同一系列各柱保持同一换算关系。
                double extent = horizontal ? (double)column.End.x - column.Start.x : (double)column.End.y - column.Start.y;
                unit = Math.Max(unit, Math.Abs(extent) / MaxSymbols);
            }

            // 仅在两根绑定轴都可用时构建这次画面的符号。
            var graphic = (ChartGeometryGraphic)Graphic;
            var geometry = graphic.BeginFrame();
            _areas.Begin();
            var axes = Group.Axes;
            if (frame.TryGetProjection(axes.Horizontal, axes.Vertical, out var projection))
            {
                // 象形图和实心柱可以参加同一组槽位的计算。
                foreach (var column in Columns) DrawColumn(geometry, projection, column, horizontal, unit);
            }

            // 实际单位、网格与可见拾取在同次提交中更新。
            graphic.CommitFrame();
            EffectiveUnit = unit;
            _areas.Commit();
        }

        /// <summary>沿一个柱段添加经过数值边界和类目边界共同裁切的符号。</summary>
        /// <param name="geometry">本轮画布批次。</param>
        /// <param name="projection">两根轴的投影。</param>
        /// <param name="column">来自公用布局的柱段及源数据。</param>
        /// <param name="horizontal">是否沿横向轴重复铺放。</param>
        /// <param name="unit">一个间隔的实际数值长度。</param>
        private void DrawColumn(ChartGeometry geometry, ChartProjection projection, BarColumn column, bool horizontal, double unit)
        {
            // 将槽宽和值方向分开计算，堆叠负值时从起点向反方向展开。
            double category = horizontal ? column.Start.y : column.Start.x;
            double width = (horizontal ? column.End.y : column.End.x) - category;
            double start = horizontal ? column.Start.x : column.Start.y;
            double end = horizontal ? column.End.x : column.End.y;
            if (width <= 0d || start == end) return;
            double signedUnit = start < end ? unit : -unit;

            // 在图符归一化坐标中裁剪类目宽度，反向轴仍支持相同的轮廓。
            var categoryRange = horizontal ? projection.YRange : projection.XRange;
            var valueRange = horizontal ? projection.XRange : projection.YRange;
            double left = Math.Max(0d, (Math.Min(categoryRange.x, categoryRange.y) - category) / width);
            double right = Math.Min(1d, (Math.Max(categoryRange.x, categoryRange.y) - category) / width);
            if (left >= right) return;

            // 预先截取可能可见的符号编号，避免循环处理完全离开绘图区的形状。
            double viewStart = ((double)valueRange.x - start) / signedUnit;
            double viewEnd = ((double)valueRange.y - start) / signedUnit;
            double first = Math.Max(0d, Math.Min(viewStart, viewEnd));
            double last = Math.Min((end - start) / signedUnit, Math.Max(viewStart, viewEnd));
            if (first >= last) return;
            int begin = Math.Max(0, (int)Math.Floor(first));
            int count = Math.Min(MaxSymbols, (int)Math.Ceiling(last));
            var shape = _symbol == PictorialSymbol.Diamond ? Diamond : _symbol == PictorialSymbol.Hexagon ? Hexagon : Block;
            var hit = new ChartHit(Id, column.Origin.Index, new Vector2(column.Category, column.Origin.Value),
                0f, column.Origin.Id);

            // 安全地重用同一段裁切缓冲来绘制各个符号。
            Span<Vector2> polygon = stackalloc Vector2[12];
            Span<Vector2> buffer = stackalloc Vector2[12];
            for (int index = begin; index < count; index++)
            {
                // 尾端剩余小于完整符号时，保留轮廓的实际可见部分。
                float bottom = (float)Math.Max(0d, (first - index) / (1d - _gap));
                float top = (float)Math.Min(1d, (last - index) / (1d - _gap));
                if (bottom >= top) continue;
                shape.AsSpan().CopyTo(polygon);
                int corners = Clip(polygon, shape.Length, buffer, 0, (float)left, true);
                corners = Clip(buffer, corners, polygon, 0, (float)right, false);
                corners = Clip(polygon, corners, buffer, 1, bottom, true);
                corners = Clip(buffer, corners, polygon, 1, top, false);
                if (corners < 3) continue;

                // 将剩余多边形映射到局部 Canvas，再以同一组面片参与交互。
                for (int corner = 0; corner < corners; corner++)
                {
                    // 避免将超出有限轴值范围的中间计算结果交给投影。
                    float categoryValue = (float)(category + width * polygon[corner].x);
                    float value = (float)(start + signedUnit * (index + (1d - _gap) * polygon[corner].y));
                    polygon[corner] = projection.Project(horizontal ? new Vector2(value, categoryValue) : new Vector2(categoryValue, value));
                }

                // 凸轮廓可以用第一个顶点构造一连串可拾取的三角形。
                for (int corner = 2; corner < corners; corner++)
                {
                    // 共享轮廓的实际渲染与命中区域。
                    geometry.AddTriangle(polygon[0], polygon[corner - 1], polygon[corner], Color);
                    _areas.AddTriangle(polygon[0], polygon[corner - 1], polygon[corner], hit);
                }
            }
        }

        /// <summary>用水平或垂直半平面裁切一个符号轮廓。</summary>
        /// <param name="input">提供有效顶点的上轮缓冲。</param>
        /// <param name="count">输入有效顶点数。</param>
        /// <param name="output">接收裁切结果的独立缓冲。</param>
        /// <param name="axis">需要比较的横向或纵向分量。</param>
        /// <param name="limit">符号归一化坐标内的边界。</param>
        /// <param name="greater">是否保留大于等于当前边界的一侧。</param>
        /// <returns>新轮廓的有效顶点数。</returns>
        private static int Clip(ReadOnlySpan<Vector2> input, int count, Span<Vector2> output, int axis, float limit,
            bool greater)
        {
            // 空轮廓无需再参加剩余平面裁切。
            if (count == 0) return 0;
            int written = 0;
            var previous = input[count - 1];
            bool previousInside = greater ? previous[axis] >= limit : previous[axis] <= limit;
            for (int index = 0; index < count; index++)
            {
                // 跨界时插入交点，保留内部顶点与原折线顺序。
                var current = input[index];
                bool inside = greater ? current[axis] >= limit : current[axis] <= limit;
                if (inside != previousInside && previous[axis] != limit && current[axis] != limit)
                    output[written++] = Vector2.LerpUnclamped(previous, current, (limit - previous[axis]) / (current[axis] - previous[axis]));
                if (inside) output[written++] = current;
                previous = current;
                previousInside = inside;
            }

            // 后续步骤只读取本次写入范围。
            return written;
        }

        /// <summary>拾取已显示符号所代表的原始柱值。</summary>
        /// <param name="localPoint">Canvas 图层中的指针位置。</param>
        /// <param name="radius">通用交互容差，象形柱采用可见面积。</param>
        /// <param name="hit">源数据索引、类目和实际幅值。</param>
        /// <returns>指针覆盖真正显示的符号时返回 true。</returns>
        protected override bool TryHit(Vector2 localPoint, float radius, out ChartHit hit)
        {
            // 符号之间的间隔和菱形的空白外角不产生命中。
            return _areas.TryHit(localPoint, out hit);
        }
    }
}

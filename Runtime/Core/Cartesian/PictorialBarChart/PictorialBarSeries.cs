using System;
using System.Collections.Generic;
using UnityEngine;

namespace JH
{
    /// <summary>复用各类柱槽并在实际数值区间重复绘制可裁切的图形符号。</summary>
    /// <typeparam name="TPoint">业务原始记录类型。</typeparam>
    public sealed class PictorialBarSeries<TPoint> : BarLayoutSeries<TPoint> where TPoint : struct
    {
#if !NET_STANDARD_2_1
        /// <summary>旧版 Unity 用于裁剪输入的可复用顶点缓冲。</summary>
        private readonly Vector2[] _clipPolygon = new Vector2[12];

        /// <summary>旧版 Unity 用于接收裁剪结果的可复用顶点缓冲。</summary>
        private readonly Vector2[] _clipBuffer = new Vector2[12];
#endif

        /// <summary>每个柱段能够生成的符号数量上限。</summary>
        private const int MaxSymbols = 128;

        /// <summary>正方轮廓在符号坐标内的顶点。</summary>
        private static readonly Vector2[] Block = { Vector2.zero, Vector2.up, Vector2.one, Vector2.right };

        /// <summary>菱形轮廓在符号坐标内的顶点。</summary>
        private static readonly Vector2[] Diamond = { new Vector2(0.5f, 0f), new Vector2(0f, 0.5f), new Vector2(0.5f, 1f), new Vector2(1f, 0.5f) };

        /// <summary>六边形轮廓在符号坐标内的顶点。</summary>
        private static readonly Vector2[] Hexagon =
        {
            new Vector2(0.5f, 0f), new Vector2(0f, 0.25f), new Vector2(0f, 0.75f), new Vector2(0.5f, 1f), new Vector2(1f, 0.75f), new Vector2(1f, 0.25f)
        };

        /// <summary>底边在数值起点、尖端在数值终点的归一化三角形。</summary>
        private static readonly Vector2[] Triangle =
        {
            Vector2.zero, new Vector2(0.5f, 1f), Vector2.right
        };

        /// <summary>按 <see cref="PictorialSymbol"/> 枚举值保存的归一化轮廓。</summary>
        private static readonly Vector2[][] Shapes = { Block, Diamond, Hexagon, Triangle };

        /// <summary>仅覆盖实际可见符号的交互区域。</summary>
        private readonly ChartAreaHits _areas = new ChartAreaHits();

        /// <summary>一个完整符号希望代表的轴单位。</summary>
        private float _unit = 10f;

        /// <summary>相邻符号之间的轴向间隔比例。</summary>
        private float _gap = 0.15f;

        /// <summary>未单独指定形状的类目使用的符号。</summary>
        private PictorialSymbol _symbol;

        /// <summary>按业务类目标识保存单根柱子使用的符号。</summary>
        private Dictionary<string, PictorialSymbol> _categorySymbols;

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

        /// <summary>配置默认符号和各类目共用的重复间隔。</summary>
        /// <param name="symbol">未指定独立轮廓的类目使用的形状。</param>
        /// <param name="unit">希望由一个完整符号代表的正数单位。</param>
        /// <param name="gap">在每个完整间隔尾部保留的空白比例。</param>
        public void SetSymbol(PictorialSymbol symbol, float unit, float gap = 0.15f)
        {
            // 所有类目共用同一个数值单位和间隔比例。
            if (!ChartRuntimeCompatibility.IsFinite(unit) || unit <= 0f) throw new ArgumentOutOfRangeException(nameof(unit));
            if (!ChartRuntimeCompatibility.IsFinite(gap) || gap < 0f || gap >= 1f) throw new ArgumentOutOfRangeException(nameof(gap));
            ValidateSymbol(symbol);

            // 更新默认轮廓及共用的重复参数，再请求重画。
            _symbol = symbol;
            _unit = unit;
            _gap = gap;
            RequestRefresh();
        }

        /// <summary>为指定类目的柱子分配独立的符号形状。</summary>
        /// <param name="categoryId">类目轴上的业务标识。</param>
        /// <param name="symbol">该类目重复绘制的符号。</param>
        public void SetCategorySymbol(string categoryId, PictorialSymbol symbol)
        {
            // 以稳定的业务标识保存形状，类目重排时继续跟随原来的记录。
            if (string.IsNullOrWhiteSpace(categoryId)) throw new ArgumentException("类目标识不能为空。", nameof(categoryId));
            ValidateSymbol(symbol);

            // 首次使用独立形状时才建立索引，并通知绘图区刷新。
            if (_categorySymbols == null)
                _categorySymbols = new Dictionary<string, PictorialSymbol>(StringComparer.Ordinal);
            _categorySymbols[categoryId] = symbol;
            RequestRefresh();
        }

        /// <summary>检查符号是否有对应的几何轮廓。</summary>
        /// <param name="symbol">需要检查的符号。</param>
        private static void ValidateSymbol(PictorialSymbol symbol)
        {
            // 拒绝越界枚举值，保证提交时能够使用同一轮廓索引。
            if ((uint)symbol >= (uint)Shapes.Length) throw new ArgumentOutOfRangeException(nameof(symbol));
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
                // 只有配置过独立形状时才读取类目轴，每个柱槽的位置对应当前类目顺序。
                var categories = _categorySymbols == null ? null :
                    Chart.GetAxis(horizontal ? axes.Vertical : axes.Horizontal)?.Categories;
                foreach (var column in Columns)
                {
                    // 以类目标识查找独立轮廓，其余柱槽使用默认轮廓。
                    var symbol = _symbol;
                    int categoryIndex = (int)column.Category;
                    if (categories != null && (uint)categoryIndex < (uint)categories.Count &&
                        _categorySymbols.TryGetValue(categories[categoryIndex].Id, out var configured))
                        symbol = configured;

                    // 柱槽布局、间隔和尾端裁切继续使用系列共用的参数。
                    DrawColumn(geometry, projection, column, horizontal, unit, symbol);
                }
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
        /// <param name="symbol">当前柱段共用的默认符号形状。</param>
        private void DrawColumn(ChartGeometry geometry, ChartProjection projection, BarColumn column, bool horizontal,
            double unit, PictorialSymbol symbol)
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

            // 所有符号均返回这根柱子对应的原始记录。
            var hit = new ChartHit(Id, column.Origin.Index, new Vector2(column.Category, column.Origin.Value),
                0f, column.Origin.Id);

            // 安全地重用同一段裁切缓冲来绘制各个符号。
#if NET_STANDARD_2_1
            Span<Vector2> polygon = stackalloc Vector2[12];
            Span<Vector2> buffer = stackalloc Vector2[12];
#else
            var polygon = _clipPolygon;
            var buffer = _clipBuffer;
#endif
            for (int index = begin; index < count; index++)
            {
                // 尾端剩余小于完整符号时，保留轮廓的实际可见部分。
                float bottom = (float)Math.Max(0d, (first - index) / (1d - _gap));
                float top = (float)Math.Min(1d, (last - index) / (1d - _gap));
                if (bottom >= top) continue;

                // 单枚符号的轮廓和材质覆盖随记录及重复序号确定。
                using (var element = geometry.BeginElement(this, column.Origin.Id, ChartElementRole.Symbol, index))
                {
                    // 当前业务记录未覆盖形状时沿用类目样式。
                    int shapeIndex = element.Shape ?? (int)symbol;
                    var shape = Shapes[(uint)shapeIndex < (uint)Shapes.Length ? shapeIndex : (int)symbol];
#if NET_STANDARD_2_1
                    shape.AsSpan().CopyTo(polygon);
#else
                    Array.Copy(shape, polygon, shape.Length);
#endif
                    int corners = ChartPolygonClip.Clip(polygon, shape.Length, buffer, 0, (float)left, true);
                    corners = ChartPolygonClip.Clip(buffer, corners, polygon, 0, (float)right, false);
                    corners = ChartPolygonClip.Clip(polygon, corners, buffer, 1, bottom, true);
                    corners = ChartPolygonClip.Clip(buffer, corners, polygon, 1, top, false);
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

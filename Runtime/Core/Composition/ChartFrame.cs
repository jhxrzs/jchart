using System.Collections.Generic;
using UnityEngine;

namespace JH
{
    /// <summary>
    ///  一次刷新中各坐标轴的数值范围汇总。
    /// </summary>
    public readonly struct ChartRangeCollector
    {
        /// <summary>当前绘图区管理的轴。</summary>
        private readonly IReadOnlyDictionary<string, ChartAxis> _axes;

        /// <summary>用当前绘图区的轴建立范围收集器。</summary>
        /// <param name="axes">按标识查询的坐标轴。</param>
        internal ChartRangeCollector(IReadOnlyDictionary<string, ChartAxis> axes)
        {
            // 收集器的有效期限定在当前准备阶段。
            _axes = axes;
        }

        /// <summary>确认系列绑定的两根轴都已注册且方向正确。</summary>
        /// <param name="binding">系列的 Cartesian 轴绑定。</param>
        /// <returns>当前绘图区可以为此绑定解析范围时返回 true。</returns>
        public bool HasAxes(ChartAxisBinding binding)
        {
            // 只有能形成当前投影的系列才会贡献自己的范围。
            return _axes != null && binding.Horizontal != null && binding.Vertical != null &&
                _axes.TryGetValue(binding.Horizontal, out var horizontal) && horizontal.IsHorizontal &&
                _axes.TryGetValue(binding.Vertical, out var vertical) && !vertical.IsHorizontal;
        }

        /// <summary>向指定坐标轴贡献数据范围。</summary>
        /// <param name="axisId">系列绑定的轴标识。</param>
        /// <param name="range">两个轴值端点。</param>
        public void Include(string axisId, Vector2 range)
        {
            // 轴尚未添加时，其他已绑定系列仍正常准备范围。
            if (axisId != null && _axes != null && _axes.TryGetValue(axisId, out var axis)) axis.Include(range);
        }
    }

    /// <summary>
    ///  单次绘制中使用的局部绘图区和坐标系。
    /// </summary>
    public readonly struct ChartFrame
    {
        /// <summary>在本轮提交阶段读取的轴。</summary>
        private readonly IReadOnlyDictionary<string, ChartAxis> _axes;

        /// <summary>同尺寸叠放的图层使用的局部尺寸。</summary>
        internal Vector2 Size { get; }

        /// <summary>本轮用于所有图层动画的统一时间。</summary>
        public double TimeSeconds { get; }

        /// <summary>相对于图层左下角的有效绘图区。</summary>
        public Rect PlotRect { get; }

        /// <summary>创建当前绘制阶段的上下文。</summary>
        /// <param name="size">包含轴标签与边距的图层尺寸。</param>
        /// <param name="plotRect">应用边距后的绘图区。</param>
        /// <param name="axes">按标识绑定的轴。</param>
        internal ChartFrame(Vector2 size, Rect plotRect, IReadOnlyDictionary<string, ChartAxis> axes)
        {
            // 图层共用本轮绘图区，在提交期间读取已解析的轴范围。
            Size = size;
            PlotRect = plotRect;
            _axes = axes;
            TimeSeconds = Application.isPlaying ? ChartRuntimeCompatibility.Realtime : 0d;
        }

        /// <summary>根据两根已绑定的数值轴创建二维投影。</summary>
        /// <param name="horizontalAxisId">负责 X 值的轴标识。</param>
        /// <param name="verticalAxisId">负责 Y 值的轴标识。</param>
        /// <param name="projection">当前图层可保留的值类型投影。</param>
        /// <returns>两根轴存在且方向正确时返回 true。</returns>
        public bool TryGetProjection(string horizontalAxisId, string verticalAxisId, out ChartProjection projection)
        {
            // 两根轴必须存在并分别承担横向和纵向映射。
            if (_axes != null && horizontalAxisId != null && verticalAxisId != null &&
                _axes.TryGetValue(horizontalAxisId, out var horizontal) && horizontal.IsHorizontal &&
                _axes.TryGetValue(verticalAxisId, out var vertical) && !vertical.IsHorizontal)
            {
                // 复制范围值，图层可在 Canvas 重建或命中查询时继续使用。
                projection = new ChartProjection(new BoundaryHandler.Projection(Size, PlotRect.position,
                    PlotRect.size, horizontal.Range, vertical.Range));
                return true;
            }

            // 当前图层缺少有效的轴绑定。
            projection = default;
            return false;
        }
    }

    /// <summary>
    ///  确定一次渲染所使用的二维范围与局部坐标转换。
    /// </summary>
    public readonly struct ChartProjection
    {
        /// <summary>现有 uGUI 绘图所使用的有限坐标运算。</summary>
        internal BoundaryHandler.Projection Value { get; }

        /// <summary>X 轴的有效范围。</summary>
        public Vector2 XRange => Value.XRange;

        /// <summary>Y 轴的有效范围。</summary>
        public Vector2 YRange => Value.YRange;

        /// <summary>保存一轮渲染使用的坐标映射。</summary>
        /// <param name="value">投影的局部绘图参数。</param>
        internal ChartProjection(BoundaryHandler.Projection value)
        {
            // 包装既有投影，避免各图层重复实现坐标数学。
            Value = value;
        }

        /// <summary>把数值坐标转换为图层内的局部坐标。</summary>
        /// <param name="axisPoint">系列发来的轴坐标。</param>
        /// <returns>相对于图层左下角的局部坐标。</returns>
        public Vector2 Project(Vector2 axisPoint)
        {
            // 使用已解析的双轴范围映射到有效绘图区。
            return Value.GetOsPositionByOriginPoint(axisPoint);
        }

        /// <summary>截取数值矩形在当前绘图区内的部分。</summary>
        /// <param name="a">矩形的一角。</param>
        /// <param name="b">矩形的对角。</param>
        /// <param name="rect">当前实际可见的局部矩形。</param>
        /// <returns>裁剪后仍有面积时返回 true。</returns>
        public bool TryProjectRect(Vector2 a, Vector2 b, out Rect rect)
        {
            // 两轴分别求交集，避免把整根不可见的柱子移动到边缘。
            rect = default;
            if (!ClipInterval(a.x, b.x, XRange, out var x) ||
                !ClipInterval(a.y, b.y, YRange, out var y)) return false;

            // 反向轴仍输出方向正常的局部绘制矩形。
            var first = Project(new Vector2(x.x, y.x));
            var second = Project(new Vector2(x.y, y.y));
            var low = Vector2.Min(first, second);
            var high = Vector2.Max(first, second);
            rect = Rect.MinMaxRect(low.x, low.y, high.x, high.y);
            return rect.width > 0f && rect.height > 0f;
        }

        /// <summary>投影两个精度高于业务轴坐标的 X 轴端点。</summary>
        /// <param name="left">待显示柱形的较小端点。</param>
        /// <param name="right">待显示柱形的较大端点。</param>
        /// <param name="span">排序后的屏幕局部横向边界。</param>
        /// <returns>柱槽有实际宽度时返回 true。</returns>
        internal bool TryProjectHorizontalInterval(double left, double right, out Vector2 span)
        {
            // 在转回 float 之前完成范围裁剪和比例换算。
            var axis = XRange;
            left = System.Math.Max(left, Mathf.Min(axis.x, axis.y));
            right = System.Math.Min(right, Mathf.Max(axis.x, axis.y));
            span = default;
            if (left >= right) return false;

            // 排序屏幕端点，支持反向轴和极窄柱槽。
            float a = Value.ProjectPlotX(left);
            float b = Value.ProjectPlotX(right);
            span = new Vector2(Mathf.Min(a, b), Mathf.Max(a, b));
            return span.x < span.y;
        }

        /// <summary>将一个垂直区间裁切并投影到实际绘图区。</summary>
        /// <param name="first">柱形起始轴值。</param>
        /// <param name="second">柱形结束轴值。</param>
        /// <param name="span">排序后的屏幕局部纵向边界。</param>
        /// <returns>区间与当前视窗相交时返回 true。</returns>
        internal bool TryProjectVerticalInterval(float first, float second, out Vector2 span)
        {
            // 单值交集仍能用于绘制持平蜡烛，因此允许两个端点相等。
            span = default;
            if (!ClipInterval(first, second, YRange, out var y)) return false;
            float a = Project(new Vector2(XRange.x, y.x)).y;
            float b = Project(new Vector2(XRange.x, y.y)).y;
            span = new Vector2(Mathf.Min(a, b), Mathf.Max(a, b));
            return true;
        }

        /// <summary>取一个待绘制区间在轴范围中的可见部分。</summary>
        /// <param name="first">待绘制的第一个端点。</param>
        /// <param name="second">待绘制的第二个端点。</param>
        /// <param name="axis">有效轴范围。</param>
        /// <param name="result">两个区间的交集。</param>
        /// <returns>两个区间在当前轴上相交时返回 true。</returns>
        private static bool ClipInterval(float first, float second, Vector2 axis, out Vector2 result)
        {
            // 先规范数值方向，再取区间交集。
            float low = Mathf.Max(Mathf.Min(first, second), Mathf.Min(axis.x, axis.y));
            float high = Mathf.Min(Mathf.Max(first, second), Mathf.Max(axis.x, axis.y));
            result = new Vector2(low, high);
            return ChartRuntimeCompatibility.IsFinite(low) && ChartRuntimeCompatibility.IsFinite(high) && low <= high;
        }

        /// <summary>判断原始数值点是否位于当前可见范围。</summary>
        /// <param name="axisPoint">要检查的轴值。</param>
        /// <returns>两个分量均在有效范围内时返回 true。</returns>
        public bool Contains(Vector2 axisPoint)
        {
            // 尊重反向轴，恒定轴采用已有的居中行为。
            return ContainsValue(axisPoint.x, XRange) && ContainsValue(axisPoint.y, YRange);
        }

        /// <summary>裁剪轴值线段并返回它在图层上真正可见的部分。</summary>
        /// <param name="first">原始线段起点。</param>
        /// <param name="second">原始线段终点。</param>
        /// <param name="start">裁剪后的局部起点。</param>
        /// <param name="end">裁剪后的局部终点。</param>
        /// <returns>线段与当前绘图区相交时返回 true。</returns>
        public bool TryProjectSegment(Vector2 first, Vector2 second, out Vector2 start, out Vector2 end)
        {
            // 只需要可见位置的图种可以省略裁剪比例。
            return TryProjectSegment(first, second, out start, out end, out _, out _);
        }

        /// <summary>同时取得线段裁剪后的局部位置及其原始参数。</summary>
        /// <param name="first">裁剪前的第一个业务坐标。</param>
        /// <param name="second">裁剪前的第二个业务坐标。</param>
        /// <param name="start">裁剪后局部线段的起点。</param>
        /// <param name="end">裁剪后局部线段的终点。</param>
        /// <param name="from">起点在原始未裁剪线段上的参数。</param>
        /// <param name="to">终点在原始未裁剪线段上的参数。</param>
        /// <returns>线段与当前投影范围有交集时返回 true。</returns>
        internal bool TryProjectSegment(Vector2 first, Vector2 second, out Vector2 start, out Vector2 end,
            out double from, out double to)
        {
            // 常见情况下两端均可见，无需进行区间剪裁。
            from = 0d;
            to = 1d;
            if (Contains(first) && Contains(second))
            {
                // 两端按同一坐标映射提交给图形层。
                start = Project(first);
                end = Project(second);
                return true;
            }

            // 在轴值空间用双精度截取线段，避免超宽数据先被错误夹到边缘。
            if (ClipAxis(first.x, second.x, XRange, ref from, ref to) &&
                ClipAxis(first.y, second.y, YRange, ref from, ref to))
            {
                // 区间交集确定线段在当前显示区域内的实际起止点。
                start = Project(Interpolate(first, second, from));
                end = Project(Interpolate(first, second, to));
                return true;
            }

            // 两端及中间均不可见时不画图元。
            start = end = default;
            return false;
        }

        /// <summary>判断有限的轴值是否处在端点之间。</summary>
        /// <param name="value">当前轴值。</param>
        /// <param name="range">已解析的轴范围。</param>
        /// <returns>可在本轴显示时返回 true。</returns>
        private static bool ContainsValue(float value, Vector2 range)
        {
            // 单值范围仅显示该值，合法数据仍由投影放到中间。
            return ChartRuntimeCompatibility.IsFinite(value) &&
                value >= Mathf.Min(range.x, range.y) && value <= Mathf.Max(range.x, range.y);
        }

        /// <summary>求当前轴覆盖的线段比例区间。</summary>
        /// <param name="a">原始起点的轴值。</param>
        /// <param name="b">原始终点的轴值。</param>
        /// <param name="range">当前轴值范围。</param>
        /// <param name="from">累计得到的起始比例。</param>
        /// <param name="to">累计得到的结束比例。</param>
        /// <returns>两轴限制仍有交集时返回 true。</returns>
        private static bool ClipAxis(float a, float b, Vector2 range, ref double from, ref double to)
        {
            // 与边缘平行的线段必须本来就在该轴的可见范围内。
            if (!ChartRuntimeCompatibility.IsFinite(a) || !ChartRuntimeCompatibility.IsFinite(b)) return false;
            if (a == b) return ContainsValue(a, range);

            // 两个边缘分别提供一个比例，以交集限制可见区间。
            double delta = (double)b - a;
            double edgeA = ((double)range.x - a) / delta;
            double edgeB = ((double)range.y - a) / delta;
            from = System.Math.Max(from, System.Math.Min(edgeA, edgeB));
            to = System.Math.Min(to, System.Math.Max(edgeA, edgeB));
            return from <= to;
        }

        /// <summary>将截取比例还原成原始线段上的二维值。</summary>
        /// <param name="first">原始起点。</param>
        /// <param name="second">原始终点。</param>
        /// <param name="fraction">截取比例。</param>
        /// <returns>用于坐标投影的轴值。</returns>
        private static Vector2 Interpolate(Vector2 first, Vector2 second, double fraction)
        {
            // 用双精度计算中间差值，兼容远距且有限的端点。
            return new Vector2((float)(first.x + ((double)second.x - first.x) * fraction),
                (float)(first.y + ((double)second.y - first.y) * fraction));
        }

        /// <summary>把图层上的局部坐标转换为绘图区比例。</summary>
        /// <param name="localPoint">相对于图层左下角的点。</param>
        /// <returns>用于悬停或裁剪的归一化坐标。</returns>
        public Vector2 GetUV(Vector2 localPoint)
        {
            // 同一份投影能让交互与可见几何对齐。
            return Value.GetUVByOsPosition(localPoint);
        }
    }
}

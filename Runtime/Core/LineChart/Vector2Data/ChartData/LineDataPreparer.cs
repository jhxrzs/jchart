using System.Collections.Generic;
using UnityEngine;

namespace JH
{
    /// <summary>
    ///  供渲染和坐标轴同步读取的折线绘制数据。
    /// </summary>
    internal readonly struct LinePlot
    {
        /// <summary>
        ///  沿折线顺序排列的轴坐标，在下一次准备前保持有效。
        /// </summary>
        internal IReadOnlyList<Vector2> Points { get; }

        /// <summary>
        ///  降采样前的 X 轴最小值与最大值。
        /// </summary>
        internal Vector2 XRange { get; }

        /// <summary>
        ///  降采样前的 Y 轴最小值与最大值。
        /// </summary>
        internal Vector2 YRange { get; }

        /// <summary>
        ///  记录一轮刷新使用的轴数据和范围。
        /// </summary>
        /// <param name="points">准备层持有的有序轴坐标缓冲。</param>
        /// <param name="minimum">本轮双轴范围的下界。</param>
        /// <param name="maximum">本轮双轴范围的上界。</param>
        internal LinePlot(IReadOnlyList<Vector2> points, Vector2 minimum, Vector2 maximum)
        {
            // 坐标轴和折线共享同一轮准备的结果。
            Points = points;
            XRange = new Vector2(minimum.x, maximum.x);
            YRange = new Vector2(minimum.y, maximum.y);
        }
    }

    /// <summary>
    ///  折线渲染器和坐标轴通过此接口读取同一批折线坐标和轴范围。
    /// </summary>
    internal interface ILinePlotSource
    {
        /// <summary>
        ///  当前准备完成的折线数据。
        /// </summary>
        LinePlot Plot { get; }
    }

    /// <summary>
    ///  将一批原始记录转换为有序的折线轴坐标与范围。
    /// </summary>
    /// <typeparam name="TPoint">图表存储的原始记录类型。</typeparam>
    internal sealed class LineDataPreparer<TPoint> where TPoint : struct
    {
        /// <summary>
        ///  乱序输入需要排序时使用的原始点缓冲。
        /// </summary>
        private readonly List<TPoint> _sorted = new List<TPoint>();

        /// <summary>
        ///  各次刷新复用的轴坐标缓冲。
        /// </summary>
        private readonly List<Vector2> _axisPoints = new List<Vector2>();

        /// <summary>
        ///  按系列的顺序组装本轮折线数据。
        /// </summary>
        /// <param name="data">按写入顺序保存的原始记录。</param>
        /// <param name="order">确定折线绘制顺序的比较器。</param>
        /// <param name="mapper">将原始记录转换成轴坐标的映射。</param>
        /// <returns>本轮的折线数据和轴范围。</returns>
        internal LinePlot Prepare(IReadOnlyList<TPoint> data, IComparer<TPoint> order, ILinePointMapper<TPoint> mapper)
        {
            // 释放上轮乱序缓冲持有的记录，同时保留容量。
            _sorted.Clear();

            // 连续上报的时序数据通常已经有序，保留上一条记录以减少窗口读取。
            var previous = data.Count > 1 ? data[0] : default;
            for (int index = 1; index < data.Count; index++)
            {
                // 已经有序时只更新下一轮比较的前一条记录。
                var current = data[index];
                if (order.Compare(previous, current) <= 0)
                {
                    previous = current;
                    continue;
                }

                // 首个逆序点出现时才复制全量记录并排序。
                for (int sourceIndex = 0; sourceIndex < data.Count; sourceIndex++)
                {
                    // 保留原始窗口的写入顺序和去重索引。
                    _sorted.Add(data[sourceIndex]);
                }

                // 只对本轮绘制使用的缓冲排序。
                _sorted.Sort(order);
                data = _sorted;
                break;
            }

            // 使用有序的记录准备绘图和坐标轴共用的数据。
            return PrepareOrdered(data, mapper);
        }

        /// <summary>
        ///  映射有序记录，并用实际参与绘制的轴坐标计算完整范围。
        /// </summary>
        /// <param name="data">按折线绘制顺序排列的记录。</param>
        /// <param name="mapper">将原始记录转换成轴坐标的映射。</param>
        /// <returns>本轮的折线数据和轴范围。</returns>
        private LinePlot PrepareOrdered(IReadOnlyList<TPoint> data, ILinePointMapper<TPoint> mapper)
        {
            // 保留上轮缓冲容量，当前为空时将范围回到零。
            _axisPoints.Clear();
            Vector2 minimum = default;
            Vector2 maximum = default;

            // 使用同一次遍历生成绘图点及对应的范围。
            for (int index = 0; index < data.Count; index++)
            {
                // 缺测或非有限值不写入折线，也不影响自动范围。
                var point = data[index];
                if (!mapper.TryMap(in point, out var axis) || !ChartRuntimeCompatibility.IsFinite(axis.x) || !ChartRuntimeCompatibility.IsFinite(axis.y))
                    continue;

                // 首个有效点同时初始化两条轴的上下界。
                if (_axisPoints.Count == 0)
                    minimum = maximum = axis;
                else
                {
                    // 一次遍历同时更新两条轴的范围。
                    minimum = Vector2.Min(minimum, axis);
                    maximum = Vector2.Max(maximum, axis);
                }

                // 准备层保留完整序列，降采样由折线组件按配置执行。
                _axisPoints.Add(axis);
            }

            // 发布数据和范围，供本轮渲染同步读取。
            return new LinePlot(_axisPoints, minimum, maximum);
        }
    }
}

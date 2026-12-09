using System;
using System.Collections.Generic;

namespace JH
{
    /// <summary>
    ///  一张图表的主组件，挂在这张图表最外层的对象上。
    /// </summary>
    public interface IChart : IChartBase
    {
        /// <summary>
        ///  请求刷新当前图表。
        /// </summary>
        void Refresh();
    }

    /// <summary>
    ///  使用同一种数据点类型的图表。
    /// </summary>
    /// <typeparam name="TPoint">图表保存的原始数据点类型。</typeparam>
    public interface IChart<TPoint> : IChartProcessorLookup<TPoint>, IChart
        where TPoint : struct
    {
        /// <summary>
        ///  所属图表的渲染组件，按绘制顺序排列。
        /// </summary>
        IChartRender[] Renders { get; }

        /// <summary>
        ///  图表当前保留的原始数据点。
        /// </summary>
        IReadOnlyList<TPoint> Data { get; }

        /// <summary>
        ///  添加一个数据点。
        /// </summary>
        /// <param name="point">要写入的数据点。</param>
        void AddPoint(TPoint point);

        /// <summary>
        ///  按枚举顺序添加数据点。
        /// </summary>
        /// <param name="points">按枚举顺序写入的数据点。</param>
        void AddPoints(IEnumerable<TPoint> points);

        /// <summary>
        ///  按数组顺序添加数据点。
        /// </summary>
        /// <param name="points">按数组顺序写入的数据点。</param>
        void AddPoints(TPoint[] points);

        /// <summary>
        ///  从图表移除指定的数据点。
        /// </summary>
        /// <param name="point">需要移除的数据点。</param>
        void RemovePoint(TPoint point);

        /// <summary>
        ///  从图表移除给定的多个数据点。
        /// </summary>
        /// <param name="points">需要移除的数据点集合。</param>
        void RemovePoints(IEnumerable<TPoint> points);

        /// <summary>
        ///  移除满足条件的数据点。
        /// </summary>
        /// <param name="predicate">判断数据点是否需要移除的条件。</param>
        void RemovePoints(Predicate<TPoint> predicate);

        /// <summary>
        ///  清空图表数据。
        /// </summary>
        void Clear();
    }
}

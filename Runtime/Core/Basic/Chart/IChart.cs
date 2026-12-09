using System;
using System.Collections.Generic;

namespace JH
{
    /// <summary>
    ///  图表的数据接口，数据不允许重复
    /// </summary>
    /// <typeparam name="TPoint">数据点类型</typeparam>
    public interface IChart<TPoint> : IDataProcessor<TPoint>, IChartRoot
        where TPoint : struct
    {
        /// <summary>
        ///  图表的渲染器列表
        /// </summary>
        IChartRender[] Renders { get; }

        /// <summary>
        ///  数据点集合
        /// </summary>
        IReadOnlyList<TPoint> Data { get; }

        /// <summary>
        ///  添加数据点到图表数据中
        /// </summary>
        /// <param name="point">要写入的数据点。</param>
        void AddPoint(TPoint point);

        /// <summary>
        ///  添加多个数据点到图表数据中
        /// </summary>
        /// <param name="points">按枚举顺序写入的数据点。</param>
        void AddPoints(IEnumerable<TPoint> points);

        /// <summary>
        ///  添加多个数据点到图表数据中
        /// </summary>
        /// <param name="points">按数组顺序写入的数据点。</param>
        void AddPoints( TPoint[] points);
        
        /// <summary>
        ///  从图表数据中移除数据点
        /// </summary>
        /// <param name="point">需要移除的数据点。</param>
        void RemovePoint(TPoint point);

        /// <summary>
        ///  从图表数据中移除多个数据点
        /// </summary>
        /// <param name="points">需要移除的数据点集合。</param>
        void RemovePoints(IEnumerable<TPoint> points);

        /// <summary>
        ///  根据条件移除数据点
        /// </summary>
        /// <param name="predicate">判断数据点是否需要移除的条件。</param>
        void RemovePoints(Predicate<TPoint> predicate);

        /// <summary>
        ///  清空图表数据
        /// </summary>
        void Clear();
    }
}
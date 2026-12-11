using System.Collections.Generic;

namespace JChart
{
    /// <summary>
    ///  根据比较器排列数据点的处理器。
    /// </summary>
    /// <typeparam name="TPoint">参与排序的原始数据点类型。</typeparam>
    public interface ISort<TPoint> : IProcessor<TPoint>
        where TPoint : struct
    {
        /// <summary>
        ///  排序器
        /// </summary>
        IComparer<TPoint> Comparer { get; }

        /// <summary>
        ///  按此处理器的比较器排列的数据点。
        /// </summary>
        IReadOnlyList<TPoint> SortedData { get; }

        /// <summary>
        ///  获取数据的最小值
        /// </summary>
        TPoint Min { get; }

        /// <summary>
        ///  获取数据的最大值
        /// </summary>
        TPoint Max { get; }
    }
}
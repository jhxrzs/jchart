using System;
using System.Collections.Generic;
using UnityEngine;

namespace JChart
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

    /// <summary>查找和重新绑定归属于当前图表的组件。</summary>
    internal static class ChartExtension
    {
        /// <summary>复用仍属于该图表的子组件，组件移走后重新查找。</summary>
        /// <typeparam name="TFind">要查找的组件类型。</typeparam>
        /// <param name="chart">组件应当归属的图表。</param>
        /// <param name="previousComponent">已绑定的组件，可以来自缓存或预制体。</param>
        /// <returns>该图表中的组件，未找到时返回 null。</returns>
        internal static TFind ResolveChildComponent<TFind>(this IChart chart, TFind previousComponent)
            where TFind : Component, IChartComponent
        {
            // 同一图表内保留原来的绑定，包括尚未激活的组件。
            if (chart == null) return null;
            if (previousComponent && previousComponent.FindOwningChart() == chart) return previousComponent;

            // 原有绑定失效后，在当前图表里找替代组件。
            return chart.FindChartComponent<TFind>(true);
        }

        /// <summary>
        ///  查找归属该图表的组件。
        /// </summary>
        /// <typeparam name="TFind">需要查找的组件类型。</typeparam>
        /// <param name="chart">要查找子组件的图表。</param>
        /// <param name="includeInactive">是否包含未激活的子对象。</param>
        /// <returns>按 Unity 层级顺序排列的匹配组件，未找到时返回空数组。</returns>
        internal static TFind[] FindOwnedChartComponents<TFind>(this IChart chart, bool includeInactive = false)
        {
            // 只有挂在 Unity 对象上的图表才能查找子组件。
            if (!(chart is Component chartComponent) || !chartComponent) return Array.Empty<TFind>();

            // 扫描图表所在对象和其下级对象，再筛掉属于子图表的组件。
            var components = chartComponent.GetComponentsInChildren<TFind>(includeInactive);
            int count = 0;
            foreach (var candidate in components)
            {
                // 只保留向上查找时首先遇到当前图表的组件。
                if (candidate is Component child && child.FindNearestChart() == chart)
                    components[count++] = candidate;
            }

            // 有候选项被筛掉时缩短数组。
            if (count != components.Length) Array.Resize(ref components, count);
            return components;
        }
    }
}

using System;
using UnityEngine;

namespace JH
{
    /// <summary>
    ///  图表及其子组件共用的接口。
    /// </summary>
    public interface IChartBase
    {
    }

    /// <summary>
    ///  挂在一张图表最外层对象上的主组件。
    /// </summary>
    public interface IChartRoot : IChartBase
    {
        /// <summary>
        ///  请求刷新当前图表。
        /// </summary>
        void Refresh();
    }

    /// <summary>记录图表组件查找结果的版本。</summary>
    internal interface IChartComponentVersion
    {
        /// <summary>图表每次要求重新查找子组件时递增的版本号。</summary>
        int ComponentVersion { get; }
    }

    /// <summary>
    ///  图表与子组件的层级查找和矩形设置方法。
    /// </summary>
    public static class ChartBaseExtension
    {
        /// <summary>
        ///  从图表组件所在的对象开始向父级查找所属图表。
        /// </summary>
        /// <param name="chartComponent">一张图表或它的子组件。</param>
        /// <returns>遇到的第一张图表，未找到时返回 null。</returns>
        internal static IChartRoot FindOwningChart(this IChartBase chartComponent)
        {
            // 只有仍存在的 Unity 组件才能沿对象层级查找图表。
            return chartComponent is Component component && component
                ? component.FindNearestChart()
                : null;
        }

        /// <summary>
        ///  在所属图表中查找一个渲染或布局组件。
        /// </summary>
        /// <typeparam name="TFind">要查找的组件类型。</typeparam>
        /// <param name="chartComponent">用于确定所属图表的组件。</param>
        /// <param name="includeInactive">是否查找未激活的子对象。</param>
        /// <returns>找到的组件，尚未绑定时返回默认值。</returns>
        internal static TFind FindChartComponent<TFind>(this IChartBase chartComponent, bool includeInactive = false)
            where TFind : IChartBase
        {
            // 只返回所属图表中的第一个匹配组件。
            var components = chartComponent.FindOwningChart().FindOwnedChartComponents<TFind>(includeInactive);
            return components.Length > 0 ? components[0] : default;
        }

        /// <summary>从当前对象向父级查找第一张图表，包括禁用中的图表。</summary>
        /// <param name="component">确定查找起点的组件。</param>
        /// <returns>遇到的第一张图表，未找到时返回 null。</returns>
        internal static IChartRoot FindNearestChart(this Component component)
        {
#if UNITY_2021_3_OR_NEWER
            // 查找时也识别仍然实现 IChartRoot 的旧组件。
            return component.GetComponentInParent<IChartRoot>(true);
#else
            // 旧版 Unity 的父级查找缺少包含禁用对象的参数。
            for (var node = component.transform; node; node = node.parent)
            {
                // 遇到第一张图表就停止向上查找。
                var chart = node.GetComponent<IChartRoot>();
                if (chart != null) return chart;
            }

            // 自身和所有父级都没有图表。
            return null;
#endif
        }

        /// <summary>复用仍属于该图表的组件，组件移走后重新查找。</summary>
        /// <typeparam name="TFind">要查找的组件类型。</typeparam>
        /// <param name="chart">组件应当归属的图表。</param>
        /// <param name="previousComponent">已绑定的组件，可以来自缓存或预制体。</param>
        /// <returns>该图表中的组件，未找到时返回 null。</returns>
        internal static TFind ResolveOwnedComponent<TFind>(this IChartRoot chart, TFind previousComponent)
            where TFind : Component, IChartBase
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
        internal static TFind[] FindOwnedChartComponents<TFind>(this IChartRoot chart, bool includeInactive = false)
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

        /// <summary>
        ///  获取所属图表的数据接口。
        /// </summary>
        /// <typeparam name="TPoint">调用方需要的原始点类型。</typeparam>
        /// <param name="chartBase">发起查找的组件。</param>
        /// <returns>最近图表的类型化数据接口，类型不同或找不到图表时返回 null。</returns>
        public static IChart<TPoint> GetChart<TPoint>(this IChartBase chartBase) where TPoint : struct
        {
            // 空引用或未挂到 Unity 对象上的组件没有可查找的层级。
            if (chartBase == null)
            {
                Debug.LogWarning("当前图表组件为空，无法获取图表");
                return null;
            }

            var component = chartBase as Component;
            if (!component)
            {
                Debug.LogWarning("当前图表组件不是Component类型，无法获取图表");
                return null;
            }

            // 只检查最近的图表，类型不同也停在这一张图表。
            return component.FindNearestChart() as IChart<TPoint>;
        }


        /// <summary>
        ///  查找属于当前图表的第一个指定组件。
        /// </summary>
        /// <typeparam name="TFind">要读取的组件类型。</typeparam>
        /// <typeparam name="TPoint">图表的原始点类型。</typeparam>
        /// <param name="chartBase">发起查找的组件。</param>
        /// <param name="includeInactive">是否包括未激活的对象。</param>
        /// <returns>指定组件，未找到时返回默认值。</returns>
        public static TFind GetChartComp<TFind, TPoint>(this IChartBase chartBase, bool includeInactive = false)
            where TFind : IChartBase
            where TPoint : struct
        {
            // 先确定组件所属的图表。
            var chart = chartBase.GetChart<TPoint>();
            if (chart == null)
            {
                Debug.LogWarning("当前图表组件没有所属的图表，无法获取组件");
                return default;
            }

            // 图表组件本身匹配时直接返回它。
            if (chart is TFind matchingChart) return matchingChart;

            // 只有 Unity 图表组件拥有可查找的对象层级。
            if (!(chart is Component))
            {
                Debug.LogWarning($"当前图表组件不是Component类型，无法获取类型为{typeof(TFind).Name}的组件");
                return default;
            }

            // 在当前图表拥有的子组件中找第一项。
            return chart.FindChartComponent<TFind>(includeInactive);
        }

        /// <summary>
        ///  查找属于当前图表的全部指定组件。
        /// </summary>
        /// <typeparam name="TFind">要读取的组件类型。</typeparam>
        /// <typeparam name="TPoint">图表的原始点类型。</typeparam>
        /// <param name="chartBase">发起查找的组件。</param>
        /// <param name="includeInactive">是否包括未激活的对象。</param>
        /// <returns>符合归属与类型的组件，缺少图表时返回 null。</returns>
        public static TFind[] GetChartComps<TFind, TPoint>(this IChartBase chartBase, bool includeInactive = false)
            where TFind : IChartBase
            where TPoint : struct
        {
            // 先确定组件所属的图表。
            var chart = chartBase.GetChart<TPoint>();
            if (chart == null)
            {
                Debug.LogWarning("当前图表组件没有所属的图表，无法获取组件");
                return null;
            }

            // 只有 Unity 图表组件拥有可查找的对象层级。
            if (!(chart is Component))
            {
                Debug.LogWarning($"当前图表组件不是Component类型，无法获取类型为{typeof(TFind).Name}的组件");
                return null;
            }

            // 排除嵌套图表中的组件。
            return chart.FindOwnedChartComponents<TFind>(includeInactive);
        }

        /// <summary>
        ///  将组件的矩形拉伸到父对象的范围。
        /// </summary>
        /// <param name="comp">需要同步矩形的图表组件。</param>
        public static void SetRectTransform(this IChartBase comp)
        {
            // 空引用无法设置矩形。
            if (comp == null)
            {
                Debug.LogWarning("当前图表组件为空，无法设置RectTransform");
                return;
            }

            // 只有 Unity 组件可以从当前层级读取矩形。
            if (!(comp is Component component))
            {
                Debug.LogWarning("当前图表组件不是Component类型，无法设置RectTransform");
                return;
            }

            // 只有具备矩形的 UI 组件可以设置锚点。
            var rect = component.GetComponent<RectTransform>();
            if (!rect)
            {
                Debug.LogWarning("当前图表组件没有RectTransform组件，无法设置RectTransform");
                return;
            }

            // 重置局部变换，并将两个锚点放到父矩形的对角。
            rect.localRotation = Quaternion.identity;
            rect.localPosition = Vector3.zero;
            rect.localScale = Vector3.one;
            rect.anchorMin = rect.anchoredPosition = rect.sizeDelta = rect.pivot = Vector2.zero;
            rect.anchorMax = Vector2.one;
        }
    }
}
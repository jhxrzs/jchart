using System;
using UnityEngine;

namespace JH
{
    /// <summary>
    ///  图表组件的基接口，所有组件的接口都应该由此派生
    /// </summary>
    public interface IChartBase
    {
    }

    /// <summary>
    ///  标识图表在 Unity 层级中的根组件，供子组件查找所属图表并请求刷新。
    /// </summary>
    public interface IChartRoot : IChartBase
    {
        /// <summary>
        ///  请求所属图表刷新。
        /// </summary>
        void Refresh();
    }

    /// <summary>提供一次组件重新发现对应的层级版本。</summary>
    internal interface IChartComponentVersion
    {
        /// <summary>当前图表层级的组件版本。</summary>
        int ComponentVersion { get; }
    }

    /// <summary>
    ///  提供图表和子组件的层级查找及布局方法。
    /// </summary>
    public static class ChartBaseExtension
    {
        /// <summary>
        ///  查找最近的图表根，包含禁用中的图表。
        /// </summary>
        /// <param name="chartBase">图表或它的子组件。</param>
        /// <returns>最近的图表根，组件尚未安装时返回 null。</returns>
        internal static IChartRoot FindChartRoot(this IChartBase chartBase)
        {
            // 保留编辑器中组件还未绑定到图表时的空结果。
            return chartBase is Component component && component
                ? component.FindParentChart()
                : null;
        }

        /// <summary>
        ///  在所属图表中查找一个渲染或布局组件。
        /// </summary>
        /// <typeparam name="TFind">要查找的组件类型。</typeparam>
        /// <param name="chartBase">发起查找的图表组件。</param>
        /// <param name="includeInactive">是否查找未激活的子对象。</param>
        /// <returns>找到的组件，尚未绑定时返回默认值。</returns>
        internal static TFind FindChartComponent<TFind>(this IChartBase chartBase, bool includeInactive = false)
            where TFind : IChartBase
        {
            // 从当前图表空间读取第一个候选项，跳过嵌套图表。
            var components = chartBase.FindChartRoot().FindOwnedChartComponents<TFind>(includeInactive);
            return components.Length > 0 ? components[0] : default;
        }

        /// <summary>查找自身或最近祖先上的图表根，包括禁用节点。</summary>
        /// <param name="component">从哪个组件所在的节点开始查找。</param>
        /// <returns>最近的图表根，未绑定时返回空。</returns>
        internal static IChartRoot FindParentChart(this Component component)
        {
#if UNITY_2021_3_OR_NEWER
            // 新版 Unity 可直接沿父级查找并包含禁用对象。
            return component.GetComponentInParent<IChartRoot>(true);
#else
            // 旧版 Unity 的父级查找缺少包含禁用对象的参数。
            for (var node = component.transform; node; node = node.parent)
            {
                // 按由近到远的顺序取第一个图表根。
                var chart = node.GetComponent<IChartRoot>();
                if (chart != null) return chart;
            }

            // 当前对象不属于图表层级。
            return null;
#endif
        }

        /// <summary>保留仍由当前图表拥有的绑定，迁移后重新解析。</summary>
        /// <typeparam name="TFind">绘图区拥有的组件类型。</typeparam>
        /// <param name="owner">当前图表根。</param>
        /// <param name="candidate">上次查找或预制体序列化得到的组件。</param>
        /// <returns>仍位于当前图表内的绑定，未找到时返回空值。</returns>
        internal static TFind ResolveOwnedComponent<TFind>(this IChartRoot owner, TFind candidate)
            where TFind : Component, IChartBase
        {
            // 保留同一图表中的显式引用，避免取到同类型的其他组件。
            if (owner == null) return null;
            if (candidate && candidate.FindChartRoot() == owner) return candidate;
            return owner.FindChartComponent<TFind>(true);
        }

        /// <summary>
        ///  收集以此图表为最近图表根的全部组件。
        /// </summary>
        /// <typeparam name="TFind">需要查找的组件类型。</typeparam>
        /// <param name="owner">拥有这些组件的图表根。</param>
        /// <param name="includeInactive">是否包含未激活的子对象。</param>
        /// <returns>按层级顺序排列的直属图表组件。</returns>
        internal static TFind[] FindOwnedChartComponents<TFind>(this IChartRoot owner, bool includeInactive = false)
        {
            // 支持尚未在 Unity 层级中绑定的图表。
            if (!(owner is Component root) || !root) return Array.Empty<TFind>();

            // 只在发现或重新绑定时扫描，按原层级顺序压缩结果。
            var components = root.GetComponentsInChildren<TFind>(includeInactive);
            int count = 0;
            foreach (var candidate in components)
            {
                // 子图表及其子节点由各自最近的图表根管理。
                if (candidate is Component child && child.FindParentChart() == owner)
                    components[count++] = candidate;
            }

            // 单图层级直接复用 Unity 返回的数组。
            if (count != components.Length) Array.Resize(ref components, count);
            return components;
        }

        /// <summary>
        ///  查找最近且数据类型匹配的所属图表。
        /// </summary>
        /// <typeparam name="TPoint">调用方需要的原始点类型。</typeparam>
        /// <param name="chartBase">发起查找的组件。</param>
        /// <returns>数据类型匹配的图表，未找到时返回 null。</returns>
        public static IChart<TPoint> GetChart<TPoint>(this IChartBase chartBase) where TPoint : struct
        {
            if (chartBase == null)
            {
                Debug.LogWarning("当前图表组件为空，无法获取图表");
                return null;
            }

            var comp = chartBase as Component;
            if (!comp)
            {
                Debug.LogWarning("当前图表组件不是Component类型，无法获取图表");
                return null;
            }

            // 用最近图表判断数据类型，保留嵌套图表之间的隔离。
            return comp.FindParentChart() as IChart<TPoint>;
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
            var chart = chartBase.GetChart<TPoint>();
            if (chart == null)
            {
                Debug.LogWarning("当前图表组件没有所属的图表，无法获取组件");
                return default;
            }

            // 如果chartBase本身就是T类型，直接返回
            if (chart is TFind tChart) return tChart;

            // 如果chartBase是Component类型，获取其子组件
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
            var chart = chartBase.GetChart<TPoint>();
            if (chart == null)
            {
                Debug.LogWarning("当前图表组件没有所属的图表，无法获取组件");
                return null;
            }

            // 如果chartBase是Component类型，获取其子组件
            if (!(chart is Component))
            {
                Debug.LogWarning($"当前图表组件不是Component类型，无法获取类型为{typeof(TFind).Name}的组件");
                return null;
            }

            // 排除嵌套图表中的组件。
            return chart.FindOwnedChartComponents<TFind>(includeInactive);
        }

        /// <summary>
        ///  设置Render的RectTransform强制为和父物体一起缩放一样大
        /// </summary>
        /// <param name="comp">需要同步矩形的图表组件。</param>
        public static void SetRectTransform(this IChartBase comp)
        {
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

            var rect = component.GetComponent<RectTransform>();
            if (!rect)
            {
                Debug.LogWarning("当前图表组件没有RectTransform组件，无法设置RectTransform");
                return;
            }

            rect.localRotation = Quaternion.identity;
            rect.localPosition = Vector3.zero;
            rect.localScale = Vector3.one;
            rect.anchorMin = rect.anchoredPosition = rect.sizeDelta = rect.pivot = Vector2.zero;
            rect.anchorMax = Vector2.one;
        }
    }
}
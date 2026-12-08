using UnityEngine;

namespace JH
{
    /// <summary>
    ///  折线图数据类，数据点类型为 Vector2。
    /// </summary>
    public class Vector2LineChart : Vector2CartesianChart, IChartRectProvider
    {
        /// <summary>
        ///  为旧折线图保留原先由渲染器提供的坐标矩形。
        /// </summary>
        /// <returns>旧实例的折线矩形，尚未创建时返回 null。</returns>
        RectTransform IChartRectProvider.GetDefaultChartRect()
        {
            // 旧预制体可能还处于禁用状态，仍能用原有层级解析引用。
            var renderer = this.GetChartComp<Vector2LineRender, Vector2>(true);
            return renderer ? renderer.rectTransform : null;
        }
    }
}

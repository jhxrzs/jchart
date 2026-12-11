using UnityEngine;

namespace JChart
{
    /// <summary>
    ///  为未显式设置坐标基准的绘图区提供默认矩形。
    /// </summary>
    internal interface IChartRectProvider
    {
        /// <summary>
        ///  获取当前图表的默认布局矩形。
        /// </summary>
        /// <returns>默认布局矩形，尚未创建时返回 null。</returns>
        RectTransform GetDefaultChartRect();
    }
}

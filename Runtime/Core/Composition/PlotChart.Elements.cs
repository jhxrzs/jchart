using UnityEngine.UI;

namespace JH
{
    /// <summary>在当前绘图区定位直接显示各个图元的 Unity 对象。</summary>
    public sealed partial class PlotChart
    {
        /// <summary>取得当前投影中对应图元的实际绘制组件。</summary>
        /// <param name="key">系列或坐标轴下的图元身份。</param>
        /// <param name="graphic">能独立编辑材质、颜色和显隐的图形组件。</param>
        /// <returns>当前绘图区中存在对应的投影对象时返回 true。</returns>
        public bool TryGetElementGraphic(ChartElementKey key, out Graphic graphic)
        {
            // 轴和系列各自维护自己创建的实际 UI 对象。
            if (key.IsAxisElement) graphic = _axisLayer?.FindElementGraphic(key);
            else graphic = _seriesById.TryGetValue(key.SeriesId ?? string.Empty, out var series)
                ? series.FindElementGraphic(key) : null;
            return graphic;
        }

        /// <summary>读取定义中对坐标轴实际绘制对象的样式覆盖。</summary>
        /// <param name="key">轴线、刻度或网格线的图元身份。</param>
        /// <returns>当前定义指定的独立外观。</returns>
        internal ChartElementAppearance ReadAxisElementAppearance(ChartElementKey key)
        {
            // 没有覆盖时由图层原有的几何负责基础颜色和外观。
            return _axes.TryGetValue(key.SeriesId ?? string.Empty, out var axis)
                ? axis.ReadElementAppearance(key) : default;
        }
    }
}

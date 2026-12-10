using System;
using UnityEngine;

namespace JH
{
    /// <summary>可从 Inspector 建立普通柱状图的系列配置。</summary>
    [Serializable]
    public sealed class BarSeriesDefinition : BarLayoutSeriesDefinition
    {
        /// <summary>组装保存类目和数值记录的柱形系列。</summary>
        /// <param name="group">此系列使用的共享柱槽。</param>
        /// <param name="color">此系列使用的默认颜色。</param>
        /// <returns>尚未安装的普通柱形系列。</returns>
        protected override PointSeries<ChartBarRecord> CreateBarSeries(BarSeriesGroup group, Color32 color)
        {
            // 现有柱状图负责布局、绘制和记录命中。
            return new BarSeries<ChartBarRecord>(Id, Label, group, this, color, point => point.Id);
        }
    }
}

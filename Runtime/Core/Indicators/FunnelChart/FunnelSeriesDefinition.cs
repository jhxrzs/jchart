using System;
using UnityEngine;

namespace JH
{
    /// <summary>保存创建 Funnel 系列所需的数据和可配置外观。</summary>
    [Serializable]
    public sealed class FunnelSeriesDefinition : ValueSeriesDefinition
    {
        /// <summary>底部宽度相对整个绘图区的比例。</summary>
        public float NeckRatio = 0.55f;

        /// <summary>相邻阶段在 Canvas 上的间距。</summary>
        public float Gap = 4f;

        /// <summary>使用配置保存的样式创建具名数值系列。</summary>
        /// <param name="context">当前图表允许使用的布局与坐标轴。</param>
        /// <returns>准备好接收各条业务记录的系列。</returns>
        protected override PointSeries<ChartValue> CreatePointSeries(ChartSeriesBuildContext context)
        {
            // 继续由现有图种处理范围、投影和显示。
            var series = new FunnelSeries<ChartValue>(Id, Label, this);
            series.SetShape(NeckRatio, Gap);
            return series;
        }
    }
}

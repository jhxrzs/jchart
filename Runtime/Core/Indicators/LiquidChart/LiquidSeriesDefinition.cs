using System;
using UnityEngine;

namespace JH
{
    /// <summary>保存创建 Liquid 系列所需的数据和可配置外观。</summary>
    [Serializable]
    public sealed class LiquidSeriesDefinition : ValueSeriesDefinition
    {
        /// <summary>液位读数的取值范围。</summary>
        public Vector2 Range = new Vector2(0f, 100f);

        /// <summary>液面相对于容器的波幅。</summary>
        public float Amplitude = 0.065f;

        /// <summary>液面动画的一轮周期。</summary>
        public float Period = 2.8f;

        /// <summary>使用配置保存的样式创建具名数值系列。</summary>
        /// <param name="context">当前图表允许使用的布局与坐标轴。</param>
        /// <returns>准备好接收各条业务记录的系列。</returns>
        protected override PointSeries<ChartValue> CreatePointSeries(ChartSeriesBuildContext context)
        {
            // 继续由现有图种处理范围、投影和显示。
            var series = new LiquidSeries<ChartValue>(Id, Label, this) { Range = Range };
            series.SetWave(Amplitude, Period);
            return series;
        }
    }
}

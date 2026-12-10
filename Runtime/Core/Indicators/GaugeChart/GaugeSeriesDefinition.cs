using System;
using UnityEngine;

namespace JH
{
    /// <summary>保存创建 Gauge 系列所需的数据和可配置外观。</summary>
    [Serializable]
    public sealed class GaugeSeriesDefinition : ValueSeriesDefinition
    {
        /// <summary>仪表读数的取值范围。</summary>
        public Vector2 Range = new Vector2(0f, 100f);

        /// <summary>以结束比例和颜色排列的相邻色带。</summary>
        public GaugeBandDefinition[] Bands = Array.Empty<GaugeBandDefinition>();

        /// <summary>使用配置保存的样式创建具名数值系列。</summary>
        /// <param name="context">当前图表允许使用的布局与坐标轴。</param>
        /// <returns>准备好接收各条业务记录的系列。</returns>
        protected override PointSeries<ChartValue> CreatePointSeries(ChartSeriesBuildContext context)
        {
            // 继续由现有图种处理范围、投影和显示。
            var series = new GaugeSeries<ChartValue>(Id, Label, this) { Range = Range };
            var bands = new GaugeBand[Bands.Length];
            for (int index = 0; index < bands.Length; index++) bands[index] = Bands[index].CreateBand();
            if (bands.Length != 0) series.SetBands(bands);
            return series;
        }
    }
}

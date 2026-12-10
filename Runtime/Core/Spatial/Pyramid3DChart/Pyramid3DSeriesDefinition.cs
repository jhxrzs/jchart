using System;
using UnityEngine;

namespace JH
{
    /// <summary>保存创建 Pyramid3D 系列所需的数据和可配置外观。</summary>
    [Serializable]
    public sealed class Pyramid3DSeriesDefinition : ValueSeriesDefinition
    {
        /// <summary>使用体积或高度解释数据。</summary>
        public PyramidStageMeasure Measure = PyramidStageMeasure.Volume;

        /// <summary>上下层之间的空间间隔。</summary>
        public float Gap = 0.018f;

        /// <summary>图表的初始观察方向和投影方式。</summary>
        public ChartViewDefinition View = new ChartViewDefinition(-32f, -18f, true);

        /// <summary>使用配置保存的样式创建具名数值系列。</summary>
        /// <param name="context">当前图表允许使用的布局与坐标轴。</param>
        /// <returns>准备好接收各条业务记录的系列。</returns>
        protected override PointSeries<ChartValue> CreatePointSeries(ChartSeriesBuildContext context)
        {
            // 继续由现有图种处理范围、投影和显示。
            var series = new Pyramid3DSeries<ChartValue>(Id, Label, this) { View = View.CreateView() };
            series.SetStages(Measure, Gap);
            return series;
        }
    }
}

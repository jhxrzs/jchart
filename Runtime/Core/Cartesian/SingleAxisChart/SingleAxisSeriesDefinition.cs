using System;
using UnityEngine;

namespace JH
{
    /// <summary>保存创建 SingleAxis 系列所需的数据和可配置外观。</summary>
    [Serializable]
    public sealed class SingleAxisSeriesDefinition : ValueSeriesDefinition
    {
        /// <summary>轴是否沿水平方向展示。</summary>
        public bool Horizontal = true;

        /// <summary>是否采用下方指定的范围。</summary>
        public bool UseFixedRange = false;

        /// <summary>轴需要显示的取值范围。</summary>
        public Vector2 Range = new Vector2(0f, 120f);

        /// <summary>使用配置保存的样式创建具名数值系列。</summary>
        /// <param name="context">当前图表允许使用的布局与坐标轴。</param>
        /// <returns>准备好接收各条业务记录的系列。</returns>
        protected override PointSeries<ChartValue> CreatePointSeries(ChartSeriesBuildContext context)
        {
            // 继续由现有图种处理范围、投影和显示。
            var series = new SingleAxisSeries<ChartValue>(Id, Label, this, Horizontal);
            if (UseFixedRange) series.FixedRange = Range;
            return series;
        }
    }
}

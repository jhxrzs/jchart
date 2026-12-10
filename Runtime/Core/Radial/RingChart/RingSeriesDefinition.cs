using System;
using UnityEngine;

namespace JH
{
    /// <summary>保存创建 Ring 系列所需的数据和可配置外观。</summary>
    [Serializable]
    public sealed class RingSeriesDefinition : ValueSeriesDefinition
    {
        /// <summary>整条轨道代表的共同上限。</summary>
        public float Maximum = 100f;

        /// <summary>最内层圆环留下的中心空白。</summary>
        public float HoleRatio = 0.32f;

        /// <summary>扇形在绘图区中占用的外半径比例。</summary>
        public float OuterRadiusRatio = 0.86f;

        /// <summary>第一个扇段的起始方向。</summary>
        public float StartAngle = 90f;

        /// <summary>扇段是否沿顺时针展开。</summary>
        public bool Clockwise = true;

        /// <summary>使用配置保存的样式创建具名数值系列。</summary>
        /// <param name="context">当前图表允许使用的布局与坐标轴。</param>
        /// <returns>准备好接收各条业务记录的系列。</returns>
        protected override PointSeries<ChartValue> CreatePointSeries(ChartSeriesBuildContext context)
        {
            // 继续由现有图种处理范围、投影和显示。
            var series = new RingSeries<ChartValue>(Id, Label, this)
            {
                Maximum = Maximum, HoleRatio = HoleRatio, OuterRadiusRatio = OuterRadiusRatio,
                StartAngle = StartAngle, Clockwise = Clockwise
            };
            return series;
        }
    }
}

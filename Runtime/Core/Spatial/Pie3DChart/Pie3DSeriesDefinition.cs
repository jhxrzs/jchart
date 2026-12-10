using System;
using UnityEngine;

namespace JH
{
    /// <summary>保存创建 Pie3D 系列所需的数据和可配置外观。</summary>
    [Serializable]
    public sealed class Pie3DSeriesDefinition : ValueSeriesDefinition
    {
        /// <summary>各扇区的空间厚度。</summary>
        public float Thickness = 0.2f;

        /// <summary>圆心空白相对半径的比例。</summary>
        public float Hole = 0.36f;

        /// <summary>相邻扇区之间的角度。</summary>
        public float Gap = 2.3f;

        /// <summary>是否显示各扇区的名称。</summary>
        public bool ShowLabels = true;

        /// <summary>图表的初始观察方向和投影方式。</summary>
        public ChartViewDefinition View = new ChartViewDefinition(15f, -48f, true);

        /// <summary>使用配置保存的样式创建具名数值系列。</summary>
        /// <param name="context">当前图表允许使用的布局与坐标轴。</param>
        /// <returns>准备好接收各条业务记录的系列。</returns>
        protected override PointSeries<ChartValue> CreatePointSeries(ChartSeriesBuildContext context)
        {
            // 继续由现有图种处理范围、投影和显示。
            var series = new Pie3DSeries<ChartValue>(Id, Label, this) { View = View.CreateView() };
            series.SetShape(Thickness, Hole, Gap, ShowLabels);
            return series;
        }
    }
}

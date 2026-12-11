using System.Collections.Generic;
using UnityEngine;

namespace JChart
{
    /// <summary>
    ///  根据柱子的方向提供类别、数值范围和刻度，坐标投影仍由通用组件处理。
    /// </summary>
    public class BarChartBoundary : BoundaryHandler
    {
        /// <summary>提供本次柱状数据的所属图表。</summary>
        private Vector2BarChart _barChart;

        /// <summary>获取提供柱槽和零基线范围的图表。</summary>
        private Vector2BarChart BarChart => _barChart ? _barChart : _barChart = this.GetChart<Vector2>() as Vector2BarChart;

        /// <summary>横向图在 X 轴绘制数值，竖向图在 X 轴绘制类别。</summary>
        protected override Vector2 XDataRange => !BarChart ? base.XDataRange :
            BarChart.Orientation == BarChartOrientation.Horizontal ? BarChart.ValueRange : BarChart.CategoryRange;

        /// <summary>横向图在 Y 轴绘制类别，竖向图在 Y 轴绘制数值。</summary>
        protected override Vector2 YDataRange => !BarChart ? base.YDataRange :
            BarChart.Orientation == BarChartOrientation.Horizontal ? BarChart.CategoryRange : BarChart.ValueRange;

        /// <summary>仅在类别方向提供柱组中心的刻度位置。</summary>
        /// <param name="horizontalLine">分割线是否横向延伸，对应 Y 轴。</param>
        /// <returns>类别位置列表，数值轴返回 null。</returns>
        internal override IReadOnlyList<float> GetCategoryTicks(bool horizontalLine)
        {
            // 把横线对应的 Y 轴与条形图的类别方向交叉判定。
            var chart = BarChart;
            return chart && horizontalLine == (chart.Orientation == BarChartOrientation.Horizontal)
                ? chart.CategoryPositions
                : null;
        }

        /// <summary>读取某个类别位置配置的文本。</summary>
        /// <param name="value">类别的数值位置。</param>
        /// <returns>自定义标签，未设置时返回 null。</returns>
        internal override string GetCategoryLabel(float value) => BarChart ? BarChart.GetCategoryLabel(value) : null;
    }
}

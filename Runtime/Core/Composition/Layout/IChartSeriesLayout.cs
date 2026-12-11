namespace JChart
{
    /// <summary>多个系列共用的布局规则。</summary>
    public interface IChartSeriesLayout
    {
        /// <summary>在系列数据全部就绪后计算布局与范围。</summary>
        /// <param name="chart">当前提交中的绘图区。</param>
        /// <param name="ranges">这轮提交使用的范围收集器。</param>
        void Prepare(PlotChart chart, ChartRangeCollector ranges);
    }
}

namespace JChart
{
    /// <summary>
    ///  决定同一类别的多个系列如何布置。
    /// </summary>
    public enum BarChartLayout
    {
        /// <summary>为每个系列分配一个并列的子槽。</summary>
        Grouped,
        /// <summary>正值和负值分别从零累加。</summary>
        Stacked,
        /// <summary>正负数据分别按各自合计归一化为百分比。</summary>
        PercentStacked
    }
}

namespace JH
{
    /// <summary>按数值坐标为柱、线段和填充区域计算可重用的图元身份。</summary>
    public static class ChartCartesianElementKeys
    {
        /// <summary>取得某一类别及系列的柱段身份。</summary>
        /// <param name="category">数据中的原始类别坐标。</param>
        /// <param name="series">主系列为零，随后按图表中的系列次序编号。</param>
        /// <returns>改变分组布局或排序时保持一致的柱段身份。</returns>
        public static ChartElementKey Column(float category, int series = 0) =>
            new ChartElementKey("column", ChartRuntimeCompatibility.CoordinateId(category), ChartElementRole.Column, series);

        /// <summary>取得两个原始横坐标之间的线段身份。</summary>
        /// <param name="start">靠近本段起点的原始横坐标。</param>
        /// <param name="end">靠近本段终点的原始横坐标。</param>
        /// <param name="occurrence">同一横坐标区间内连续出现的线段序号，从零开始。</param>
        /// <returns>含有前后两个坐标身份的线段图元。</returns>
        public static ChartElementKey Segment(float start, float end, int occurrence = 0) =>
            new ChartElementKey("line", ChartRuntimeCompatibility.CoordinateId(start), ChartElementRole.Segment,
                occurrence, ChartRuntimeCompatibility.CoordinateId(end));

        /// <summary>取得两个原始横坐标组成的填充图元身份。</summary>
        /// <param name="start">填充起点所在的原始横坐标。</param>
        /// <param name="end">填充终点所在的原始横坐标。</param>
        /// <returns>与整条折线中一个确定区间对应的面积身份。</returns>
        public static ChartElementKey Area(float start, float end) =>
            new ChartElementKey("area", ChartRuntimeCompatibility.CoordinateId(start), ChartElementRole.Area,
                otherRecordId: ChartRuntimeCompatibility.CoordinateId(end));
    }
}

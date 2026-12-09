namespace JH
{
    /// <summary>
    ///  显示一条刻度分割线和其标签的子组件。
    /// </summary>
    public interface IDivisionLine : IChartChildComponent
    {
        /// <summary>
        ///  是否展示分割线
        /// </summary>
        bool ShowLine { get; set; }

        /// <summary>
        ///  是否展示分割线标签
        /// </summary>
        bool ShowLabel { get; set; }

        /// <summary>
        ///  分割线对应的数据
        /// </summary>
        float Value { get; set; }
    }
}

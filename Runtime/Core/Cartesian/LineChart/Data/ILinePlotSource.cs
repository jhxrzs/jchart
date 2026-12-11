namespace JChart
{
    /// <summary>
    ///  折线渲染器和坐标轴通过此接口读取同一批折线坐标和轴范围。
    /// </summary>
    internal interface ILinePlotSource
    {
        /// <summary>
        ///  当前准备完成的折线数据。
        /// </summary>
        LinePlot Plot { get; }
    }
}

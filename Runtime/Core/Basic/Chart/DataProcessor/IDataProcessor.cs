namespace JH
{
    /// <summary>
    ///  图表原有的处理器查询接口。
    /// </summary>
    /// <remarks>新代码使用 <see cref="IChartProcessorLookup{TPoint}"/>。</remarks>
    /// <typeparam name="TPoint">处理器读取的原始数据点类型。</typeparam>
    public interface IDataProcessor<TPoint> : IChartBase
        where TPoint : struct
    {
        /// <summary>
        ///  图表当前使用的处理器列表。
        /// </summary>
        IProcessor<TPoint>[] Processors { get; }

        /// <summary>
        ///  查找指定类型的处理器。
        /// </summary>
        /// <typeparam name="TProcessor">要查找的处理器类型。</typeparam>
        /// <returns>匹配的处理器，找不到时返回 null。</returns>
        TProcessor GetProcessor<TProcessor>() where TProcessor : class, IProcessor<TPoint>;
    }
}

namespace JH
{
    /// <summary>一张图表的处理器查询接口。</summary>
    /// <typeparam name="TPoint">处理器读取的原始数据点类型。</typeparam>
    public interface IChartProcessorLookup<TPoint> : IDataProcessor<TPoint> where TPoint : struct
    {
    }
}

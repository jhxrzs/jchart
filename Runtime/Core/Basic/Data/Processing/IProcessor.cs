namespace JChart
{
    /// <summary>
    ///  读取原始数据并计算图表所需结果的处理器。
    /// </summary>
    /// <typeparam name="TPoint">处理器所用的原始数据点类型。</typeparam>
    public interface IProcessor<TPoint>
        where TPoint : struct
    {
        /// <summary>
        ///  处理器优先级
        /// </summary>
        int Priority { get; }
        
        /// <summary>
        ///  处理器读取数据的图表。
        /// </summary>
        IChart<TPoint> Data { get; }
        
        /// <summary>
        ///  加工图表数据
        /// </summary>
        void Process();
        
     
    }
}
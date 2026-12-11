namespace JChart
{
    /// <summary>把一个业务结构映射成有名称和数值的数据项。</summary>
    /// <typeparam name="TPoint">系列持有的原始数据类型。</typeparam>
    public interface IValuePointMapper<TPoint> where TPoint : struct
    {
        /// <summary>读取业务记录的数值和显示信息。</summary>
        /// <param name="point">源数据。</param>
        /// <param name="result">映射后的显示所需值。</param>
        /// <returns>可以参与当前图表计算时返回 true。</returns>
        bool TryMap(in TPoint point, out ChartValue result);
    }
}

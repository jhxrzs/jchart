namespace JChart
{
    /// <summary>从源记录中提取当前周期的金融数值。</summary>
    /// <typeparam name="TPoint">系列保存的业务结构。</typeparam>
    public interface ICandlestickMapper<TPoint> where TPoint : struct
    {
        /// <summary>取得当前周期需要绘制的实际开高低收数据。</summary>
        /// <param name="point">原始记录。</param>
        /// <param name="value">显示涉及的全部字段。</param>
        /// <returns>源记录可以映射时返回 true。</returns>
        bool TryMap(in TPoint point, out CandlestickValue value);
    }
}

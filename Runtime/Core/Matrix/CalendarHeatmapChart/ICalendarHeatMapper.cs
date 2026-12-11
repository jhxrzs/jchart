namespace JChart
{
    /// <summary>取得业务记录对应的日期和强度。</summary>
    /// <typeparam name="TPoint">源业务类型。</typeparam>
    public interface ICalendarHeatMapper<TPoint> where TPoint : struct
    {
        /// <summary>将业务记录转换成单日热力信息。</summary>
        /// <param name="point">业务原始内容。</param>
        /// <param name="value">日期和数值。</param>
        /// <returns>此记录描述了可视化日期时返回 true。</returns>
        bool TryMap(in TPoint point, out CalendarHeatValue value);
    }
}

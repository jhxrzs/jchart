namespace JChart
{
    /// <summary>从源业务结构提取三维数值、可读名称和身份。</summary>
    /// <typeparam name="TPoint">原始业务记录类型。</typeparam>
    public interface IChartPoint3DMapper<TPoint> where TPoint : struct
    {
        /// <summary>读取该条记录的业务三维位置。</summary>
        /// <param name="point">原始业务结构。</param>
        /// <param name="value">可用的数值与元数据。</param>
        /// <returns>存在业务记录值时返回 true。</returns>
        bool TryMap(in TPoint point, out ChartPoint3D value);
    }
}

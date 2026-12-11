namespace JChart
{
    /// <summary>提取业务记录对应的热力位置和值。</summary>
    /// <typeparam name="TPoint">热力的原始记录。</typeparam>
    public interface IHeatmapMapper<TPoint> where TPoint : struct
    {
        /// <summary>取出一条记录对应的热力网格信息。</summary>
        /// <param name="point">原始记录。</param>
        /// <param name="cell">对应格子的数值与身份。</param>
        /// <returns>当前记录可以参加热力布局时返回 true。</returns>
        bool TryMap(in TPoint point, out HeatmapValue cell);
    }
}

namespace JChart
{
    /// <summary>提取一条业务记录中需要展现的多个维度。</summary>
    /// <typeparam name="TPoint">业务结构体类型。</typeparam>
    public interface IDimensionMapper<TPoint> where TPoint : struct
    {
        /// <summary>将源记录转换为维度值和元数据。</summary>
        /// <param name="point">原始业务记录。</param>
        /// <param name="value">在当前维度顺序下对应的显示数据。</param>
        /// <returns>业务记录可以进入绘制校验时返回 true。</returns>
        bool TryMap(in TPoint point, out ChartDimensionValue value);
    }
}

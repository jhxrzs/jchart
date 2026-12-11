namespace JChart
{
    /// <summary>把业务方向和径向指标转换为一个极坐标记录。</summary>
    /// <typeparam name="TPoint">原始记录类型。</typeparam>
    public interface IPolarMapper<TPoint> where TPoint : struct
    {
        /// <summary>读取可供极坐标图使用的方向和数据值。</summary>
        /// <param name="point">业务侧原始记录。</param>
        /// <param name="value">保留源身份的极坐标数据。</param>
        /// <returns>可以映射时返回 true。</returns>
        bool TryMap(in TPoint point, out PolarValue value);
    }
}

namespace JChart
{
    /// <summary>从原始记录读取柱子的类目 ID 和数值。</summary>
    /// <typeparam name="TPoint">系列保存的原始记录类型。</typeparam>
    public interface IBarPointMapper<TPoint> where TPoint : struct
    {
        /// <summary>为一条记录取得绘制柱形需要的字段。</summary>
        /// <param name="point">要转换的原始记录。</param>
        /// <param name="category">在类目轴上使用的业务标识。</param>
        /// <param name="value">需要展示的数值。</param>
        /// <returns>记录有效且可以参加布局时返回 true。</returns>
        bool TryMap(in TPoint point, out string category, out float value);
    }
}

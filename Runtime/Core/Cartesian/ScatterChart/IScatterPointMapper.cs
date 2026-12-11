namespace JChart
{
    /// <summary>读取散点和气泡所需要的坐标与显示属性。</summary>
    /// <typeparam name="TPoint">源记录结构。</typeparam>
    public interface IScatterPointMapper<TPoint> where TPoint : struct
    {
        /// <summary>将源记录转换为可绘制的散点属性。</summary>
        /// <param name="point">待映射记录。</param>
        /// <param name="result">二维位置、显示大小与记录来源。</param>
        /// <returns>有效记录应进入图形准备时返回 true。</returns>
        bool TryMap(in TPoint point, out ScatterValue result);
    }
}

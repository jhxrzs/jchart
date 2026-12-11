namespace JChart
{
    /// <summary>从原始记录读取泳道、起止日期和任务 ID。</summary>
    /// <typeparam name="TPoint">系列保存的原始记录类型。</typeparam>
    public interface IGanttMapper<TPoint> where TPoint : struct
    {
        /// <summary>读取实际任务时间与元数据。</summary>
        /// <param name="point">需要绘制的原始记录。</param>
        /// <param name="interval">映射后的业务区间。</param>
        /// <returns>记录可供布局使用时返回 true。</returns>
        bool TryMap(in TPoint point, out GanttInterval interval);
    }
}

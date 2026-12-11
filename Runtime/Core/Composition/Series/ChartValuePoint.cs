namespace JChart
{
    /// <summary>数值有效的数据项及其原始记录索引。</summary>
    public readonly struct ChartValuePoint
    {
        /// <summary>在准备图形时该记录的源索引。</summary>
        public int Index { get; }

        /// <summary>数据项的名称、数值和原始记录 ID。</summary>
        public ChartValue Data { get; }

        /// <summary>保持源位置到显示数据的引用。</summary>
        /// <param name="index">该记录的原始位置。</param>
        /// <param name="data">进入布局的数值和名称。</param>
        internal ChartValuePoint(int index, ChartValue data)
        {
            // 显示数据和原始索引共同传递到交互。
            Index = index;
            Data = data;
        }
    }
}

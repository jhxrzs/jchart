namespace JChart
{
    /// <summary>命中记录所在的原始数据集合。</summary>
    public enum ChartHitSource
    {
        /// <summary>普通图种的原始记录集合。</summary>
        Point,

        /// <summary>网络图的原始节点集合。</summary>
        Node,

        /// <summary>网络图的原始关系集合。</summary>
        Link
    }
}

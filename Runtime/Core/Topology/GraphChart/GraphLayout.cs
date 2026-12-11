namespace JChart
{
    /// <summary>关系网络中没有固定位置的节点采用的布局。</summary>
    public enum GraphLayout
    {
        /// <summary>沿同一个椭圆稳定排列。</summary>
        Circular,

        /// <summary>在计算预算内按边和节点排斥力排列。</summary>
        ForceDirected
    }
}

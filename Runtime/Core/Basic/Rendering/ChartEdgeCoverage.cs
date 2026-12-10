namespace JH
{
    /// <summary>图表网格与边缘着色器共用的覆盖率参数。</summary>
    internal static class ChartEdgeCoverage
    {
        /// <summary>单侧允许的最大局部外扩距离，与 ChartEdgeCoverage.cginc 中的上限一致。</summary>
        internal const float MaximumLocalExpansion = 8f;
    }
}

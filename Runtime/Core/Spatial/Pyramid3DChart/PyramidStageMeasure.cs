namespace JChart
{
    /// <summary>比例棱锥各阶段如何占用空间。</summary>
    public enum PyramidStageMeasure
    {
        /// <summary>使阶段高度与业务值成比。</summary>
        Height,

        /// <summary>使金字塔未留间隔前的各阶段体积与业务值成比。</summary>
        Volume
    }
}

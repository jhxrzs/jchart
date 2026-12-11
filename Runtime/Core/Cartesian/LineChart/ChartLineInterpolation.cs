namespace JChart
{
    /// <summary>两条连续业务记录之间的连接方式。</summary>
    public enum ChartLineInterpolation
    {
        /// <summary>连接两个记录位置的直线。</summary>
        Straight,

        /// <summary>进入区间后立即变更数值。</summary>
        StepBefore,

        /// <summary>采用两个横向位置的中点变更数值。</summary>
        StepMiddle,

        /// <summary>延续原值到下一个记录位置再变更。</summary>
        StepAfter,

        /// <summary>在有序横向位置之间采用保留单调性的平滑插值。</summary>
        Smooth
    }
}

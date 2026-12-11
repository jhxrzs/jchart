using System;

namespace JChart
{
    /// <summary>共享的聚合权重与可见轴值换算。</summary>
    internal static class ChartMagnitude
    {
        /// <summary>将非负聚合结果限制在可交互的有限单精度范围。</summary>
        /// <param name="value">使用双精度累计的非负权重。</param>
        /// <returns>适合保存到命中结果的数值。</returns>
        internal static float ToFloat(double value)
        {
            // 用完整双精度权重布局，仅在交互值边界收窄。
            return (float)Math.Min(value, float.MaxValue);
        }
    }
}

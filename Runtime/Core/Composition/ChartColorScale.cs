using UnityEngine;

namespace JH
{
    /// <summary>热力图和其他色阶图共用的有限值归一化。</summary>
    internal static class ChartColorScale
    {
        /// <summary>按连续的三色插值读取一个数值的颜色。</summary>
        /// <param name="value">当前原始强度。</param>
        /// <param name="range">当前有效色阶范围。</param>
        /// <param name="low">最小值颜色。</param>
        /// <param name="middle">中点颜色。</param>
        /// <param name="high">最大值颜色。</param>
        /// <returns>与当前业务值对应的实际显示颜色。</returns>
        internal static Color Evaluate(float value, Vector2 range, Color low, Color middle, Color high)
        {
            // 使用双精度计算超宽或反向范围的相对位置。
            float ratio = range.x == range.y || !ChartRuntimeCompatibility.IsFinite(value) ? 0.5f :
                Mathf.Clamp01((float)(((double)value - range.x) / ((double)range.y - range.x)));

            // 中间点同时是两段色阶的连续边界。
            return ratio <= 0.5f ? Color.Lerp(low, middle, ratio * 2f) : Color.Lerp(middle, high, ratio * 2f - 1f);
        }
    }
}

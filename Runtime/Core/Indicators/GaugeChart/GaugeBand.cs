using UnityEngine;

namespace JChart
{
    /// <summary>仪表色带在固定范围内的一段相邻区间。</summary>
    public readonly struct GaugeBand
    {
        /// <summary>这一段色带的累计结束比例。</summary>
        public float EndRatio { get; }

        /// <summary>这个区间对应的色带颜色。</summary>
        public Color32 Color { get; }

        /// <summary>指定色带结束位置和颜色。</summary>
        /// <param name="endRatio">相对于整个仪表范围的累计结束比例。</param>
        /// <param name="color">该区间的填充颜色。</param>
        public GaugeBand(float endRatio, Color32 color)
        {
            // 顺序和有效性在安装整条色带时统一检查。
            EndRatio = endRatio;
            Color = color;
        }
    }
}

using System;
using UnityEngine;

namespace JH
{
    /// <summary>可在 Inspector 中设置的一个仪表色带区间。</summary>
    [Serializable]
    public struct GaugeBandDefinition
    {
        /// <summary>当前区间的累计结束比例。</summary>
        [SerializeField] private float endRatio;

        /// <summary>当前区间的颜色。</summary>
        [SerializeField] private Color32 color;

        /// <summary>记录色带的累计结束位置与颜色。</summary>
        /// <param name="endRatio">区间的归一化结束比例。</param>
        /// <param name="color">当前色带的填充颜色。</param>
        public GaugeBandDefinition(float endRatio, Color32 color)
        {
            // 每个区间的起点由上一段色带决定。
            this.endRatio = endRatio;
            this.color = color;
        }

        /// <summary>取得可供现有仪表系列绘制的色带。</summary>
        /// <returns>当前这一个连续色带区间。</returns>
        internal GaugeBand CreateBand()
        {
            // 整体比例校验继续由仪表系列处理。
            return new GaugeBand(endRatio, color);
        }
    }
}

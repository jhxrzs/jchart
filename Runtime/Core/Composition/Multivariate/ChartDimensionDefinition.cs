using System;
using UnityEngine;

namespace JH
{
    /// <summary>在 Inspector 中维护一个维度名称和显示范围。</summary>
    [Serializable]
    public struct ChartDimensionDefinition
    {
        /// <summary>此维度在图表上显示的名称。</summary>
        [SerializeField] private string label;

        /// <summary>该方向的最小值和最大值，端点顺序影响轴的方向。</summary>
        [SerializeField] private Vector2 range;

        /// <summary>保存一个独立业务维度的名称与范围。</summary>
        /// <param name="label">此维度的名称。</param>
        /// <param name="range">绘图需要使用的范围。</param>
        public ChartDimensionDefinition(string label, Vector2 range)
        {
            // 各个维度保留自己独立的业务单位。
            this.label = label;
            this.range = range;
        }

        /// <summary>创建供实际多维图使用的坐标定义。</summary>
        /// <returns>保留设置的轴名称和范围的维度。</returns>
        internal ChartDimension CreateDimension()
        {
            // 由运行时统一校验显示范围。
            return new ChartDimension(label, range);
        }
    }
}

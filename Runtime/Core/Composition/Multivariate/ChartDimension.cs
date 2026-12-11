using System;
using UnityEngine;

namespace JChart
{
    /// <summary>多维图中一根指标轴所采用的固定值域。</summary>
    public readonly struct ChartDimension
    {
        /// <summary>显示在指标轴旁的名称。</summary>
        public string Label { get; }

        /// <summary>该维度显示的两个端点。</summary>
        public Vector2 Range { get; }

        /// <summary>为当前业务维度定义名称和单位范围。</summary>
        /// <param name="label">该指标的标签。</param>
        /// <param name="range">当前维度的边界，允许反向。</param>
        public ChartDimension(string label, Vector2 range)
        {
            // 每个维度可以选择自己的有限数值范围。
            if (!ChartRuntimeCompatibility.IsFinite(range.x) || !ChartRuntimeCompatibility.IsFinite(range.y)) throw new ArgumentOutOfRangeException(nameof(range));
            Label = label;
            Range = range;
        }

        /// <summary>将有限值换算为此维度的显示比例。</summary>
        /// <param name="value">业务指标的值。</param>
        /// <returns>可用于几何绘制的有效比例。</returns>
        internal float Normalize(float value)
        {
            // 使用双精度处理很宽的取值区间与反向轴。
            return Range.x == Range.y ? 0.5f :
                Mathf.Clamp01((float)(((double)value - Range.x) / ((double)Range.y - Range.x)));
        }
    }
}

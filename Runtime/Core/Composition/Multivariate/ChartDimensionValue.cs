using System.Collections.Generic;
using UnityEngine;

namespace JChart
{
    /// <summary>一条记录的多维指标与独立显示信息。</summary>
    public readonly struct ChartDimensionValue
    {
        /// <summary>与当前图的维度数量和顺序对应的原始指标。</summary>
        public IReadOnlyList<float> Values { get; }

        /// <summary>显示在提示框中的记录名称。</summary>
        public string Label { get; }

        /// <summary>业务系统用于定位该记录的可选身份。</summary>
        public long? RecordId { get; }

        /// <summary>该记录专用的可选颜色。</summary>
        public Color? Color { get; }

        /// <summary>创建能够参与多个维度显示的映射结果。</summary>
        /// <param name="values">按维度排列的业务指标。</param>
        /// <param name="label">该记录的可读文本。</param>
        /// <param name="recordId">原始记录标识。</param>
        /// <param name="color">可选覆盖显示颜色。</param>
        public ChartDimensionValue(IReadOnlyList<float> values, string label, long? recordId = null, Color? color = null)
        {
            // 业务来源不会被归一化覆盖。
            Values = values;
            Label = label;
            RecordId = recordId;
            Color = color;
        }
    }
}

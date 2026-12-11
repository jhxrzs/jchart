using UnityEngine;

namespace JChart
{
    /// <summary>一条需要名称、数值和可选元数据的业务记录。</summary>
    public readonly struct ChartValue
    {
        /// <summary>数据项的可读名称。</summary>
        public string Label { get; }

        /// <summary>用于当前图种的数据值。</summary>
        public float Value { get; }

        /// <summary>业务系统提供的可选记录 ID。</summary>
        public long? RecordId { get; }

        /// <summary>业务数据指定的覆盖颜色。</summary>
        public Color? Color { get; }

        /// <summary>将业务数据表达为可绘制值。</summary>
        /// <param name="label">当前记录名称。</param>
        /// <param name="value">当前记录数值。</param>
        /// <param name="recordId">用于悬停查找原始数据的可选记录 ID。</param>
        /// <param name="color">可选的覆盖颜色。</param>
        public ChartValue(string label, float value, long? recordId = null, Color? color = null)
        {
            // 数值以外的业务信息也能延续到可见画面。
            Label = label;
            Value = value;
            RecordId = recordId;
            Color = color;
        }
    }
}

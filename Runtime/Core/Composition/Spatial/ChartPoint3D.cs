using UnityEngine;

namespace JChart
{
    /// <summary>可同时保存有深度的原始数值与业务标识。</summary>
    public readonly struct ChartPoint3D
    {
        /// <summary>业务端提供的原始三维值。</summary>
        public Vector3 Position { get; }

        /// <summary>可用于显示的记录名称。</summary>
        public string Label { get; }

        /// <summary>可选的原始记录身份。</summary>
        public long? RecordId { get; }

        /// <summary>该记录可选的局部着色。</summary>
        public Color32? Color { get; }

        /// <summary>为三维位置保存一条完整的显示记录。</summary>
        /// <param name="position">三个独立数值方向的值。</param>
        /// <param name="label">可选可读名称。</param>
        /// <param name="recordId">业务提供方的稳定记录身份。</param>
        /// <param name="color">覆盖系列颜色的可选样式。</param>
        public ChartPoint3D(Vector3 position, string label = null, long? recordId = null, Color32? color = null)
        {
            // 原始坐标完整进入准备和交互过程。
            Position = position;
            Label = label;
            RecordId = recordId;
            Color = color;
        }
    }
}

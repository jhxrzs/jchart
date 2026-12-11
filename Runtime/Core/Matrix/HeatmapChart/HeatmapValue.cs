using UnityEngine;

namespace JChart
{
    /// <summary>一个热力网格单元的轴值、色阶数值和原始记录身份。</summary>
    public readonly struct HeatmapValue
    {
        /// <summary>单元的轴坐标中心。</summary>
        public Vector2 Center { get; }

        /// <summary>映射到颜色的原始强度。</summary>
        public float Intensity { get; }

        /// <summary>业务记录的可选标识。</summary>
        public long? RecordId { get; }

        /// <summary>单元的可选名称。</summary>
        public string Label { get; }

        /// <summary>创建一个中心位置独立于强度的热力单元。</summary>
        /// <param name="center">当前格子位于两根轴上的位置。</param>
        /// <param name="intensity">原始颜色映射数值。</param>
        /// <param name="recordId">可选原始标识。</param>
        /// <param name="label">详情文字中的单元名称。</param>
        public HeatmapValue(Vector2 center, float intensity, long? recordId = null, string label = null)
        {
            // 原始强度保留到交互，归一化只用于绘制颜色。
            Center = center;
            Intensity = intensity;
            RecordId = recordId;
            Label = label;
        }
    }
}

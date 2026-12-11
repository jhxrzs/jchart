using UnityEngine;

namespace JChart
{
    /// <summary>散点使用的二维位置和可选业务样式。</summary>
    public readonly struct ScatterValue
    {
        /// <summary>两根坐标轴上的位置。</summary>
        public Vector2 Position { get; }

        /// <summary>图层局部单位下的标记半径，零表示使用系列半径。</summary>
        public float Radius { get; }

        /// <summary>点的可选可读名称。</summary>
        public string Label { get; }

        /// <summary>散点对应的可选原始记录 ID。</summary>
        public long? RecordId { get; }

        /// <summary>为单个记录覆盖系列颜色。</summary>
        public Color? Color { get; }

        /// <summary>创建一个可以生成气泡或固定标记的数值点。</summary>
        /// <param name="position">数据坐标。</param>
        /// <param name="radius">标记显示半径。</param>
        /// <param name="label">提示框显示名称。</param>
        /// <param name="recordId">业务识别标识。</param>
        /// <param name="color">可选颜色。</param>
        public ScatterValue(Vector2 position, float radius = 0f, string label = null, long? recordId = null, Color? color = null)
        {
            // 保留散点样式和原始记录 ID。
            Position = position;
            Radius = radius;
            Label = label;
            RecordId = recordId;
            Color = color;
        }
    }
}

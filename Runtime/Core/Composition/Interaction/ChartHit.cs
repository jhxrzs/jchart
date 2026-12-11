using UnityEngine;

namespace JChart
{
    /// <summary>指针命中图形时对应的系列和数据记录。</summary>
    public readonly struct ChartHit
    {
        /// <summary>命中的系列标识。</summary>
        public string SeriesId { get; }

        /// <summary>系列在当前画面中保存的原始记录位置。</summary>
        public int DataIndex { get; }

        /// <summary>该索引所引用的原始输入集合。</summary>
        public ChartHitSource Source { get; }

        /// <summary>数据提供方用于跨刷新追踪记录的稳定标识。</summary>
        public long? RecordId { get; }

        /// <summary>命中位置对应的轴值或图种原始值。</summary>
        public Vector2 Value { get; }

        /// <summary>三维图的原始深度值，普通二维图使用空值。</summary>
        public float? DepthValue { get; }

        /// <summary>记录的可选可读名称。</summary>
        public string Label { get; }

        /// <summary>指针到可见图形的局部距离。</summary>
        public float Distance { get; }

        /// <summary>记录一次图形命中的来源。</summary>
        /// <param name="seriesId">所属系列。</param>
        /// <param name="dataIndex">提交画面时的源记录位置。</param>
        /// <param name="value">命中对应的数据值。</param>
        /// <param name="distance">指针到可见图形的距离。</param>
        /// <param name="recordId">数据提供方可选的稳定记录标识。</param>
        /// <param name="label">当前命中记录供提示框使用的名称。</param>
        public ChartHit(string seriesId, int dataIndex, Vector2 value, float distance, long? recordId = null,
            string label = null) : this(seriesId, dataIndex, value, distance, recordId, label, ChartHitSource.Point)
        {
        }

        /// <summary>记录来源可以在多个原始输入集合中区分的图形命中。</summary>
        /// <param name="seriesId">所属系列。</param>
        /// <param name="dataIndex">提交画面时在对应原始集合中的位置。</param>
        /// <param name="value">命中对应的数据值。</param>
        /// <param name="distance">指针到可见图形的距离。</param>
        /// <param name="recordId">数据提供方可选的稳定记录标识。</param>
        /// <param name="label">提示框可以使用的记录名称。</param>
        /// <param name="source">当前命中的原始输入集合。</param>
        /// <param name="depthValue">三维记录的可选原始深度。</param>
        public ChartHit(string seriesId, int dataIndex, Vector2 value, float distance, long? recordId, string label,
            ChartHitSource source, float? depthValue = null)
        {
            // 将画面上的值与其具体业务记录和数据集合关联。
            SeriesId = seriesId;
            DataIndex = dataIndex;
            RecordId = recordId;
            Label = label;
            Source = source;
            DepthValue = depthValue;
            Value = value;
            Distance = distance;
        }
    }
}

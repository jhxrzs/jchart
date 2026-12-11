using System;
using UnityEngine;

namespace JChart
{
    /// <summary>一个时间计划中的任务区间或零时长里程碑。</summary>
    public readonly struct GanttInterval
    {
        /// <summary>识别任务所属业务泳道。</summary>
        public string LaneId { get; }

        /// <summary>任务可读名称。</summary>
        public string Label { get; }

        /// <summary>任务实际开始日期和时间。</summary>
        public DateTime Start { get; }

        /// <summary>任务实际结束日期和时间。</summary>
        public DateTime End { get; }

        /// <summary>任务在业务数据中的可选记录 ID。</summary>
        public long? RecordId { get; }

        /// <summary>该任务实际显示的颜色。</summary>
        public Color32 Color { get; }

        /// <summary>记录使用同一时间基准的开始和结束时间。</summary>
        /// <param name="laneId">任务所在泳道的 ID。</param>
        /// <param name="label">用于交互和标签的任务名称。</param>
        /// <param name="start">任务起始时间。</param>
        /// <param name="end">任务结束时间，与起始相同时视为里程碑。</param>
        /// <param name="recordId">用于悬停查找的可选任务记录 ID。</param>
        /// <param name="color">可选的任务颜色。</param>
        public GanttInterval(string laneId, string label, DateTime start, DateTime end, long? recordId = null,
            Color32? color = null)
        {
            // 原始日期和标识完整保留到图形准备阶段。
            LaneId = laneId;
            Label = label;
            Start = start;
            End = end;
            RecordId = recordId;
            Color = color ?? new Color32(97, 204, 190, 245);
        }
    }
}

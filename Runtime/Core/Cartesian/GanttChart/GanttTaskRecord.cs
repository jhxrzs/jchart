using System;
using System.Globalization;
using UnityEngine;

namespace JH
{
    /// <summary>在图表编辑层级中保存的一条甘特任务记录。</summary>
    [Serializable]
    public struct GanttTaskRecord : IChartDefinitionRecord<GanttInterval>
    {
        /// <summary>系列内用于保留业务关联的记录标识。</summary>
        [SerializeField] private long id;

        /// <summary>任务所在泳道的稳定标识。</summary>
        [SerializeField] private string laneId;

        /// <summary>任务在时间条和提示中的名称。</summary>
        [SerializeField] private string label;

        /// <summary>以 ISO 日期表示的开始时间。</summary>
        [SerializeField] private string start;

        /// <summary>以 ISO 日期表示的结束时间。</summary>
        [SerializeField] private string end;

        /// <summary>该任务着色使用的颜色。</summary>
        [SerializeField] private Color32 color;

        /// <summary>系列内用于保留业务关联的记录标识。</summary>
        public long Id => id;

        /// <summary>从已有业务数据建立一条可在 Inspector 中编辑的记录。</summary>
        /// <param name="point">业务侧的原始记录。</param>
        /// <param name="fallbackId">原记录缺少稳定标识时使用的编号。</param>
        public GanttTaskRecord(GanttInterval point, long fallbackId)
        {
            // 保存已有的业务身份和图种处理所需的数据。
            id = point.RecordId ?? fallbackId;
            laneId = point.LaneId;
            label = point.Label;
            start = point.Start.ToString("s", CultureInfo.InvariantCulture);
            end = point.End.ToString("s", CultureInfo.InvariantCulture);
            color = point.Color;
        }

        /// <summary>创建交给图种处理的甘特任务数据。</summary>
        /// <returns>可以传给现有系列的业务数据。</returns>
        public GanttInterval ToValue()
        {
            // 映射回已有系列使用的原始数据类型。
            return new GanttInterval(laneId, label, DateTime.Parse(start, CultureInfo.InvariantCulture), DateTime.Parse(end, CultureInfo.InvariantCulture), id, color);
        }
    }
}

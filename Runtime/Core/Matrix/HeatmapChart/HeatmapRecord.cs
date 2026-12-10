using System;
using UnityEngine;

namespace JH
{
    /// <summary>在图表编辑层级中保存的一条二维热力格记录。</summary>
    [Serializable]
    public struct HeatmapRecord : IChartDefinitionRecord<HeatmapValue>
    {
        /// <summary>系列内用于保留业务关联的记录标识。</summary>
        [SerializeField] private long id;

        /// <summary>格子中心在横纵轴上的坐标。</summary>
        [SerializeField] private Vector2 center;

        /// <summary>决定格子着色的强度。</summary>
        [SerializeField] private float intensity;

        /// <summary>实际记录的显示名称。</summary>
        [SerializeField] private string label;

        /// <summary>系列内用于保留业务关联的记录标识。</summary>
        public long Id => id;

        /// <summary>从已有业务数据建立一条可在 Inspector 中编辑的记录。</summary>
        /// <param name="point">业务侧的原始记录。</param>
        /// <param name="fallbackId">原记录缺少稳定标识时使用的编号。</param>
        public HeatmapRecord(HeatmapValue point, long fallbackId)
        {
            // 保存已有的业务身份和图种处理所需的数据。
            id = point.RecordId ?? fallbackId;
            center = point.Center;
            intensity = point.Intensity;
            label = point.Label;
        }

        /// <summary>创建交给图种处理的二维热力格数据。</summary>
        /// <returns>可以传给现有系列的业务数据。</returns>
        public HeatmapValue ToValue()
        {
            // 映射回已有系列使用的原始数据类型。
            return new HeatmapValue(center, intensity, id, label);
        }
    }
}

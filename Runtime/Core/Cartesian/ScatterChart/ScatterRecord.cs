using System;
using UnityEngine;

namespace JH
{
    /// <summary>在图表编辑层级中保存的一条二维散点记录。</summary>
    [Serializable]
    public struct ScatterRecord : IChartDefinitionRecord<ScatterValue>
    {
        /// <summary>系列内用于保留业务关联的记录标识。</summary>
        [SerializeField] private long id;

        /// <summary>点在横纵轴上的位置。</summary>
        [SerializeField] private Vector2 position;

        /// <summary>该点的独立显示半径。</summary>
        [SerializeField] private float radius;

        /// <summary>该点在提示中的名称。</summary>
        [SerializeField] private string label;

        /// <summary>决定是否使用此记录提供的颜色。</summary>
        [SerializeField] private bool hasColor;

        /// <summary>该点的独立颜色。</summary>
        [SerializeField] private Color color;

        /// <summary>系列内用于保留业务关联的记录标识。</summary>
        public long Id => id;

        /// <summary>从已有业务数据建立一条可在 Inspector 中编辑的记录。</summary>
        /// <param name="point">业务侧的原始记录。</param>
        /// <param name="fallbackId">原记录缺少稳定标识时使用的编号。</param>
        public ScatterRecord(ScatterValue point, long fallbackId)
        {
            // 保存已有的业务身份和图种处理所需的数据。
            id = point.RecordId ?? fallbackId;
            position = point.Position;
            radius = point.Radius;
            label = point.Label;
            hasColor = point.Color.HasValue;
            color = point.Color.GetValueOrDefault();
        }

        /// <summary>创建交给图种处理的二维散点数据。</summary>
        /// <returns>可以传给现有系列的业务数据。</returns>
        public ScatterValue ToValue()
        {
            // 映射回已有系列使用的原始数据类型。
            return new ScatterValue(position, radius, label, id, hasColor ? color : (Color?)null);
        }
    }
}

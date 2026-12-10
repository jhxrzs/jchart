using System;
using UnityEngine;

namespace JH
{
    /// <summary>在图表编辑层级中保存的一条树图节点记录。</summary>
    [Serializable]
    public struct TreemapRecord : IChartDefinitionRecord<TreemapValue>
    {
        /// <summary>系列内用于保留业务关联的记录标识。</summary>
        [SerializeField] private long id;

        /// <summary>构成树关系的业务节点标识。</summary>
        [SerializeField] private string key;

        /// <summary>直属父节点的业务标识。</summary>
        [SerializeField] private string parentId;

        /// <summary>图元或提示显示的节点名称。</summary>
        [SerializeField] private string label;

        /// <summary>决定节点面积的数值。</summary>
        [SerializeField] private float weight;

        /// <summary>节点填充颜色。</summary>
        [SerializeField] private Color32 color;

        /// <summary>系列内用于保留业务关联的记录标识。</summary>
        public long Id => id;

        /// <summary>从已有业务数据建立一条可在 Inspector 中编辑的记录。</summary>
        /// <param name="point">业务侧的原始记录。</param>
        /// <param name="fallbackId">原记录缺少稳定标识时使用的编号。</param>
        public TreemapRecord(TreemapValue point, long fallbackId)
        {
            // 保存已有的业务身份和图种处理所需的数据。
            id = point.RecordId ?? fallbackId;
            key = point.Id;
            parentId = point.ParentId;
            label = point.Label;
            weight = point.Weight;
            color = point.Color;
        }

        /// <summary>创建交给图种处理的树图节点数据。</summary>
        /// <returns>可以传给现有系列的业务数据。</returns>
        public TreemapValue ToValue()
        {
            // 映射回已有系列使用的原始数据类型。
            return new TreemapValue(key, parentId, label, weight, id, color);
        }
    }
}

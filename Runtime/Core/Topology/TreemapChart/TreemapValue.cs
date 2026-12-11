using UnityEngine;

namespace JChart
{
    /// <summary>树形矩图的一个业务层级节点。</summary>
    public readonly struct TreemapValue
    {
        /// <summary>节点在整棵树中的稳定标识。</summary>
        public string Id { get; }

        /// <summary>父节点标识，空值表示一个根。</summary>
        public string ParentId { get; }

        /// <summary>节点的可读名称。</summary>
        public string Label { get; }

        /// <summary>叶子节点参加面积分配的权重。</summary>
        public float Weight { get; }

        /// <summary>可选的原始记录身份。</summary>
        public long? RecordId { get; }

        /// <summary>节点的自定义填充颜色。</summary>
        public Color32 Color { get; }

        /// <summary>连接业务身份、父节点和原始权重。</summary>
        /// <param name="id">全树唯一节点标识。</param>
        /// <param name="parentId">直接父节点标识，空值表示根。</param>
        /// <param name="label">用于区域标题和拾取的名称。</param>
        /// <param name="weight">叶节点可参与计算的非负权重。</param>
        /// <param name="recordId">来自源系统的可选身份。</param>
        /// <param name="color">用于图形的可选颜色。</param>
        public TreemapValue(string id, string parentId, string label, float weight, long? recordId = null,
            Color32? color = null)
        {
            // 结构化父关系使树层级与源存储顺序分离。
            Id = id;
            ParentId = parentId;
            Label = label;
            Weight = weight;
            RecordId = recordId;
            Color = color ?? new Color32(86, 168, 194, 236);
        }
    }
}

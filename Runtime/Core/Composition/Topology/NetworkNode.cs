using UnityEngine;

namespace JChart
{
    /// <summary>可供关系布局与流量布局共同使用的业务节点。</summary>
    public readonly struct NetworkNode
    {
        /// <summary>关系引用的稳定端点标识。</summary>
        public string Id { get; }

        /// <summary>对用户显示的名称。</summary>
        public string Label { get; }

        /// <summary>节点在业务数据中的可选记录 ID。</summary>
        public long? RecordId { get; }

        /// <summary>节点的显示颜色。</summary>
        public Color32 Color { get; }

        /// <summary>为一个业务实体记录可用于连接的标识。</summary>
        /// <param name="id">系列中唯一的端点键。</param>
        /// <param name="label">节点的可读名称。</param>
        /// <param name="recordId">可选的源系统识别信息。</param>
        /// <param name="color">可选的节点填充色。</param>
        public NetworkNode(string id, string label, long? recordId = null, Color32? color = null)
        {
            // 没有专门显示名称的节点使用业务键。
            Id = id;
            Label = string.IsNullOrEmpty(label) ? id : label;
            RecordId = recordId;
            Color = color ?? new Color32(103, 194, 214, 245);
        }
    }
}

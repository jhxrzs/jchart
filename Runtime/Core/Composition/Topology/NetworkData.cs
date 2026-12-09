using UnityEngine;

namespace JH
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

    /// <summary>两个节点之间的一条关系及其数值和记录 ID。</summary>
    public readonly struct NetworkLink
    {
        /// <summary>关系开始端点。</summary>
        public string From { get; }

        /// <summary>关系结束端点。</summary>
        public string To { get; }

        /// <summary>用于流带与线宽的正数权重。</summary>
        public float Weight { get; }

        /// <summary>关系的可选说明。</summary>
        public string Label { get; }

        /// <summary>关系在业务数据中的可选记录 ID。</summary>
        public long? RecordId { get; }

        /// <summary>覆盖默认关系颜色的可选值。</summary>
        public Color32? Color { get; }

        /// <summary>描述一条从起点到终点的带权业务关系。</summary>
        /// <param name="from">起点的节点 ID。</param>
        /// <param name="to">终点的节点 ID。</param>
        /// <param name="weight">可视布局所使用的权重。</param>
        /// <param name="label">可选关系名称。</param>
        /// <param name="recordId">关系在业务数据中的可选记录 ID。</param>
        /// <param name="color">可选的边显示颜色。</param>
        public NetworkLink(string from, string to, float weight, string label = null, long? recordId = null,
            Color32? color = null)
        {
            // 布局在端点全部读取之后检查连接是否存在。
            From = from;
            To = to;
            Weight = weight;
            Label = label;
            RecordId = recordId;
            Color = color;
        }
    }

    /// <summary>将源模型的节点与关系映射成同一个拓扑模型。</summary>
    /// <typeparam name="TNode">源业务节点结构。</typeparam>
    /// <typeparam name="TLink">源业务边结构。</typeparam>
    public interface INetworkMapper<TNode, TLink> where TNode : struct where TLink : struct
    {
        /// <summary>从原始记录读取节点 ID、名称和样式。</summary>
        /// <param name="source">业务节点记录。</param>
        /// <param name="node">布局使用的节点。</param>
        /// <returns>成功读取可参与处理的节点时返回 true。</returns>
        bool TryMapNode(in TNode source, out NetworkNode node);

        /// <summary>从关系记录读取端点、权重与来源。</summary>
        /// <param name="source">原始的关系记录。</param>
        /// <param name="link">布局使用的关系。</param>
        /// <returns>成功读取关系时返回 true。</returns>
        bool TryMapLink(in TLink source, out NetworkLink link);
    }
}

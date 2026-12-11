using UnityEngine;

namespace JChart
{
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
}

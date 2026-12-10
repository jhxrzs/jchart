using System;
using UnityEngine;

namespace JH
{
    /// <summary>在图表编辑层级中保存的一条网络连线记录。</summary>
    [Serializable]
    public struct ChartNetworkLinkRecord : IChartDefinitionRecord<NetworkLink>
    {
        /// <summary>系列内用于保留业务关联的记录标识。</summary>
        [SerializeField] private long id;

        /// <summary>连接的起点节点标识。</summary>
        [SerializeField] private string from;

        /// <summary>连接的终点节点标识。</summary>
        [SerializeField] private string to;

        /// <summary>决定连线宽度的权重。</summary>
        [SerializeField] private float weight;

        /// <summary>在拾取时显示的连接名称。</summary>
        [SerializeField] private string label;

        /// <summary>决定是否使用此记录提供的颜色。</summary>
        [SerializeField] private bool hasColor;

        /// <summary>连接覆盖的着色。</summary>
        [SerializeField] private Color32 color;

        /// <summary>系列内用于保留业务关联的记录标识。</summary>
        public long Id => id;

        /// <summary>从已有业务数据建立一条可在 Inspector 中编辑的记录。</summary>
        /// <param name="point">业务侧的原始记录。</param>
        /// <param name="fallbackId">原记录缺少稳定标识时使用的编号。</param>
        public ChartNetworkLinkRecord(NetworkLink point, long fallbackId)
        {
            // 保存已有的业务身份和图种处理所需的数据。
            id = point.RecordId ?? fallbackId;
            from = point.From;
            to = point.To;
            weight = point.Weight;
            label = point.Label;
            hasColor = point.Color.HasValue;
            color = point.Color.GetValueOrDefault();
        }

        /// <summary>创建交给图种处理的网络连线数据。</summary>
        /// <returns>可以传给现有系列的业务数据。</returns>
        public NetworkLink ToValue()
        {
            // 映射回已有系列使用的原始数据类型。
            return new NetworkLink(from, to, weight, label, id, hasColor ? color : (Color32?)null);
        }
    }
}

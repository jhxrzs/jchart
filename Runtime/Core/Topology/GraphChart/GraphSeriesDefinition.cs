using System;
using System.Collections.Generic;
using UnityEngine;

namespace JH
{
    /// <summary>为关系图保存节点、连线和确定节点位置的方式。</summary>
    [Serializable]
    public sealed class GraphSeriesDefinition : NetworkSeriesDefinition
    {
        /// <summary>节点默认采用的布局算法。</summary>
        public GraphLayout Layout = GraphLayout.Circular;

        /// <summary>是否显示关系方向。</summary>
        public bool Directed = true;

        /// <summary>允许固定在预设位置的节点。</summary>
        [SerializeField] private List<GraphNodePosition> positions = new List<GraphNodePosition>();

        /// <summary>按业务身份保存固定在视图内的节点位置。</summary>
        /// <param name="values">各节点在绘图区内的归一化坐标。</param>
        public void SetPositions(IReadOnlyDictionary<string, Vector2> values)
        {
            // 节点的其它业务字段由独立的记录列表保存。
            positions.Clear();
            foreach (var pair in values) positions.Add(new GraphNodePosition(pair.Key, pair.Value));
        }

        /// <summary>应用关系图的方向、布局和固定坐标配置。</summary>
        /// <returns>可以使用预设节点位置的泛型关系图系列。</returns>
        protected override NetworkSeries<NetworkNode, NetworkLink> CreateNetwork()
        {
            // 由实际图种继续判断未固定节点的排列和连线方式。
            var series = new GraphSeries<NetworkNode, NetworkLink>(Id, Label, this);
            series.SetLayout(Layout, Directed);
            if (positions.Count == 0) return series;

            // 固定位置按稳定节点身份传入布局。
            var map = new Dictionary<string, Vector2>(StringComparer.Ordinal);
            foreach (var item in positions) map.Add(item.NodeId, item.Position);
            series.SetPositions(map);
            return series;
        }
    }
}

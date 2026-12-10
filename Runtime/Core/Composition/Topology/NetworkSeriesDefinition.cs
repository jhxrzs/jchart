using System;
using System.Collections.Generic;
using UnityEngine;

namespace JH
{
    /// <summary>为网络图和桑基图保存可独立编辑的节点与连线。</summary>
    [Serializable]
    public abstract class NetworkSeriesDefinition : ChartPointSeriesDefinition<ChartNetworkNodeRecord, NetworkNode>,
        INetworkMapper<NetworkNode, NetworkLink>
    {
        /// <summary>可连到多条关系的业务节点。</summary>
        [SerializeField] private List<ChartNetworkNodeRecord> nodes = new List<ChartNetworkNodeRecord>();

        /// <summary>在业务节点之间独立编辑的带权连线。</summary>
        [SerializeField] private List<ChartNetworkLinkRecord> links = new List<ChartNetworkLinkRecord>();

        /// <summary>在当前配置中保存的初始节点。</summary>
        protected override List<ChartNetworkNodeRecord> SavedRecords => nodes;

        /// <summary>替换起始的连线数据。</summary>
        /// <param name="values">权重和关系均已由调用方指定的边。</param>
        public void SetLinks(IEnumerable<NetworkLink> values)
        {
            // 普通关系与独立的运行时连线保持同一业务结构。
            links.Clear();
            foreach (var value in values) links.Add(new ChartNetworkLinkRecord(value, links.Count + 1));
        }

        /// <summary>配置实际拓扑系列及其初始的关联数据。</summary>
        /// <param name="context">图表可用的共有布局及轴。</param>
        /// <returns>已准备初始边并等待写入节点的泛型系列。</returns>
        protected sealed override PointSeries<NetworkNode> CreatePointSeries(ChartSeriesBuildContext context)
        {
            // 端点身份使用业务节点键，外观则按各自的记录编号绑定。
            var byKey = new HashSet<string>(StringComparer.Ordinal);
            foreach (var record in nodes)
            {
                // 先校验所有连接可能使用的端点。
                string key = record.ToValue().Id;
                if (string.IsNullOrWhiteSpace(key) || !byKey.Add(key))
                    throw new InvalidOperationException($"系列 {Id} 的节点标识 {key} 为空或重复。");
            }

            // 每条边保持自己的数据身份，即使起止节点相同。
            var ids = new HashSet<long>();
            var edges = new List<NetworkLink>(links.Count);
            foreach (var record in links)
            {
                // 编译阶段指出缺失端点或重复编号。
                var edge = record.ToValue();
                if (!ids.Add(record.Id) || !byKey.Contains(edge.From) || !byKey.Contains(edge.To))
                    throw new InvalidOperationException($"系列 {Id} 的连线 {record.Id} 编号重复或端点不存在。");
                edges.Add(edge);
            }

            // 由原网络图或桑基图负责后续数据准备与绘制。
            var series = CreateNetwork();
            series.SetLinks(edges);
            return series;
        }

        /// <summary>创建实现当前网络布局规则的已有类型。</summary>
        /// <returns>尚未写入节点和边的系列。</returns>
        protected abstract NetworkSeries<NetworkNode, NetworkLink> CreateNetwork();

        /// <summary>为当前配置保存一条节点。</summary>
        /// <param name="value">输入节点及其显示字段。</param>
        /// <param name="fallbackId">当前节点缺少身份时使用的记录号。</param>
        /// <returns>可在 Inspector 中编辑的节点。</returns>
        protected override ChartNetworkNodeRecord StoreRecord(in NetworkNode value, long fallbackId)
        {
            // 保存独立的业务端点标识与原记录编号。
            return new ChartNetworkNodeRecord(value, fallbackId);
        }

        /// <summary>取得此节点用于绑定图元的记录编号。</summary>
        /// <param name="record">已保存的业务节点。</param>
        /// <returns>系列内稳定的记录编号。</returns>
        protected override long ReadId(in ChartNetworkNodeRecord record)
        {
            // 节点的位置由独立的网络布局处理。
            return record.Id;
        }

        /// <summary>取得一条供网络图系列处理的原节点。</summary>
        /// <param name="record">保存在 Inspector 中的节点。</param>
        /// <returns>由泛型系列保存的源节点。</returns>
        protected override NetworkNode ReadValue(in ChartNetworkNodeRecord record)
        {
            // 使用与运行时代码相同的业务节点类型。
            return record.ToValue();
        }

        /// <summary>读取已经具有位置或显示元数据的节点。</summary>
        /// <param name="source">实际业务节点。</param>
        /// <param name="node">图表布局所需的节点。</param>
        /// <returns>读取完整节点时返回 true。</returns>
        bool INetworkMapper<NetworkNode, NetworkLink>.TryMapNode(in NetworkNode source, out NetworkNode node)
        {
            // 原类型已经保存相关字段。
            node = source;
            return true;
        }

        /// <summary>读取已经具有关系和权重的边。</summary>
        /// <param name="source">实际业务连线。</param>
        /// <param name="link">图表布局所需的连线。</param>
        /// <returns>读取完整连线时返回 true。</returns>
        bool INetworkMapper<NetworkNode, NetworkLink>.TryMapLink(in NetworkLink source, out NetworkLink link)
        {
            // 原类型已经保存端点与权重。
            link = source;
            return true;
        }
    }
}

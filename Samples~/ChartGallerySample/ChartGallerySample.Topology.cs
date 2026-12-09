using System.Collections.Generic;
using JH;
using UnityEngine;

/// <summary>画廊的原生层级、关系与流量图示例。</summary>
public sealed partial class ChartGallerySample
{
    /// <summary>登记树、相连网络和有向流量的独立页面。</summary>
    private void RegisterTopologyPages()
    {
        // 树形矩聚焦页与关系图布局变化都使用相同的原始业务数据。
        Register("treemap", "Treemap", "Warehouse area grouped by service and use", chart => BuildTreemap(chart, null));
        Register("treemap-focus", "Treemap detail", "Zoom into the freight sub-tree while retaining record identities",
            chart => BuildTreemap(chart, "freight"));
        Register("graph", "Network map", "Route map with fixed stations and directed links",
            chart => BuildGraph(chart, true));
        Register("graph-force", "Force graph", "The same routes arranged by a deterministic force layout",
            chart => BuildGraph(chart, false));
        Register("sankey", "Sankey flow", "Power routed from generation through the grid to destinations", BuildSankey);
    }

    /// <summary>以具体站场功能和业务空间展示仓库面积。</summary>
    /// <param name="chart">画廊当前图层。</param>
    /// <param name="focus">可选的业务子树身份。</param>
    private static void BuildTreemap(PlotChart chart, string focus)
    {
        // 可持续更新的业务树与显示层选择分别设置。
        var tree = chart.AddSeries(new TreemapSeries<TreemapValue>("warehouse", "Warehouse area", new TreeAdapter()));
        tree.FocusId = focus;
        tree.AddPoints(new[]
        {
            new TreemapValue("freight", null, "Freight", 0, 2101, new Color32(76, 167, 194, 255)),
            new TreemapValue("dock", "freight", "Docks", 62, 2102, new Color32(54, 129, 154, 255)),
            new TreemapValue("consolidation", "freight", "Consolidation", 45, 2103, new Color32(64, 151, 177, 255)),
            new TreemapValue("dispatch", "freight", "Dispatch", 33, 2104, new Color32(76, 141, 172, 255)),
            new TreemapValue("repair", null, "Maintenance", 0, 2151, new Color32(171, 101, 130, 255)),
            new TreemapValue("workshop", "repair", "Workshop", 32, 2152, new Color32(158, 82, 121, 255)),
            new TreemapValue("inspection", "repair", "Inspection", 26, 2153, new Color32(150, 83, 142, 255)),
            new TreemapValue("admin", null, "Office", 24, 2201, new Color32(137, 119, 173, 255))
        });
    }

    /// <summary>在固定站点位置或自动分布位置显示路线网络。</summary>
    /// <param name="chart">画廊当前绘图区。</param>
    /// <param name="usePositions">是否使用业务地图中的固定位置。</param>
    private static void BuildGraph(PlotChart chart, bool usePositions)
    {
        // 相同的节点与关系记录可以选择不同布局来解释。
        var graph = chart.AddSeries(new GraphSeries<NetworkNode, NetworkLink>("transit", "Regional links", new NetworkAdapter()));
        graph.SetLayout(usePositions ? GraphLayout.Circular : GraphLayout.ForceDirected, true);
        if (usePositions)
        {
            // 有固定业务位置时，关系只影响边显示与节点尺度。
            graph.SetPositions(new Dictionary<string, Vector2>
            {
                ["north"] = new Vector2(0.14f, 0.77f), ["terminal"] = new Vector2(0.43f, 0.64f), ["hill"] = new Vector2(0.77f, 0.84f),
                ["west"] = new Vector2(0.08f, 0.27f), ["dock"] = new Vector2(0.66f, 0.52f), ["east"] = new Vector2(0.89f, 0.38f),
                ["park"] = new Vector2(0.34f, 0.2f), ["yard"] = new Vector2(0.62f, 0.09f)
            });
        }

        // 节点色别表示承担的交通功能，边身份对应独立的业务路段。
        var core = new Color32(100, 224, 215, 255);
        var transfer = new Color32(241, 179, 103, 255);
        graph.AddPoints(new[]
        {
            new NetworkNode("north", "North Pass", 2301), new NetworkNode("terminal", "Central", 2302, core),
            new NetworkNode("hill", "Hill Dock", 2303, transfer), new NetworkNode("west", "West Point", 2304),
            new NetworkNode("dock", "Ferry", 2305, transfer), new NetworkNode("east", "East Gate", 2306),
            new NetworkNode("park", "City Park", 2307), new NetworkNode("yard", "Depot", 2308, core)
        });
        graph.SetLinks(new[]
        {
            new NetworkLink("north", "terminal", 11, "Northern Express", 2351),
            new NetworkLink("terminal", "hill", 8, "Hill Branch", 2352), new NetworkLink("west", "terminal", 9, recordId: 2353),
            new NetworkLink("terminal", "dock", 13, recordId: 2354), new NetworkLink("dock", "terminal", 7, recordId: 2355),
            new NetworkLink("dock", "east", 5, recordId: 2356), new NetworkLink("west", "park", 6, recordId: 2357),
            new NetworkLink("park", "terminal", 10, recordId: 2358), new NetworkLink("park", "yard", 4, recordId: 2359),
            new NetworkLink("yard", "dock", 9, recordId: 2360), new NetworkLink("yard", "east", 4, recordId: 2361)
        });
    }

    /// <summary>以独立关系记录解释产生、分配和最后接收的电量。</summary>
    /// <param name="chart">画廊当前绘图区。</param>
    private static void BuildSankey(PlotChart chart)
    {
        // 各列由拓扑深度决定，同一流量在两端拥有一致带宽。
        var flow = chart.AddSeries(new SankeySeries<NetworkNode, NetworkLink>("power", "Power distribution", new NetworkAdapter()));
        flow.AddPoints(new[]
        {
            new NetworkNode("wind", "Wind", 2401, new Color32(94, 211, 182, 255)),
            new NetworkNode("solar", "Solar", 2402, new Color32(245, 184, 105, 255)),
            new NetworkNode("reserve", "Reserve", 2403, new Color32(178, 157, 233, 255)),
            new NetworkNode("north", "North grid", 2404, new Color32(86, 169, 226, 255)),
            new NetworkNode("south", "South grid", 2405, new Color32(89, 187, 197, 255)),
            new NetworkNode("homes", "Housing", 2406, new Color32(112, 188, 227, 255)),
            new NetworkNode("port", "Port", 2407, new Color32(108, 205, 168, 255)),
            new NetworkNode("storage", "Storage", 2408, new Color32(229, 143, 168, 255))
        });
        flow.SetLinks(new[]
        {
            new NetworkLink("wind", "north", 30, recordId: 2451), new NetworkLink("wind", "south", 10, recordId: 2452),
            new NetworkLink("solar", "north", 14, recordId: 2453), new NetworkLink("solar", "south", 20, recordId: 2454),
            new NetworkLink("reserve", "south", 11, recordId: 2455),
            new NetworkLink("north", "homes", 27, recordId: 2456), new NetworkLink("north", "port", 10, recordId: 2457),
            new NetworkLink("north", "storage", 7, recordId: 2458), new NetworkLink("south", "homes", 8, recordId: 2459),
            new NetworkLink("south", "port", 23, recordId: 2460), new NetworkLink("south", "storage", 10, recordId: 2461)
        });
    }

    /// <summary>读取样例已有的树节点记录。</summary>
    private sealed class TreeAdapter : ITreemapMapper<TreemapValue>
    {
        /// <summary>保留业务树节点的权重、端点和原始记录。</summary>
        /// <param name="point">样例树节点。</param>
        /// <param name="value">原样交给布局的业务节点。</param>
        /// <returns>可以读取节点时返回 true。</returns>
        public bool TryMap(in TreemapValue point, out TreemapValue value)
        {
            // 布局会从当前输入判断正确的树根与层次。
            value = point;
            return true;
        }
    }

    /// <summary>给两个网络图种提供相同的样例业务字段。</summary>
    private sealed class NetworkAdapter : INetworkMapper<NetworkNode, NetworkLink>
    {
        /// <summary>读取业务节点与图例字段。</summary>
        /// <param name="source">样例原始节点记录。</param>
        /// <param name="node">已定义的可见业务节点。</param>
        /// <returns>可以交给布局准备时返回 true。</returns>
        public bool TryMapNode(in NetworkNode source, out NetworkNode node)
        {
            // 保留原始的端点标识与业务名称。
            node = source;
            return true;
        }

        /// <summary>读取真实方向和边连接值。</summary>
        /// <param name="source">样例中的原始关系。</param>
        /// <param name="link">布局使用的关系字段。</param>
        /// <returns>可以交给拓扑解析时返回 true。</returns>
        public bool TryMapLink(in NetworkLink source, out NetworkLink link)
        {
            // 两种布局各自解释边长或宽度。
            link = source;
            return true;
        }
    }
}

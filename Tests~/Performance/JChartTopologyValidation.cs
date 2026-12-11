using System;
using System.Collections;
using System.Collections.Generic;
using JChart;
using UnityEngine;

/// <summary>核对树形矩、关系网络与桑基流量的显示和原始来源。</summary>
public sealed class JChartTopologyValidation : MonoBehaviour
{
    /// <summary>本轮验证是否报告了错误。</summary>
    private bool _failed;

    /// <summary>只在独立拓扑验证模式中生成验证对象。</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Launch()
    {
        // 其他样例保留原运行路径。
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-verify-jchart-topology") < 0) return;
        new GameObject("Topology validation").AddComponent<JChartTopologyValidation>();
    }

    /// <summary>以实际 Canvas 绘图测试真实布局。</summary>
    /// <returns>等待各图种的网格和业务拾取结果生效。</returns>
    private IEnumerator Start()
    {
        // 以独立工程的 Canvas 为各个拓扑图提供一致的局部坐标。
        yield return null;
        var canvas = FindAnyObjectByType<Vector2LineChart>().GetComponentInParent<Canvas>();
        FindAnyObjectByType<TestChart>().enabled = false;
        foreach (Transform child in canvas.transform) child.gameObject.SetActive(false);
        var holder = new GameObject("Topology cases", typeof(RectTransform));
        var rect = (RectTransform)holder.transform;
        rect.SetParent(canvas.transform, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(30, 30);
        rect.offsetMax = new Vector2(-30, -30);
        var chart = holder.AddComponent<PlotChart>();
        var adapter = new Adapter();

        // 后写入的业务节点接管权重，游离节点和环不参加面积分配。
        var tree = chart.AddSeries(new TreemapSeries<TreemapValue>("tree", "Tree", adapter) { FocusId = "group" });
        tree.AddPoint(new TreemapValue("group", null, "Group", 100, 9100));
        tree.AddPoint(new TreemapValue("leaf", "group", "Stale weight", 7, 9101));
        tree.AddPoint(new TreemapValue("leaf", "group", "Visible leaf", 42, 9102));
        tree.AddPoint(new TreemapValue("missing", "no parent", "Orphan", 72, 9103));
        tree.AddPoint(new TreemapValue("cycle-a", "cycle-b", "Cycle A", 91, 9104));
        tree.AddPoint(new TreemapValue("cycle-b", "cycle-a", "Cycle B", 92, 9105));
        yield return new WaitForSecondsRealtime(0.17f);
        var plot = chart.PlotRect;
        bool leaf = chart.TryHit(plot.center, 0f, out var hit) && hit.RecordId == 9102 && hit.Value.y == 42f;
        var title = new Vector2(plot.center.x, plot.yMax - 23.5f);
        bool parent = chart.TryHit(title, 0f, out hit) && hit.RecordId == 9100 && hit.Value.x == 42f;
        Check(leaf && parent, "树形矩的聚焦、后写权重、父子命中与聚合面积正确");
        tree.FocusId = "cycle-a";
        yield return new WaitForSecondsRealtime(0.15f);
        Check(chart.TryHit(plot.center, 0f, out hit) && hit.RecordId == 9102,
            "聚焦到无法从根到达的环时仍能显示健康的业务树");
        chart.RemoveSeries("tree");

        // 关系与节点可以各自拥有索引零，由来源属性明确区分。
        var graph = chart.AddSeries(new GraphSeries<NetworkNode, NetworkLink>("routes", "Routes", adapter));
        graph.SetPositions(new Dictionary<string, Vector2> { ["a"] = new(0.2f, 0.5f), ["b"] = new(0.8f, 0.5f) });
        graph.AddPoint(new NetworkNode("a", "Source", 9200));
        graph.AddPoint(new NetworkNode("b", "Target", 9201));
        graph.AddLink(new NetworkLink("a", "b", 8f, "Route", 9250));
        graph.AddLink(new NetworkLink("a", "missing", 123f, "Invalid", 9251));
        yield return new WaitForSecondsRealtime(0.17f);
        float margin = Mathf.Min(39f, Mathf.Min(plot.width, plot.height) * 0.12f);
        float x = plot.xMin + margin + (plot.width - 2f * margin) * 0.2f;
        bool node = chart.TryHit(new Vector2(x, plot.center.y), 0f, out hit) && hit.RecordId == 9200 &&
            hit.Source == ChartHitSource.Node && hit.DataIndex == 0 && hit.Value.x == 1;
        bool link = chart.TryHit(plot.center, 0f, out hit) && hit.RecordId == 9250 &&
            hit.Source == ChartHitSource.Link && hit.DataIndex == 0 && hit.Value.x == 8;
        Check(node && link, "关系的固定节点与独立边可分别使用原始索引并互相区分");
        graph.SetLinks(graph.Links);
        yield return new WaitForSecondsRealtime(0.15f);
        Check(chart.TryHit(plot.center, 0f, out hit) && hit.RecordId == 9250 && graph.Links.Count == 2,
            "替换批次可以安全枚举自身关系视图");
        chart.RemoveSeries("routes");

        // 流量共享一个宽度尺度，并确定性忽略回边。
        var sankey = chart.AddSeries(new SankeySeries<NetworkNode, NetworkLink>("flow", "Flow", adapter));
        sankey.AddPoint(new NetworkNode("a", "Input", 9300));
        sankey.AddPoint(new NetworkNode("b", "Transit", 9301));
        sankey.AddPoint(new NetworkNode("c", "Output", 9302));
        sankey.AddLink(new NetworkLink("a", "b", 8, recordId: 9351));
        sankey.AddLink(new NetworkLink("a", "c", 2, recordId: 9352));
        sankey.AddLink(new NetworkLink("b", "c", 8, recordId: 9353));
        sankey.AddLink(new NetworkLink("c", "b", 50, recordId: 9354));
        yield return new WaitForSecondsRealtime(0.17f);
        float horizontal = Mathf.Min(41f, plot.width * 0.12f);
        var source = new Vector2(plot.xMin + horizontal, plot.center.y);
        node = chart.TryHit(source, 0f, out hit) && hit.RecordId == 9300 &&
            hit.Source == ChartHitSource.Node && hit.Value == new Vector2(0, 10);
        bool middle = chart.TryHit(plot.center, 0f, out hit) && hit.RecordId == 9301 &&
            hit.Value == new Vector2(8, 8);
        Check(node && middle && sankey.SkippedCycleLinkCount == 1,
            "桑基节点保留流入流出量、正确分列并排除一个真实回边");

        // 在源和中转节点之间查找较大流带内部的可交互位置。
        float column = Mathf.Lerp(source.x, plot.center.x, 0.42f);
        link = false;
        for (int step = 0; step <= 20 && !link; step++)
        {
            // 每个可见流带必须返回自身的原始业务关系而非节点。
            var local = new Vector2(column, Mathf.Lerp(plot.yMin, plot.yMax, step / 20f));
            link = chart.TryHit(local, 0f, out hit) && hit.RecordId == 9351 &&
                hit.Source == ChartHitSource.Link && hit.Value == new Vector2(8f, 0.8f);
        }
        Check(link, "桑基连接可从实际曲线流带取得原重量和来源占比");

        // 退出码和完成标记供完整测试运行器检查。
        Destroy(holder);
        Debug.Log($"JCHART TOPOLOGY DONE failed={_failed}");
        Application.Quit(_failed ? 1 : 0);
    }

    /// <summary>记录独立的一项拓扑检查。</summary>
    /// <param name="condition">行为是否符合预期。</param>
    /// <param name="message">核查的具体内容。</param>
    private void Check(bool condition, string message)
    {
        // 全部类型都能在同一次验证中完成。
        _failed |= !condition;
        if (condition) Debug.Log("JCHART TOPOLOGY PASS " + message);
        else Debug.LogError("JCHART TOPOLOGY FAIL " + message);
    }

    /// <summary>保持每个验证源已经携带的业务身份。</summary>
    private sealed class Adapter : ITreemapMapper<TreemapValue>, INetworkMapper<NetworkNode, NetworkLink>
    {
        /// <summary>读取已经准备好的业务树记录。</summary>
        /// <param name="point">验证用树节点。</param>
        /// <param name="value">图层读到的树记录。</param>
        /// <returns>已读取字段时返回 true。</returns>
        public bool TryMap(in TreemapValue point, out TreemapValue value)
        {
            // 有效树根、父指针和环由布局解释。
            value = point;
            return true;
        }

        /// <summary>读取连接图中的真实业务端点。</summary>
        /// <param name="source">验证节点源。</param>
        /// <param name="node">网络准备阶段读到的端点。</param>
        /// <returns>成功获取端点时返回 true。</returns>
        public bool TryMapNode(in NetworkNode source, out NetworkNode node)
        {
            // 端点身份在节点空间独立校验。
            node = source;
            return true;
        }

        /// <summary>读取实际的边权重与业务元数据。</summary>
        /// <param name="source">验证所用业务连接。</param>
        /// <param name="link">网络准备阶段使用的关系。</param>
        /// <returns>成功获取关系时返回 true。</returns>
        public bool TryMapLink(in NetworkLink source, out NetworkLink link)
        {
            // 关系独立于节点公开读取。
            link = source;
            return true;
        }
    }
}

using System;
using System.Collections;
using JChart;
using UnityEngine;

/// <summary>在 Unity Player 验证运行时组件发现和嵌套图表隔离。</summary>
public sealed class JChartOwnershipValidation : MonoBehaviour
{
    /// <summary>是否有验证条件失败。</summary>
    private bool _failed;

    /// <summary>在专用命令参数下启动组件归属回归。</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Launch()
    {
        // 普通图表示例维持自己的运行逻辑。
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-verify-jchart-ownership") < 0) return;
        new GameObject("Chart ownership validation").AddComponent<JChartOwnershipValidation>();
    }

    /// <summary>验证实际刷新、运行时重绑以及子图表隔离。</summary>
    /// <returns>等候提交完成的回归协程。</returns>
    private IEnumerator Start()
    {
        // 创建嵌套图表和各自的探针，两个图表使用相同数据类型。
        var outerObject = new GameObject("Outer chart", typeof(RectTransform));
        var outer = outerObject.AddComponent<Vector2LineChart>();
        var outerProbe = outerObject.AddComponent<JChartOwnershipProbe>();
        var innerObject = new GameObject("Inner chart", typeof(RectTransform));
        innerObject.transform.SetParent(outerObject.transform, false);
        var inner = innerObject.AddComponent<Vector2LineChart>();
        var innerProbe = innerObject.AddComponent<JChartOwnershipProbe>();

        // 运行时安装组件后刷新归属，两个列表各自只包含自己的探针。
        outer.RefreshComponents();
        inner.RefreshComponents();
        yield return new WaitForSecondsRealtime(0.15f);
        Check(outer.Renders.Length == 1 && ReferenceEquals(outer.Renders[0], outerProbe) &&
            inner.Renders.Length == 1 && ReferenceEquals(inner.Renders[0], innerProbe),
            "嵌套图表的渲染组件各自归属于最近的一张图表");

        // 单独写入父图，统计这一轮真正收到的绘制请求。
        int beforeOuter = outerProbe.RenderCount;
        int beforeInner = innerProbe.RenderCount;
        outer.AddPoint(new Vector2(0, 1));
        yield return new WaitForSecondsRealtime(0.15f);
        Check(outerProbe.RenderCount == beforeOuter + 1 && innerProbe.RenderCount == beforeInner,
            "更新父图时子图渲染器不进入父图的刷新循环");

        // 在候选子对象已存在的情况下动态添加组件并明确重绑。
        var slot = new GameObject("Runtime slot", typeof(RectTransform));
        slot.transform.SetParent(outerObject.transform, false);
        yield return null;
        var added = slot.AddComponent<JChartOwnershipProbe>();
        var processor = slot.AddComponent<SortByX>();
        outer.RefreshComponents();
        yield return new WaitForSecondsRealtime(0.15f);
        Check(added.RenderCount > 0 && outer.GetProcessor<SortByX>() == processor,
            "运行时重绑会纳入新安装的渲染器和处理器");

        // 将整个子对象转移到另一张图并重新解析两个根。
        slot.transform.SetParent(innerObject.transform, false);
        outer.RefreshComponents();
        inner.RefreshComponents();
        yield return new WaitForSecondsRealtime(0.15f);
        Check(outer.Renders.Length == 1 && inner.Renders.Length == 2 && ReferenceEquals(processor.Data, inner) &&
            !outer.GetProcessor<SortByX>() && inner.GetProcessor<SortByX>() == processor,
            "移动组件后旧图表释放归属，新图表接管");

        // 在仍有缓存的情况下移除处理器，下一次写入应安全完成。
        Destroy(processor);
        yield return null;
        inner.AddPoint(new Vector2(1, 2));
        yield return new WaitForSecondsRealtime(0.15f);
        Check(innerProbe.RenderCount > beforeInner && !inner.GetProcessor<SortByX>(),
            "删除缓存中的处理器后图表继续刷新并跳过失效引用");

        // 在同一层级验证不同类型的图表及组件归属。
        VerifyChartInterfaces(outer);

        // 以进程状态返回验证结果。
        Destroy(outerObject);
        Debug.Log($"JCHART OWNERSHIP DONE failed={_failed}");
        Application.Quit(_failed ? 1 : 0);
    }

    /// <summary>验证折线图与组合图的公共接口和子组件隔离。</summary>
    /// <param name="parentChart">用于挂载子图表的折线图。</param>
    private void VerifyChartInterfaces(Vector2LineChart parentChart)
    {
        // 在折线图下创建组合图以及组合图的渲染组件。
        var plotObject = new GameObject("Plot chart", typeof(RectTransform));
        plotObject.transform.SetParent(parentChart.transform, false);
        IChart plot = plotObject.AddComponent<PlotChart>();
        var plotRenderer = plotObject.AddComponent<JChartOwnershipProbe>();

        // 通过统一的图表接口请求两张图表刷新。
        IChart line = parentChart;
        line.Refresh();
        plot.Refresh();
        Check(ReferenceEquals(line, parentChart) && plot is PlotChart, "折线图和组合图都实现 IChart");

        // 父图排除归属于内层组合图的渲染组件。
        parentChart.RefreshComponents();
        Check(Array.IndexOf(parentChart.Renders, plotRenderer) < 0,
            "父图的渲染列表排除内层组合图的组件");
    }

    /// <summary>输出一个组件归属断言并记录失败。</summary>
    /// <param name="condition">待验证的行为。</param>
    /// <param name="description">该行为的可读说明。</param>
    private void Check(bool condition, string description)
    {
        // 保留全部失败信息，避免一次失败遮住之后的结果。
        _failed |= !condition;
        if (condition) Debug.Log("JCHART OWNERSHIP PASS " + description);
        else Debug.LogError("JCHART OWNERSHIP FAIL " + description);
    }
}

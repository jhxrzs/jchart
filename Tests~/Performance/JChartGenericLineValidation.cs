using System;
using System.Collections;
using System.Reflection;
using JH;
using UnityEngine;

/// <summary>
///  用现有样例的折线、坐标轴和填充验证泛型数据入口。
/// </summary>
public sealed class JChartGenericLineValidation : MonoBehaviour
{
    /// <summary>
    ///  检查失败时累计到验证退出状态。
    /// </summary>
    private bool _failed;

    /// <summary>
    ///  在独立 Player 请求时启动自定义数据点回归。
    /// </summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Launch()
    {
        // 普通样例运行时不创建验证对象。
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-verify-jchart-generic-line") < 0) return;

        // 允许隐藏窗口继续处理刷新和 Canvas 更新。
        Application.runInBackground = true;
        new GameObject("JChart generic line validation").AddComponent<JChartGenericLineValidation>();
    }

    /// <summary>
    ///  检查存储、映射、坐标轴、网格和生命周期的完整链路。
    /// </summary>
    /// <returns>逐轮等待图表和 Canvas 提交的协程。</returns>
    private IEnumerator Start()
    {
        // 从实际导入的样例复制 UI，使用同一组可序列化的渲染组件。
        yield return null;
        var origin = FindAnyObjectByType<Vector2LineChart>();
        var parent = new GameObject("Generic chart parent", typeof(RectTransform));
        var layout = (RectTransform)parent.transform;
        layout.SetParent(origin.transform.parent, false);
        layout.anchorMin = Vector2.zero;
        layout.anchorMax = Vector2.one;
        layout.offsetMin = layout.offsetMax = Vector2.zero;
        parent.SetActive(false);

        // 在相同尺寸的绘图区验证副本，避免原演示重叠或继续更新。
        var copy = Instantiate(origin.gameObject, layout, false);
        FindAnyObjectByType<TestChart>().enabled = false;
        origin.gameObject.SetActive(false);

        // 在启用前替换数据入口，保留渲染组件和所有子组件引用。
        Destroy(copy.GetComponent<Vector2LineChart>());
        Destroy(copy.GetComponentInChildren<SortByX>(true));
        Destroy(copy.GetComponentInChildren<SortByY>(true));
        yield return null;

        // 在 Player 中模拟 Inspector 的容量并使用自动范围。
        var chart = copy.AddComponent<JChartSensorLine>();
        var capacity = typeof(FixedBasicChart<JChartSensorSample>).GetField("maxSize",
            BindingFlags.Instance | BindingFlags.NonPublic);
        capacity.SetValue(chart, 4);
        var boundary = copy.GetComponentInChildren<BoundaryHandler>(true);
        boundary.customYRange = false;
        var line = copy.GetComponentInChildren<Vector2LineRender>(true);
        var area = copy.GetComponentInChildren<LinAreaRender>(true);
        var hover = copy.GetComponentInChildren<LineChartMouseHover>(true);
        var axes = copy.GetComponentsInChildren<BasicDividingLineRender>(true);

        // 用真实泛型 API 写入乱序、同刻不同 ID 和不参与绘制的记录。
        IChart<JChartSensorSample> input = chart;
        parent.SetActive(true);
        long start = JChartSensorLine.WindowStart;
        input.AddPoints(new[]
        {
            new JChartSensorSample(8, start + 2, 8),
            new JChartSensorSample(5, start + 1, 5),
            new JChartSensorSample(3, start + 1, 3),
            new JChartSensorSample(9, start + 90, float.PositiveInfinity)
        });
        yield return new WaitForSecondsRealtime(0.14f);

        // 原始列表保留写入、绝对时间和无效记录，折线按时间与 ID 显示有限点。
        Check(input.Data.Count == 4 && input.Data[0].Id == 8 && input.Data[1].TimestampMs == start + 1 &&
            input.Data[3].Id == 9 && chart.TargetRenderFrameRate == 30, "泛型存储保留原始记录及默认刷新率");
        Check(HasPoints(line, new Vector2(1, 3), new Vector2(1, 5), new Vector2(2, 8)),
            "乱序记录按时间与 ID 绘制，绝对毫秒时间保留相邻间隔");
        Check(boundary.XRange == new Vector2(1, 2) && boundary.YRange == new Vector2(3, 8),
            "折线及双轴共用已映射的有限值范围");
        // 让所有需要 Canvas 更新的组件完成真实网格与刻度提交。
        Canvas.ForceUpdateCanvases();
        var lineMesh = JChartElementMeshProbe.Snapshot(line.transform, ChartElementRole.Segment);
        var areaMesh = JChartElementMeshProbe.Snapshot(area.transform, ChartElementRole.Area);
        Check(lineMesh && areaMesh && lineMesh.vertexCount == 8 && areaMesh.vertexCount == 4 &&
            JChartElementMeshProbe.Graphics(line.transform, ChartElementRole.Segment).Length == 2 &&
            JChartElementMeshProbe.Graphics(area.transform, ChartElementRole.Area).Length == 1 &&
            axes.Length >= 2 && Array.TrueForAll(axes, axis => axis.GetComponentInChildren<BasicDivisionLine>()),
            $"原预制体的折线、区域网格和轴组件随泛型入口一起运行，顶点 {lineMesh?.vertexCount}/{areaMesh?.vertexCount}");

        // 使用原来的悬停二分查找，验证它仍能读取新绘制出的线段。
        var sample = typeof(LineChartMouseHover).GetMethod("Sample", BindingFlags.Instance | BindingFlags.NonPublic);
        var vertex = (LineVertexInfo?)sample.Invoke(hover, new object[] { 0.5f });
        Check(vertex.HasValue && Mathf.Approximately(vertex.Value.OriginPoint.x, 1.5f) &&
            Mathf.Approximately(vertex.Value.OriginPoint.y, 6.5f), "相同悬停组件对映射后的折线进行插值");

        // 修正 ID 为 5 的记录时保留存储槽，也保留同刻 ID 为 3 的记录。
        input.AddPoint(new JChartSensorSample(5, start + 1, -5));
        yield return new WaitForSecondsRealtime(0.14f);
        Check(input.Data.Count == 4 && input.Data[1].Reading == -5 && input.Data[2].Reading == 3 &&
            HasPoints(line, new Vector2(1, 3), new Vector2(1, -5), new Vector2(2, 8)) &&
            boundary.YRange == new Vector2(-5, 8), "同 ID 原位更新并重新准备范围");

        // 超过容量后淘汰第一条写入的记录，即使它的时间更晚。
        input.AddPoint(new JChartSensorSample(10, start, 10));
        yield return new WaitForSecondsRealtime(0.14f);
        Check(input.Data.Count == 4 && input.Data[0].Id == 5 &&
            HasPoints(line, new Vector2(0, 10), new Vector2(1, 3), new Vector2(1, -5)),
            "窗口淘汰顺序独立于折线绘制顺序");

        // 禁用时写入先进入存储，重新启用时才能更新已显示的快照。
        chart.enabled = false;
        input.Clear();
        yield return new WaitForSecondsRealtime(0.14f);
        Check(input.Data.Count == 0 && line.NoWidthVertexList.Count == 3, "禁用期间保留最后一次绘制");
        chart.enabled = true;
        yield return new WaitForSecondsRealtime(0.14f);
        Check(line.NoWidthVertexList.Count == 0 && boundary.XRange == Vector2.zero && boundary.YRange == Vector2.zero,
            "重新启用后清除旧折线和轴范围");

        // 清空后再次提交有效记录，并确认排队时销毁图表可以结束。
        input.AddPoints(new[]
        {
            new JChartSensorSample(11, start + 5, 2),
            new JChartSensorSample(12, start + 6, 4),
            new JChartSensorSample(13, start + 7, 100, false)
        });
        yield return new WaitForSecondsRealtime(0.14f);
        Check(HasPoints(line, new Vector2(5, 2), new Vector2(6, 4)) && input.Data.Count == 3,
            "清空后正常重画，映射规则可以跳过质量不合格的记录");

        // 同一时间的三条业务记录会形成两个可分别选中的竖直线段。
        input.Clear();
        input.AddPoints(new[]
        {
            new JChartSensorSample(11, start + 5, 2),
            new JChartSensorSample(12, start + 5, 4),
            new JChartSensorSample(13, start + 5, 6)
        });
        yield return new WaitForSecondsRealtime(0.14f);
        var firstVertical = line.FindElementGraphic(ChartCartesianElementKeys.Segment(5f, 5f));
        var secondVertical = line.FindElementGraphic(ChartCartesianElementKeys.Segment(5f, 5f, 1));
        Check(firstVertical && secondVertical && firstVertical != secondVertical &&
            JChartElementMeshProbe.Graphics(line.transform, ChartElementRole.Segment).Length == 2 &&
            JChartElementMeshProbe.Graphics(area.transform, ChartElementRole.Area).Length == 0,
            "同一横坐标的两条线段各自绘制，重合横坐标之间没有零宽填充");

        // 下个刷新周期到达前销毁图表，让取消流程处理排队中的请求。
        input.AddPoint(new JChartSensorSample(14, start + 8, -1));
        Destroy(parent);
        yield return new WaitForSecondsRealtime(0.14f);
        Check(!chart && !line, "销毁泛型图表及其渲染组件");

        // 同一验证场景继续检查内置轴坐标的单次扫描路径。
        origin.gameObject.SetActive(true);
        origin.Clear();
        var defaultBoundary = origin.GetComponentInChildren<BoundaryHandler>();
        var defaultLine = origin.GetComponentInChildren<Vector2LineRender>();
        defaultBoundary.customYRange = false;
        origin.AddPoints(new[] { new Vector2(3, 7), new Vector2(2, -4), new Vector2(1, float.NaN),
            new Vector2(float.PositiveInfinity, 10), new Vector2(2, -5) });
        yield return new WaitForSecondsRealtime(0.14f);
        Check(origin.Data.Count == 4 && HasPoints(defaultLine, new Vector2(2, -5), new Vector2(3, 7)) &&
            defaultBoundary.XRange == new Vector2(2, 3) && defaultBoundary.YRange == new Vector2(-5, 7),
            "默认 Vector2 入口按 X 更新、排序并只绘制有限轴值");

        // 用退出码和成功标记同时反映断言结果。
        Debug.Log($"JCHART GENERIC LINE DONE failed={_failed}");
        Application.Quit(_failed ? 1 : 0);
    }

    /// <summary>
    ///  检查实际进入折线网格的轴坐标。
    /// </summary>
    /// <param name="line">读取顶点的现有折线渲染器。</param>
    /// <param name="expected">期望按顺序出现的轴点。</param>
    /// <returns>折线顶点和所有期望点一致时返回 true。</returns>
    private static bool HasPoints(Vector2LineRender line, params Vector2[] expected)
    {
        // 顶点保留各自的轴坐标，核对顺序和值。
        var points = line.NoWidthVertexList;
        if (points == null || points.Count != expected.Length) return false;
        for (int index = 0; index < expected.Length; index++)
        {
            // 任一点偏离期望就标记该校验失败。
            if (points[index].OriginPoint != expected[index]) return false;
        }

        // 每个点都符合期望，整条折线通过检查。
        return true;
    }

    /// <summary>
    ///  输出单项验收结论并记录失败。
    /// </summary>
    /// <param name="condition">用例断言结果。</param>
    /// <param name="message">当前校验的具体行为。</param>
    private void Check(bool condition, string message)
    {
        // 同一个 Player 会记录多条断言，便于定位层级。
        _failed |= !condition;
        if (condition) Debug.Log("JCHART GENERIC PASS " + message);
        else Debug.LogError("JCHART GENERIC FAIL " + message);
    }
}

using System;
using System.Collections;
using System.Collections.Generic;
using JChart;
using UnityEngine;

/// <summary>在真实 Canvas 上验证饼图、圆环图和散点图的几何与业务拾取。</summary>
public sealed class JChartRadialScatterValidation : MonoBehaviour
{
    /// <summary>记录是否有图形或交互断言失败。</summary>
    private bool _failed;

    /// <summary>仅在独立验证命令中加载图种回归。</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Launch()
    {
        // 让原有折线样例的入口保持独立。
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-verify-jchart-radial-scatter") < 0) return;
        new GameObject("Radial and scatter validation").AddComponent<JChartRadialScatterValidation>();
    }

    /// <summary>依次验证饼图、独立圆环和散点数据布局。</summary>
    /// <returns>逐轮等待实际 Canvas 几何提交。</returns>
    private IEnumerator Start()
    {
        // 使用已经通过 UPM 安装的 Canvas 和实际 Player。
        yield return null;
        var canvas = FindAnyObjectByType<Vector2LineChart>().GetComponentInParent<Canvas>();
        FindAnyObjectByType<TestChart>().enabled = false;
        foreach (Transform child in canvas.transform) child.gameObject.SetActive(false);
        var chart = BuildChart(canvas.transform);

        // 饼图将正数映射为围绕中心的可拾取扇区。
        var pie = chart.AddSeries(new PieSeries<ChartValue>("pie", "Pie", new ValueMapper()));
        pie.AddPoints(new[]
        {
            new ChartValue("Primary", 70f, 101), new ChartValue("Secondary", 30f, 102),
            new ChartValue("Missing", float.NaN, 103), new ChartValue("Negative", -10f, 104)
        });
        yield return new WaitForSecondsRealtime(0.16f);
        var plot = chart.PlotRect;
        float radius = Radius(plot, pie.OuterRadiusRatio);
        var center = plot.center;
        bool pieHit = chart.TryHit(center + Vector2.right * (radius * 0.8f), 0f, out var hit);
        Check(Vertices(chart, "Pie") > 0 && pieHit && hit.RecordId == 101 &&
            hit.Label == "Primary" && Mathf.Approximately(hit.Value.x, 0.7f),
            "饼图比例取自正数，实际扇区可拾取业务身份");

        // 两个有间距的扇区各提交两条覆盖带，间距中心继续没有命中。
        var gapCenter = center + Vector2.up * (radius * 0.8f);
        Check(GapEdgeVertices(chart, "Pie") == 16 && !chart.TryHit(gapCenter, 0f, out _),
            "实心饼图柔化两侧间隔直边，同时保留间隔拾取边界");

        // 空心布局的外圈仍保留记录，孔洞没有命中。
        pie.InnerRadiusRatio = 0.55f;
        pie.Mode = PieLayout.RoseArea;
        yield return new WaitForSecondsRealtime(0.14f);
        Check(!chart.TryHit(center, 0f, out _) &&
            chart.TryHit(center + Vector2.right * (radius * 0.8f), 0f, out hit) && hit.RecordId == 101,
            "玫瑰圆环使用实际内外半径进行命中");
        Check(GapEdgeVertices(chart, "Pie") == 16 && !chart.TryHit(gapCenter, 0f, out _),
            "圆环扇区从内弧到外弧都有间隔边缘覆盖");

        // 闭合扇区保持实心共边，边缘覆盖带数量应回到零。
        pie.GapAngle = 0f;
        yield return new WaitForSecondsRealtime(0.14f);
        Check(GapEdgeVertices(chart, "Pie") == 0 && chart.TryHit(gapCenter, 0f, out _),
            "零间距保留相邻扇区的实心共边");

        // 清空后去掉上次提交的扇区网格。
        pie.Clear();
        yield return new WaitForSecondsRealtime(0.14f);
        Check(Vertices(chart, "Pie") == 0 && !chart.TryHit(center, 0f, out _), "空饼图回收旧几何和命中");
        chart.RemoveSeries("pie");

        // 两个指标共用中心，但各自有目标值与圆环路径。
        var rings = chart.AddSeries(new RingSeries<ChartValue>("rings", "Ring progress", new ValueMapper()));
        rings.AddPoints(new[] { new ChartValue("Completed", 65f, 201), new ChartValue("Active", 130f, 202) });
        yield return new WaitForSecondsRealtime(0.14f);
        radius = Radius(plot, rings.OuterRadiusRatio);
        var innerPoint = center + Vector2.up * (radius * 0.56f);
        var trackPoint = center + new Vector2(-0.63f, 0.63f) * radius;
        Check(Vertices(chart, "Ring progress") > 0 && !chart.TryHit(trackPoint, 0f, out _) &&
            chart.TryHit(innerPoint, 0f, out hit) && hit.RecordId == 202 && hit.Value.x == 1f && hit.Value.y == 130f,
            "独立圆环保留超出目标的原始值，并限制显示比例");
        chart.RemoveSeries("rings");

        // 散点使用独立的二维范围，只绘制当前视窗里的有效记录。
        chart.AddAxis(new ChartAxis("x", ChartAxisSide.Bottom) { FixedRange = new Vector2(0f, 10f) });
        chart.AddAxis(new ChartAxis("y", ChartAxisSide.Left) { FixedRange = new Vector2(0f, 10f) });
        var scatter = chart.AddSeries(new ScatterSeries<ScatterValue>("scatter", "Scatter", new("x", "y"),
            new ScatterMapper(), Color.cyan));
        scatter.Marker = ScatterMarker.Square;
        scatter.AddPoints(new[]
        {
            new ScatterValue(new Vector2(3, 4), 14, "Visible", 301),
            new ScatterValue(new Vector2(8, 6), 9, "Second", 302),
            new ScatterValue(new Vector2(20, 6), 12, "Outside", 303),
            new ScatterValue(new Vector2(float.NaN, 2), 9, "Missing", 304)
        });
        yield return new WaitForSecondsRealtime(0.14f);
        var local = plot.min + Vector2.Scale(plot.size, new Vector2(0.3f, 0.4f));
        Check(Vertices(chart, "Scatter") == 8 && chart.TryHit(local + new Vector2(11, 11), 0f, out hit) &&
            hit.RecordId == 301 && hit.Label == "Visible", "只有视窗内有效的方形点可命中且保留记录");

        // 菱形边界比正方形角落窄，光环只参与视觉效果。
        scatter.Marker = ScatterMarker.Diamond;
        scatter.PulsePeriod = 1.2f;
        yield return new WaitForSecondsRealtime(0.14f);
        Check(Vertices(chart, "Scatter") > 8 && !chart.TryHit(local + new Vector2(11, 11), 0f, out _) &&
            chart.TryHit(local, 0f, out hit) && hit.RecordId == 301, "动态光环不扩大菱形的拾取区域");

        // 释放显示对象并以实际检查结果结束进程。
        Destroy(chart.gameObject);
        Debug.Log($"JCHART RADIAL SCATTER DONE failed={_failed}");
        Application.Quit(_failed ? 1 : 0);
    }

    /// <summary>在真实 Canvas 上留出足够大的独立绘图区。</summary>
    /// <param name="canvas">现有游戏画面的 Canvas 节点。</param>
    /// <returns>测试使用的绘图区。</returns>
    private static PlotChart BuildChart(Transform canvas)
    {
        // 使用稳定的轴标签边距和面板锚点。
        var holder = new GameObject("Radial regression", typeof(RectTransform));
        var rect = (RectTransform)holder.transform;
        rect.SetParent(canvas, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(28f, 28f);
        rect.offsetMax = new Vector2(-28f, -28f);
        return holder.AddComponent<PlotChart>();
    }

    /// <summary>读取当前绘图区的径向显示半径。</summary>
    /// <param name="plot">实际局部布局。</param>
    /// <param name="ratio">系列设置的外半径比例。</param>
    /// <returns>实际扇区外半径。</returns>
    private static float Radius(Rect plot, float ratio)
    {
        // 以实际绘图区尺寸选择可重复的像素命中位置。
        return Mathf.Min(plot.width, plot.height) * 0.5f * ratio;
    }

    /// <summary>取得所选图层已经提交的顶点数量。</summary>
    /// <param name="chart">所属测试图表。</param>
    /// <param name="name">系列实现使用的图层名称。</param>
    /// <returns>Canvas 网格顶点数量。</returns>
    private static int Vertices(PlotChart chart, string name)
    {
        // 从 CanvasRenderer 读取实际提交结果，避免只验证准备数据。
        var graphic = chart.transform.Find(name).GetComponent<ChartGeometryGraphic>();
        var mesh = graphic.canvasRenderer.GetMesh();
        return mesh ? mesh.vertexCount : 0;
    }

    /// <summary>统计实际 Canvas 网格写入的间隔边缘参数。</summary>
    /// <param name="chart">当前验证图表。</param>
    /// <param name="name">径向系列的图层名称。</param>
    /// <returns>带有覆盖带标记的顶点数。</returns>
    private static int GapEdgeVertices(PlotChart chart, string name)
    {
        // UV0.z 的负值区间区分间隔边缘与原有的弧线顶点。
        var graphic = chart.transform.Find(name).GetComponent<ChartGeometryGraphic>();
        var mesh = graphic.canvasRenderer.GetMesh();
        if (!mesh) return 0;

        // 从提交给 Canvas 的顶点中核对覆盖带真正进入渲染。
        var uv = new List<Vector4>();
        mesh.GetUVs(0, uv);
        return uv.FindAll(vertex => vertex.z < -2f).Count;
    }

    /// <summary>输出一条实际图种断言。</summary>
    /// <param name="condition">断言是否成立。</param>
    /// <param name="message">断言描述。</param>
    private void Check(bool condition, string message)
    {
        // 所有子用例均执行，再集中返回结果。
        _failed |= !condition;
        if (condition) Debug.Log("JCHART RADIAL PASS " + message);
        else Debug.LogError("JCHART RADIAL FAIL " + message);
    }

    /// <summary>使用已经准备好的数值和业务来源。</summary>
    private sealed class ValueMapper : IValuePointMapper<ChartValue>
    {
        /// <summary>转交测试所使用的完整记录。</summary>
        /// <param name="point">包含数值和身份的测试记录。</param>
        /// <param name="result">对应的数值记录。</param>
        /// <returns>记录可以交给系列校验时返回 true。</returns>
        public bool TryMap(in ChartValue point, out ChartValue result)
        {
            // 非有限值应当由共享准备层主动过滤。
            result = point;
            return true;
        }
    }

    /// <summary>直接提供带业务身份的散点。</summary>
    private sealed class ScatterMapper : IScatterPointMapper<ScatterValue>
    {
        /// <summary>转交已经配置的散点数据。</summary>
        /// <param name="point">源散点。</param>
        /// <param name="result">对应的坐标与样式。</param>
        /// <returns>直接映射总是取得测试记录时返回 true。</returns>
        public bool TryMap(in ScatterValue point, out ScatterValue result)
        {
            // 实际可见性由系列和坐标投影一同确定。
            result = point;
            return true;
        }
    }
}

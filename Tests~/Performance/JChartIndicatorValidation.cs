using System;
using System.Collections;
using JChart;
using UnityEngine;

/// <summary>以真实 Canvas 图形检查五种业务图形的数值语义。</summary>
public sealed class JChartIndicatorValidation : MonoBehaviour
{
    /// <summary>合并各项检查的失败状态。</summary>
    private bool _failed;

    /// <summary>在请求单独模式时启动业务图形回归。</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Launch()
    {
        // 仅在正确的测试入口中创建验证对象。
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-verify-jchart-indicators") < 0) return;
        new GameObject("Indicator validation").AddComponent<JChartIndicatorValidation>();
    }

    /// <summary>按图种等待实际布局并核查可见部分对应的原值。</summary>
    /// <returns>等待每个图种完成计划的网格和拾取提交。</returns>
    private IEnumerator Start()
    {
        // 重用独立工程的实际 Player Canvas 配置。
        yield return null;
        var canvas = FindAnyObjectByType<Vector2LineChart>().GetComponentInParent<Canvas>();
        FindAnyObjectByType<TestChart>().enabled = false;
        foreach (Transform child in canvas.transform) child.gameObject.SetActive(false);
        var holder = new GameObject("Indicator cases", typeof(RectTransform));
        var rect = (RectTransform)holder.transform;
        rect.SetParent(canvas.transform, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(30, 30);
        rect.offsetMax = new Vector2(-30, -30);
        var chart = holder.AddComponent<PlotChart>();
        var adapter = new Adapter();

        // 阶段宽度只解释正向有效量，间隔不会点击到相邻阶段。
        var funnel = chart.AddSeries(new FunnelSeries<ChartValue>("flow", "Flow", adapter));
        funnel.AddPoint(new ChartValue("First", 100, 8101));
        funnel.AddPoint(new ChartValue("Empty", 0, 8102));
        funnel.AddPoint(new ChartValue("Second", 40, 8103));
        yield return new WaitForSecondsRealtime(0.17f);
        var plot = chart.PlotRect;
        var funnelCenter = plot.center - Vector2.right * (plot.width * 0.065f);
        float half = plot.height * 0.78f / 4f;
        bool first = chart.TryHit(funnelCenter + Vector2.up * half, 0f, out var hit) && hit.RecordId == 8101;
        bool second = chart.TryHit(funnelCenter - Vector2.up * half, 0f, out hit) && hit.RecordId == 8103 && hit.Value.x == 0.4f;
        Check(first && second && !chart.TryHit(funnelCenter, 0f, out _),
            "漏斗按原阶段顺序绘制真实梯形，零值和阶段间距没有命中");
        chart.RemoveSeries("flow");

        // 负下限仍允许正确解释当前读数，旧记录和无效数据不替换当前值。
        var gauge = chart.AddSeries(new GaugeSeries<ChartValue>("pressure", "Pressure", adapter));
        gauge.Range = new Vector2(-20, 80);
        gauge.SetBands(new GaugeBand(0.6f, Color.green), new GaugeBand(1f, Color.red));
        gauge.AddPoint(new ChartValue("Previous", 45, 8200));
        gauge.AddPoint(new ChartValue("Current", 30, 8201));
        gauge.AddPoint(new ChartValue("Invalid", float.NaN, 8202));
        yield return new WaitForSecondsRealtime(0.17f);
        float radius = Mathf.Min(plot.width, plot.height) * 0.405f;
        Check(chart.TryHit(plot.center + Vector2.up * (radius * 0.35f), 0f, out hit) && hit.RecordId == 8201 &&
            hit.Value == new Vector2(0.5f, 30f) && !chart.TryHit(plot.center + Vector2.up * (radius * 0.95f), 0f, out _),
            "仪表在实际范围内指向最新有效读数，轨道色带没有命中");
        chart.RemoveSeries("pressure");

        // 静止液面只在容器中真实填充的区域提供记录。
        var liquid = chart.AddSeries(new LiquidSeries<ChartValue>("level", "Level", adapter));
        liquid.SetWave(0f, 0f);
        liquid.AddPoint(new ChartValue("Tank", 40, 8301));
        yield return new WaitForSecondsRealtime(0.17f);
        radius = Mathf.Min(plot.width, plot.height) * 0.398f;
        var wet = plot.center - Vector2.up * (radius * 0.55f);
        Check(chart.TryHit(wet, 0f, out hit) && hit.RecordId == 8301 && hit.Value.y == 40f &&
            !chart.TryHit(plot.center + Vector2.up * (radius * 0.45f), 0f, out _),
            "液位的实际填充和上方空白范围一致");
        liquid.Clear();
        yield return new WaitForSecondsRealtime(0.15f);
        Check(!chart.TryHit(wet, 0f, out _), "液位清空只保留参考容器");
        chart.RemoveSeries("level");

        // 象形柱与普通柱共用类目和可用范围，间隔和剩余符号使用精确轮廓。
        var category = new ChartAxis("category", ChartAxisSide.Bottom);
        category.SetCategories(new[] { new ChartCategory("row", "Row") });
        chart.AddAxis(category);
        chart.AddAxis(new ChartAxis("value", ChartAxisSide.Left) { FixedRange = new Vector2(-20, 20) });
        var pictorial = chart.AddSeries(new PictorialBarSeries<ChartValue>("glyph", "Glyph", new(new("category", "value")),
            adapter, Color.cyan, point => point.RecordId.GetValueOrDefault()));
        pictorial.SetSymbol(PictorialSymbol.Diamond, 10, 0.2f);
        pictorial.AddPoint(new ChartValue("row", 14, 8401));
        yield return new WaitForSecondsRealtime(0.17f);
        plot = chart.PlotRect;
        first = chart.TryHit(Glyph(plot, 4f), 0f, out hit) && hit.RecordId == 8401 && hit.Value.y == 14f;
        second = chart.TryHit(Glyph(plot, 13.2f), 0f, out hit) && hit.RecordId == 8401;
        Check(first && second && !chart.TryHit(Glyph(plot, 9f), 0f, out _) && !chart.TryHit(Glyph(plot, 15f), 0f, out _),
            "象形柱保留部分末端图形，间隙和超过幅值的位置不响应");
        pictorial.AddPoint(new ChartValue("row", -14, 8402));
        yield return new WaitForSecondsRealtime(0.15f);
        Check(chart.TryHit(Glyph(plot, -13.2f), 0f, out hit) && hit.RecordId == 8402 && hit.Value.y == -14f &&
            !chart.TryHit(Glyph(plot, 4f), 0f, out _), "象形柱的负轴方向和同类目覆盖行为正确");
        chart.RemoveSeries("glyph");
        chart.RemoveAxis("category");
        chart.RemoveAxis("value");

        // 甘特图在显示窗内裁切任务，返回的仍是完整业务日期范围。
        var start = new DateTime(2026, 1, 1);
        var gantt = chart.AddSeries(new GanttSeries<GanttInterval>("gantt", "Gantt",
            new[] { new ChartCategory("lane", "Task lane") }, adapter));
        gantt.SetWindow(start, start.AddDays(10));
        gantt.AddPoint(new GanttInterval("lane", "Build", start.AddDays(-3), start.AddDays(2), 8501));
        gantt.AddPoint(new GanttInterval("lane", "Release", start.AddDays(7), start.AddDays(7), 8502));
        gantt.AddPoint(new GanttInterval("elsewhere", "Ignored", start.AddDays(4), start.AddDays(6), 8503));
        yield return new WaitForSecondsRealtime(0.17f);
        plot = chart.PlotRect;
        float inset = Mathf.Min(130f, plot.width * 0.24f);
        var graph = Rect.MinMaxRect(plot.xMin + inset, plot.yMin + 36f, plot.xMax - 16f, plot.yMax - 11f);
        first = chart.TryHit(graph.min + Vector2.Scale(graph.size, new Vector2(0.1f, 0.5f)), 0f, out hit) &&
            hit.RecordId == 8501 && hit.Value == new Vector2(-3f, 2f);
        second = chart.TryHit(graph.min + Vector2.Scale(graph.size, new Vector2(0.7f, 0.5f)), 0f, out hit) &&
            hit.RecordId == 8502 && hit.Value == new Vector2(7f, 7f);
        Check(first && second && !chart.TryHit(graph.center, 0f, out _),
            "甘特的裁剪任务、里程碑和无效泳道保留各自语义");

        // 输出可被完整 Player 验证脚本识别的结果。
        Destroy(holder);
        Debug.Log($"JCHART INDICATORS DONE failed={_failed}");
        Application.Quit(_failed ? 1 : 0);
    }

    /// <summary>从固定值域取得图符所在的局部位置。</summary>
    /// <param name="plot">实际绘图区。</param>
    /// <param name="value">用于验证的数值轴位置。</param>
    /// <returns>唯一类目中心该位置的图层坐标。</returns>
    private static Vector2 Glyph(Rect plot, float value)
    {
        // 验证数据范围固定为负二十到正二十。
        return new Vector2(plot.center.x, Mathf.Lerp(plot.yMin, plot.yMax, (value + 20f) / 40f));
    }

    /// <summary>记录单个形状的验证结果。</summary>
    /// <param name="condition">检查是否成功。</param>
    /// <param name="message">要验证的行为说明。</param>
    private void Check(bool condition, string message)
    {
        // 保留第一个错误并继续运行其他图种。
        _failed |= !condition;
        if (condition) Debug.Log("JCHART INDICATORS PASS " + message);
        else Debug.LogError("JCHART INDICATORS FAIL " + message);
    }

    /// <summary>直接使用验证记录中的原始字段。</summary>
    private sealed class Adapter : IValuePointMapper<ChartValue>, IBarPointMapper<ChartValue>, IGanttMapper<GanttInterval>
    {
        /// <summary>读取带原始元数据的测量值。</summary>
        /// <param name="point">单数值用例数据。</param>
        /// <param name="result">用来映射画面的真实值。</param>
        /// <returns>可以交给业务图种处理时返回 true。</returns>
        public bool TryMap(in ChartValue point, out ChartValue result)
        {
            // 图种自己决定零值、负值和非有限值的语义。
            result = point;
            return true;
        }

        /// <summary>获取供共用柱槽使用的类别与实际幅值。</summary>
        /// <param name="point">象形柱原始记录。</param>
        /// <param name="category">柱形的类目标识。</param>
        /// <param name="value">该柱子的原始值。</param>
        /// <returns>可用于布局时返回 true。</returns>
        public bool TryMap(in ChartValue point, out string category, out float value)
        {
            // 一个标签代表一个业务类别。
            category = point.Label;
            value = point.Value;
            return true;
        }

        /// <summary>交出真实任务与日期范围。</summary>
        /// <param name="point">甘特图源记录。</param>
        /// <param name="interval">包含泳道和日期数据的任务。</param>
        /// <returns>任务已完成映射时返回 true。</returns>
        public bool TryMap(in GanttInterval point, out GanttInterval interval)
        {
            // 泳道和日期窗口由运行中的甘特布局判断。
            interval = point;
            return true;
        }
    }
}

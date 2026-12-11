using System;
using System.Collections;
using JChart;
using UnityEngine;

/// <summary>验证替代坐标中的真实位置、范围和原始记录。</summary>
public sealed class JChartCoordinateValidation : MonoBehaviour
{
    /// <summary>记录所有坐标验证中的失败状态。</summary>
    private bool _failed;

    /// <summary>在指定模式中运行非笛卡尔坐标回归。</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Launch()
    {
        // 常规样例的启动流程不受测试影响。
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-verify-jchart-coordinate") < 0) return;
        new GameObject("Coordinate validation").AddComponent<JChartCoordinateValidation>();
    }

    /// <summary>在实际 Canvas 中依次提交极坐标、单轴和日历。</summary>
    /// <returns>等待被验证的图形进入呈现阶段。</returns>
    private IEnumerator Start()
    {
        // 替换当前 Canvas 的示例内容，保留实际 Player 的缩放配置。
        yield return null;
        var canvas = FindAnyObjectByType<Vector2LineChart>().GetComponentInParent<Canvas>();
        FindAnyObjectByType<TestChart>().enabled = false;
        foreach (Transform child in canvas.transform) child.gameObject.SetActive(false);
        var holder = new GameObject("Coordinate cases", typeof(RectTransform));
        var rect = (RectTransform)holder.transform;
        rect.SetParent(canvas.transform, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(30, 30);
        rect.offsetMax = new Vector2(-30, -30);
        var chart = holder.AddComponent<PlotChart>();
        var adapter = new Adapter();

        // 检查正东方向、固定上限和被排除的记录。
        var polar = chart.AddSeries(new PolarSeries<PolarValue>("bearing", "Bearing", adapter) { FixedMaximum = 10f });
        polar.AddPoint(new PolarValue(90f, 5f, 7001, "East"));
        polar.AddPoint(new PolarValue(0f, 11f, 7002, "Over range"));
        yield return new WaitForSecondsRealtime(0.18f);
        var plot = chart.PlotRect;
        float radius = Mathf.Min(plot.width, plot.height) * 0.37f;
        bool hitEast = chart.TryHit(plot.center + Vector2.right * (radius * 0.5f), 0, out var hit);
        Check(hitEast && hit.RecordId == 7001 && hit.Value == new Vector2(90, 5) &&
            !chart.TryHit(plot.center + Vector2.up * radius, 0f, out _),
            "极坐标方向、径向范围与原始观测量一致");
        chart.RemoveSeries("bearing");

        // 单轴的反向范围只改变位置，拾取依然回报原单位。
        var axis = chart.AddSeries(new SingleAxisSeries<ChartValue>("events", "Events", adapter));
        axis.FixedRange = new Vector2(100, 0);
        axis.AddPoint(new ChartValue("End", 90f, 7101));
        axis.AddPoint(new ChartValue("Over range", 101f, 7102));
        yield return new WaitForSecondsRealtime(0.18f);
        var location = new Vector2(plot.xMin + plot.width * (0.06f + 0.88f * 0.1f), plot.center.y);
        Check(chart.TryHit(location, 0f, out hit) && hit.RecordId == 7101 && hit.Value.x == 90f,
            "单轴的逆向范围按原数值提供正确位置和命中");
        chart.RemoveSeries("events");

        // 日历跨月且从星期一开始，同日新记录接管实际单元。
        var start = new DateTime(2026, 11, 30);
        var calendar = chart.AddSeries(new CalendarHeatmapSeries<CalendarHeatValue>("days", "Days", start, 14, adapter));
        calendar.AddPoint(new CalendarHeatValue(start, 18, 7200));
        calendar.AddPoint(new CalendarHeatValue(start.AddHours(20), 42, 7201));
        calendar.AddPoint(new CalendarHeatValue(start.AddDays(6), 31, 7202));
        yield return new WaitForSecondsRealtime(0.18f);
        float cell = Mathf.Min((plot.width - 64f) / 2f, (plot.height - 52f) / 7f);
        var monday = plot.center + new Vector2(24f - cell * 0.5f, cell * 3f - 8f);
        bool hasMonday = chart.TryHit(monday, 0f, out hit) && hit.RecordId == 7201 && hit.Label == "2026-11-30";
        bool hasSunday = chart.TryHit(monday - Vector2.up * (cell * 6f), 0f, out hit) && hit.RecordId == 7202;
        bool emptyTuesday = !chart.TryHit(monday - Vector2.up * cell, 0f, out _);
        Check(hasMonday && hasSunday && emptyTuesday, "日历的同日覆盖、跨月、周末顺序和缺测命中正确");

        // 给完整验证脚本留下明确的完成状态。
        Destroy(holder);
        Debug.Log($"JCHART COORDINATE DONE failed={_failed}");
        Application.Quit(_failed ? 1 : 0);
    }

    /// <summary>记录一次坐标行为检查。</summary>
    /// <param name="condition">实际行为是否符合期待。</param>
    /// <param name="message">当前检查项的说明。</param>
    private void Check(bool condition, string message)
    {
        // 各用例均能运行至实际检查。
        _failed |= !condition;
        if (condition) Debug.Log("JCHART COORDINATE PASS " + message);
        else Debug.LogError("JCHART COORDINATE FAIL " + message);
    }

    /// <summary>把测试定义的数据直接交给各自的坐标系列。</summary>
    private sealed class Adapter : IPolarMapper<PolarValue>, IValuePointMapper<ChartValue>, ICalendarHeatMapper<CalendarHeatValue>
    {
        /// <summary>读取极坐标业务记录。</summary>
        /// <param name="point">测试原记录。</param>
        /// <param name="value">极坐标使用的记录。</param>
        /// <returns>能够读取时返回 true。</returns>
        public bool TryMap(in PolarValue point, out PolarValue value)
        {
            // 保留业务角度和径向值供布局验证。
            value = point;
            return true;
        }

        /// <summary>读取单轴事件记录。</summary>
        /// <param name="point">测试原记录。</param>
        /// <param name="value">单轴使用的带名称数值。</param>
        /// <returns>能够读取时返回 true。</returns>
        public bool TryMap(in ChartValue point, out ChartValue value)
        {
            // 事件原值交给单轴解释。
            value = point;
            return true;
        }

        /// <summary>读取日历中的时间和值。</summary>
        /// <param name="point">测试原记录。</param>
        /// <param name="value">日历使用的记录。</param>
        /// <returns>能够读取时返回 true。</returns>
        public bool TryMap(in CalendarHeatValue point, out CalendarHeatValue value)
        {
            // 保留日内时间以验证自然日合并。
            value = point;
            return true;
        }
    }
}

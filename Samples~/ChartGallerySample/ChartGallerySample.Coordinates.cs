using System;
using JH;
using UnityEngine;

/// <summary>画廊中独立于普通笛卡尔布局的图形。</summary>
public sealed partial class ChartGallerySample
{
    /// <summary>登记极坐标、单一数值轴和连续日历页面。</summary>
    private void RegisterCoordinatePages()
    {
        // 极坐标使用方向和径向值，另外两种使用各自的独立布局。
        Register("polar", "Polar trajectory", "Angle is a compass bearing and radius is signal strength",
            chart => BuildPolar(chart, true));
        Register("polar-scatter", "Polar scatter", "Independent radar observations in bearing and distance",
            chart => BuildPolar(chart, false));
        Register("single-axis", "Single axis", "Events positioned by elapsed minutes", BuildSingleAxis);
        Register("calendar", "Calendar heatmap", "Daily station activity arranged by week", BuildCalendar);
    }

    /// <summary>构建有方向的观测点或轨迹。</summary>
    /// <param name="chart">当前画廊的绘图区。</param>
    /// <param name="connect">是否连接同一片段的观测点。</param>
    private static void BuildPolar(PlotChart chart, bool connect)
    {
        // 参考网与实际图点使用相同的强度上限和角度定义。
        var series = chart.AddSeries(new PolarSeries<PolarValue>("signal", "Direction sample", new PolarAdapter()));
        series.FixedMaximum = 100;
        series.SetStyle(connect ? new Color32(106, 220, 199, 255) : new Color32(252, 184, 103, 255), connect, true);

        // 生成不同方向上的测量，并保留便于区分的记录名称。
        for (int index = 0; index <= 20; index++)
        {
            // 使用确定性组合让极坐标形状随方向产生自然起伏。
            float angle = index * 18f;
            float strength = 61f + Mathf.Sin(index * 0.9f) * 16f + Mathf.Cos(index * 1.9f) * 7f;
            series.AddPoint(new PolarValue(angle, strength, 1200 + index, $"Bearing {angle:0}°"));
        }
    }

    /// <summary>展示一串沿单根轴排列的业务事件。</summary>
    /// <param name="chart">当前画廊绘图区。</param>
    private static void BuildSingleAxis(PlotChart chart)
    {
        // 事件轴没有第二个数值变量，原始名称由该系列提供。
        var series = chart.AddSeries(new SingleAxisSeries<ChartValue>("events", "Incident log", new ChartValueAdapter()));
        series.FixedRange = new Vector2(0f, 120f);
        series.AddPoints(new[]
        {
            new ChartValue("Dispatch", 8f, 1301), new ChartValue("Arrival", 29f, 1302),
            new ChartValue("Scan", 52f, 1303), new ChartValue("Transfer", 77f, 1304),
            new ChartValue("Closure", 106f, 1305)
        });
    }

    /// <summary>按星期和月份展示日常记录。</summary>
    /// <param name="chart">当前画廊绘图区。</param>
    private static void BuildCalendar(PlotChart chart)
    {
        // 使用固定显示期，间歇缺测仍显示其对应日期格。
        var first = new DateTime(2026, 2, 2);
        const int days = 140;
        var series = chart.AddSeries(new CalendarHeatmapSeries<CalendarHeatValue>("usage", "Daily activity",
            first, days, new CalendarAdapter()));
        for (int index = 0; index < days; index++)
        {
            // 周末背景和少量缺测共同展示了真实日历定位。
            if (index % 13 == 0) continue;
            float quantity = 18f + Mathf.Max(0f, Mathf.Sin(index * 0.2f)) * 23f + index % 7 * 5f;
            series.AddPoint(new CalendarHeatValue(first.AddDays(index), quantity, 1400 + index));
        }
    }

    /// <summary>直接保留样例观测到的方向和距离。</summary>
    private sealed class PolarAdapter : IPolarMapper<PolarValue>
    {
        /// <summary>读取已由业务侧准备好的极坐标记录。</summary>
        /// <param name="point">实际观测值。</param>
        /// <param name="value">包含身份和显示字段的转换结果。</param>
        /// <returns>能够向极坐标图提供原始值时返回 true。</returns>
        public bool TryMap(in PolarValue point, out PolarValue value)
        {
            // 范围和有限性由极坐标准备层核对。
            value = point;
            return true;
        }
    }

    /// <summary>按业务日期提供自然日的实际强度。</summary>
    private sealed class CalendarAdapter : ICalendarHeatMapper<CalendarHeatValue>
    {
        /// <summary>将日常活动记录交给日历图。</summary>
        /// <param name="point">业务端的一天活动。</param>
        /// <param name="value">日期和当日强度。</param>
        /// <returns>记录可交给日历图合并时返回 true。</returns>
        public bool TryMap(in CalendarHeatValue point, out CalendarHeatValue value)
        {
            // 重复业务日期由日历布局统一处理。
            value = point;
            return true;
        }
    }
}

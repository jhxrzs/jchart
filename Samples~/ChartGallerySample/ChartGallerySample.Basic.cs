using JH;
using UnityEngine;

/// <summary>画廊中可直接对照折线插值与通用柱槽的基础图种。</summary>
public sealed partial class ChartGallerySample
{
    /// <summary>登记真实阶梯、平滑面积与基础组合柱示例。</summary>
    private void RegisterBasicPages()
    {
        // 同一条业务信号可以采用不同插值和面积方式。
        Register("line-basic", "Line", "Source readings with an explicit break", chart => BuildLinePage(chart, ChartLineInterpolation.Straight));
        Register("line-step", "Stepped line", "Holds each sensor value until its next reading",
            chart => BuildLinePage(chart, ChartLineInterpolation.StepAfter));
        Register("line-area", "Smooth area", "Monotonic interpolation with a zero reference area",
            chart => BuildLinePage(chart, ChartLineInterpolation.Smooth));

        // 与原独立柱图样例使用相同的共享轴和柱槽概念。
        Register("bar-basic", "Signed columns", "Two units compared by category with a shared zero baseline", BuildBarPage);
    }

    /// <summary>用指定连接方式解释同一段信号记录。</summary>
    /// <param name="chart">当前画廊绘图区。</param>
    /// <param name="interpolation">相邻记录之间的路径样式。</param>
    private static void BuildLinePage(PlotChart chart, ChartLineInterpolation interpolation)
    {
        // 固定范围使不同的连接方式可以直接比较。
        chart.AddAxis(new ChartAxis("time", ChartAxisSide.Bottom) { FixedRange = new Vector2(0, 22), TickCount = 6 });
        chart.AddAxis(new ChartAxis("height", ChartAxisSide.Left) { FixedRange = new Vector2(-4, 8), TickCount = 7 });
        var series = chart.AddSeries(new LineSeries<Vector2>("signal", "Sensor output", new ChartAxisBinding("time", "height"),
            new CanvasLineAdapter(), new Color32(113, 231, 214, 255), identify: sample => 2900 + (long)sample.x)
        {
            Width = 3.5f,
            Interpolation = interpolation
        });
        if (interpolation == ChartLineInterpolation.Smooth) series.SetArea(new Color32(69, 166, 183, 125));

        // 中间无效读数让三种样式都保留相同的真实缺失区。
        series.AddPoints(new[]
        {
            new Vector2(1, 1), new Vector2(3, 5.2f), new Vector2(5, 3), new Vector2(7.5f, 6.1f),
            new Vector2(9, 2.8f), new Vector2(10, float.NaN), new Vector2(12, -1.8f),
            new Vector2(14, -2.9f), new Vector2(16, 3.2f), new Vector2(18, 5.1f), new Vector2(21, 2.7f)
        });
    }

    /// <summary>显示两个业务系列在同类槽位上的正负占用。</summary>
    /// <param name="chart">当前画廊绘图区。</param>
    private static void BuildBarPage(PlotChart chart)
    {
        // 类目标识按照实际展示顺序配置，并由两条系列共享。
        var categories = new ChartAxis("port", ChartAxisSide.Bottom);
        categories.SetCategories(new[] { new ChartCategory("east", "East"), new ChartCategory("west", "West"),
            new ChartCategory("north", "North"), new ChartCategory("dock", "Dock") });
        chart.AddAxis(categories);
        chart.AddAxis(new ChartAxis("count", ChartAxisSide.Left) { FixedRange = new Vector2(-16, 32), TickCount = 7 });
        var group = new BarSeriesGroup(new ChartAxisBinding("port", "count"));
        var adapter = new VolumeAdapter();
        var actual = chart.AddSeries(new BarSeries<ChartValue>("logged", "Logged", group, adapter,
            new Color32(105, 210, 205, 245), point => point.RecordId.GetValueOrDefault()));
        var forecast = chart.AddSeries(new BarSeries<ChartValue>("planned", "Planned", group, adapter,
            new Color32(144, 168, 245, 245), point => point.RecordId.GetValueOrDefault()));

        // 数值正负保留各自方向，每一根柱仍能查到原业务记录。
        actual.AddPoints(new[] { new ChartValue("east", 25, 2941), new ChartValue("west", -9, 2942),
            new ChartValue("north", 19, 2943), new ChartValue("dock", 14, 2944) });
        forecast.AddPoints(new[] { new ChartValue("east", 28, 2951), new ChartValue("west", -5, 2952),
            new ChartValue("north", 11, 2953), new ChartValue("dock", 21, 2954) });
    }

    /// <summary>使用业务已提供的实际信号坐标。</summary>
    private sealed class CanvasLineAdapter : ILinePointMapper<Vector2>
    {
        /// <summary>把接收到的读数放在自己的时间和数据轴上。</summary>
        /// <param name="point">样例中的真实点。</param>
        /// <param name="axisPoint">供折线解释的坐标。</param>
        /// <returns>输入交给系列处理时返回 true。</returns>
        public bool TryMap(in Vector2 point, out Vector2 axisPoint)
        {
            // 非有限的缺测记录由系列保留成断点。
            axisPoint = point;
            return true;
        }
    }
}

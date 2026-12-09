using JH;
using UnityEngine;

/// <summary>画廊中的饼图、圆环图和散点示例数据。</summary>
public sealed partial class ChartGallerySample
{
    /// <summary>登记径向与点标记图种的独立页面。</summary>
    private void RegisterRadialAndScatterPages()
    {
        // 同一数据可以通过不同的比例或半径规则表达。
        Register("pie", "Pie", "Shipping mix by delivery method", chart => BuildPie(chart, PieLayout.Proportional, 0f));
        Register("donut", "Donut", "Delivery shares with a hollow centre", chart => BuildPie(chart, PieLayout.Proportional, 0.58f));
        Register("rose", "Rose", "Equal angles with area scaled to order counts", chart => BuildPie(chart, PieLayout.RoseArea, 0.17f));
        Register("rings", "Progress rings", "Independent completion rates against a common target", BuildRings);

        // 显示固定标记、数据控制的大小与可选光环。
        Register("scatter", "Scatter", "Response time in ms against a workload index", chart => BuildScatter(chart, false, false));
        Register("bubble", "Bubble", "Larger markers represent higher event volumes", chart => BuildScatter(chart, true, false));
        Register("pulse", "Pulsing scatter", "Animated emphasis preserves the same record hit area", chart => BuildScatter(chart, true, true));
    }

    /// <summary>绘制实心、空心或玫瑰扇区。</summary>
    /// <param name="chart">当前画廊绘图区。</param>
    /// <param name="layout">角度与半径的计算方式。</param>
    /// <param name="hole">中心留空比例。</param>
    private static void BuildPie(PlotChart chart, PieLayout layout, float hole)
    {
        // 扇区使用同源记录，切换只改变几何映射方式。
        var series = chart.AddSeries(new PieSeries<ChartValue>("shipping", "Delivery method", new ChartValueAdapter())
        {
            Mode = layout,
            InnerRadiusRatio = hole,
            GapAngle = 2.2f
        });
        series.AddPoints(new[]
        {
            new ChartValue("Bicycle", 34, 101),
            new ChartValue("Rail", 28, 102),
            new ChartValue("Electric van", 19, 103),
            new ChartValue("Collection point", 11, 104),
            new ChartValue("Waterway", 8, 105)
        });
    }

    /// <summary>展示三个具有同一参考上限的独立圆环。</summary>
    /// <param name="chart">当前画廊绘图区。</param>
    private static void BuildRings(PlotChart chart)
    {
        // 各条圆环画出自己的进度，背景保留尚未完成的量。
        var series = chart.AddSeries(new RingSeries<ChartValue>("targets", "Targets", new ChartValueAdapter())
        {
            Maximum = 100f,
            HoleRatio = 0.34f
        });
        series.AddPoints(new[]
        {
            new ChartValue("Builds completed", 82, 201),
            new ChartValue("Checks passed", 65, 202),
            new ChartValue("Assets published", 43, 203)
        });
    }

    /// <summary>建立带不同大小和强调方式的散点示例。</summary>
    /// <param name="chart">当前画廊绘图区。</param>
    /// <param name="bubble">是否按点数据改变大小。</param>
    /// <param name="pulse">是否启用扩散光环。</param>
    private static void BuildScatter(PlotChart chart, bool bubble, bool pulse)
    {
        // 有限值轴保留适量边距，让大标记仍能完全看见。
        chart.AddAxis(new ChartAxis("load", ChartAxisSide.Bottom) { FixedRange = new Vector2(0, 100) });
        chart.AddAxis(new ChartAxis("response", ChartAxisSide.Left)
        {
            FixedRange = new Vector2(0, 60),
            Formatter = value => $"{value:0} ms"
        });
        var series = chart.AddSeries(new ScatterSeries<ScatterValue>("nodes", "Sample cluster", new ChartAxisBinding("load", "response"),
            new ScatterValueAdapter(), new Color32(100, 214, 206, 230))
        {
            Marker = bubble ? ScatterMarker.Circle : ScatterMarker.Diamond,
            MarkerRadius = 6f,
            PulsePeriod = pulse ? 2.1f : 0f
        });

        // 业务点的显示大小、名称和原始标识彼此独立。
        for (int index = 0; index < 18; index++)
        {
            // 使用确定性数据展示方向趋势和局部分布。
            float x = 11f + index * 4.25f;
            float y = 10f + x * 0.38f + Mathf.Sin(index * 1.2f) * 7f;
            float radius = bubble ? 5f + 5f * (index % 4) : 0f;
            Color32 color = index % 3 == 0 ? new Color32(249, 174, 99, 224) : new Color32(87, 213, 208, 217);
            series.AddPoint(new ScatterValue(new Vector2(x, y), radius, $"Node {index + 1:00}", 500 + index, color));
        }
    }

    /// <summary>使用样例直接提供的具名数值。</summary>
    private sealed class ChartValueAdapter : IValuePointMapper<ChartValue>
    {
        /// <summary>取得原有的数值和记录身份。</summary>
        /// <param name="point">样例数据项。</param>
        /// <param name="result">作为绘制模型使用的原始量。</param>
        /// <returns>已读取所有样例字段时返回 true。</returns>
        public bool TryMap(in ChartValue point, out ChartValue result)
        {
            // 具名数值已包含径向图所需的数据。
            result = point;
            return true;
        }
    }

    /// <summary>使用样例直接提供的散点数据。</summary>
    private sealed class ScatterValueAdapter : IScatterPointMapper<ScatterValue>
    {
        /// <summary>读取当前标记的轴值、大小和来源。</summary>
        /// <param name="point">样例散点记录。</param>
        /// <param name="result">该散点的绘制配置。</param>
        /// <returns>原记录带有绘制配置时返回 true。</returns>
        public bool TryMap(in ScatterValue point, out ScatterValue result)
        {
            // 保持示例数据和图中可见标记逐条对应。
            result = point;
            return true;
        }
    }
}

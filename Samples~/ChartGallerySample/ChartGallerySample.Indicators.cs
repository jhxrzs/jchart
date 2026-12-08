using System;
using JH;
using UnityEngine;

/// <summary>画廊中带原始交互的流程、仪表、象形和日期图形。</summary>
public sealed partial class ChartGallerySample
{
    /// <summary>登记各类独立业务和数值图种。</summary>
    private void RegisterIndicatorPages()
    {
        // 各页面保留独立的布局和实际业务单位。
        Register("funnel", "Funnel", "Transit permits retained through four review stages", BuildFunnel);
        Register("gauge", "Gauge", "Pressure reading with three operating bands in kPa", BuildGauge);
        Register("liquid", "Liquid level", "Tank level by height with an animated liquid surface", BuildLiquid);
        Register("pictorial", "Pictorial bars", "Repeated cells represent ten delivered units, with partial cells for the remainder", BuildPictorial);
        Register("gantt", "Gantt", "Harbour commissioning plan with tasks and a release milestone", BuildGantt);
    }

    /// <summary>显示按原顺序通过审查流程的数量。</summary>
    /// <param name="chart">样例当前的绘图区。</param>
    private static void BuildFunnel(PlotChart chart)
    {
        // 每个阶段拥有实际独立的数据身份。
        var funnel = chart.AddSeries(new FunnelSeries<ChartValue>("permits", "Permit count", new ChartValueAdapter()));
        funnel.SetShape(0.58f, 6f);
        funnel.AddPoints(new[]
        {
            new ChartValue("Filed", 124, 1501), new ChartValue("Reviewed", 91, 1502),
            new ChartValue("Approved", 64, 1503), new ChartValue("Issued", 47, 1504)
        });
    }

    /// <summary>显示当前压力在正常与警戒区域中的位置。</summary>
    /// <param name="chart">样例当前的绘图区。</param>
    private static void BuildGauge(PlotChart chart)
    {
        // 使用同一压力单位定义阈值带和仪表指示。
        var gauge = chart.AddSeries(new GaugeSeries<ChartValue>("pressure", "Reservoir pressure", new ChartValueAdapter()));
        gauge.Range = new Vector2(20, 120);
        gauge.SetBands(new GaugeBand(0.58f, new Color32(85, 192, 176, 255)),
            new GaugeBand(0.83f, new Color32(225, 176, 101, 255)), new GaugeBand(1f, new Color32(221, 113, 129, 255)));
        gauge.AddPoint(new ChartValue("Manifold A", 84, 1601, new Color32(240, 246, 254, 255)));
    }

    /// <summary>展示封闭容器中的实时液面示意。</summary>
    /// <param name="chart">样例当前的绘图区。</param>
    private static void BuildLiquid(PlotChart chart)
    {
        // 同一记录的高度、实际读数和波动都可独立查看。
        var liquid = chart.AddSeries(new LiquidSeries<ChartValue>("level", "Water level", new ChartValueAdapter()));
        liquid.SetWave(0.1f, 3.4f);
        liquid.AddPoint(new ChartValue("Tank A • %", 63.5f, 1701, new Color32(55, 151, 199, 255)));
    }

    /// <summary>使用不同截断程度的六边符号表达配送量。</summary>
    /// <param name="chart">样例当前的绘图区。</param>
    private static void BuildPictorial(PlotChart chart)
    {
        // 象形柱接入同一套类目、轴和普通柱槽。
        var categories = new ChartAxis("station", ChartAxisSide.Bottom);
        categories.SetCategories(new[]
        {
            new ChartCategory("east", "East"), new ChartCategory("dock", "Dock"),
            new ChartCategory("market", "Market"), new ChartCategory("hill", "Hill")
        });
        chart.AddAxis(categories);
        chart.AddAxis(new ChartAxis("units", ChartAxisSide.Left) { FixedRange = new Vector2(0f, 84f) });
        var series = chart.AddSeries(new PictorialBarSeries<ChartValue>("deliveries", "Delivered crates",
            new BarSeriesGroup(new ChartAxisBinding("station", "units"), widthRatio: 0.53f), new VolumeAdapter(),
            new Color32(109, 205, 238, 247), point => point.RecordId.GetValueOrDefault()));
        series.SetSymbol(PictorialSymbol.Hexagon, 10f, 0.16f);
        series.AddPoints(new[]
        {
            new ChartValue("east", 77, 1801), new ChartValue("dock", 53, 1802),
            new ChartValue("market", 31, 1803), new ChartValue("hill", 64, 1804)
        });
    }

    /// <summary>展示固定范围中重叠或前后衔接的执行任务。</summary>
    /// <param name="chart">样例当前的绘图区。</param>
    private static void BuildGantt(PlotChart chart)
    {
        // 固定显示期独立于原始任务起止时间。
        var start = new DateTime(2026, 7, 6);
        var series = chart.AddSeries(new GanttSeries<GanttInterval>("launch", "Harbour commissioning",
            new[] { new ChartCategory("works", "Quayside"), new ChartCategory("systems", "Systems"),
                new ChartCategory("operations", "Operations"), new ChartCategory("release", "Release") }, new TaskAdapter()));
        series.SetWindow(start, start.AddDays(22));
        series.AddPoints(new[]
        {
            new GanttInterval("works", "Fitout", start.AddDays(-2), start.AddDays(7), 1901, new Color32(111, 190, 240, 255)),
            new GanttInterval("systems", "Signalling", start.AddDays(3), start.AddDays(12), 1902),
            new GanttInterval("operations", "Trial service", start.AddDays(10), start.AddDays(18), 1903, new Color32(240, 185, 119, 255)),
            new GanttInterval("release", "Open to traffic", start.AddDays(19), start.AddDays(19), 1904, new Color32(228, 142, 181, 255))
        });
    }

    /// <summary>直接将执行计划记录交给甘特系列。</summary>
    private sealed class TaskAdapter : IGanttMapper<GanttInterval>
    {
        /// <summary>保留真实任务日期、泳道、标签和身份。</summary>
        /// <param name="point">计划中的执行任务。</param>
        /// <param name="interval">供绘制解释的业务日期记录。</param>
        /// <returns>可以读取计划记录时返回 true。</returns>
        public bool TryMap(in GanttInterval point, out GanttInterval interval)
        {
            // 由甘特图层统一解释泳道是否存在及日期是否有效。
            interval = point;
            return true;
        }
    }
}

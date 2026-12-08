using JH;
using UnityEngine;

/// <summary>可用互相独立的多项指标进行比较的图种样例。</summary>
public sealed partial class ChartGallerySample
{
    /// <summary>登记闭合雷达与开放平行坐标的示例。</summary>
    private void RegisterDimensionPages()
    {
        // 同组业务记录既能比较总体轮廓，也能逐指标查看数值。
        Register("radar", "Radar", "Compare profiles across five service indicators", BuildRadar);
        Register("parallel", "Parallel axes", "Different ranges for cost, latency, throughput, and reliability", BuildParallel);
    }

    /// <summary>在雷达轴上显示多个对象的同组指标。</summary>
    /// <param name="chart">当前画廊绘图区。</param>
    private static void BuildRadar(PlotChart chart)
    {
        // 指标共享相同满分，但每个方向都有独立的业务名称。
        var dimensions = new[]
        {
            new ChartDimension("Availability", new Vector2(0f, 100f)),
            new ChartDimension("Efficiency", new Vector2(0f, 100f)),
            new ChartDimension("Coverage", new Vector2(0f, 100f)),
            new ChartDimension("Response", new Vector2(0f, 100f)),
            new ChartDimension("Reliability", new Vector2(0f, 100f))
        };
        var radar = chart.AddSeries(new RadarSeries<ChartDimensionValue>("profiles", "Service profiles", dimensions,
            new DimensionAdapter()));
        radar.AddPoints(new[]
        {
            new ChartDimensionValue(new[] { 91f, 66f, 74f, 86f, 77f }, "North profile", 1001, new Color32(95, 218, 204, 255)),
            new ChartDimensionValue(new[] { 75f, 87f, 81f, 61f, 93f }, "South profile", 1002, new Color32(248, 171, 99, 255))
        });
    }

    /// <summary>在不同数值范围的轴上显示多维业务记录。</summary>
    /// <param name="chart">当前画廊绘图区。</param>
    private static void BuildParallel(PlotChart chart)
    {
        // 不同单位各自归一化，路径详情保留完整原始数值。
        var dimensions = new[]
        {
            new ChartDimension("Cost / day", new Vector2(0, 2400)),
            new ChartDimension("Latency ms", new Vector2(170, 0)),
            new ChartDimension("Throughput", new Vector2(0, 900)),
            new ChartDimension("Reliability", new Vector2(80, 100))
        };
        var parallel = chart.AddSeries(new ParallelSeries<ChartDimensionValue>("routes", "Routes", dimensions,
            new DimensionAdapter()));
        parallel.AddPoints(new[]
        {
            new ChartDimensionValue(new[] { 1150f, 54f, 810f, 96f }, "Primary", 1101, new Color32(95, 218, 204, 255)),
            new ChartDimensionValue(new[] { 1490f, 88f, 630f, 99f }, "Secondary", 1102, new Color32(250, 176, 101, 255)),
            new ChartDimensionValue(new[] { 810f, 36f, 470f, 88f }, "Express", 1103, new Color32(123, 146, 237, 255))
        });
    }

    /// <summary>直接转交多维样例数据和业务来源。</summary>
    private sealed class DimensionAdapter : IDimensionMapper<ChartDimensionValue>
    {
        /// <summary>读取图中使用的完整指标序列。</summary>
        /// <param name="point">保留业务标识的源记录。</param>
        /// <param name="value">当前记录的指标序列。</param>
        /// <returns>源记录可继续交给图种检查时返回 true。</returns>
        public bool TryMap(in ChartDimensionValue point, out ChartDimensionValue value)
        {
            // 共享系列负责核对指标数量和有限性。
            value = point;
            return true;
        }
    }
}

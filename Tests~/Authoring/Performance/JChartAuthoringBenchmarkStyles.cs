#if UNITY_2020_2_OR_NEWER
using System;
using System.Collections.Generic;
using JH;
using UnityEngine;

/// <summary>设置图表编译配置的共享材质和独立材质压力场景。</summary>
internal static class JChartAuthoringBenchmarkStyles
{
    /// <summary>在 Player 启动时注册可以用于对照的逐图元配置。</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Install()
    {
        // 存在逐图元配置的新版本才提供这两种附加负载模式。
        JChartAuthoringBenchmarkProbe.StyledChart = CreateChart;
    }

    /// <summary>建立一张拥有指定材质覆盖的实际柱形图。</summary>
    /// <param name="chart">需要安装配置的独立图表。</param>
    /// <param name="mode">没有覆盖、所有图元共用或各自使用材质。</param>
    /// <returns>给这张图按 30 Hz 更新数据的操作。</returns>
    private static Action<float> CreateChart(PlotChart chart, string mode)
    {
        // 样本和轴配置与默认基线采用共同的类目和业务数值。
        var axes = new[]
        {
            new ChartAxisDefinition("station", ChartAxisSide.Bottom, tickCount: 4, categories: new[]
            {
                new ChartCategoryDefinition("east", "E"), new ChartCategoryDefinition("west", "W"),
                new ChartCategoryDefinition("north", "N"), new ChartCategoryDefinition("south", "S")
            }),
            new ChartAxisDefinition("value", ChartAxisSide.Left, new Vector2(0f, 90f), 4)
        };
        var settings = new PictorialBarSeriesDefinition();
        settings.SetIdentity("values", "Readings");
        settings.SetLayout("station", "value", widthRatio: 0.53f);
        settings.SetSymbols(PictorialSymbol.Hexagon, 10f, 0.16f);

        // 只有显式指定材质压力时才创建覆盖，默认配置走相同的运行时编译产物入口。
        var styles = new List<ChartElementStyle>();
        if (mode == "shared" || mode == "unique")
        {
            // 为从最低到最高值过程中可能显示的每枚图符准备材质。
            var stock = new Material(Shader.Find("UI/Default"));
            for (int category = 1; category <= 4; category++)
            {
                // 共享或独立材质的用例保留相同的数据记录和绘制顺序。
                for (int ordinal = 0; ordinal < 9; ordinal++)
                {
                    // 两种压力模式仅在材质实例数量上有区别。
                    var material = mode == "unique" ? new Material(stock) : stock;
                    var appearance = new ChartElementAppearance(material: material);
                    styles.Add(new ChartElementStyle(new ChartElementKey("values", category, ChartElementRole.Symbol, ordinal),
                        appearance));
                }
            }
        }

        // 将实际运行时配置一次性安装到各自图表。
        var definition = ScriptableObject.CreateInstance<ChartDefinition>();
        definition.SetContents(axes, new ChartSeriesDefinition[] { settings }, styles.ToArray());
        chart.ApplyDefinition(definition);
        UnityEngine.Object.Destroy(definition);
        var series = (PictorialBarSeries<ChartBarRecord>)chart.GetSeries("values");
        var data = new ChartBarRecord[4];
        return phase =>
        {
            // 样本保持与没有图元覆盖的基准相同。
            data[0] = new ChartBarRecord(1, "east", 77f + phase);
            data[1] = new ChartBarRecord(2, "west", 53f + phase);
            data[2] = new ChartBarRecord(3, "north", 31f + phase);
            data[3] = new ChartBarRecord(4, "south", 64f + phase);
            series.SetPoints(data);
        };
    }
}
#endif

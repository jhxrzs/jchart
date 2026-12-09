using JH;
using UnityEngine;

/// <summary>画廊中使用金额、时间与色阶的示例图种。</summary>
public sealed partial class ChartGallerySample
{
    /// <summary>登记开高低收与热力网格的样例。</summary>
    private void RegisterCartesianDetailPages()
    {
        // 同一种金融数据可单独展示，也可与成交量共用横轴。
        Register("candlestick", "Candlestick", "Open, high, low and close for each trading session",
            chart => BuildCandlestick(chart, false));
        Register("candlestick-volume", "Price and volume", "Shared session axis with independent price and volume scales",
            chart => BuildCandlestick(chart, true));
        Register("heatmap", "Heatmap", "Response latency in ms by station and weekday", BuildHeatmap);
    }

    /// <summary>生成一段确定性的日线行情及可选成交量叠加。</summary>
    /// <param name="chart">画廊绘图区。</param>
    /// <param name="showVolume">是否同时展示独立轴上的成交量。</param>
    private static void BuildCandlestick(PlotChart chart, bool showVolume)
    {
        // 使用独立类目和价格轴保留每个交易日的稳定位置。
        const int count = 14;
        var categories = new ChartCategory[count];
        var samples = new CandlestickValue[count];
        var volume = new ChartValue[count];
        float previous = 102f;
        for (int index = 0; index < count; index++)
        {
            // 周期名称与 OHLC 的正负变化使用确定性数据。
            string day = $"D{index + 1:00}";
            categories[index] = new ChartCategory(day, day);
            float next = previous + Mathf.Sin(index * 1.18f + 0.3f) * 4.3f + 0.7f;
            float high = Mathf.Max(previous, next) + 0.8f + index % 3;
            float low = Mathf.Min(previous, next) - 1.05f - index % 2;
            samples[index] = new CandlestickValue(index, previous, high, low, next, 700 + index, day);
            volume[index] = new ChartValue(day, 450 + index % 5 * 120, 800 + index);
            previous = next;
        }

        // 价格和成交量可独立缩放，轴通过稳定标识重用。
        var sessions = new ChartAxis("session", ChartAxisSide.Bottom) { TickCount = 7 };
        sessions.SetCategories(categories);
        chart.AddAxis(sessions);
        chart.AddAxis(new ChartAxis("price", ChartAxisSide.Left) { Formatter = value => $"{value:0.0}" });
        if (showVolume)
        {
            // 成交量为底层半透明矩形，仍有独立的实际图形与拾取。
            chart.AddAxis(new ChartAxis("volume", ChartAxisSide.Right) { Formatter = value => $"{value:0} lots" });
            var group = new BarSeriesGroup(new ChartAxisBinding("session", "volume"), widthRatio: 0.62f);
            var series = chart.AddSeries(new BarSeries<ChartValue>("volume", "Traded volume", group, new VolumeAdapter(),
                new Color32(93, 129, 222, 97), point => point.RecordId ?? 0));
            series.AddPoints(volume);
        }

        // OHLC 图层在柱形之上保持明显的涨跌色。
        var prices = chart.AddSeries(new CandlestickSeries<CandlestickValue>("price", "Trading sessions",
            new ChartAxisBinding("session", "price"), new CandleAdapter()));
        prices.AddPoints(samples);
    }

    /// <summary>构建按星期和站点组织的响应时间着色网格。</summary>
    /// <param name="chart">画廊的共享绘图区。</param>
    private static void BuildHeatmap(PlotChart chart)
    {
        // 在每行每列各放一根独立的类目轴。
        var horizontal = new ChartAxis("weekday", ChartAxisSide.Bottom) { TickCount = 7 };
        horizontal.SetCategories(new[]
        {
            new ChartCategory("mon", "Mon"), new ChartCategory("tue", "Tue"), new ChartCategory("wed", "Wed"),
            new ChartCategory("thu", "Thu"), new ChartCategory("fri", "Fri"), new ChartCategory("sat", "Sat"),
            new ChartCategory("sun", "Sun")
        });
        var vertical = new ChartAxis("station", ChartAxisSide.Left);
        vertical.SetCategories(new[]
        {
            new ChartCategory("n", "North"), new ChartCategory("c", "Central"),
            new ChartCategory("e", "East"), new ChartCategory("w", "West"), new ChartCategory("s", "South")
        });
        chart.AddAxis(horizontal);
        chart.AddAxis(vertical);
        var series = chart.AddSeries(new HeatmapSeries<HeatmapValue>("latency", "Response latency", new ChartAxisBinding("weekday", "station"),
            new HeatAdapter()));
        series.FixedIntensityRange = new Vector2(20, 140);

        // 使用可重复的数据形态展示各站点和时间的强度变化。
        for (int row = 0; row < vertical.Categories.Count; row++)
        {
            // 每行应用自己的背景强度差。
            for (int col = 0; col < horizontal.Categories.Count; col++)
            {
                // 可视化值、记录位置和业务标题互相独立。
                float latency = 45f + 45f * Mathf.Abs(Mathf.Sin(col * 0.63f + row * 1.21f)) + row * 7f;
                string label = $"{vertical.Categories[row].Label} / {horizontal.Categories[col].Label}";
                series.AddPoint(new HeatmapValue(new Vector2(col, row), latency, 900 + row * 7 + col, label));
            }
        }
    }

    /// <summary>直接提供周期样例的开高低收值。</summary>
    private sealed class CandleAdapter : ICandlestickMapper<CandlestickValue>
    {
        /// <summary>读取图形已经需要的完整周期记录。</summary>
        /// <param name="point">原始每日记录。</param>
        /// <param name="value">完整开高低收值。</param>
        /// <returns>源值可进入周期校验时返回 true。</returns>
        public bool TryMap(in CandlestickValue point, out CandlestickValue value)
        {
            // 具体有效性由蜡烛准备层处理。
            value = point;
            return true;
        }
    }

    /// <summary>从样例成交量读取类目身份和数值。</summary>
    private sealed class VolumeAdapter : IBarPointMapper<ChartValue>
    {
        /// <summary>读取交易日标识和成交量。</summary>
        /// <param name="point">源成交记录。</param>
        /// <param name="category">对应交易日。</param>
        /// <param name="value">当前周期成交量。</param>
        /// <returns>记录可以参加柱形绘制时返回 true。</returns>
        public bool TryMap(in ChartValue point, out string category, out float value)
        {
            // 源类别通过公共交易日轴再转成槽位。
            category = point.Label;
            value = point.Value;
            return category != null;
        }
    }

    /// <summary>直接读取带原始身份的热力格子。</summary>
    private sealed class HeatAdapter : IHeatmapMapper<HeatmapValue>
    {
        /// <summary>转交该热力单元的原始位置和响应强度。</summary>
        /// <param name="point">原始网格记录。</param>
        /// <param name="cell">参与渲染的热力单元。</param>
        /// <returns>记录可进入数据校验时返回 true。</returns>
        public bool TryMap(in HeatmapValue point, out HeatmapValue cell)
        {
            // 系列仍会校验强度和坐标的有效性。
            cell = point;
            return true;
        }
    }
}

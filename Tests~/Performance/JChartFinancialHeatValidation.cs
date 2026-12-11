using System;
using System.Collections;
using JChart;
using UnityEngine;

/// <summary>验证 K 线和热力图的有效输入、轴范围、实际着色和业务拾取。</summary>
public sealed class JChartFinancialHeatValidation : MonoBehaviour
{
    /// <summary>本次回归是否发现错误。</summary>
    private bool _failed;

    /// <summary>在独立回归参数下启动当前用例。</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Launch()
    {
        // 默认运行模式继续使用现有折线示例。
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-verify-jchart-financial-heat") < 0) return;
        new GameObject("Financial and heat validation").AddComponent<JChartFinancialHeatValidation>();
    }

    /// <summary>检查实际金融实体和热力格子。</summary>
    /// <returns>等待有实际 Canvas 网格的各轮提交。</returns>
    private IEnumerator Start()
    {
        // 复用真实样例的 Canvas 及字体环境。
        yield return null;
        var canvas = FindAnyObjectByType<Vector2LineChart>().GetComponentInParent<Canvas>();
        FindAnyObjectByType<TestChart>().enabled = false;
        foreach (Transform child in canvas.transform) child.gameObject.SetActive(false);

        // 一个简单的测试图层可以先检查行情，再检查强度单元。
        var host = new GameObject("Financial and heat cases", typeof(RectTransform));
        var rect = (RectTransform)host.transform;
        rect.SetParent(canvas.transform, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(30, 30);
        rect.offsetMax = new Vector2(-30, -30);
        var chart = host.AddComponent<PlotChart>();
        var axisX = new ChartAxis("x", ChartAxisSide.Bottom);
        var axisY = new ChartAxis("y", ChartAxisSide.Left);
        chart.AddAxis(axisX);
        chart.AddAxis(axisY);

        // 涨跌、持平、乱序与畸形的周期记录同时进入原始数据缓冲。
        var candles = chart.AddSeries(new CandlestickSeries<CandlestickValue>("ohlc", "OHLC", new("x", "y"),
            new CandleMapper()));
        candles.AddPoints(new[]
        {
            new CandlestickValue(2, 13, 16, 6, 8, 103, "Fall"),
            new CandlestickValue(0, 8, 13, 7, 11, 101, "Rise"),
            new CandlestickValue(1, 10, 15, 9, 10, 102, "Doji"),
            new CandlestickValue(3, 25, 21, 15, 22, 999, "Invalid")
        });
        yield return new WaitForSecondsRealtime(0.18f);
        var mesh = GetMesh(chart, "OHLC");
        Check(candles.Data.Count == 4 && mesh && mesh.vertexCount == 24 && axisX.Range == new Vector2(-0.5f, 2.5f) &&
            axisY.Range == new Vector2(6f, 16f), "K 线有效范围包含完整影线与端部半槽，畸形记录不进入网格");
        Check(chart.TryHit(Local(chart.PlotRect, 0.5f, 0.4f), 1f, out var hit) && hit.RecordId == 102 &&
            hit.Label == "Doji" && hit.Value.y == 10f, "持平实体保持可见和可拾取");
        // Unix 秒量级的单根 K 线也要保留可点击的实体宽度。
        candles.SetPoints(new[] { new CandlestickValue(1700000000f, 2, 5, 1, 4, 104, "Unix") });
        yield return new WaitForSecondsRealtime(0.16f);
        mesh = GetMesh(chart, "OHLC");
        Check(axisX.Range.x < axisX.Range.y && mesh && mesh.vertexCount == 8 &&
            chart.TryHit(chart.PlotRect.center + Vector2.right * 10f, 1f, out hit) && hit.RecordId == 104,
            "Unix 秒量级的单根 K 线保留实体和原始业务记录");
        chart.RemoveSeries("ohlc");

        // 独立网格的底部与顶部色阶值各自保留原始标识。
        var heat = chart.AddSeries(new HeatmapSeries<HeatmapValue>("heat", "Heat", new("x", "y"), new HeatMapper()));
        heat.SetGradient(Color.blue, Color.gray, Color.yellow);
        heat.AddPoints(new[]
        {
            new HeatmapValue(new Vector2(0, 0), -10, 201, "Cool"),
            new HeatmapValue(new Vector2(1, 0), 30, 202, "Warm"),
            new HeatmapValue(new Vector2(2, 0), float.NaN, 203, "Missing")
        });
        yield return new WaitForSecondsRealtime(0.16f);

        // 验证实际 Mesh 色阶以及填色位置的自动范围。
        mesh = GetMesh(chart, "Heat");
        var colors = mesh ? mesh.colors32 : Array.Empty<Color32>();
        Check(colors.Length == 8 && colors[0].Equals((Color32)Color.blue) && colors[^1].Equals((Color32)Color.yellow) &&
            heat.IntensityRange == new Vector2(-10, 30) && axisX.Range == new Vector2(-0.5f, 1.5f),
            "热力格子的实际颜色、独立强度范围和半格边距正确");
        Check(chart.TryHit(Local(chart.PlotRect, 0.75f, 0.5f), 1f, out hit) &&
            hit.RecordId == 202 && hit.Value.y == 30f && !chart.TryHit(Local(chart.PlotRect, 0.5f, 0.5f), 1f, out _),
            "拾取保留强度原值，格子之间的间隙不触发命中");

        // 修改色阶不重排数据或改变格子位置。
        heat.FixedIntensityRange = new Vector2(30, -10);
        yield return new WaitForSecondsRealtime(0.16f);
        mesh = GetMesh(chart, "Heat");
        colors = mesh ? mesh.colors32 : Array.Empty<Color32>();
        Check(heat.Data.Count == 3 && colors.Length == 8 && colors[0].Equals((Color32)Color.yellow) &&
            colors[^1].Equals((Color32)Color.blue) && axisX.Range == new Vector2(-0.5f, 1.5f),
            "反向色阶改变最终颜色并保留原始数据和网格位置");

        // 用明确结果报告整轮是否通过。
        Destroy(host);
        Debug.Log($"JCHART FINANCIAL HEAT DONE failed={_failed}");
        Application.Quit(_failed ? 1 : 0);
    }

    /// <summary>将绘图区比例转换为实际可拾取坐标。</summary>
    /// <param name="plot">局部绘图区。</param>
    /// <param name="x">横向比例。</param>
    /// <param name="y">纵向比例。</param>
    /// <returns>与当前画面一致的局部坐标。</returns>
    private static Vector2 Local(Rect plot, float x, float y)
    {
        // 此测试可使用不同分辨率并保持相同的业务命中区。
        return plot.min + Vector2.Scale(plot.size, new Vector2(x, y));
    }

    /// <summary>取得当前系列已经提交的实际网格。</summary>
    /// <param name="chart">当前测试图表。</param>
    /// <param name="layer">拥有数据图层的系列名称。</param>
    /// <returns>CanvasRenderer 当前显示的网格。</returns>
    private static Mesh GetMesh(PlotChart chart, string layer)
    {
        // 通过真实 CanvasRenderer 读取顶点和颜色。
        return chart.transform.Find(layer).GetComponent<ChartGeometryGraphic>().canvasRenderer.GetMesh();
    }

    /// <summary>记录单个验证结果。</summary>
    /// <param name="condition">是否通过。</param>
    /// <param name="message">待验证的实际行为。</param>
    private void Check(bool condition, string message)
    {
        // 保留所有断言的独立结果。
        _failed |= !condition;
        if (condition) Debug.Log("JCHART FINANCIAL PASS " + message);
        else Debug.LogError("JCHART FINANCIAL FAIL " + message);
    }

    /// <summary>直接提供金融测试使用的源周期。</summary>
    private sealed class CandleMapper : ICandlestickMapper<CandlestickValue>
    {
        /// <summary>将源 OHLC 交给蜡烛图准备层验证。</summary>
        /// <param name="point">原始周期。</param>
        /// <param name="value">交给绘制的数据。</param>
        /// <returns>已读取源周期时返回 true。</returns>
        public bool TryMap(in CandlestickValue point, out CandlestickValue value)
        {
            // 畸形周期由当前图种过滤。
            value = point;
            return true;
        }
    }

    /// <summary>直接提供热力网格的源记录。</summary>
    private sealed class HeatMapper : IHeatmapMapper<HeatmapValue>
    {
        /// <summary>读取用于验证的原始网格单元。</summary>
        /// <param name="point">原始热力数据。</param>
        /// <param name="cell">未转换的值和位置。</param>
        /// <returns>已读取业务记录时返回 true。</returns>
        public bool TryMap(in HeatmapValue point, out HeatmapValue cell)
        {
            // 只验证图表自己的过滤，不在测试映射中预先排除缺测。
            cell = point;
            return true;
        }
    }
}

using System;
using System.Collections;
using JH;
using UnityEngine;

/// <summary>核查折线插值、裁剪区间的原始身份与所见面积。</summary>
public sealed class JChartLineShapeValidation : MonoBehaviour
{
    /// <summary>本轮验证中的总失败状态。</summary>
    private bool _failed;

    /// <summary>为选定的独立运行模式建立验证入口。</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Launch()
    {
        // 未请求时继续使用示例的正常数据写入。
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-verify-jchart-line-shapes") < 0) return;
        new GameObject("Line shape validation").AddComponent<JChartLineShapeValidation>();
    }

    /// <summary>在实际 Canvas 中交替验证各种形状的显示和拾取。</summary>
    /// <returns>等待每次已安排的绘制。</returns>
    private IEnumerator Start()
    {
        // 真实独立 Unity 工程提供本次画布和窗口尺寸。
        yield return null;
        var canvas = FindAnyObjectByType<Vector2LineChart>().GetComponentInParent<Canvas>();
        FindAnyObjectByType<TestChart>().enabled = false;
        foreach (Transform child in canvas.transform) child.gameObject.SetActive(false);
        var host = new GameObject("Line shapes", typeof(RectTransform));
        var rect = (RectTransform)host.transform;
        rect.SetParent(canvas.transform, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(30, 30);
        rect.offsetMax = new Vector2(-30, -30);
        var chart = host.AddComponent<PlotChart>();
        chart.AddAxis(new ChartAxis("x", ChartAxisSide.Bottom) { FixedRange = new Vector2(0, 10) });
        chart.AddAxis(new ChartAxis("y", ChartAxisSide.Left) { FixedRange = new Vector2(0, 10) });
        var series = chart.AddSeries(new LineSeries<Vector2>("path", "Path", new("x", "y"), new Mapper(), Color.cyan,
            identify: point => 1000 + (long)point.x));

        // 下一个记录出现以前保持原读数，插值不应穿过直线的对角。
        series.Interpolation = ChartLineInterpolation.StepAfter;
        series.SetPoints(new[] { new Vector2(2, 2), new Vector2(8, 8) });
        yield return new WaitForSecondsRealtime(0.17f);
        var plot = chart.PlotRect;
        bool holds = chart.TryHit(Location(plot, 5, 2), 1f, out var hit) && hit.RecordId == 1002;
        bool jump = chart.TryHit(Location(plot, 8, 5), 1f, out _);
        Check(holds && jump && !chart.TryHit(Location(plot, 5, 5), 1f, out _),
            "后阶梯持有原值，并在下一个真实位置产生垂直变化");

        // 单调平滑经过业务点之间的位置，同时保持在两个端点幅值范围内。
        series.Interpolation = ChartLineInterpolation.Smooth;
        series.SetPoints(new[] { new Vector2(0, 0), new Vector2(3, 8), new Vector2(6, 10), new Vector2(9, 0) });
        yield return new WaitForSecondsRealtime(0.17f);
        bool curved = chart.TryHit(Location(plot, 4.5f, 9.4f), 1.3f, out hit) &&
            (hit.RecordId == 1003 || hit.RecordId == 1006);
        Check(curved && !chart.TryHit(Location(plot, 4.5f, 9f), 1.3f, out _),
            "平滑曲线按实际插值路径绘制，与直线位置及原始记录保持区分");

        // 仅有前半段进入视口时，靠右的可见描边仍属于离它较近的第一个记录。
        series.Interpolation = ChartLineInterpolation.Straight;
        series.SetPoints(new[] { new Vector2(1, 5), new Vector2(21, 5) });
        yield return new WaitForSecondsRealtime(0.17f);
        Check(chart.TryHit(Location(plot, 9, 5), 1f, out hit) && hit.RecordId == 1001,
            "裁切后的末端按原区间参数选择记录，避免跳到更远的源点");

        // 描边全部在视口上方时，面积与绘图区仍实际相交。
        series.Width = 0f;
        series.SetArea(new Color32(102, 202, 210, 175));
        series.SetPoints(new[] { new Vector2(2, 15), new Vector2(8, 15) });
        yield return new WaitForSecondsRealtime(0.17f);
        var mesh = chart.transform.Find("Path").GetComponent<ChartGeometryGraphic>().canvasRenderer.GetMesh();
        var positions = mesh ? mesh.vertices : Array.Empty<Vector3>();
        bool top = Array.Exists(positions, p => Mathf.Abs(p.y - plot.yMax) < 0.001f);
        bool bottom = Array.Exists(positions, p => Mathf.Abs(p.y - plot.yMin) < 0.001f);
        bool clipped = Array.TrueForAll(positions, p => p.y >= plot.yMin - 0.001f && p.y <= plot.yMax + 0.001f);
        Check(top && bottom && clipped && !chart.TryHit(plot.center, 0f, out _),
            "面积图即使源描边离开视口仍保留真实裁切填充，且不会产生额外线段命中");

        // 输出用于判定本轮 Player 测试是否完成的状态。
        Destroy(host);
        Debug.Log($"JCHART LINE SHAPES DONE failed={_failed}");
        Application.Quit(_failed ? 1 : 0);
    }

    /// <summary>从固定范围取得真实局部测量位置。</summary>
    /// <param name="plot">当前绘图区。</param>
    /// <param name="x">需要检查的横轴值。</param>
    /// <param name="y">需要检查的纵轴值。</param>
    /// <returns>探测绘图区内的对应位置。</returns>
    private static Vector2 Location(Rect plot, float x, float y)
    {
        // 本项验证的两个固定轴都是零到十。
        return plot.min + Vector2.Scale(plot.size, new Vector2(x, y) * 0.1f);
    }

    /// <summary>记录对所见路径与数据的检查。</summary>
    /// <param name="condition">实际行为是否满足期望。</param>
    /// <param name="message">本次检测的具体内容。</param>
    private void Check(bool condition, string message)
    {
        // 保留其余的独立检测直到本轮结束。
        _failed |= !condition;
        if (condition) Debug.Log("JCHART LINE SHAPES PASS " + message);
        else Debug.LogError("JCHART LINE SHAPES FAIL " + message);
    }

    /// <summary>把测试的原始坐标按定义交给显示系列。</summary>
    private sealed class Mapper : ILinePointMapper<Vector2>
    {
        /// <summary>读取独立测试中的业务轴值。</summary>
        /// <param name="point">源业务记录。</param>
        /// <param name="axisPoint">用于显示的真实轴位置。</param>
        /// <returns>成功读取时返回 true。</returns>
        public bool TryMap(in Vector2 point, out Vector2 axisPoint)
        {
            // 使用实际生产的裁剪和插值逻辑。
            axisPoint = point;
            return true;
        }
    }
}

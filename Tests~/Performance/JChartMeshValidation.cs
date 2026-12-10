using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using JH;
using UnityEngine;
using UnityEngine.UI;

/// <summary>验证随包折线的真实图元、轮廓顶点、材质及标准 uGUI 网格效果。</summary>
public sealed class JChartMeshValidation : MonoBehaviour
{
    /// <summary>当前 Player 是否出现断言失败。</summary>
    private bool _failed;

    /// <summary>当验证程序请求检查实际网格时启动独立验收。</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Launch()
    {
        // 仅在专用验证运行中读取实际 CanvasRenderer 的网格。
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-verify-jchart-mesh") < 0) return;
        new GameObject("JChart 图元网格验收").AddComponent<JChartMeshValidation>();
    }

    /// <summary>核对真实线段持有的网格通道、效果和生命周期。</summary>
    /// <returns>等待各次 uGUI 提交完成的协程。</returns>
    private IEnumerator Start()
    {
        // 只检查 Canvas 上实际提交的图元轮廓，不使用多采样解析后的合成四边形。
        ChartCanvasAntialiasing.OffscreenMultisamplingEnabled = false;
        yield return null;
        var sample = FindAnyObjectByType<TestChart>();
        var field = typeof(TestChart).GetField("chart", BindingFlags.NonPublic | BindingFlags.Instance);
        var chart = sample ? field?.GetValue(sample) as Vector2LineChart : null;
        if (!chart)
        {
            // 预制体缺失时给出明确的回归结果。
            Check(false, "样例包含可以实例化的包内折线预制体");
            Finish();
            yield break;
        }

        // 通过实际折线数据入口准备两个相邻的线段及面积。
        sample.enabled = false;
        if (sample.AuthoredChart) sample.AuthoredChart.gameObject.SetActive(false);
        chart.gameObject.SetActive(true);
        var line = chart.GetComponentInChildren<Vector2LineRender>();
        var area = chart.GetComponentInChildren<LinAreaRender>();
        chart.Clear();
        chart.AddPoints(new[] { Vector2.zero, new Vector2(1f, 0.5f), new Vector2(2f, 1f) });
        yield return new WaitForSecondsRealtime(0.15f);

        // 每一段线身和渐变面积应有各自的实际组件。
        var key = ChartCartesianElementKeys.Segment(0f, 1f);
        var first = line.FindElementGraphic(key);
        var second = line.FindElementGraphic(ChartCartesianElementKeys.Segment(1f, 2f));
        var fill = area.FindElementGraphic(ChartCartesianElementKeys.Area(0f, 1f));
        Check(first && second && fill && first != second && first != fill &&
            JChartElementMeshProbe.IndexCount(first) == 6 && JChartElementMeshProbe.IndexCount(fill) == 6,
            "折线和填充的实际 CanvasRenderer 各自接收自己的两块三角形");
        if (_failed)
        {
            // 后续用例依赖这里读取到的真实组件。
            Finish();
            yield break;
        }

        // 描边参数由 Unity 的第二组纹理通道提交，透明渐变的 UV0 连续。
        var coverage = new List<Vector2>();
        first.canvasRenderer.GetMesh().GetUVs(1, coverage);
        var leftUv = fill.canvasRenderer.GetMesh().uv.Max(vertex => vertex.x);
        var adjacentFill = area.FindElementGraphic(ChartCartesianElementKeys.Area(1f, 2f));
        var rightUv = adjacentFill.canvasRenderer.GetMesh().uv.Min(vertex => vertex.x);
        Check(coverage.Count == 4 && coverage.Any(value => Mathf.Abs(value.x) > 2f) &&
            Mathf.Abs(leftUv - rightUv) < 0.0001f, "描边和相邻区域沿绘图区保留实际着色坐标");

        // 在第一段实际组件上启用 Unity 网格特效。
        var shadow = first.gameObject.AddComponent<Shadow>();
        yield return new WaitForSecondsRealtime(0.12f);
        Check(JChartElementMeshProbe.IndexCount(first) == 12 && JChartElementMeshProbe.IndexCount(second) == 6,
            "Unity Shadow 只作用在选中的线段上");
        Destroy(shadow);

        // 在真实 Mask 下重建画面，图元继续自行读取模板材质。
        var host = new GameObject("图元遮罩验收", typeof(RectTransform), typeof(Image), typeof(Mask));
        var oldParent = chart.transform.parent;
        var maskRect = (RectTransform)host.transform;
        maskRect.SetParent(oldParent, false);
        maskRect.anchorMin = Vector2.zero;
        maskRect.anchorMax = Vector2.one;
        maskRect.offsetMin = maskRect.offsetMax = Vector2.zero;
        host.GetComponent<Mask>().showMaskGraphic = false;
        chart.transform.SetParent(maskRect, false);
        chart.Refresh();
        yield return new WaitForSecondsRealtime(0.14f);
        Check(line.FindElementGraphic(key) == first && first.materialForRendering.GetInt("_Stencil") > 0,
            "图元移动到 Mask 下仍保留自身的 Canvas 模板绘制");

        // 补面和线身由同一区间的实际对象交给 Canvas。
        var sharp = new[] { new Vector2(-4f, 0f), new Vector2(-0.06f, -2f), new Vector2(0f, 2f),
            new Vector2(0.06f, -2f), new Vector2(4f, 0f) };
        chart.Clear();
        chart.AddPoints(sharp);
        yield return new WaitForSecondsRealtime(0.14f);
        var pieces = JChartElementMeshProbe.Graphics(line.transform, ChartElementRole.Segment);
        Check(pieces.Length == 4 && pieces.Any(piece => JChartElementMeshProbe.IndexCount(piece) == 9),
            "急转补面属于一段真正的线段组件");

        // 仍待刷新的图表销毁时，其实际图元不能独自留在 Canvas。
        var pieceObject = pieces.Length > 0 ? pieces[0].gameObject : null;
        chart.AddPoint(new Vector2(5f, 1f));
        Destroy(host);
        yield return null;
        Check(pieceObject == null && !line && !area, "销毁图表回收独立线身、填充和其布局对象");
        Finish();
    }

    /// <summary>输出一项真实 Canvas 绘制断言。</summary>
    /// <param name="passed">本项图形检查是否通过。</param>
    /// <param name="description">能够定位被测组件和行为的说明。</param>
    private void Check(bool passed, string description)
    {
        // 记录失败状态，其他可独立验证的行为继续执行。
        _failed |= !passed;
        if (passed) Debug.Log($"JCHART MESH PASS {description}");
        else Debug.LogError($"JCHART MESH FAIL {description}");
    }

    /// <summary>按实际验收结果退出专用 Player。</summary>
    private void Finish()
    {
        // 结果同时进入 Unity 日志和进程状态。
        Debug.Log($"JCHART MESH DONE failed={_failed}");
        Application.Quit(_failed ? 1 : 0);
    }
}

using System;
using System.Collections;
using JChart;
using TMPro;
using UnityEngine;

/// <summary>用实际轮廓、标签和逆向指标验证多维图。</summary>
public sealed class JChartMultivariateValidation : MonoBehaviour
{
    /// <summary>保存当前一轮的断言状态。</summary>
    private bool _failed;

    /// <summary>在指定验证模式时启动多维数据回归。</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Launch()
    {
        // 未请求此用例时不改变原有场景行为。
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-verify-jchart-multivariate") < 0) return;
        new GameObject("Multivariate validation").AddComponent<JChartMultivariateValidation>();
    }

    /// <summary>检查真实雷达区域及平行坐标对应的原始维度。</summary>
    /// <returns>等待各图形与标签的显示提交。</returns>
    private IEnumerator Start()
    {
        // 在实际 Player Canvas 中创建不依赖笛卡尔轴的绘图区。
        yield return null;
        var canvas = FindAnyObjectByType<Vector2LineChart>().GetComponentInParent<Canvas>();
        FindAnyObjectByType<TestChart>().enabled = false;
        foreach (Transform child in canvas.transform) child.gameObject.SetActive(false);
        var holder = new GameObject("Multivariate cases", typeof(RectTransform));
        var rect = (RectTransform)holder.transform;
        rect.SetParent(canvas.transform, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(30, 30);
        rect.offsetMax = new Vector2(-30, -30);
        var chart = holder.AddComponent<PlotChart>();

        // 三个不同值域的指标可交给雷达与平行坐标共同解释。
        var dimensions = new[]
        {
            new ChartDimension("Capacity", new Vector2(0, 10)),
            new ChartDimension("Latency", new Vector2(100, 0)),
            new ChartDimension("Score", new Vector2(0, 5))
        };
        var radar = chart.AddSeries(new RadarSeries<ChartDimensionValue>("radar", "Radar", dimensions, new Mapper()));
        var source = new[] { 7.5f, 25f, 3.75f };
        radar.AddPoint(new ChartDimensionValue(source, "Valid route", 410));
        radar.AddPoint(new ChartDimensionValue(new[] { 7.5f, 25f }, "Wrong length", 411));
        radar.AddPoint(new ChartDimensionValue(new[] { 7.5f, float.NaN, 3.75f }, "Missing metric", 412));
        yield return new WaitForSecondsRealtime(0.17f);

        // 确认实际闭合路径和文字，并从已显示的面积内读回正确来源。
        var layer = chart.transform.Find("Radar");
        var mesh = layer.GetComponent<ChartGeometryGraphic>().canvasRenderer.GetMesh();
        bool hasLabel = Array.Exists(layer.GetComponentsInChildren<TextMeshProUGUI>(), label => label.text == "Latency");
        Check(mesh && mesh.vertexCount > 70 && hasLabel && radar.Data.Count == 3 &&
            chart.TryHit(chart.PlotRect.center, 0, out var hit) && hit.RecordId == 410,
            "雷达显示各维度网格与有效面积，缺失或长度无效的记录不进入拾取");

        // 原始对象在提交后仍可能修改数组，旧的显示记录值继续来自自己的快照。
        source[1] = 99f;
        var old = chart.PlotRect.center + RadialPoint(chart.PlotRect, 1, 0.75f);
        Check(chart.TryHit(old, 3f, out hit) && hit.RecordId == 410 && hit.Value.y == 25f,
            "雷达交互读取已显示帧中的业务值，在外部数组改动时保持稳定");
        chart.RemoveSeries("radar");

        // 逆向温度轴和普通数值轴可以在不同单位下共用同一条路径。
        var parallel = chart.AddSeries(new ParallelSeries<ChartDimensionValue>("parallel", "Parallel", dimensions, new Mapper()));
        parallel.AddPoint(new ChartDimensionValue(new[] { 7.5f, 25f, 3.75f }, "Uniform rank", 420));
        yield return new WaitForSecondsRealtime(0.17f);
        var plot = chart.PlotRect;
        var local = plot.min + Vector2.Scale(plot.size, new Vector2(0.5f, 0.095f + 0.81f * 0.75f));
        Check(chart.TryHit(local, 2f, out hit) && hit.RecordId == 420 && hit.Value.x == 1 && hit.Value.y == 25f,
            "平行坐标的反向轴正确定位，并回报该维的原始单位");

        // 切换到原始数据为空时，依然可以保留参考轴供继续写入。
        parallel.Clear();
        yield return new WaitForSecondsRealtime(0.15f);
        layer = chart.transform.Find("Parallel");
        mesh = layer.GetComponent<ChartGeometryGraphic>().canvasRenderer.GetMesh();
        Check(mesh && mesh.vertexCount == 12 && !chart.TryHit(local, 2f, out _),
            "清空平行坐标后仅保留真实参考轴");

        // 把曾经显示过标签的实例挂到新的绘图区，并确认复用数据也能恢复绘图。
        var another = new GameObject("Reattached radar", typeof(RectTransform));
        var target = (RectTransform)another.transform;
        target.SetParent(canvas.transform, false);
        target.sizeDelta = ((RectTransform)chart.transform).rect.size;
        var destination = another.AddComponent<PlotChart>();
        destination.AddSeries(radar);
        yield return new WaitForSecondsRealtime(0.15f);
        layer = destination.transform.Find("Radar");
        mesh = layer.GetComponent<ChartGeometryGraphic>().canvasRenderer.GetMesh();
        Check(layer.GetComponentsInChildren<TextMeshProUGUI>().Length == 3 &&
            mesh && mesh.vertexCount > 70 && destination.TryHit(destination.PlotRect.center, 0, out hit) && hit.RecordId == 410,
            "雷达重挂新绘图区后重建标签并恢复几何和拾取");

        // 同帧移除再重新加入时，延迟销毁的旧标签不会被新图层复用。
        destination.RemoveSeries("radar");
        destination.AddSeries(radar);
        yield return new WaitForSecondsRealtime(0.15f);
        Check(destination.GetComponentsInChildren<TextMeshProUGUI>().Length == 3,
            "同帧重新挂载只保留当前图层拥有的标签");
        Destroy(another);

        // 回报实际行为的通过状态。
        Destroy(holder);
        Debug.Log($"JCHART MULTIVARIATE DONE failed={_failed}");
        Application.Quit(_failed ? 1 : 0);
    }

    /// <summary>找到已验证雷达布局的指定轴位置。</summary>
    /// <param name="plot">当前局部绘图区。</param>
    /// <param name="dimension">轴的序号。</param>
    /// <param name="ratio">显示半径的比例。</param>
    /// <returns>要求命中的局部偏移。</returns>
    private static Vector2 RadialPoint(Rect plot, int dimension, float ratio)
    {
        // 使用实际雷达半径定位一个确定的指标顶点。
        float angle = (90f - 120f * dimension) * Mathf.Deg2Rad;
        float radius = Mathf.Min(plot.width, plot.height) * 0.36f * ratio;
        return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
    }

    /// <summary>记录多维图的单项测试结果。</summary>
    /// <param name="condition">待校验的行为。</param>
    /// <param name="message">该行为的说明。</param>
    private void Check(bool condition, string message)
    {
        // 失败不会跳过其他布局的后续验证。
        _failed |= !condition;
        if (condition) Debug.Log("JCHART MULTIVARIATE PASS " + message);
        else Debug.LogError("JCHART MULTIVARIATE FAIL " + message);
    }

    /// <summary>将原始指标交给共享图形准备层。</summary>
    private sealed class Mapper : IDimensionMapper<ChartDimensionValue>
    {
        /// <summary>转交多维顺序和记录身份。</summary>
        /// <param name="point">多维测试记录。</param>
        /// <param name="value">当前图种实际收到的原始指标。</param>
        /// <returns>可以读到原始记录时返回 true。</returns>
        public bool TryMap(in ChartDimensionValue point, out ChartDimensionValue value)
        {
            // 无效维度由运行时图形的共同准备层处理。
            value = point;
            return true;
        }
    }
}

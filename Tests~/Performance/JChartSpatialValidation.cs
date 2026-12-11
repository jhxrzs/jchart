using System;
using System.Collections;
using JChart;
using UnityEngine;

/// <summary>检查空间表面遮挡、三轴范围和旋转后的真实命中。</summary>
public sealed class JChartSpatialValidation : MonoBehaviour
{
    /// <summary>验证期间是否有任何失败。</summary>
    private bool _failed;

    /// <summary>按独立玩家启动参数启用三维验证。</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Launch()
    {
        // 普通样例只在显式要求时加载空间测试。
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-verify-jchart-spatial") < 0) return;
        new GameObject("Spatial validation").AddComponent<JChartSpatialValidation>();
    }

    /// <summary>从真实绘图区测量各种空间图的投影和源数据。</summary>
    /// <returns>等待视角及网格提交进实际 Player Canvas。</returns>
    private IEnumerator Start()
    {
        // 在正常示例的独立 Unity Canvas 下建立空间验证区。
        yield return null;
        var canvas = FindAnyObjectByType<Vector2LineChart>().GetComponentInParent<Canvas>();
        FindAnyObjectByType<TestChart>().enabled = false;
        foreach (Transform child in canvas.transform) child.gameObject.SetActive(false);
        var holder = new GameObject("Spatial cases", typeof(RectTransform));
        var rect = (RectTransform)holder.transform;
        rect.SetParent(canvas.transform, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(30, 30);
        rect.offsetMax = new Vector2(-30, -30);
        var chart = holder.AddComponent<PlotChart>();
        var adapter = new Adapter();

        // 固定视图中两个 Z 轴不同的柱体会相互遮挡。
        var bar = chart.AddSeries(new Bar3DSeries<ChartPoint3D>("bars", "Bars", adapter, new Color32(113, 228, 185, 255)));
        bar.FixedRange = new ChartRange3D(Vector3.zero, Vector3.one * 10);
        bar.View = new ChartView3D(0, 0);
        bar.AddPoint(new ChartPoint3D(new Vector3(5, 8, 1), "Near", 9701));
        bar.AddPoint(new ChartPoint3D(new Vector3(5, 8, 9), "Far", 9702));
        yield return new WaitForSecondsRealtime(0.17f);
        var plot = chart.PlotRect;
        var renderer = chart.transform.Find("Bars").GetComponent<ChartGeometryGraphic>().canvasRenderer;
        var mesh = renderer.GetMesh();
        Check(mesh && mesh.vertexCount > 8 && chart.TryHit(plot.center, 0, out var hit) &&
            hit.RecordId == 9701 && hit.DepthValue == 1f, "三维柱按观察深度遮挡，拾取回报源 Z 值");

        // 观察方向转到另一边，相同坐标命中新的最前面柱体。
        bar.View = new ChartView3D(180, 0, true);
        yield return new WaitForSecondsRealtime(0.17f);
        Check(chart.TryHit(plot.center, 0, out hit) && hit.RecordId == 9702 && hit.DepthValue == 9f,
            "经过半圈旋转并切换透视后，前后柱的拾取顺序反转");
        chart.RemoveSeries("bars");

        // 两个不在范围内的原始点仍可形成穿过范围的空间线段。
        var line = chart.AddSeries(new Line3DSeries<ChartPoint3D>("path", "Path", adapter, new Color32(115, 223, 231, 255)));
        line.FixedRange = new ChartRange3D(Vector3.zero, Vector3.one * 10);
        line.View = new ChartView3D(0, 0);
        line.AddPoint(new ChartPoint3D(new Vector3(-5, 5, 5), "Left", 9801));
        line.AddPoint(new ChartPoint3D(new Vector3(15, 5, 5), "Right", 9802));
        line.AddPoint(new ChartPoint3D(new Vector3(float.NaN, 0, 0), "Missing", 9803));
        line.AddPoint(new ChartPoint3D(new Vector3(5, 8, 5), "Next part", 9804));
        yield return new WaitForSecondsRealtime(0.17f);
        float scale = Mathf.Min(plot.width, plot.height) * 0.86f;
        bool lineVisible = chart.TryHit(plot.center, 0, out hit) && hit.RecordId == 9802 && hit.Value.x == 15 && hit.DepthValue == 5;
        bool gap = !chart.TryHit(plot.center + Vector2.up * (scale * 0.15f), 0, out _);
        bool marker = chart.TryHit(plot.center + Vector2.up * (scale * 0.30f), 0, out hit) && hit.RecordId == 9804;
        Check(lineVisible && gap && marker, "三维折线拥有空间裁剪、缺测断点和真实记录标记");
        chart.RemoveSeries("path");

        // 从接近顶部的视角看空心扇形，中心必须保持实际空缺。
        var pie = chart.AddSeries(new Pie3DSeries<ChartValue>("pie", "Pie", adapter));
        pie.SetShape(0.18f, 0.5f, 3.0f, false);
        pie.View = new ChartView3D(0, -85);
        pie.AddPoint(new ChartValue("First", 3, 9901));
        pie.AddPoint(new ChartValue("Second", 1, 9902));
        pie.AddPoint(new ChartValue("Ignored", -1, 9903));
        yield return new WaitForSecondsRealtime(0.17f);
        bool visibleWedge = false;
        for (int index = 0; index < 16; index++)
        {
            // 沿大致中径采样实际面片，避免把扇区间距当有效位置。
            float angle = Mathf.PI * index / 8f;
            var point = plot.center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (scale * 0.35f);
            visibleWedge |= chart.TryHit(point, 0, out hit) && hit.RecordId == 9901 && hit.Value.x == 0.75f;
        }
        Check(visibleWedge && !chart.TryHit(plot.center, 0, out _),
            "三维饼的空孔未被遮盖，分量回报真实角度份额与业务值");
        pie.Clear();
        yield return new WaitForSecondsRealtime(0.15f);
        Check(!chart.transform.Find("Pie").GetComponent<ChartGeometryGraphic>().canvasRenderer.GetMesh() ||
            chart.transform.Find("Pie").GetComponent<ChartGeometryGraphic>().canvasRenderer.GetMesh().vertexCount == 0,
            "清空三维饼移除已经提交的实体表面");
        chart.RemoveSeries("pie");

        // 相同正面投影中的棱锥上、下部各自返回真实阶段。
        var pyramid = chart.AddSeries(new Pyramid3DSeries<ChartValue>("pyramid", "Pyramid", adapter));
        pyramid.View = new ChartView3D(0, 0);
        pyramid.AddPoint(new ChartValue("Top", 10, 9951));
        pyramid.AddPoint(new ChartValue("Base", 10, 9952));
        yield return new WaitForSecondsRealtime(0.17f);
        bool upper = chart.TryHit(plot.center + Vector2.up * (scale * 0.28f), 0, out hit) && hit.RecordId == 9951;
        bool lower = chart.TryHit(plot.center - Vector2.up * (scale * 0.28f), 0, out hit) && hit.RecordId == 9952;
        Check(upper && lower, "棱锥层的不同真实表面仍保留各自业务来源");

        // 验证脚本要求退出状态和准确完成标记。
        Destroy(holder);
        Debug.Log($"JCHART SPATIAL DONE failed={_failed}");
        Application.Quit(_failed ? 1 : 0);
    }

    /// <summary>写出一项真实空间行为的验证结果。</summary>
    /// <param name="condition">判断结果。</param>
    /// <param name="message">实际检查项描述。</param>
    private void Check(bool condition, string message)
    {
        // 单个案例失败仍继续测试其他空间图种。
        _failed |= !condition;
        if (condition) Debug.Log("JCHART SPATIAL PASS " + message);
        else Debug.LogError("JCHART SPATIAL FAIL " + message);
    }

    /// <summary>提供验证用数值或空间业务记录。</summary>
    private sealed class Adapter : IChartPoint3DMapper<ChartPoint3D>, IValuePointMapper<ChartValue>
    {
        /// <summary>将空间数据交给范围与裁剪流程。</summary>
        /// <param name="point">原始轨迹或柱体记录。</param>
        /// <param name="value">供空间系列使用的数据。</param>
        /// <returns>能够输出原始字段时返回 true。</returns>
        public bool TryMap(in ChartPoint3D point, out ChartPoint3D value)
        {
            // 保持原始三个坐标方向以验证拾取。
            value = point;
            return true;
        }

        /// <summary>读取阶段及饼图份额的业务字段。</summary>
        /// <param name="point">原始份额或阶段记录。</param>
        /// <param name="result">当前份额值和真实业务身份。</param>
        /// <returns>已读取源业务值时返回 true。</returns>
        public bool TryMap(in ChartValue point, out ChartValue result)
        {
            // 有效正值由份额几何建立前统一判断。
            result = point;
            return true;
        }
    }
}

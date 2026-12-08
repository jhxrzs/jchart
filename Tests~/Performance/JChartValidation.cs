using System;
using System.Collections;
using System.IO;
using System.Linq;
using JH;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>验证样例的可见内容、指针事件与重绘过程。</summary>
public sealed class JChartValidation : MonoBehaviour
{
    /// <summary>读取已提交 Canvas 后使用的协程指令。</summary>
    private static readonly WaitForEndOfFrame RenderedFrame = new();

    /// <summary>观察到的运行时错误数量。</summary>
    private int _errors;

    /// <summary>启用命令行选择的显示测试。</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Launch()
    {
        // 普通运行只启动原样例。
        if (!Environment.GetCommandLineArgs().Contains("-verify-jchart")) return;

        // 用固定的逻辑时间驱动演示信号。
        var host = new GameObject("JChart validation");
        host.AddComponent<JChartValidation>();
        Time.captureFramerate = 60;
        Application.runInBackground = true;
    }

    /// <summary>订阅本次显示测试的日志。</summary>
    private void OnEnable()
    {
        Application.logMessageReceived += OnLog;
    }

    /// <summary>解除显示测试的日志订阅。</summary>
    private void OnDisable()
    {
        Application.logMessageReceived -= OnLog;
    }

    /// <summary>统计本次 Player 运行期间出现的异常。</summary>
    private void OnLog(string message, string stackTrace, LogType type)
    {
        if (type is LogType.Error or LogType.Assert or LogType.Exception) _errors++;
    }

    /// <summary>依次验证首屏、加点、悬停、重绘与生命周期。</summary>
    private IEnumerator Start()
    {
        // 获取示例实际使用的组件。
        var chart = FindAnyObjectByType<Vector2LineChart>();
        var producer = FindObjectsByType<MonoBehaviour>()
            .Single(behaviour => behaviour.GetType().Name == "TestChart");
        var line = chart.GetComponentInChildren<Vector2LineRender>();
        var area = chart.GetComponentInChildren<LinAreaRender>();
        for (int attempt = 0; attempt < 8 && VertexCount(line) == 0; attempt++)
            yield return RenderedFrame;
        int initial = VertexCount(line);
        Check(initial >= 4 && VertexCount(area) >= 4 && chart.Data.Count == TestChart.WindowSampleCount,
            $"first displayed line: {initial} vertices, {chart.Data.Count} points");
        float firstX = chart.Data[0].x;

        // 让示例写满并滚动现有窗口。
        for (int frame = 0; frame < 90; frame++) yield return RenderedFrame;
        int streaming = VertexCount(line);
        Check(streaming == initial && chart.Data.Count == TestChart.WindowSampleCount && chart.Data[0].x > firstX,
            $"rolling window retained {chart.Data.Count} points and advanced from {firstX:0.00} to {chart.Data[0].x:0.00}");
        // 停止生产者并等待截图切换 Canvas 引发的布局重建。
        producer.enabled = false;
        yield return new WaitForSecondsRealtime(0.1f);
        Capture("line-streaming");
        yield return new WaitForSecondsRealtime(0.1f);
        yield return RenderedFrame;

        // 从当前的可见折线定位指针。
        var hover = chart.GetComponentInChildren<LineChartMouseHover>(true);
        var marker = chart.GetComponentInChildren<IntersectionPoint>(true).GetComponent<RectTransform>();
        var vertices = line.NoWidthVertexList;
        var localPoint = Vector2.Lerp(vertices[110].OSPosition, vertices[111].OSPosition, 0.38f);
        var screenPoint = RectTransformUtility.WorldToScreenPoint(null,
            line.rectTransform.TransformPoint(line.rectTransform.rect.min + localPoint));
        var pointer = new PointerEventData(EventSystem.current) { position = screenPoint };
        var hits = new System.Collections.Generic.List<RaycastResult>();
        EventSystem.current.RaycastAll(pointer, hits);
        Check(hits.Any(hit => hit.gameObject == hover.gameObject), $"hover graphic receives UI raycasts ({hits.Count} hits)");

        pointer.pointerCurrentRaycast = hits.FirstOrDefault();
        ExecuteEvents.Execute(hover.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
        yield return null;
        yield return RenderedFrame;
        var markerScreenPoint = RectTransformUtility.WorldToScreenPoint(null, marker.TransformPoint(marker.rect.center));
        Check(marker.gameObject.activeInHierarchy && Vector2.Distance(screenPoint, markerScreenPoint) < 1f,
            $"hover marker aligns with displayed curve ({Vector2.Distance(screenPoint, markerScreenPoint):0.00} pixels)");
        Capture("line-hover");
        pointer.position = screenPoint + Vector2.right * 30f;
        ExecuteEvents.Execute(hover.gameObject, pointer, ExecuteEvents.pointerMoveHandler);
        yield return null;
        yield return RenderedFrame;
        var moved = RectTransformUtility.WorldToScreenPoint(null, marker.TransformPoint(marker.rect.center));
        Check(marker.gameObject.activeInHierarchy && Mathf.Abs(moved.x - pointer.position.x) < 1f,
            "pointer movement tracks the new displayed X position");
        ExecuteEvents.Execute(hover.gameObject, pointer, ExecuteEvents.pointerExitHandler);
        Check(!marker.gameObject.activeInHierarchy, "hover indicators hide on pointer exit");

        // 清空后用乱序输入重绘曲线。
        chart.Clear();
        yield return WaitForChart(() => VertexCount(line) == 0 && VertexCount(area) == 0);
        Check(chart.Data.Count == 0 && VertexCount(line) == 0 && VertexCount(area) == 0,
            "Clear removes both submitted meshes");
        Capture("line-cleared");

        chart.AddPoints(new[] { new Vector2(3, 1), new Vector2(1, -0.9f), new Vector2(2, 0.3f) });
        yield return WaitForChart(() => line.NoWidthVertexList.Count == 3 && VertexCount(line) > 0);
        Check(line.NoWidthVertexList.Select(vertex => vertex.OriginPoint.x).SequenceEqual(new[] { 1f, 2f, 3f })
            && VertexCount(line) > 0 && VertexCount(area) > 0, "AddPoints redraws in sorted order");
        Capture("line-redrawn");

        yield return null;
        // 禁用期间继续写入，启用后应显示最新数据。
        chart.AddPoint(new Vector2(4, 0.8f));
        chart.enabled = false;
        chart.AddPoint(new Vector2(5, -0.8f));
        yield return RenderedFrame;
        yield return RenderedFrame;
        Check(chart.Data.Count == 5 && line.NoWidthVertexList.Count == 3, "disable cancels pending refresh");
        chart.enabled = true;
        yield return WaitForChart(() => line.NoWidthVertexList.Count == 5);
        Check(line.NoWidthVertexList.Count == 5 && VertexCount(line) > 0, "enable catches up from current data");

        yield return null;
        // 单独禁用折线组件仍会更新图表内部数据。
        line.enabled = false;
        chart.Clear();
        chart.AddPoints(new[] { new Vector2(8, 0), new Vector2(7, 1) });
        yield return WaitForChart(() => line.NoWidthVertexList.Count == 2);
        Check(VertexCount(line) == 0 && line.NoWidthVertexList.Count == 2, "disabled line has no submitted mesh");
        line.enabled = true;
        yield return RenderedFrame;
        yield return RenderedFrame;
        Check(VertexCount(line) > 0 && line.NoWidthVertexList[0].OriginPoint.x == 7f,
            "re-enabled line submits only the latest frame data");

        yield return null;
        // 常数数据应位于自动轴范围的中间。
        var boundary = chart.GetComponent<BoundaryHandler>();
        boundary.customYRange = false;
        chart.Clear();
        chart.AddPoints(new[] { new Vector2(1, 0.4f), new Vector2(2, 0.4f) });
        yield return WaitForChart(() => line.NoWidthVertexList.Count == 2 && line.NoWidthVertexList[0].OriginPoint.x == 1f);
        var middle = line.rectTransform.rect.height * 0.5f;
        Check(VertexCount(line) == 4 && Mathf.Abs(line.canvasRenderer.GetMesh().bounds.center.y - middle) < 0.01f,
            "constant values render a centered horizontal stroke with auto range");

        yield return null;
        chart.AddPoint(new Vector2(9, 1));
        var beforeDestroy = line.NoWidthVertexList;
        Destroy(chart.gameObject);
        yield return RenderedFrame;
        yield return RenderedFrame;
        Check(chart == null && beforeDestroy.Count == 2, "destroy with queued work skips stale refresh");
        Check(_errors == 0, "no runtime errors");
        Application.Quit(_errors == 0 ? 0 : 1);
    }

    /// <summary>
    ///  等待已节流的画面到达，并限制测试的等待时间。
    /// </summary>
    /// <param name="ready">用于确认目标画面已经生成的条件。</param>
    /// <returns>逐帧检查画面的协程。</returns>
    private static IEnumerator WaitForChart(Func<bool> ready)
    {
        // 首次检查等待本帧的 Canvas 重建。
        yield return RenderedFrame;

        // 以真实时间限制等待，不依赖测试设置的 captureFramerate。
        double deadline = Time.realtimeSinceStartupAsDouble + 0.5d;
        while (!ready() && Time.realtimeSinceStartupAsDouble < deadline)
            yield return RenderedFrame;
    }

    private static int VertexCount(Vector2LineRender graphic) => graphic.canvasRenderer.GetMesh()?.vertexCount ?? 0;
    private static int VertexCount(LinAreaRender graphic) => graphic.canvasRenderer.GetMesh()?.vertexCount ?? 0;

    /// <summary>在 Player 日志中记录一次检查。</summary>
    private static void Check(bool passed, string description)
    {
        if (passed) Debug.Log($"JCHART PASS {description}");
        else Debug.LogError($"JCHART FAIL {description}");
    }

    /// <summary>将当前 Canvas 渲染保存为 PNG。</summary>
    private static void Capture(string name)
    {
        // 将 Canvas 交给场景摄像机，读取目标纹理像素。
        var canvas = FindAnyObjectByType<Canvas>();
        var camera = Camera.main;
        var target = RenderTexture.GetTemporary(Screen.width, Screen.height, 24);
        var active = RenderTexture.active;
        camera.targetTexture = target;
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = camera;
        canvas.planeDistance = 1f;
        Canvas.ForceUpdateCanvases();
        camera.Render();
        RenderTexture.active = target;
        var screenshot = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
        screenshot.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
        // 与本轮验证的 Player 日志放在同一目录。
        var destination = Path.Combine(Path.GetDirectoryName(Application.dataPath),
            $"{name}-{target.width}x{target.height}.png");
        File.WriteAllBytes(destination, screenshot.EncodeToPNG());
        Destroy(screenshot);
        // 恢复屏幕叠加 Canvas 的配置。
        RenderTexture.active = active;
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.worldCamera = null;
        camera.targetTexture = null;
        RenderTexture.ReleaseTemporary(target);
    }
}

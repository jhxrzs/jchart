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

        // 创建独立的用例宿主，并用固定的逻辑时间驱动演示信号。
        var host = new GameObject("JChart validation");
        host.AddComponent<JChartValidation>();
        Time.captureFramerate = 60;
        Application.runInBackground = true;
    }

    /// <summary>订阅本次显示测试的日志。</summary>
    private void OnEnable()
    {
        // 让 Player 的错误处理记录用例开始后的异常。
        Application.logMessageReceived += OnLog;
    }

    /// <summary>解除显示测试的日志订阅。</summary>
    private void OnDisable()
    {
        // 离开用例时恢复原有的日志订阅状态。
        Application.logMessageReceived -= OnLog;
    }

    /// <summary>统计本次 Player 运行期间出现的异常。</summary>
    /// <param name="message">Unity 发出的日志文本。</param>
    /// <param name="stackTrace">日志的调用堆栈。</param>
    /// <param name="type">该条日志的级别。</param>
    private void OnLog(string message, string stackTrace, LogType type)
    {
        // 错误、断言失败和异常都会影响最终退出码。
        if (type is LogType.Error or LogType.Assert or LogType.Exception) _errors++;
    }

    /// <summary>依次验证首屏、加点、悬停、重绘与生命周期。</summary>
    /// <returns>逐帧运行样例并检查画面的协程。</returns>
    private IEnumerator Start()
    {
        // 获取示例实际使用的组件。
        var chart = FindAnyObjectByType<Vector2LineChart>();
        var producer = FindObjectsByType<MonoBehaviour>()
            .Single(behaviour => behaviour.GetType().Name == "TestChart");
        var line = chart.GetComponentInChildren<Vector2LineRender>();
        var area = chart.GetComponentInChildren<LinAreaRender>();

        // 等待首次提交后确认折线、填充和初始数据均已显示。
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

        // 使用 uGUI 的射线检测确认悬停层能够接收指针事件。
        var pointer = new PointerEventData(EventSystem.current) { position = screenPoint };
        var hits = new System.Collections.Generic.List<RaycastResult>();
        EventSystem.current.RaycastAll(pointer, hits);
        Check(hits.Any(hit => hit.gameObject == hover.gameObject), $"hover graphic receives UI raycasts ({hits.Count} hits)");

        // 发送指针进入事件并检查交点是否与可见曲线重合。
        pointer.pointerCurrentRaycast = hits.FirstOrDefault();
        ExecuteEvents.Execute(hover.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
        yield return null;
        yield return RenderedFrame;
        var markerScreenPoint = RectTransformUtility.WorldToScreenPoint(null, marker.TransformPoint(marker.rect.center));
        Check(marker.gameObject.activeInHierarchy && Vector2.Distance(screenPoint, markerScreenPoint) < 1f,
            $"hover marker aligns with displayed curve ({Vector2.Distance(screenPoint, markerScreenPoint):0.00} pixels)");
        Capture("line-hover");

        // 移动指针后确认交点跟随新的 X 坐标。
        pointer.position = screenPoint + Vector2.right * 30f;
        ExecuteEvents.Execute(hover.gameObject, pointer, ExecuteEvents.pointerMoveHandler);
        yield return null;
        yield return RenderedFrame;
        var moved = RectTransformUtility.WorldToScreenPoint(null, marker.TransformPoint(marker.rect.center));
        Check(marker.gameObject.activeInHierarchy && Mathf.Abs(moved.x - pointer.position.x) < 1f,
            "pointer movement tracks the new displayed X position");

        // 指针离开绘图区时收起交点。
        ExecuteEvents.Execute(hover.gameObject, pointer, ExecuteEvents.pointerExitHandler);
        Check(!marker.gameObject.activeInHierarchy, "hover indicators hide on pointer exit");

        // 清空后等待折线和填充的网格一起消失。
        chart.Clear();
        yield return WaitForChart(() => VertexCount(line) == 0 && VertexCount(area) == 0);
        Check(chart.Data.Count == 0 && VertexCount(line) == 0 && VertexCount(area) == 0,
            "Clear removes both submitted meshes");
        Capture("line-cleared");

        // 用乱序输入重绘，并核对显示顺序。
        chart.AddPoints(new[] { new Vector2(3, 1), new Vector2(1, -0.9f), new Vector2(2, 0.3f) });
        yield return WaitForChart(() => line.NoWidthVertexList.Count == 3 && VertexCount(line) > 0);
        Check(line.NoWidthVertexList.Select(vertex => vertex.OriginPoint.x).SequenceEqual(new[] { 1f, 2f, 3f })
            && VertexCount(line) > 0 && VertexCount(area) > 0, "AddPoints redraws in sorted order");
        Capture("line-redrawn");

        // 禁用期间继续写入，启用后应显示最新数据。
        yield return null;
        chart.AddPoint(new Vector2(4, 0.8f));
        chart.enabled = false;
        chart.AddPoint(new Vector2(5, -0.8f));
        yield return RenderedFrame;
        yield return RenderedFrame;
        Check(chart.Data.Count == 5 && line.NoWidthVertexList.Count == 3, "disable cancels pending refresh");
        chart.enabled = true;
        yield return WaitForChart(() => line.NoWidthVertexList.Count == 5);
        Check(line.NoWidthVertexList.Count == 5 && VertexCount(line) > 0, "enable catches up from current data");

        // 单独禁用折线组件仍会更新图表内部数据。
        yield return null;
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

        // 常数数据应位于自动轴范围的中间。
        yield return null;
        var boundary = chart.GetComponent<BoundaryHandler>();
        boundary.customYRange = false;
        chart.Clear();
        chart.AddPoints(new[] { new Vector2(1, 0.4f), new Vector2(2, 0.4f) });
        yield return WaitForChart(() => line.NoWidthVertexList.Count == 2 && line.NoWidthVertexList[0].OriginPoint.x == 1f);
        var middle = line.rectTransform.rect.height * 0.5f;
        Check(VertexCount(line) == 4 && Mathf.Abs(JChartElementMeshProbe.Snapshot(line.transform, ChartElementRole.Segment).bounds.center.y - middle) < 0.01f,
            "constant values render a centered horizontal stroke with auto range");

        // 带有待提交请求时销毁图表，确认旧快照没有再被写入。
        yield return null;
        chart.AddPoint(new Vector2(9, 1));
        var beforeDestroy = line.NoWidthVertexList;
        Destroy(chart.gameObject);
        yield return RenderedFrame;
        yield return RenderedFrame;
        Check(chart == null && beforeDestroy.Count == 2, "destroy with queued work skips stale refresh");

        // 将 Player 中记录到的运行时错误反馈给外部脚本。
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

    /// <summary>读取折线已经提交给 Canvas 的顶点数。</summary>
    /// <param name="graphic">待检查的折线组件。</param>
    /// <returns>当前折线网格的顶点数，空网格返回零。</returns>
    private static int VertexCount(Vector2LineRender graphic) =>
        JChartElementMeshProbe.VertexCount(graphic.transform, ChartElementRole.Segment);

    /// <summary>读取填充区域已经提交给 Canvas 的顶点数。</summary>
    /// <param name="graphic">待检查的填充组件。</param>
    /// <returns>当前填充网格的顶点数，空网格返回零。</returns>
    private static int VertexCount(LinAreaRender graphic) => JChartElementMeshProbe.VertexCount(graphic.transform);

    /// <summary>在 Player 日志中记录一次检查。</summary>
    /// <param name="passed">本项检查是否通过。</param>
    /// <param name="description">写入 Player 日志的检查说明。</param>
    private static void Check(bool passed, string description)
    {
        // 将失败按错误级别记录，让日志回调统一统计。
        if (passed) Debug.Log($"JCHART PASS {description}");
        else Debug.LogError($"JCHART FAIL {description}");
    }

    /// <summary>将当前 Canvas 渲染保存为 PNG。</summary>
    /// <param name="name">截图文件名的前缀。</param>
    private static void Capture(string name)
    {
        // 准备与屏幕同尺寸的目标纹理，并保存当前的渲染目标。
        var canvas = FindAnyObjectByType<Canvas>();
        var camera = Camera.main;
        var target = RenderTexture.GetTemporary(Screen.width, Screen.height, 24);
        var active = RenderTexture.active;

        // 将 Canvas 暂交给摄像机渲染，再读取目标纹理中的像素。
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

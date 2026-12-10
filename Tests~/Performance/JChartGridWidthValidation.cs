using System;
using System.Collections;
using System.Reflection;
using JH;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
///  确认屏幕像素下限能保住细网格线，并验证曲线边距。
/// </summary>
public sealed class JChartGridWidthValidation : MonoBehaviour
{
    /// <summary>用于读取网格线覆盖率的正方形渲染目标大小。</summary>
    private const int TargetSize = 128;

    /// <summary>给独立测试摄像机使用的图层。</summary>
    private const int GridLayer = 30;

    /// <summary>当前回归是否观察到问题。</summary>
    private bool _failed;

    /// <summary>在命令行请求时运行网格线回归。</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Launch()
    {
        // 普通样例运行只显示原有图表。
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-verify-jchart-grid-width") == -1) return;
        Application.runInBackground = true;
        new GameObject("JChart grid width verification").AddComponent<JChartGridWidthValidation>();
    }

    /// <summary>运行屏幕缩放采样和图表上下边界检查。</summary>
    /// <returns>等待样例和网格线完成重建的协程。</returns>
    private IEnumerator Start()
    {
        // 等待样例生成轴线实例后停止生产者，保留真实预制体的材质配置。
        yield return null;
        yield return null;
        FindAnyObjectByType<TestChart>().enabled = false;
        var chart = FindAnyObjectByType<Vector2LineChart>();
        yield return new WaitForSecondsRealtime(0.12f);

        // 轴线和虚线共用着色器，按虚线周期区分两类实例。
        Material material = null;
        bool horizontalAxis = false;
        bool verticalAxis = false;
        foreach (var division in chart.GetComponentsInChildren<BasicDivisionLine>())
        {
            // 仅检查图表实际生成的线条 Image。
            var graphic = division.GetComponent<Image>();
            var current = graphic ? graphic.material : null;
            if (!current || !current.HasProperty("_MinPixelWidth")) continue;

            // 轴线使用无虚线周期的两像素材质，分割线使用原来的像素下限。
            float minimumWidth = current.GetFloat("_MinPixelWidth");
            if (current.GetFloat("_DotCount") > 0f && Mathf.Approximately(minimumWidth, 1.5f))
                material = current;
            if (current.GetFloat("_DotCount") != 0f || !Mathf.Approximately(minimumWidth, 2f)) continue;

            // 两个方向都要有启用的实线实例及正确的 Image 显示状态。
            if (current.IsKeywordEnabled("_VERTICAL_ON"))
                verticalAxis |= graphic.isActiveAndEnabled;
            else
                horizontalAxis |= graphic.isActiveAndEnabled;
        }

        // 对实际启用像素下限的着色器执行不同缩放比例的光栅检查。
        Check(material, "预制体默认启用 1.5 屏幕像素的网格线材质");
        Check(horizontalAxis, "横轴默认可见，使用 2 屏幕像素的实线材质");
        Check(verticalAxis, "纵轴默认可见，使用 2 屏幕像素的实线材质");
        if (material)
            CheckRasterCoverage(material.shader);

        // 核对折线预制体的旧引用以及没有折线渲染器时的共享投影。
        CheckChartRectBinding(chart);

        // 在真实图表中比较零边距和预留一倍线宽时的描边包围盒。
        yield return CheckStrokeMargin(chart);

        // 确认预制体中的竖线能在第一个悬停事件显示。
        yield return CheckHoverGuide(chart);

        // 用独立进程的退出状态向运行脚本报告验证结果。
        Debug.Log($"JCHART GRID WIDTH DONE failed={_failed}");
        Application.Quit(_failed ? 1 : 0);
    }

    /// <summary>检查显式矩形、旧预制体和重入刷新采用的坐标映射。</summary>
    /// <param name="chart">示例里的折线图实例。</param>
    private void CheckChartRectBinding(Vector2LineChart chart)
    {
        // 确认旧预制体缺少新字段时能解析原先使用的矩形。
        var boundary = chart.GetComponent<BoundaryHandler>();
        var lineRect = chart.GetComponentInChildren<Vector2LineRender>().rectTransform;
        var explicitRect = boundary.ChartRect;
        try
        {
            // 示例显式使用原绘图区，清字段后仍由折线图提供相同坐标基准。
            boundary.ChartRect = null;
            Check(explicitRect == lineRect && boundary.ChartRect == lineRect,
                "显式绑定与旧预制体的折线坐标基准一致");
        }
        finally
        {
            // 后续视觉回归继续使用预制体原有的显式引用。
            boundary.ChartRect = explicitRect;
        }

        // 用一个没有折线渲染器的矩形验证范围、边距和作用域。
        var plot = new GameObject("Independent plot", typeof(RectTransform), typeof(BoundaryHandler));
        try
        {
            // 固定范围和底部留白使高度变化能反映在投影位置上。
            var rect = (RectTransform)plot.transform;
            var projection = plot.GetComponent<BoundaryHandler>();
            projection.ChartRect = rect;
            projection.customYRange = true;
            projection.yCustomRange = new Vector2(-1f, 1f);
            rect.sizeDelta = new Vector2(320f, 120f);
            typeof(BoundaryHandler).GetField("bottom", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(projection, 30f);
            var begin = typeof(BoundaryHandler).GetMethod("BeginProjectionScope", BindingFlags.Instance | BindingFlags.NonPublic);

            // 进入嵌套刷新时读取新高度，退出后恢复外层已经使用的投影。
            float before;
            float inner;
            float restored;
            using ((IDisposable)begin.Invoke(projection, null))
            {
                // 外层读取坐标后，模拟本轮绘制期间发生的布局调整。
                before = projection.GetUVByOriginPoint(Vector2.zero).y;
                rect.sizeDelta = new Vector2(320f, 80f);

                // 同步重入得到新投影，退出后外层仍用旧投影完成当前图形。
                using ((IDisposable)begin.Invoke(projection, null))
                    inner = projection.GetUVByOriginPoint(Vector2.zero).y;
                restored = projection.GetUVByOriginPoint(Vector2.zero).y;
            }

            // 后续查询读取真实尺寸，投影无需折线渲染器就能工作。
            float current = projection.GetUVByOriginPoint(Vector2.zero).y;
            Check(Mathf.Approximately(before, 0.625f) && Mathf.Approximately(inner, 0.6875f) &&
                Mathf.Approximately(restored, before) && Mathf.Approximately(current, inner),
                $"独立绘图区复用本轮投影并正确恢复嵌套作用域，Y 坐标 {before:F4}、{inner:F4}、{restored:F4}、{current:F4}");
        }
        finally
        {
            // 释放临时对象，避免影响后续截图和输入事件。
            Destroy(plot);
        }
    }

    /// <summary>读取不同缩放和像素位置下的实际着色覆盖率。</summary>
    /// <param name="shader">样例使用的网格线着色器。</param>
    private void CheckRasterCoverage(Shader shader)
    {
        // 使用独立图层的正交摄像机模拟 Scene 视图缩放和像素位置变化。
        var cameraObject = new GameObject("Grid Width Camera", typeof(Camera));
        var camera = cameraObject.GetComponent<Camera>();
        camera.transform.position = new Vector3(0f, 0f, -10f);
        camera.orthographic = true;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Color.black;
        camera.cullingMask = 1 << GridLayer;
        camera.allowHDR = false;
        camera.allowMSAA = false;
        var target = RenderTexture.GetTemporary(TargetSize, TargetSize, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
        camera.targetTexture = target;
        var readback = new Texture2D(TargetSize, TargetSize, TextureFormat.RGB24, false, true);

        // 构造与预制体 Image 等价的白色网格线，其他内容不进入此摄像机。
        var canvasObject = new GameObject("Grid Width Canvas", typeof(RectTransform), typeof(Canvas));
        canvasObject.layer = GridLayer;
        canvasObject.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        var lineObject = new GameObject("Grid Width Image", typeof(RectTransform), typeof(Image));
        lineObject.layer = GridLayer;
        lineObject.transform.SetParent(canvasObject.transform, false);
        var image = lineObject.GetComponent<Image>();
        var material = new Material(shader);
        image.material = material;

        // 同一组资源用于所有光栅结果，出现异常时也统一释放。
        try
        {
            // 横向和纵向都在三个缩放等级及不同的亚像素相位下采样。
            foreach (bool vertical in new[] { false, true })
            {
                // 两种方向跟随材质的本地关键字，复用同一组像素判定。
                material.SetFloat("_Vertical", vertical ? 1f : 0f);
                if (vertical) material.EnableKeyword("_VERTICAL_ON");
                else material.DisableKeyword("_VERTICAL_ON");

                // 极细的原始 Image 提供能漏掉整条线的对照组。
                image.rectTransform.sizeDelta = vertical ? new Vector2(0.05f, 100f) : new Vector2(100f, 0.05f);
                float smallestWithoutFloor = float.PositiveInfinity;
                float smallestWithFloor = float.PositiveInfinity;
                foreach (float zoom in new[] { 32f, 64f, 128f })
                {
                    // 将线条中心逐次移动四分之一画面像素。
                    camera.orthographicSize = zoom;
                    for (int phase = 0; phase < 4; phase++)
                    {
                        float position = phase * 0.25f * 2f * zoom / TargetSize;
                        image.rectTransform.localPosition = vertical ? new Vector3(position, 0f) : new Vector3(0f, position);

                        // 同一像素相位分别读取关闭和开启像素下限的输出。
                        material.SetFloat("_MinPixelWidth", 0f);
                        smallestWithoutFloor = Mathf.Min(smallestWithoutFloor, ReadCoverage(camera, readback, vertical));
                        material.SetFloat("_MinPixelWidth", 1.5f);
                        smallestWithFloor = Mathf.Min(smallestWithFloor, ReadCoverage(camera, readback, vertical));
                    }
                }

                // 对照组至少有一次近乎消失；启用下限后，所有相位都至少覆盖约一个像素。
                Check(smallestWithoutFloor < 0.25f && smallestWithFloor >= 1.1f,
                    $"{(vertical ? "竖线" : "横线")}最弱覆盖率由 {smallestWithoutFloor:F2} 提高为 {smallestWithFloor:F2} 像素");

                // 轴线与悬停竖线所用的下限也要在实际渲染中达到两个像素。
                material.SetFloat("_MinPixelWidth", 2f);
                float axisCoverage = ReadCoverage(camera, readback, vertical);
                Check(Mathf.Abs(axisCoverage - 2f) <= 0.15f,
                    $"{(vertical ? "纵轴" : "横轴")}最小线宽覆盖 {axisCoverage:F2} 屏幕像素");

                // 检查下限不会覆盖原本已足够粗的线宽设定。
                camera.orthographicSize = 64f;
                image.rectTransform.localPosition = Vector3.zero;
                image.rectTransform.sizeDelta = vertical ? new Vector2(4f, 100f) : new Vector2(100f, 4f);
                material.SetFloat("_MinPixelWidth", 0f);
                float nativeCoverage = ReadCoverage(camera, readback, vertical);
                material.SetFloat("_MinPixelWidth", 1.5f);
                float adjustedCoverage = ReadCoverage(camera, readback, vertical);
                Check(Mathf.Abs(nativeCoverage - adjustedCoverage) <= 0.15f,
                    $"{(vertical ? "竖线" : "横线")}原有 {nativeCoverage:F2} 像素线宽保持为 {adjustedCoverage:F2} 像素");
            }

            // 每个虚线周期短于一个像素时，剩下按覆盖率计算的连续亮度。
            image.rectTransform.sizeDelta = new Vector2(8f, 0.05f);
            material.SetFloat("_Vertical", 0f);
            material.DisableKeyword("_VERTICAL_ON");
            material.SetFloat("_DotCount", 30f);
            float dashCoverage = ReadCoverage(camera, readback, false);
            Check(dashCoverage > 0.5f && dashCoverage < 1f,
                $"亚像素虚线覆盖 {dashCoverage:F2} 像素，保留半占空比的可见性");

            // 给同一条恢复为实线的细线加矩形遮罩，确认扩张仍遵守裁切。
            var mask = new GameObject("Grid Rect Mask", typeof(RectTransform), typeof(RectMask2D));
            mask.layer = GridLayer;
            var maskRect = (RectTransform)mask.transform;
            maskRect.SetParent(canvasObject.transform, false);
            maskRect.sizeDelta = new Vector2(24f, 24f);
            image.rectTransform.SetParent(maskRect, false);
            image.rectTransform.localPosition = Vector3.zero;
            image.rectTransform.sizeDelta = new Vector2(100f, 0.05f);
            material.SetFloat("_DotCount", 0f);
            float inside = ReadCoverage(camera, readback, false);
            float outside = ReadCoverage(camera, readback, false, 20);
            Check(inside >= 1.1f && outside < 0.05f, $"矩形遮罩内覆盖 {inside:F2} 像素，外侧覆盖 {outside:F2} 像素");
        }
        finally
        {
            // 释放测试用摄像机、材质和纹理，原样例保留自己的资源。
            camera.targetTexture = null;
            RenderTexture.ReleaseTemporary(target);
            Destroy(readback);
            Destroy(material);
            Destroy(canvasObject);
            Destroy(cameraObject);
        }
    }

    /// <summary>从屏幕中心横切线条，累计颜色覆盖量。</summary>
    /// <param name="camera">用于渲染独立网格的测试摄像机。</param>
    /// <param name="readback">读回目标纹理时复用的缓冲。</param>
    /// <param name="vertical">是否读取竖线的横向截面。</param>
    /// <param name="offsetAlong">沿线条长度方向相对于中心的取样偏移。</param>
    /// <returns>颜色覆盖量折算成的屏幕像素数。</returns>
    private static float ReadCoverage(Camera camera, Texture2D readback, bool vertical, int offsetAlong = 0)
    {
        // 完成 uGUI 重建后读取同一渲染目标。
        Canvas.ForceUpdateCanvases();
        camera.Render();
        var previous = RenderTexture.active;
        RenderTexture.active = camera.targetTexture;
        readback.ReadPixels(new Rect(0, 0, TargetSize, TargetSize), 0, 0);
        RenderTexture.active = previous;

        // 在选定的长轴位置取样，沿线条厚度方向累计颜色。
        var colors = readback.GetPixels32();
        int center = TargetSize / 2;
        int position = center + offsetAlong;
        float coverage = 0f;
        for (int index = center - 8; index <= center + 8; index++)
            coverage += colors[vertical ? position * TargetSize + index : index * TargetSize + position].r / 255f;
        return coverage;
    }

    /// <summary>比较零边距和实际预留空白时的曲线超出量。</summary>
    /// <param name="chart">独立验证工程样例中的折线图。</param>
    /// <returns>等待两组边界投影提交的协程。</returns>
    private IEnumerator CheckStrokeMargin(Vector2LineChart chart)
    {
        // 让两个端点位于固定 Y 范围的最上边缘。
        var boundary = chart.GetComponent<BoundaryHandler>();
        var line = chart.GetComponentInChildren<Vector2LineRender>();
        var top = typeof(BoundaryHandler).GetField("top", BindingFlags.Instance | BindingFlags.NonPublic);
        var width = typeof(Vector2LineRender).GetField("lineWidth", BindingFlags.Instance | BindingFlags.NonPublic);
        boundary.customYRange = true;
        boundary.yCustomRange = new Vector2(-1.5f, 1.5f);
        top.SetValue(boundary, 0f);
        chart.Clear();
        chart.AddPoints(new[] { new Vector2(0f, 1.5f), new Vector2(1f, 1.5f) });
        yield return new WaitForSecondsRealtime(0.12f);
        var unpaddedMesh = JChartElementMeshProbe.Snapshot(line.transform, ChartElementRole.Segment);
        float unpaddedY = unpaddedMesh ? unpaddedMesh.bounds.max.y : float.NaN;

        // 预留一倍线宽，覆盖描边允许的最大连接偏移。
        float margin = (float)width.GetValue(line);
        top.SetValue(boundary, margin);
        chart.Refresh();
        yield return new WaitForSecondsRealtime(0.12f);
        var paddedMesh = JChartElementMeshProbe.Snapshot(line.transform, ChartElementRole.Segment);
        float paddedY = paddedMesh ? paddedMesh.bounds.max.y : float.NaN;
        float height = line.rectTransform.rect.height;
        Check(unpaddedY > height && paddedY <= height,
            $"顶部边距 {margin:F1} 让描边从超出 {unpaddedY - height:F2} 变为留出 {height - paddedY:F2} 局部单位");
    }

    /// <summary>验证悬停竖线的默认状态、像素下限和首次显示位置。</summary>
    /// <param name="chart">使用包内预制体的样例图表。</param>
    /// <returns>等待悬停入口处理本帧指针的协程。</returns>
    private IEnumerator CheckHoverGuide(Vector2LineChart chart)
    {
        // 竖线用于绘制，指针事件仍由外层悬停组件接收。
        var hover = chart.GetComponentInChildren<LineChartMouseHover>(true);
        var guide = chart.GetComponentInChildren<LineActive>(true).GetComponent<Image>();
        var dot = guide.GetComponentInChildren<IntersectionPoint>(true).GetComponent<RectTransform>();
        Check(!guide.gameObject.activeSelf && !dot.gameObject.activeInHierarchy, "指针进入前竖线和交点不可见");
        Check(!guide.raycastTarget && guide.material.HasProperty("_MinPixelWidth") &&
            Mathf.Approximately(guide.material.GetFloat("_MinPixelWidth"), 2f) &&
            guide.material.IsKeywordEnabled("_VERTICAL_ON"), "悬停竖线启用 2 屏幕像素下限并交由外层接收指针");

        // 选取已提交的折线中点，通过现有事件入口触发首次显示。
        var line = chart.GetComponentInChildren<Vector2LineRender>();
        var center = Vector2.Lerp(line.NoWidthVertexList[0].OSPosition, line.NoWidthVertexList[1].OSPosition, 0.5f);
        // 用绘图区内侧的指针位置取相同的 X，避开贴边案例的坐标舍入误差。
        var rect = line.rectTransform;
        var hit = rect.rect.min + center + Vector2.down * 8f;
        var screen = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(hit));
        var pointer = new PointerEventData(EventSystem.current) { position = screen };
        hover.OnPointerEnter(pointer);
        yield return null;
        yield return new WaitForEndOfFrame();

        // 核对竖线和交点都已显示，且线宽调整后仍以取样横坐标为中心。
        float guideX = RectTransformUtility.WorldToScreenPoint(null,
            guide.rectTransform.TransformPoint(guide.rectTransform.rect.center)).x;
        float dotX = RectTransformUtility.WorldToScreenPoint(null, dot.TransformPoint(dot.rect.center)).x;
        Check(guide.gameObject.activeInHierarchy && dot.gameObject.activeInHierarchy &&
            Mathf.Abs(guideX - screen.x) < 1f && Mathf.Abs(dotX - guideX) < 1f,
            $"首次悬停同时显示竖线和交点，横坐标误差 {Mathf.Abs(guideX - screen.x):F2}px");

        // 指针离开后立即关闭悬停子层级。
        hover.OnPointerExit(pointer);
        Check(!guide.gameObject.activeSelf && !dot.gameObject.activeInHierarchy, "指针离开后竖线和交点复位");
    }

    /// <summary>记录网格回归中的一项断言。</summary>
    /// <param name="passed">该项断言是否通过。</param>
    /// <param name="description">写入 Player 日志的说明。</param>
    private void Check(bool passed, string description)
    {
        // 记录失败并继续检查其余角度和边界配置。
        _failed |= !passed;
        if (passed) Debug.Log($"JCHART GRID WIDTH PASS {description}");
        else Debug.LogError($"JCHART GRID WIDTH FAIL {description}");
    }
}

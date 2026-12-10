using System;
using System.Collections;
using System.Reflection;
using JH;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;

/// <summary>在 Play Mode 或独立 Windows Player 中验证跨版本安装的四套样例。</summary>
public sealed class JChartCompatibilityValidation : MonoBehaviour
{
    /// <summary>访问诊断所需的内部网格，不要求旧 CanvasRenderer 提供读取 API。</summary>
    private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;

    /// <summary>当前进程是否已经记录失败。</summary>
    private bool _failed;

    /// <summary>启动实际样例并监听场景初始化期间的日志。</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Launch()
    {
        // 普通样例运行时不启动额外验证。
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-jchart-compatibility") < 0) return;

        // 跨场景保留唯一的验证对象与日志订阅。
        Application.runInBackground = true;
        var host = new GameObject("JChart compatibility validation");
        DontDestroyOnLoad(host);
        host.AddComponent<JChartCompatibilityValidation>();
    }

    /// <summary>接收样例场景产生的运行时诊断。</summary>
    private void OnEnable()
    {
        // 在首个场景初始化前记录错误和警告。
        Application.logMessageReceived += Observe;
    }

    /// <summary>释放测试日志订阅。</summary>
    private void OnDisable()
    {
        // 测试进程结束后移除监听。
        Application.logMessageReceived -= Observe;
    }

    /// <summary>保存 Unity 实际报告的警告、错误和异常。</summary>
    /// <param name="message">Unity 发出的消息。</param>
    /// <param name="stackTrace">Unity 同时写入日志的调用栈。</param>
    /// <param name="type">当前消息级别。</param>
    private void Observe(string message, string stackTrace, LogType type)
    {
        // 普通测试结果不会递归触发错误标记。
        if (type == LogType.Log) return;
        _failed = true;
        Debug.Log($"JCHART DIAGNOSTIC [{type}] {message}");
    }

    /// <summary>逐个打开安装包中声明的所有示例。</summary>
    /// <returns>等待场景加载及 Canvas 重建的协程。</returns>
    private IEnumerator Start()
    {
        // 首个场景使用样例自身的滚动数据和交互组件。
        yield return VerifyLine();
        yield return SceneManager.LoadSceneAsync("BarChartSample");
        yield return VerifyBar();
        yield return SceneManager.LoadSceneAsync("CompositeChartSample");
        yield return new WaitForSecondsRealtime(0.2f);

        // 组合图的曲线、柱和文字都从实际显示对象读取。
        yield return VerifyComposite();

        // 画廊使用原来的导航入口打开包内所有图种。
        yield return SceneManager.LoadSceneAsync("ChartGallerySample");
        yield return VerifyGallery();
        Debug.Log($"JCHART COMPATIBILITY DONE unity={Application.unityVersion} failed={_failed}");
        if (!Application.isEditor) Application.Quit(_failed ? 1 : 0);
    }

    /// <summary>等待测试图形的输入和 Canvas 提交完成。</summary>
    /// <returns>在对应运行环境等待绘图的一帧。</returns>
    private static IEnumerator WaitForPresentation()
    {
#if UNITY_EDITOR
        // 批处理编辑器没有 Game 视图的帧尾回调，等待下一帧后主动更新 Canvas。
        yield return null;
        Canvas.ForceUpdateCanvases();
#else
        // 独立 Player 在同一帧的正常绘制步骤后继续验证。
        yield return new WaitForEndOfFrame();
#endif
    }

    /// <summary>验证组合图中的多系列和可独立编辑的原生轴文字。</summary>
    /// <returns>等待修改的实际文本和相邻文本完成 Canvas 提交的协程。</returns>
    private IEnumerator VerifyComposite()
    {
        // 从组合图已显示的轴中选择两个独立的刻度。
        var chart = FindSceneObject<PlotChart>();
        bool plotVisible = chart && chart.Series.Count >= 2 && VisibleElements(chart.transform) >= 2;
        Check(plotVisible, "composite displays multiple series");
        if (!plotVisible) yield break;
        var firstKey = new ChartElementKey("day", 1, ChartElementRole.AxisLabel);
        var secondKey = new ChartElementKey("day", 2, ChartElementRole.AxisLabel);
        chart.TryGetElementGraphic(firstKey, out var firstGraphic);
        chart.TryGetElementGraphic(secondKey, out var secondGraphic);

        // 读取实际使用的原生文本和两者各自的 CanvasRenderer。
        var first = firstGraphic as TextMeshProUGUI;
        var second = secondGraphic as TextMeshProUGUI;
        bool independent = first && second && first != second && first.canvasRenderer.materialCount > 0 &&
            second.canvasRenderer.materialCount > 0 && first.text.Length > 0 && second.text.Length > 0;
        Check(independent, "composite axis labels draw independent text");
        if (!independent) yield break;

        // 改第一项的颜色和字号，再改变绘图区以触发完整的轴排版。
        var originalSize = first.fontSize;
        var originalColor = first.color;
        var neighborSize = second.fontSize;
        var neighborColor = second.color;
        var rect = (RectTransform)chart.transform;
        var originalDimensions = rect.sizeDelta;
        first.fontSize = originalSize + 3f;
        first.color = Color.magenta;
        rect.sizeDelta += Vector2.one * 12f;
        chart.Refresh();
        yield return new WaitForSecondsRealtime(0.12f);
        yield return WaitForPresentation();

        // 排版继续使用同一个组件，相邻的刻度保持自己的字号和颜色。
        chart.TryGetElementGraphic(firstKey, out var refreshed);
        Check(refreshed == first && Mathf.Approximately(first.fontSize, originalSize + 3f) &&
            first.color == Color.magenta && Mathf.Approximately(second.fontSize, neighborSize) &&
            second.color == neighborColor, "composite axis retains independent text style after layout");

        // 还原图表样例在切换场景前的原始设置。
        rect.sizeDelta = originalDimensions;
        first.fontSize = originalSize;
        first.color = originalColor;
    }

    /// <summary>验证随包折线预制体首屏、数据刷新和重画。</summary>
    /// <returns>等待真实图表提交多帧的协程。</returns>
    private IEnumerator VerifyLine()
    {
        // 使用场景实际绑定的滚动写入器与图形。
        yield return new WaitForSecondsRealtime(0.25f);
        var sample = FindSceneObject<TestChart>();
        Check(sample && sample.AuthoredChart && sample.AuthoredChart.Definition &&
            VisibleElements(sample.AuthoredChart.transform) > 0 && FindSceneObject<EventSystem>() &&
            FindSceneObject<TextMeshProUGUI>(), "authored line first display");
        if (!sample || !sample.AuthoredChart) yield break;

        // 已编译图表接收同一系列的连续新采样。
        var series = sample.AuthoredChart.GetSeries("signal") as LineSeries<LineRecord>;
        Check(series != null && series.Data.Count == TestChart.WindowSampleCount, "authored rolling window");
        if (series != null)
        {
            // 记录实际窗口末端，再等待数个正常更新周期。
            long last = series.Data[series.Data.Count - 1].Id;
            yield return new WaitForSecondsRealtime(0.18f);
            Check(series.Data.Count == TestChart.WindowSampleCount &&
                series.Data[series.Data.Count - 1].Id > last, "authored line continuous updates");

            // 清空与重画走系列数据入口，编译配置不会覆盖实时数据。
            sample.enabled = false;
            series.Clear();
            yield return new WaitForSecondsRealtime(0.12f);
            var lineLayer = sample.AuthoredChart.transform.Find(series.Name);
            Check(series.Data.Count == 0 && lineLayer && VisibleElements(lineLayer) == 0, "authored line clear");
            series.AddPoints(new[] { new LineRecord(1, Vector2.zero), new LineRecord(2, Vector2.one) });
            yield return new WaitForSecondsRealtime(0.12f);
            Check(series.Data.Count == 2 && VisibleElements(sample.AuthoredChart.transform) > 0, "authored line redraw");
        }

        // 单独启用随包折线预制体，验证同样的原生组件和交互。
        var chart = typeof(TestChart).GetField("chart", PrivateInstance)?.GetValue(sample) as Vector2LineChart;
        Check(chart, "line prefab reference");
        if (!chart) yield break;
        sample.enabled = false;
        sample.AuthoredChart.gameObject.SetActive(false);
        chart.gameObject.SetActive(true);
        for (int index = 0; index < TestChart.WindowSampleCount; index++) chart.AddPoint(TestChart.CreateWaveSample(index));
        yield return new WaitForSecondsRealtime(0.15f);

        // 线身与渐变面积都由所属区间上的实际组件绘制。
        var render = chart.GetComponentInChildren<Vector2LineRender>();
        var area = chart.GetComponentInChildren<LinAreaRender>();
        Check(render && render.NoWidthVertexList.Count >= 2 && VisibleElements(render.transform) > 0,
            "line prefab draws independent strokes");
        Check(area && VisibleElements(area.transform) > 0, "line prefab draws independent area elements");
        if (render) VerifyEdgeCoverageSwitch(render.material);

        // 同一指针对象的位置变动覆盖新版回调和旧版输入模块复用路径。
        var hover = chart.GetComponentInChildren<LineChartMouseHover>();
        if (hover && render && render.NoWidthVertexList.Count >= 2)
        {
            // 挑选真正位于折线图中的两个位置。
            var lineRect = (RectTransform)render.transform;
            var displayed = render.NoWidthVertexList;
            var input = new PointerEventData(FindSceneObject<EventSystem>());
            input.position = RectTransformUtility.WorldToScreenPoint(null,
                lineRect.TransformPoint(displayed[displayed.Count / 3].OSPosition));
            hover.OnPointerEnter(input);
            yield return WaitForPresentation();

            // 旧版输入模块更新同一事件对象，新版 uGUI 另行派发移动事件。
            input.position = RectTransformUtility.WorldToScreenPoint(null,
                lineRect.TransformPoint(displayed[displayed.Count / 2].OSPosition));
#if UNITY_2021_3_OR_NEWER
            hover.OnPointerMove(input);
#endif
            yield return WaitForPresentation();

            // 核对实际已消费的新位置并关闭交互。
            var field = typeof(LineChartMouseHover).GetField("_pointerPosition", PrivateInstance);
            Check(field != null && (Vector2)field.GetValue(hover) == input.position, "hover position changes");
            hover.OnPointerExit(input);
        }
        else
        {
            // 缺少交互组件时仍保留其他样例验证。
            Check(false, "hover component");
        }

        // 通过公开入口清空窗口，再用原来的数据类型重画。
        sample.enabled = false;
        chart.Clear();
        yield return new WaitForSecondsRealtime(0.12f);
        // 面积位于折线层内，分别检查两种身份都退出了绘制。
        Check(chart.Data.Count == 0 && VisibleElements(render ? render.transform : null, ChartElementRole.Segment) == 0 &&
            VisibleElements(area ? area.transform : null, ChartElementRole.Area) == 0, "line clear removes strokes and areas");
        chart.AddPoints(new[] { new Vector2(0f, 0f), new Vector2(1f, 0.2f), new Vector2(2f, 0.6f) });
        yield return new WaitForSecondsRealtime(0.12f);
        // 分别记录数据和两层原生组件的数量，便于定位绘制缺失的位置。
        int strokes = VisibleElements(render ? render.transform : null, ChartElementRole.Segment);
        int areas = VisibleElements(area ? area.transform : null, ChartElementRole.Area);
        Check(chart.Data.Count == 3 && strokes == 2 && areas == 2,
            $"line redraw restores two independent strokes and areas data={chart.Data.Count} strokes={strokes} areas={areas}");
        if (render) yield return VerifyCanvasAntialiasing(render);
    }

    /// <summary>验证离屏绘制、相机多采样旁路及外部后处理声明。</summary>
    /// <param name="line">持有独立描边组件的折线渲染器。</param>
    /// <returns>等待 Canvas 路径切换后完成重建的协程。</returns>
    private IEnumerator VerifyCanvasAntialiasing(Vector2LineRender line)
    {
        // 保存场景设置并取一段由真实 Graphic 绘制的原生折线。
        var element = line.FindElementGraphic(ChartCartesianElementKeys.Segment(0f, 1f)) as ChartElementGraphic;
        Check(element, "line prefab exposes stable native segment");
        if (!element) yield break;

        // 这一段和相邻段各自持有实际 Canvas 材质。
        var canvas = line.canvas.rootCanvas;
        var originalMode = canvas.renderMode;
        var originalCamera = canvas.worldCamera;
        var originalDistance = canvas.planeDistance;
        var chartRect = (RectTransform)line.GetComponentInParent<Vector2LineChart>().transform;
        var originalMin = chartRect.anchorMin;
        var originalMax = chartRect.anchorMax;
        var originalLower = chartRect.offsetMin;
        var originalUpper = chartRect.offsetMax;
        bool enabled = ChartEdgeCoverage.Enabled;
        bool offscreen = ChartCanvasAntialiasing.OffscreenMultisamplingEnabled;
        var originalPolicy = ChartCanvasAntialiasing.CameraAntialiasingOverride;
        var testCamera = new GameObject("JChart test camera").AddComponent<Camera>();
        var target = new RenderTexture(640, 400, 24);
        var descriptor = target.descriptor;
        descriptor.msaaSamples = 4;
        int hardwareSamples = SystemInfo.GetRenderTextureSupportedMSAASampleCount(descriptor);

        try
        {
            // 先让相机使用单采样，活动图层应使用 JChart 的解析纹理。
            ChartEdgeCoverage.Enabled = true;
            ChartCanvasAntialiasing.OffscreenMultisamplingEnabled = true;
            testCamera.renderingPath = RenderingPath.Forward;
            testCamera.orthographic = true;
            testCamera.allowHDR = false;
            testCamera.allowMSAA = true;
            target.Create();
            testCamera.targetTexture = target;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = testCamera;
            canvas.planeDistance = 1f;
            Canvas.ForceUpdateCanvases();
            yield return WaitForPresentation();

            // 旧版切换 Camera 后需要按实际目标尺寸重新提交一次正常数据。
            line.Chart?.Refresh();
            yield return new WaitForSecondsRealtime(0.18f);
            if (hardwareSamples > 1)
            {
                // 材质使用真正的合成 Shader，同时保留预制体原材质。
                Check(element.materialForRendering.shader.name == "Hidden/JChart/Plot Multisample Display",
                    "single sample camera uses chart multisample");

                // 在同一相机上切到受硬件支持的多采样目标。
                testCamera.targetTexture = null;
                target.Release();
                target.antiAliasing = hardwareSamples;
                target.Create();
                testCamera.targetTexture = target;
                yield return new WaitForSecondsRealtime(0.12f);
                Check(element.materialForRendering.shader == element.material.shader &&
                    element.materialForRendering.IsKeywordEnabled("JCHART_EDGE_COVERAGE_OFF"),
                    "forward camera MSAA bypasses chart coverage");
            }

            // 项目显式声明 UI 已进入外部抗锯齿时，同样直接沿用原描边。
            testCamera.allowMSAA = false;
            ChartCanvasAntialiasing.CameraAntialiasingOverride = (candidate, camera) =>
                candidate == canvas && camera == testCamera;
            yield return new WaitForSecondsRealtime(0.12f);
            Check(element.materialForRendering.shader == element.material.shader &&
                element.materialForRendering.IsKeywordEnabled("JCHART_EDGE_COVERAGE_OFF"),
                "declared external antialiasing bypasses chart coverage");

            // 独立控制 Overlay 的图表尺寸，避免高 DPI 桌面直接超过图层的目标纹理限制。
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            chartRect.anchorMin = chartRect.anchorMax = Vector2.one * 0.5f;
            chartRect.sizeDelta = new Vector2(420f, 250f);
            Canvas.ForceUpdateCanvases();
            line.Chart?.Refresh();
            yield return new WaitForSecondsRealtime(0.18f);
            if (hardwareSamples > 1)
            {
                // 失败时记录实际屏幕尺寸、局部倍率和请求状态，方便定位渲染切换。
                bool composited = element.materialForRendering.shader.name == "Hidden/JChart/Plot Multisample Display";
                if (!composited)
                {
                    // 把几何尺寸和 Canvas 的最后一次状态一并交给验收日志。
                    var type = typeof(ChartCanvasGraphic);
                    var scale = type.GetField("_screenScale", PrivateInstance)?.GetValue(element);
                    var requested = type.GetField("_requestMultisampling", PrivateInstance)?.GetValue(element);
                    Debug.Log($"JCHART OVERLAY STATE pixels={Screen.width}x{Screen.height} scale={scale} request={requested} " +
                        $"size={element.rectTransform.rect.size} cull={element.canvasRenderer.cull} shader={element.materialForRendering.shader.name}");
                }
                Check(composited, "overlay keeps its own multisampling");

                // 用真实屏幕像素扩大这段线，批处理编辑器和 Player 可以采用不同的画面倍率。
                var rect = element.rectTransform;
                var center = RectTransformUtility.WorldToScreenPoint(null, rect.position);
                var edge = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(Vector3.right * rect.rect.width));
                float multiplier = 3072f / Mathf.Max(1f, Vector2.Distance(center, edge));
                chartRect.sizeDelta = new Vector2(chartRect.rect.width * multiplier, 350f);
                Canvas.ForceUpdateCanvases();
                line.Chart?.Refresh();
                yield return new WaitForSecondsRealtime(0.18f);
                yield return WaitForPresentation();

                // 同一个原生对象应越过纹理预算，保持直接提交而且仍有可见线身。
                bool same = line.FindElementGraphic(ChartCartesianElementKeys.Segment(0f, 1f)) == element;
                bool direct = element.materialForRendering.shader == element.material.shader;
                int drawn = VisibleElements(line.transform, ChartElementRole.Segment);
                Check(same && direct && drawn > 0,
                    $"oversized individual stroke remains visible identity={same} direct={direct} strokes={drawn}");
            }
        }
        finally
        {
            // 还原样例的相机和全局配置，再释放验证资源。
            canvas.renderMode = originalMode;
            canvas.worldCamera = originalCamera;
            canvas.planeDistance = originalDistance;

            // 后续测试仍使用样例保存的真实绘图区尺寸。
            chartRect.anchorMin = originalMin;
            chartRect.anchorMax = originalMax;
            chartRect.offsetMin = originalLower;
            chartRect.offsetMax = originalUpper;
            ChartEdgeCoverage.Enabled = enabled;
            ChartCanvasAntialiasing.OffscreenMultisamplingEnabled = offscreen;
            ChartCanvasAntialiasing.CameraAntialiasingOverride = originalPolicy;
            testCamera.targetTexture = null;
            target.Release();
            Destroy(target);
            Destroy(testCamera.gameObject);
        }
    }

    /// <summary>检查跨版本的抗锯齿开关是否保留原生 UI 属性及折线进度。</summary>
    /// <param name="lineMaterial">真实独立折线预制体使用的材质。</param>
    private void VerifyEdgeCoverageSwitch(Material lineMaterial)
    {
        // 比较开关前后的材质引用、UI 属性和折线专用参数。
        var geometryMaterial = Resources.Load<Material>("JChart/ChartGeometryEdgeCoverage");
        var lineShader = lineMaterial.shader;
        float amount = lineMaterial.GetFloat("_ChartEffectAmount");
        Color tint = lineMaterial.GetColor("_Color");
        var textureScale = lineMaterial.GetTextureScale("_MainTex");
        var textureOffset = lineMaterial.GetTextureOffset("_MainTex");
        bool wasEnabled = ChartEdgeCoverage.Enabled;
        try
        {
            // 全局切换只选择编译变体，原始 Shader 和属性值仍可从同一材质读取。
            ChartEdgeCoverage.Enabled = false;
            bool disabled = !ChartEdgeCoverage.Enabled;
            ChartEdgeCoverage.Enabled = true;
            Check(disabled && ChartEdgeCoverage.Enabled && lineMaterial.shader == lineShader &&
                lineMaterial.GetFloat("_ChartEffectAmount") == amount && lineMaterial.GetColor("_Color") == tint &&
                lineMaterial.GetTextureScale("_MainTex") == textureScale &&
                lineMaterial.GetTextureOffset("_MainTex") == textureOffset,
                "edge coverage switch preserves stroke material properties");

            // 使用本版本 Player 的 UI/Default 核对可读标签，同时检查材质实际暴露的属性。
            var defaultMaterial = Canvas.GetDefaultCanvasMaterial();
            var atlasTag = defaultMaterial.GetTag("CanUseSpriteAtlas", false);
            Check(geometryMaterial && lineMaterial.GetTag("CanUseSpriteAtlas", false) == atlasTag &&
                geometryMaterial.GetTag("CanUseSpriteAtlas", false) == atlasTag &&
                geometryMaterial.HasProperty("_StencilReadMask") && geometryMaterial.HasProperty("_DisableEdgeCoverage") &&
                lineMaterial.HasProperty("_DisableEdgeCoverage"), "edge coverage materials expose native UI controls");
        }
        finally
        {
            // 后续样例沿用原先的全局设置。
            ChartEdgeCoverage.Enabled = wasEnabled;
        }
    }

    /// <summary>核查柱图样例的真实数据与布局切换。</summary>
    /// <returns>等待更新画面的协程。</returns>
    private IEnumerator VerifyBar()
    {
        // 初次加载时应有多组可切换显示的柱形。
        yield return new WaitForSecondsRealtime(0.2f);
        var sample = FindSceneObject<BarChartSample>();
        var authored = sample ? sample.AuthoredChart : null;
        Check(authored && authored.Definition && authored.Series.Count >= 2 && VisibleElements(authored.transform) > 0,
            "authored bar first display");

        // 验证默认动作由当前编辑器解析出的 Input System 实际启用。
        var input = FindSceneObject<InputSystemUIInputModule>();
        Check(input && input.actionsAsset && input.point != null && input.point.action.enabled,
            "bar version-native UI input");
        if (!sample || !authored) yield break;

        // 控件通过已安装系列切换布局，原始类目及其图元绑定随轴方向移动。
        var grid = authored.GetSeries("grid") as BarSeries<ChartBarRecord>;
        Check(grid != null && authored.GetAxis("time")?.Categories[3].Label == "09:00", "authored bar category labels");
        if (grid != null)
        {
            // 三种模式及横向、暂停均走真实的样例操作。
            sample.ShowStacked();
            yield return new WaitForSecondsRealtime(0.08f);
            Check(grid.LayoutGroup.Mode == BarChartLayout.Stacked, "authored bar stacked");
            sample.ShowPercentStacked();
            yield return new WaitForSecondsRealtime(0.08f);
            Check(grid.LayoutGroup.Mode == BarChartLayout.PercentStacked, "authored bar percent");
            sample.ToggleOrientation();
            sample.TogglePaused();
            float before = grid.Data[3].Value;
            yield return new WaitForSecondsRealtime(0.55f);
            Check(grid.LayoutGroup.Orientation == BarChartOrientation.Horizontal &&
                grid.Data[3].Value == before && VisibleElements(authored.transform) > 0, "authored bar horizontal and pause");
        }

        // 实际柱状预制体同样使用一柱一 Image 的绘制方式。
        var chart = typeof(BarChartSample).GetField("chart", PrivateInstance)?.GetValue(sample) as Vector2BarChart;
        Check(chart, "bar prefab reference");
        if (!chart) yield break;
        authored.gameObject.SetActive(false);
        chart.gameObject.SetActive(true);
        chart.SetCategoryLabels(new[] { "00:00", "03:00", "06:00", "09:00" });
        chart.AddPoints(new[] { Vector2.up, Vector2.one, new Vector2(2, -1), new Vector2(3, 4) });
        chart.SetSeries(1, "电池", Color.cyan, new[] { Vector2.up, Vector2.one });
        yield return new WaitForSecondsRealtime(0.12f);
        // 两个系列共享类目坐标时依然分配各自的可操作组件。
        var render = chart.GetComponentInChildren<Vector2BarRender>();
        var first = render ? render.FindElementGraphic(ChartCartesianElementKeys.Column(0)) as UnityEngine.UI.Image : null;
        var adjacent = render ? render.FindElementGraphic(ChartCartesianElementKeys.Column(0, 1)) as UnityEngine.UI.Image : null;
        Check(chart.SeriesCount >= 2 && first && adjacent && first != adjacent &&
            first.canvasRenderer.materialCount != 0 && VisibleElements(render.transform) >= 6, "bar prefab draws separate images");
        if (first && adjacent)
        {
            // 单独更换材质和颜色前记录相邻柱子的实际状态。
            var original = first.material;
            var neighbor = adjacent.material;
            var custom = new Material(Shader.Find("UI/Default"));
            var tint = new Color32(210, 150, 135, 255);

            // 更换图元自己的组件属性后再次通过图表入口刷新。
            first.material = custom;
            first.color = tint;
            chart.Refresh();
            yield return WaitForPresentation();
            Check(first.material == custom && adjacent.material == neighbor && ((Color32)first.color).Equals(tint),
                "bar prefab material and color stay local");
            first.material = original;
            Destroy(custom);
        }

        // 核对原始样例通过公开入口设置的类别文本。
        var getLabel = typeof(Vector2BarChart).GetMethod("GetCategoryLabel", PrivateInstance);
        Check(getLabel != null && (string)getLabel.Invoke(chart, new object[] { 3f }) == "09:00",
            "bar category labels");

        // 在实际场景中应用堆叠及百分比布局。
        sample.ShowStacked();
        yield return new WaitForSecondsRealtime(0.08f);
        Check(chart.Layout == BarChartLayout.Stacked && first &&
            render.FindElementGraphic(ChartCartesianElementKeys.Column(0)) == first, "bar stacked keeps element identity");
        sample.ShowPercentStacked();
        yield return new WaitForSecondsRealtime(0.08f);
        Check(chart.Layout == BarChartLayout.PercentStacked, "bar percent");
    }

    /// <summary>通过画廊公开导航接口检查全部图种的实际网格。</summary>
    /// <returns>等待每个图种至少完成一轮运行时提交的协程。</returns>
    private IEnumerator VerifyGallery()
    {
        // 确认场景使用正式画廊组件和完整页面注册表。
        yield return new WaitForSecondsRealtime(0.18f);
        var gallery = FindSceneObject<ChartGallerySample>();
        Check(gallery && gallery.PageCount >= 34, "gallery navigation");
        if (!gallery) yield break;

        // 不同图种各自创建图层，使用原有图种选择逻辑。
        for (int index = 0; index < gallery.PageCount; index++)
        {
            // 等待运行时图表完成调度和 Canvas 布局。
            string id = gallery.PageIdAt(index);
            bool selected = gallery.Select(id);
            yield return new WaitForSecondsRealtime(0.10f);

            // 每一页都必须存在有效的已提交 Canvas 网格。
            var plot = gallery.GetComponentInChildren<PlotChart>();
            Check(selected && gallery.ActivePage == id && plot && VisibleElements(plot.transform) > 0, $"gallery {id}");
        }
    }

    /// <summary>读取当前场景的活动对象。</summary>
    /// <typeparam name="T">要查找的 Unity 对象类型。</typeparam>
    /// <returns>实际活动的对象，未找到时返回空。</returns>
    private static T FindSceneObject<T>() where T : UnityEngine.Object
    {
        // 避免在较新 Unity 中调用已经弃用的查找入口。
#if UNITY_2022_2_OR_NEWER
        return FindAnyObjectByType<T>();
#else
        return FindObjectOfType<T>();
#endif
    }

    /// <summary>统计已经在 Canvas 中提交可见内容的独立图元。</summary>
    /// <param name="layer">当前可见的绘图区或图元所属层。</param>
    /// <param name="role">只统计所选用途的图元，空值遍历全部形状。</param>
    /// <returns>有真实三角形且没有被剔除的活动图元数。</returns>
    private static int VisibleElements(Transform layer, ChartElementRole? role = null)
    {
        // 空图层不会向 Canvas 提交形状。
        if (!layer) return 0;

        // Unity 2019.4 通过实际组件的网格入口检查顶点，再核对 Canvas 的提交状态。
        int count = 0;
        using (var vertices = new UnityEngine.UI.VertexHelper())
        {
            // 包含标准 Image 和由真实 Graphic 逐个绘制的自定义形状。
            foreach (var view in layer.GetComponentsInChildren<ChartElementView>())
            {
                // 当前绘制层还可能包含各自独立的面积或坐标轴子层。
                if (role.HasValue && view.Key.Role != role.Value) continue;

                // 每次经过自己的原生显示方法，避免空 GameObject 通过检查。
                var graphic = view.Graphic;
                if (!graphic || !graphic.isActiveAndEnabled || graphic.canvasRenderer.materialCount == 0 ||
                    graphic.canvasRenderer.cull) continue;
                var populate = graphic.GetType().GetMethod("OnPopulateMesh", PrivateInstance, null,
                    new[] { typeof(UnityEngine.UI.VertexHelper) }, null);
                vertices.Clear();
                populate?.Invoke(graphic, new object[] { vertices });
                if (vertices.currentIndexCount >= 3) count++;
            }
        }
        return count;
    }

    /// <summary>记录独立的通过或失败项。</summary>
    /// <param name="condition">本项验证的实际结果。</param>
    /// <param name="detail">能定位到对应样例及行为的说明。</param>
    private void Check(bool condition, string detail)
    {
        // 失败不阻止其余独立样例运行。
        _failed |= !condition;
        Debug.Log($"JCHART {(condition ? "PASS" : "FAIL")} {detail}");
    }
}

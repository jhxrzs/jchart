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

        // 复合图需要同时显示多个不同数据系列。
        var composite = FindSceneObject<PlotChart>();
        Check(composite && composite.Series.Count >= 2 && VisibleBatches(composite) >= 2, "composite mesh");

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

    /// <summary>验证旧预制体首屏、数据刷新和重画。</summary>
    /// <returns>等待真实图表提交多帧的协程。</returns>
    private IEnumerator VerifyLine()
    {
        // 使用场景实际绑定的滚动写入器与图形。
        yield return new WaitForSecondsRealtime(0.25f);
        var sample = FindSceneObject<TestChart>();
        Check(sample && sample.AuthoredChart && sample.AuthoredChart.Definition &&
            VisibleBatches(sample.AuthoredChart) > 0 && FindSceneObject<EventSystem>() &&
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
            var lineLayer = sample.AuthoredChart.transform.Find(series.Name)?.GetComponent<ChartGeometryGraphic>();
            var displayed = lineLayer ? typeof(ChartGeometryGraphic).GetField("_displayed", PrivateInstance)
                ?.GetValue(lineLayer) : null;
            int? batches = displayed?.GetType().GetProperty("BatchCount", PrivateInstance)?.GetValue(displayed) as int?;
            Check(series.Data.Count == 0 && batches == 0, "authored line clear");
            series.AddPoints(new[] { new LineRecord(1, Vector2.zero), new LineRecord(2, Vector2.one) });
            yield return new WaitForSecondsRealtime(0.12f);
            Check(series.Data.Count == 2 && VisibleBatches(sample.AuthoredChart) > 0, "authored line redraw");
        }

        // 单独启用场景保留的预制体，继续执行完整的既有渲染和交互回归。
        var chart = typeof(TestChart).GetField("chart", PrivateInstance)?.GetValue(sample) as Vector2LineChart;
        Check(chart, "legacy line prefab reference");
        if (!chart) yield break;
        sample.enabled = false;
        sample.AuthoredChart.gameObject.SetActive(false);
        chart.gameObject.SetActive(true);
        for (int index = 0; index < TestChart.WindowSampleCount; index++) chart.AddPoint(TestChart.CreateWaveSample(index));
        yield return new WaitForSecondsRealtime(0.15f);

        // 核查直接提交网格已绑定到可见 uGUI 渲染器。
        var render = chart.GetComponentInChildren<Vector2LineRender>();
        Check(render && render.NoWidthVertexList.Count >= 2 && MeshVisible(render, "_lineMesh"), "legacy line mesh");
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
        Check(chart.Data.Count == 0, "line clear");
        chart.AddPoints(new[] { new Vector2(0f, 0f), new Vector2(1f, 0.2f), new Vector2(2f, 0.6f) });
        yield return new WaitForSecondsRealtime(0.12f);
        Check(chart.Data.Count == 3 && render && MeshVisible(render, "_lineMesh"), "line redraw after clear");
        if (render) yield return VerifyCanvasAntialiasing(render);
    }

    /// <summary>验证离屏绘制、相机多采样旁路及外部后处理声明。</summary>
    /// <param name="line">拥有实际描边网格的旧版样例。</param>
    /// <returns>等待 Canvas 路径切换后完成重建的协程。</returns>
    private IEnumerator VerifyCanvasAntialiasing(Vector2LineRender line)
    {
        // 保存场景的原始 Canvas 和全局设置，其他样例继续使用自己的相机。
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
                Check(line.materialForRendering.shader.name == "Hidden/JChart/Plot Multisample Display",
                    "single sample camera uses chart multisample");

                // 在同一相机上切到受硬件支持的多采样目标。
                testCamera.targetTexture = null;
                target.Release();
                target.antiAliasing = hardwareSamples;
                target.Create();
                testCamera.targetTexture = target;
                yield return new WaitForSecondsRealtime(0.12f);
                Check(line.materialForRendering.shader == line.material.shader &&
                    line.materialForRendering.IsKeywordEnabled("JCHART_EDGE_COVERAGE_OFF"),
                    "forward camera MSAA bypasses chart coverage");
            }

            // 项目显式声明 UI 已进入外部抗锯齿时，同样直接沿用原描边。
            testCamera.allowMSAA = false;
            ChartCanvasAntialiasing.CameraAntialiasingOverride = (candidate, camera) =>
                candidate == canvas && camera == testCamera;
            yield return new WaitForSecondsRealtime(0.12f);
            Check(line.materialForRendering.shader == line.material.shader &&
                line.materialForRendering.IsKeywordEnabled("JCHART_EDGE_COVERAGE_OFF"),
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
                bool composited = line.materialForRendering.shader.name == "Hidden/JChart/Plot Multisample Display";
                if (!composited)
                {
                    // 把几何尺寸和 Canvas 的最后一次状态一并交给验收日志。
                    var type = typeof(ChartCanvasGraphic);
                    var scale = type.GetField("_screenScale", PrivateInstance)?.GetValue(line);
                    var requested = type.GetField("_requestMultisampling", PrivateInstance)?.GetValue(line);
                    Debug.Log($"JCHART OVERLAY STATE pixels={Screen.width}x{Screen.height} scale={scale} request={requested} " +
                        $"size={line.rectTransform.rect.size} cull={line.canvasRenderer.cull} shader={line.materialForRendering.shader.name}");
                }
                Check(composited, "overlay keeps its own multisampling");

                // 边界情况仍须维持直接绘制，不能因离屏目标过大而留下空画面。
                chartRect.sizeDelta = new Vector2(5200f, 350f);
                Canvas.ForceUpdateCanvases();
                line.Chart?.Refresh();
                yield return new WaitForSecondsRealtime(0.18f);
                bool direct = line.materialForRendering.shader == line.material.shader;
                bool visible = MeshVisible(line, "_lineMesh");
                if (!direct || !visible)
                {
                    // 记录实际几何和 Canvas 材质，区分过大回退与图形不可见。
                    var scale = typeof(ChartCanvasGraphic).GetField("_screenScale", PrivateInstance)?.GetValue(line);
                    var mesh = ReadMesh(line, "_lineMesh");
                    Debug.Log($"JCHART OVERSIZED scale={scale} chart={chartRect.rect.size} draw={line.rectTransform.rect.size} " +
                        $"vertices={mesh?.vertexCount} bounds={mesh?.bounds.size} points={line.NoWidthVertexList.Count} " +
                        $"cull={line.canvasRenderer.cull} materials={line.canvasRenderer.materialCount} direct={direct}");
                }
                Check(direct && visible, "oversized overlay remains visible through direct rendering");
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
        Check(authored && authored.Definition && authored.Series.Count >= 2 && VisibleBatches(authored) > 0,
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
                grid.Data[3].Value == before && VisibleBatches(authored) > 0, "authored bar horizontal and pause");
        }

        // 再用同一套测试场景检查旧版独立预制体的实际组件和布局入口。
        var chart = typeof(BarChartSample).GetField("chart", PrivateInstance)?.GetValue(sample) as Vector2BarChart;
        Check(chart, "legacy bar prefab reference");
        if (!chart) yield break;
        authored.gameObject.SetActive(false);
        chart.gameObject.SetActive(true);
        chart.SetCategoryLabels(new[] { "00:00", "03:00", "06:00", "09:00" });
        chart.AddPoints(new[] { Vector2.up, Vector2.one, new Vector2(2, -1), new Vector2(3, 4) });
        chart.SetSeries(1, "电池", Color.cyan, new[] { Vector2.up, Vector2.one });
        yield return new WaitForSecondsRealtime(0.12f);
        Check(chart.SeriesCount >= 2, "legacy bar first display");

        // 核对原始样例通过公开入口设置的类别文本。
        var getLabel = typeof(Vector2BarChart).GetMethod("GetCategoryLabel", PrivateInstance);
        Check(getLabel != null && (string)getLabel.Invoke(chart, new object[] { 3f }) == "09:00",
            "bar category labels");

        // 在实际场景中应用堆叠及百分比布局。
        sample.ShowStacked();
        yield return new WaitForSecondsRealtime(0.08f);
        Check(chart.Layout == BarChartLayout.Stacked, "bar stacked");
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
            Check(selected && gallery.ActivePage == id && plot && VisibleBatches(plot) > 0, $"gallery {id}");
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
    /// <param name="plot">当前可见的实际样例绘图区。</param>
    /// <returns>有真实三角形且没有被剔除的活动图元数。</returns>
    private static int VisibleBatches(PlotChart plot)
    {
        // Unity 2019.4 通过实际组件的网格入口检查顶点，再核对 Canvas 的提交状态。
        int count = 0;
        using (var vertices = new UnityEngine.UI.VertexHelper())
        {
            // 包含标准 Image 和由真实 Graphic 逐个绘制的自定义形状。
            foreach (var view in plot.GetComponentsInChildren<ChartElementView>())
            {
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

    /// <summary>检查图形持有的网格与 Canvas 渲染状态。</summary>
    /// <param name="graphic">已加入实际场景的 uGUI 图形。</param>
    /// <param name="fieldName">当前图形持有动态网格的字段名。</param>
    /// <returns>具有可提交三角形且没有被 Canvas 剔除时返回 true。</returns>
    private static bool MeshVisible(UnityEngine.UI.Graphic graphic, string fieldName)
    {
        // 直接路径需要同时保留几何和 Canvas 的材质提交。
        var mesh = ReadMesh(graphic, fieldName);
        return mesh && mesh.vertexCount >= 3 && !graphic.canvasRenderer.cull && graphic.canvasRenderer.materialCount > 0;
    }

    /// <summary>读取跨版本验证目标实际持有的上传网格。</summary>
    /// <param name="graphic">已加入场景的 uGUI 图形。</param>
    /// <param name="fieldName">组件的动态网格容器字段。</param>
    /// <returns>已经上传过的网格，或尚未上传时的空值。</returns>
    private static Mesh ReadMesh(UnityEngine.UI.Graphic graphic, string fieldName)
    {
        // Unity 2019.4 的 CanvasRenderer 没有公开网格读取入口。
        var holder = graphic.GetType().GetField(fieldName, PrivateInstance)?.GetValue(graphic);
        return holder?.GetType().GetField("_mesh", PrivateInstance)?.GetValue(holder) as Mesh;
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

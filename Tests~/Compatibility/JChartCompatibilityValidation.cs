using System;
using System.Collections;
using System.Reflection;
using JH;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;

/// <summary>在独立 Windows Player 中验证跨版本安装的四套原始样例。</summary>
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
        // 显式请求 MeshData 时确认当前 Unity 选择了它实际支持的路径。
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-jchart-mesh-data") >= 0) VerifyMeshBackend();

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
        Application.Quit(_failed ? 1 : 0);
    }

    /// <summary>确认请求 MeshData 后的实际路径与当前 Unity 版本一致。</summary>
    private void VerifyMeshBackend()
    {
        // 读取包内开关，让旧编辑器也能验证回退而无需引用新版 API。
        var uploader = typeof(ChartGeometry).Assembly.GetType("JH.ChartMeshDataUpload", true);
        var enabled = (bool)uploader.GetProperty("Enabled", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);

#if UNITY_2020_1_OR_NEWER && !UNITY_WEBGL
        // 支持可写网格的 Player 应当实际启用 B 路径。
        Check(enabled, "mesh backend B (MeshData)");
#else
        // 缺少可写网格的 Player 继续通过原有路径显示样例。
        Check(!enabled, "mesh backend A (version fallback)");
#endif
    }

    /// <summary>验证旧预制体首屏、数据刷新和重画。</summary>
    /// <returns>等待真实图表提交多帧的协程。</returns>
    private IEnumerator VerifyLine()
    {
        // 使用场景实际绑定的滚动写入器与图形。
        yield return new WaitForSecondsRealtime(0.25f);
        var chart = FindSceneObject<Vector2LineChart>();
        var sample = FindSceneObject<TestChart>();
        Check(chart && sample && chart.Data.Count >= 2 && FindSceneObject<EventSystem>() &&
            FindSceneObject<TextMeshProUGUI>(), "line first display and scene references");
        if (!chart || !sample) yield break;

        // 核查直接提交网格已绑定到可见 uGUI 渲染器。
        var render = chart.GetComponentInChildren<Vector2LineRender>();
        Check(render && render.NoWidthVertexList.Count >= 2 && MeshVisible(render, "_lineMesh"), "legacy line mesh");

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
            yield return new WaitForEndOfFrame();

            // 旧版输入模块更新同一事件对象，新版 uGUI 另行派发移动事件。
            input.position = RectTransformUtility.WorldToScreenPoint(null,
                lineRect.TransformPoint(displayed[displayed.Count / 2].OSPosition));
#if UNITY_2021_3_OR_NEWER
            hover.OnPointerMove(input);
#endif
            yield return new WaitForEndOfFrame();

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
    }

    /// <summary>核查柱图样例的真实数据与布局切换。</summary>
    /// <returns>等待更新画面的协程。</returns>
    private IEnumerator VerifyBar()
    {
        // 初次加载时应有多组可切换显示的柱形。
        yield return new WaitForSecondsRealtime(0.2f);
        var sample = FindSceneObject<BarChartSample>();
        var chart = FindSceneObject<Vector2BarChart>();
        Check(sample && chart && chart.SeriesCount >= 2, "bar first display");

        // 验证默认动作由当前编辑器解析出的 Input System 实际启用。
        var input = FindSceneObject<InputSystemUIInputModule>();
        Check(input && input.actionsAsset && input.point != null && input.point.action.enabled,
            "bar version-native UI input");
        if (!sample || !chart) yield break;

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

    /// <summary>统计已经向 Canvas 提交内容的组合图层。</summary>
    /// <param name="plot">当前可见样例绘图区。</param>
    /// <returns>至少包含一个三角形的活动批次数。</returns>
    private static int VisibleBatches(PlotChart plot)
    {
        // 子批次使用相同的网格上传路径。
        int count = 0;
        foreach (var graphic in plot.GetComponentsInChildren<ChartGeometryGraphic>())
            if (MeshVisible(graphic, "_upload")) count++;
        return count;
    }

    /// <summary>检查图形持有的网格与 Canvas 渲染状态。</summary>
    /// <param name="graphic">已加入实际场景的 uGUI 图形。</param>
    /// <param name="fieldName">当前图形持有动态网格的字段名。</param>
    /// <returns>具有可提交三角形且没有被 Canvas 剔除时返回 true。</returns>
    private static bool MeshVisible(UnityEngine.UI.Graphic graphic, string fieldName)
    {
        // Unity 2019.4 没有公开网格读取入口，检查库实际上传的资源。
        var holder = graphic.GetType().GetField(fieldName, PrivateInstance)?.GetValue(graphic);
        var mesh = holder?.GetType().GetField("_mesh", PrivateInstance)?.GetValue(holder) as Mesh;
        return mesh && mesh.vertexCount >= 3 && !graphic.canvasRenderer.cull && graphic.canvasRenderer.materialCount > 0;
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

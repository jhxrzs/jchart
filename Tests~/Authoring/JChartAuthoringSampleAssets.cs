using System;
using System.Collections.Generic;
using JH;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>从样例起始数据生成可编辑场景和实际配置资源。</summary>
public static class JChartAuthoringSampleAssets
{
    /// <summary>四个场景在独立验证工程内的标准导入目录。</summary>
    private const string SampleRoot = "Assets/Samples/";

    /// <summary>按实际的编辑、保存及编译路径生成四套示例资产。</summary>
    public static void Generate()
    {
        // 编译资源通过 Unity 的常规序列化生成并保持文本可审查。
        EditorSettings.serializationMode = SerializationMode.ForceText;
        GenerateGallery();
        GenerateComposite();
        GenerateLine();
        GenerateBar();
        AssetDatabase.SaveAssets();
        Debug.Log("JCHART AUTHORING SAMPLES 4 gallery=34");
    }

    /// <summary>把画廊的 34 种配方保存成可分别展开的作者层级。</summary>
    private static void GenerateGallery()
    {
        // 统计使用现有导航表，逐页使用运行时共享的 ChartDefinition 入口。
        var scene = EditorSceneManager.OpenScene(SampleRoot + "ChartGallerySample/ChartGallerySample.unity");
        var gallery = Find<ChartGallerySample>();
        var font = ReadFont(gallery, "sampleFont");
        var canvas = CreatePreviewCanvas(gallery.transform, "画廊编辑预览");
        var title = MakeTitle(canvas, font, "图表画廊");
        var sources = new List<ChartAuthoring>();
        var ids = new List<string>();
        int pictorial = -1;
        gallery.VisitAuthoringPages((id, label, recipe) =>
        {
            // 新建的每页都有相同的初始绘图区尺寸和可见性的预览。
            var chart = MakePlot(canvas, label);
            chart.LabelFont = font;
            var source = ChartAuthoringHierarchy.Create(chart, "gallery-" + id);
            foreach (var axis in recipe.Axes) ChartAuthoringHierarchy.AddAxis(source, axis);
            foreach (var series in recipe.Series) ChartAuthoringHierarchy.AddSeries(source, series);
            ChartAuthoringPreview.Refresh(source);
            int elements = VerifyEditable(source);

            // 各页面使用固定身份把编辑数据对接到 Player 导航。
            if (id == "pictorial") pictorial = sources.Count;
            sources.Add(source);
            ids.Add(id);
            Debug.Log($"JCHART AUTHORING PAGE {id} editable={elements}");
        });
        if (sources.Count != 34 || pictorial < 0) throw new InvalidOperationException("画廊的编辑页不完整。");

        // 先保存作者对象，再读取自动生成并保持稳定的运行时配置引用。
        var preview = canvas.gameObject.AddComponent<GalleryAuthoringPreview>();
        preview.Configure(sources.ToArray(), title, font, pictorial);
        EditorSceneManager.SaveScene(scene);
        ChartAuthoringSave.Flush();

        // Player 导航只依赖各页的定义资产。
        var serialized = new SerializedObject(gallery);
        var pages = serialized.FindProperty("pageDefinitions");
        pages.arraySize = sources.Count;
        for (int index = 0; index < sources.Count; index++)
        {
            // 保持与示例的导航 ID 一一对应。
            var page = pages.GetArrayElementAtIndex(index);
            page.FindPropertyRelative("id").stringValue = ids[index];
            page.FindPropertyRelative("definition").objectReferenceValue = sources[index].Compiled;
        }
        serialized.ApplyModifiedPropertiesWithoutUndo();
        EditorSceneManager.SaveScene(scene);
        ChartAuthoringSave.Flush();
        ChartCompiledAssets.ValidateScene(scene);
    }

    /// <summary>生成带有两根纵轴及三条实际系列的编辑视图。</summary>
    private static void GenerateComposite()
    {
        // 组合图的显示和图例仍由自己的运行时样例组件组装。
        var scene = EditorSceneManager.OpenScene(SampleRoot + "CompositeChartSample/CompositeChartSample.unity");
        var sample = Find<CompositeChartSample>();
        var canvas = CreatePreviewCanvas(sample.transform, "组合图编辑预览");
        var font = ReadFont(sample, "sampleFont");
        MakeTitle(canvas, font, "站点客流 · 编辑预览");
        var chart = MakePlot(canvas, "双轴组合图");
        chart.LabelFont = font;
        var source = ChartAuthoringHierarchy.Create(chart, "composite");
        CompositeChartSample.CreateAuthoringData(axis => ChartAuthoringHierarchy.AddAxis(source, axis),
            series => ChartAuthoringHierarchy.AddSeries(source, series));

        // 先测可见图元，再由同一保存动作生成正式配置。
        ChartAuthoringPreview.Refresh(source);
        VerifyEditable(source);
        EditorSceneManager.SaveScene(scene);
        ChartAuthoringSave.Flush();
        Bind(sample, "authoredDefinition", source.Compiled);
        EditorSceneManager.SaveScene(scene);
        ChartAuthoringSave.Flush();
        ChartCompiledAssets.ValidateScene(scene);
    }

    /// <summary>在原独立折线示例中安装实际可编辑的滚动曲线。</summary>
    private static void GenerateLine()
    {
        // 保留原来图表的序列化对象，作为旧版接口回归的真实样例。
        var scene = EditorSceneManager.OpenScene(SampleRoot + "LineChartSample/LineChartSample.unity");
        var sample = Find<TestChart>();
        var reference = new SerializedObject(sample).FindProperty("chart").objectReferenceValue as Component;
        var chart = ReplaceDefaultPlot(reference, "滚动折线图");
        Bind(sample, "authoredChart", chart);
        var source = ChartAuthoringHierarchy.Create(chart, "rolling-line");

        // 折线从首个已显示的窗口开始，以稳定的采样编号记录路径。
        ChartAuthoringHierarchy.AddAxis(source, new ChartAxisDefinition("time", ChartAxisSide.Bottom,
            tickCount: 5, numberFormat: "0.0"));
        ChartAuthoringHierarchy.AddAxis(source, new ChartAxisDefinition("value", ChartAxisSide.Left,
            new Vector2(-1.5f, 1.5f), 7));
        var series = new LineSeriesDefinition
        {
            HorizontalAxis = "time", VerticalAxis = "value", Capacity = TestChart.WindowSampleCount,
            Width = 2.4f, Color = new Color32(103, 231, 216, 255), ShowArea = true,
            AreaColor = new Color32(52, 119, 144, 49), AreaBaseline = -1.5f
        };
        series.SetIdentity("signal", "模拟信号");
        for (int index = 0; index < TestChart.WindowSampleCount; index++)
        {
            // 场景中保存实际数据，进入 Play 后继续追加。
            series.AddPoint(new LineRecord(index, TestChart.CreateWaveSample(index)));
        }
        ChartAuthoringHierarchy.AddSeries(source, series);

        // 使用现有样例字体，在图表上方留出悬停记录文字的位置。
        var latest = new SerializedObject(sample).FindProperty("latestValue").objectReferenceValue as TMP_Text;
        if (latest) chart.LabelFont = latest.font;
        var hint = CreateText(chart.transform, "悬停读数", latest ? latest.font : null, string.Empty);
        var hintRect = (RectTransform)hint.transform;
        hintRect.anchorMin = Vector2.up;
        hintRect.anchorMax = Vector2.up;
        hintRect.pivot = Vector2.up;
        hintRect.anchoredPosition = new Vector2(110, -1);
        hintRect.sizeDelta = new Vector2(300, 26);
        hint.fontSize = 16f;
        Bind(sample, "hoverValue", hint);

        // 通过 Unity 的正常保存动作生成运行定义。
        ChartAuthoringPreview.Refresh(source);
        VerifyEditable(source);
        EditorSceneManager.SaveScene(scene);
        ChartAuthoringSave.Flush();
        ChartCompiledAssets.ValidateScene(scene);
    }

    /// <summary>将现有柱状图样例的默认显示接到真实的作者数据。</summary>
    private static void GenerateBar()
    {
        // 原按钮、鼠标输入和背景布局都使用同一独立样例场景。
        var scene = EditorSceneManager.OpenScene(SampleRoot + "BarChartSample/BarChartSample.unity");
        var sample = Find<BarChartSample>();
        var reference = new SerializedObject(sample).FindProperty("chart").objectReferenceValue as Component;
        var chart = ReplaceDefaultPlot(reference, "实时柱状图");
        var reading = new SerializedObject(sample).FindProperty("latestValue").objectReferenceValue as TMP_Text;
        if (reading) chart.LabelFont = reading.font;
        Bind(sample, "authoredChart", chart);
        var source = ChartAuthoringHierarchy.Create(chart, "realtime-bar");

        // 实际模拟数据可以在每条系列的 Inspector 中读取和修改。
        BarChartSample.CreateAuthoringData(axis => ChartAuthoringHierarchy.AddAxis(source, axis),
            series => ChartAuthoringHierarchy.AddSeries(source, series));
        ChartAuthoringPreview.Refresh(source);
        VerifyEditable(source);
        EditorSceneManager.SaveScene(scene);
        ChartAuthoringSave.Flush();
        ChartCompiledAssets.ValidateScene(scene);
    }

    /// <summary>在样例原来绘图区的位置创建编译配置使用的 PlotChart。</summary>
    /// <param name="original">此前作为场景默认展示的图表。</param>
    /// <param name="name">可编辑绘图区的显示名称。</param>
    /// <returns>与原绘图区使用同一位置和尺寸的新图表。</returns>
    private static PlotChart ReplaceDefaultPlot(Component original, string name)
    {
        // 样例保留原有预制体节点以便单独回归，默认启用配置驱动的图表。
        var oldRect = (RectTransform)original.transform;
        var current = new GameObject(name, typeof(RectTransform), typeof(PlotChart));
        var rect = (RectTransform)current.transform;
        rect.SetParent(oldRect.parent, false);
        rect.SetSiblingIndex(oldRect.GetSiblingIndex() + 1);
        rect.anchorMin = oldRect.anchorMin;
        rect.anchorMax = oldRect.anchorMax;
        rect.pivot = oldRect.pivot;
        rect.offsetMin = oldRect.offsetMin;
        rect.offsetMax = oldRect.offsetMax;
        original.gameObject.SetActive(false);
        Canvas.ForceUpdateCanvases();
        if (rect.rect.width < 10f || rect.rect.height < 10f)
        {
            // 无窗口的验证进程也需要一个真实绘图区来同步首批图元。
            var canvas = current.GetComponentInParent<Canvas>();
            ((RectTransform)canvas.transform).sizeDelta = new Vector2(1440, 900);
            Canvas.ForceUpdateCanvases();
        }
        return current.GetComponent<PlotChart>();
    }

    /// <summary>搭建只在编辑态浏览的样例画布。</summary>
    /// <param name="parent">样例组件所在的场景根。</param>
    /// <param name="name">可在 Hierarchy 中直接找到的显示名称。</param>
    /// <returns>预览画布的 RectTransform。</returns>
    private static RectTransform CreatePreviewCanvas(Transform parent, string name)
    {
        // 使用有确定尺寸的画布，可在 Scene 和无窗口测试中得到同样的图元。
        var root = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(ChartAuthoringCanvas));
        root.tag = "EditorOnly";
        var rect = (RectTransform)root.transform;
        rect.SetParent(parent, false);
        rect.sizeDelta = new Vector2(1360, 760);
        root.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        var background = new GameObject("画布背景", typeof(RectTransform), typeof(Image));
        var panel = (RectTransform)background.transform;
        panel.SetParent(rect, false);
        panel.anchorMin = Vector2.zero;
        panel.anchorMax = Vector2.one;
        panel.offsetMin = panel.offsetMax = Vector2.zero;
        var fill = background.GetComponent<Image>();
        fill.color = new Color32(20, 31, 46, 255);
        fill.raycastTarget = false;
        return rect;
    }

    /// <summary>在默认预览布局中建立一个绘图区。</summary>
    /// <param name="canvas">拥有预览空间的画布。</param>
    /// <param name="name">当前图种的显示名称。</param>
    /// <returns>使用真实样例布局的绘图区。</returns>
    private static PlotChart MakePlot(RectTransform canvas, string name)
    {
        // 统一四周边距便于比较各种图形和坐标轴。
        var plot = new GameObject(name, typeof(RectTransform), typeof(PlotChart));
        var rect = (RectTransform)plot.transform;
        rect.SetParent(canvas, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(28, 26);
        rect.offsetMax = new Vector2(-28, -72);
        return plot.GetComponent<PlotChart>();
    }

    /// <summary>在画布顶部创建当前编辑页的标题。</summary>
    /// <param name="canvas">要放置标题的画布。</param>
    /// <param name="font">样例自己的中文字体。</param>
    /// <param name="label">图表的标题文字。</param>
    /// <returns>标题使用的文字组件。</returns>
    private static TMP_Text MakeTitle(RectTransform canvas, TMP_FontAsset font, string label)
    {
        // 标题放在绘图区外，切页时不会遮挡图形。
        var text = CreateText(canvas, "图表标题", font, label);
        var rect = (RectTransform)text.transform;
        rect.anchorMin = Vector2.up;
        rect.anchorMax = Vector2.up;
        rect.pivot = Vector2.up;
        rect.anchoredPosition = new Vector2(42, -18);
        rect.sizeDelta = new Vector2(800, 45);
        return text;
    }

    /// <summary>为场景预览或已有样例界面增加带中文字体的文字。</summary>
    /// <param name="parent">素材所在的 Canvas 对象。</param>
    /// <param name="name">可在 Hierarchy 读取的名字。</param>
    /// <param name="font">样例自身持有的字体资源。</param>
    /// <param name="label">需要展示的文字。</param>
    /// <returns>配置好内容和颜色的文字组件。</returns>
    private static TextMeshProUGUI CreateText(Transform parent, string name, TMP_FontAsset font, string label)
    {
        // 复用项目实际字体及普通 uGUI 层级。
        var text = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        text.transform.SetParent(parent, false);
        if (font) text.font = font;
        text.text = label;
        text.fontSize = 30;
        text.color = new Color32(199, 227, 241, 255);
        text.raycastTarget = false;
        return text;
    }

    /// <summary>读取当前编辑树同步出的真实数据图元。</summary>
    /// <param name="source">刚刚刷新过的编辑树。</param>
    /// <returns>这张图表中可独立设置外观的对象数。</returns>
    private static int VerifyEditable(ChartAuthoring source)
    {
        // 为无法生成图元的场景报告确切的页面。
        var error = ChartAuthoringPreview.GetError(source);
        if (!string.IsNullOrEmpty(error)) throw new InvalidOperationException($"{source.Chart.name} / {error}");
        int count = source.GetComponentsInChildren<ChartElementAuthoring>(true).Length;
        if (count == 0) throw new InvalidOperationException($"{source.Chart.name} 缺少可编辑图元，尺寸 {((RectTransform)source.Chart.transform).rect}。");
        return count;
    }

    /// <summary>读取已导入样例自己绑定的字体资源。</summary>
    /// <param name="component">实际拥有样例字体的组件。</param>
    /// <param name="field">保存字体的序列化字段。</param>
    /// <returns>样例可直接使用的字体。</returns>
    private static TMP_FontAsset ReadFont(Component component, string field)
    {
        // 字体继续放在样例目录中并由场景直接引用。
        return new SerializedObject(component).FindProperty(field).objectReferenceValue as TMP_FontAsset;
    }

    /// <summary>写入已存在的场景组件这一轮生成的资源引用。</summary>
    /// <param name="component">需要绑定相应图表资源的样例组件。</param>
    /// <param name="field">需要写入的序列化字段。</param>
    /// <param name="value">场景内的组件或生成的配置。</param>
    private static void Bind(Component component, string field, UnityEngine.Object value)
    {
        // 保留已有场景对象和预制体引用，只写指定字段。
        var serialized = new SerializedObject(component);
        serialized.FindProperty(field).objectReferenceValue = value;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    /// <summary>在刚打开的单个样例场景中查找代表组件。</summary>
    /// <typeparam name="T">场景持有的目标样例组件。</typeparam>
    /// <returns>打开的样例里的实际组件。</returns>
    private static T Find<T>() where T : Component
    {
        // 同时兼容样例处于激活或临时关闭的状态。
        foreach (var root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
        {
            // 场景独立导入后只有一份正式样例组件。
            var item = root.GetComponentInChildren<T>(true);
            if (item) return item;
        }
        throw new InvalidOperationException(typeof(T).Name);
    }
}

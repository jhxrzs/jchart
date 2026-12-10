using System;
using System.Collections.Generic;
using JH;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>演示双纵轴、业务结构体、分组柱和稳定记录拾取。</summary>
public sealed class CompositeChartSample : MonoBehaviour
{
    /// <summary>卡片主背景。</summary>
    private static readonly Color32 Card = new Color32(19, 31, 45, 255);

    /// <summary>显示强调标题的文字颜色。</summary>
    private static readonly Color32 Text = new Color32(230, 239, 249, 255);

    /// <summary>正文与辅助提示色。</summary>
    private static readonly Color32 Muted = new Color32(158, 178, 199, 255);

    /// <summary>实际温度系列的颜色。</summary>
    private static readonly Color32 Temperature = new Color32(86, 221, 210, 255);

    /// <summary>流量系列的颜色。</summary>
    private static readonly Color32 Traffic = new Color32(250, 185, 106, 255);

    /// <summary>当天设定量柱形的颜色。</summary>
    private static readonly Color32 Plan = new Color32(99, 123, 232, 255);

    /// <summary>标题、图例和运行时刻度使用的示例中文字体。</summary>
    [SerializeField] private TMP_FontAsset sampleFont;

    /// <summary>从保存的编辑树编译得到的三个初始系列。</summary>
    [SerializeField] private ChartDefinition authoredDefinition;

    /// <summary>用于设置绘图区标签字体的复用列表。</summary>
    private readonly List<TMP_Text> _plotLabels = new List<TMP_Text>();

    /// <summary>样例管理的复合绘图区。</summary>
    private PlotChart _chart;

    /// <summary>用于展示当前图形命中的底部文本。</summary>
    private TextMeshProUGUI _details;

    /// <summary>当前详情文本中的命中标识。</summary>
    private string _lastSeries;

    /// <summary>当前详情文本中的源记录位置。</summary>
    private int _lastIndex = -1;

    /// <summary>创建带运行时交互的独立示例场景。</summary>
    private void Awake()
    {
        // 独立场景需要有效的渲染相机，为 Overlay Canvas 提供画面提交。
        var scene = new GameObject("Sample camera", typeof(Camera));
        scene.transform.SetParent(transform, false);
        var camera = scene.GetComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color32(11, 19, 29, 255);
        camera.cullingMask = 0;

        // 创建独立 Overlay Canvas，样例随不同窗口尺寸缩放。
        var surface = new GameObject("Composite Canvas", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster));
        surface.transform.SetParent(transform, false);
        var canvas = surface.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = surface.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1440f, 900f);

        // 确保场景内的图例按钮收到标准 Unity 输入。
#if UNITY_2022_2_OR_NEWER
        var eventSystem = FindAnyObjectByType<EventSystem>();
#else
        var eventSystem = FindObjectOfType<EventSystem>();
#endif
        if (!eventSystem)
        {
            // 新建事件系统时给输入组件装入默认 UI 动作。
            var events = new GameObject("Chart events", typeof(EventSystem), typeof(InputSystemUIInputModule));
            events.transform.SetParent(transform, false);
            events.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
        }

        // 在背景卡片上放置标题、共享绘图区与底部详情。
        var screen = Box("Background", surface.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        Fill(screen, new Color32(11, 19, 29, 255));
        var card = Box("Dataset card", screen, new Vector2(0.055f, 0.08f), new Vector2(0.945f, 0.92f),
            Vector2.zero, Vector2.zero);
        Fill(card, Card);
        var title = Box("Title", card, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(32f, -62f), new Vector2(-32f, -18f));
        Label(title, "站点客流", 30f, Text);
        var subtitle = Box("Subtitle", card, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(34f, -88f), new Vector2(-34f, -57f));
        Label(subtitle, "气温、到站人数与计划运力", 15f, Muted);

        // 每个图例按钮只控制自己对应的系列。
        var tool = Box("Legend", card, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(34f, -135f), new Vector2(-34f, -98f));
        var plotHost = Box("Shared plot", card, Vector2.zero, Vector2.one, new Vector2(24f, 55f),
            new Vector2(-24f, -140f));
        _chart = plotHost.gameObject.AddComponent<PlotChart>();
        _chart.LabelFont = sampleFont;
        var detail = Box("Details", card, Vector2.zero, Vector2.right, new Vector2(34f, 10f),
            new Vector2(-34f, 47f));
        _details = Label(detail, "将鼠标移到曲线或柱形上查看记录。", 15f, Muted);
        BindData(tool);
    }

    /// <summary>注册绘图区的中文标签显示处理。</summary>
    private void OnEnable()
    {
        // 在 Canvas 构建前处理本帧创建的坐标轴刻度。
        Canvas.preWillRenderCanvases += ApplyPlotLabels;
    }

    /// <summary>停止处理组合图的中文标签。</summary>
    private void OnDisable()
    {
        // 解除注册，避免离开示例后继续访问旧绘图区。
        Canvas.preWillRenderCanvases -= ApplyPlotLabels;
    }

    /// <summary>为图表生成的坐标轴标签设置中文字体。</summary>
    private void ApplyPlotLabels()
    {
        // 将字体限定在当前绘图区，复用列表收集各个轴的标签。
        if (!_chart || !sampleFont) return;
        _chart.GetComponentsInChildren(false, _plotLabels);

        // 首次创建的标签由图表提供，这里补上示例字体。
        foreach (var label in _plotLabels)
            if (label.font != sampleFont) label.font = sampleFont;
    }

    /// <summary>准备三种业务来源，并绑定到同一个绘图区。</summary>
    /// <param name="toolbar">用于系列开关的父节点。</param>
    private void BindData(RectTransform toolbar)
    {
        // 实际场景直接读取自己编译得到的配置。
        if (authoredDefinition) _chart.ApplyDefinition(authoredDefinition);
        else
        {
            // 通过代码创建的样例同样使用类型化定义安装。
            var axes = new List<ChartAxisDefinition>();
            var series = new List<ChartSeriesDefinition>();
            CreateAuthoringData(axes.Add, series.Add);
            var definition = ScriptableObject.CreateInstance<ChartDefinition>();
            definition.SetContents(axes.ToArray(), series.ToArray());
            _chart.ApplyDefinition(definition);
            Destroy(definition);
        }

        // 每个按钮操作自己的系列，轴范围按可见数据重新计算。
        AddToggle(toolbar, _chart.GetSeries("temperature"), Temperature, 0f);
        AddToggle(toolbar, _chart.GetSeries("arrivals"), Traffic, 158f);
        AddToggle(toolbar, _chart.GetSeries("capacity"), Plan, 316f);
    }

    /// <summary>将双轴、多系列组合图的初始数据交给搭图工具。</summary>
    /// <param name="addAxis">接收每根横纵轴的操作。</param>
    /// <param name="addSeries">按绘制顺序接收三组数据的操作。</param>
    public static void CreateAuthoringData(Action<ChartAxisDefinition> addAxis, Action<ChartSeriesDefinition> addSeries)
    {
        // 三个系列共享星期类目，两个纵轴分别表示温度和客流。
        var days = new[]
        {
            new ChartCategoryDefinition("mon", "周一"), new ChartCategoryDefinition("tue", "周二"),
            new ChartCategoryDefinition("wed", "周三"), new ChartCategoryDefinition("thu", "周四"),
            new ChartCategoryDefinition("fri", "周五"), new ChartCategoryDefinition("sat", "周六"),
            new ChartCategoryDefinition("sun", "周日")
        };
        addAxis(new ChartAxisDefinition("day", ChartAxisSide.Bottom, tickCount: 7, categories: days));
        addAxis(new ChartAxisDefinition("temp", ChartAxisSide.Left, numberFormat: "0.#'℃'"));
        addAxis(new ChartAxisDefinition("count", ChartAxisSide.Right, numberFormat: "0' 人'"));

        // 柱形先加入，后面的两个折线系列覆盖在柱形上。
        var capacity = new BarSeriesDefinition();
        capacity.SetIdentity("capacity", "计划运力");
        capacity.SetLayout("day", "count", widthRatio: 0.52f);
        capacity.SetRecords(Plan, new[]
        {
            new ChartBarRecord(301, "mon", 820), new ChartBarRecord(302, "tue", 920),
            new ChartBarRecord(303, "wed", 850), new ChartBarRecord(304, "thu", 1000),
            new ChartBarRecord(305, "fri", 1120), new ChartBarRecord(306, "sat", 1250),
            new ChartBarRecord(307, "sun", 1080)
        });
        addSeries(capacity);

        // 温度系列保留一次真实的缺测记录和两个独立可见的路径。
        var temperature = new LineSeriesDefinition { HorizontalAxis = "day", VerticalAxis = "temp",
            Color = Temperature, Width = 3f };
        temperature.SetIdentity("temperature", "气温");
        temperature.AddPoints(new[]
        {
            new LineRecord(101, new Vector2(0, 17.2f)), new LineRecord(102, new Vector2(1, 20.4f)),
            new LineRecord(103, new Vector2(2, 21.6f)), new LineRecord(104, new Vector2(3, 0f), true),
            new LineRecord(105, new Vector2(4, 25.1f)), new LineRecord(106, new Vector2(5, 23.4f)),
            new LineRecord(107, new Vector2(6, 20.3f))
        });
        addSeries(temperature);

        // 到站人数从同一星期类目读取，使用人数纵轴。
        var arrivals = new LineSeriesDefinition { HorizontalAxis = "day", VerticalAxis = "count",
            Color = Traffic, Width = 3f };
        arrivals.SetIdentity("arrivals", "到站人数");
        arrivals.AddPoints(new[]
        {
            new LineRecord(201, new Vector2(0, 610)), new LineRecord(202, new Vector2(1, 785)),
            new LineRecord(203, new Vector2(2, 720)), new LineRecord(204, new Vector2(3, 850)),
            new LineRecord(205, new Vector2(4, 1005)), new LineRecord(206, new Vector2(5, 1160)),
            new LineRecord(207, new Vector2(6, 905))
        });
        addSeries(arrivals);
    }

    /// <summary>更新鼠标对应的业务记录说明。</summary>
    private void Update()
    {
        // 样例为覆盖 Canvas，使用无相机的屏幕命中转换。
        if (!_chart || Mouse.current == null) return;
        if (_chart.TryHitScreen(Mouse.current.position.ReadValue(), null, 12f, out var hit))
        {
            // 光标仍指向同一记录时复用已有文本。
            if (_lastSeries == hit.SeriesId && _lastIndex == hit.DataIndex) return;
            _lastSeries = hit.SeriesId;
            _lastIndex = hit.DataIndex;
            var series = _chart.GetSeries(hit.SeriesId);
            string identity = hit.RecordId.HasValue ? $"   ·   记录 {hit.RecordId.Value}" : string.Empty;
            _details.text = $"{series.Name}   ·   {hit.Value.y:0.##}{identity}";
            return;
        }

        // 离开可见图形后恢复输入提示。
        if (_lastSeries == null) return;
        _lastSeries = null;
        _lastIndex = -1;
        _details.text = "将鼠标移到曲线或柱形上查看记录。";
    }

    /// <summary>在工具区创建控制一个系列的图例按钮。</summary>
    /// <param name="parent">图例父节点。</param>
    /// <param name="series">由按钮直接控制的系列。</param>
    /// <param name="color">当前系列的原始颜色。</param>
    /// <param name="left">按钮距离工具区左边缘的距离。</param>
    private void AddToggle(RectTransform parent, ChartSeries series, Color32 color, float left)
    {
        // 用户移除某个示例系列时也可以正常使用剩余图例。
        if (series == null) return;

        // 使用固定尺寸的左对齐按钮，保证焦点与浅色文字的对比。
        var rect = Box(series.Name, parent, Vector2.zero, Vector2.up, new Vector2(left, 0f),
            new Vector2(left + 146f, 0f));
        var image = Fill(rect, new Color32(37, 56, 74, 255));
        image.raycastTarget = true;
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        var colors = button.colors;
        colors.highlightedColor = new Color32(57, 85, 104, 255);
        colors.pressedColor = new Color32(45, 66, 84, 255);
        colors.selectedColor = new Color32(57, 85, 104, 255);
        button.colors = colors;

        // 显示系列色块，并按显隐状态改变按钮文字。
        var marker = Box("Series color", rect, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
            new Vector2(10f, -5f), new Vector2(20f, 5f));
        var markerImage = Fill(marker, color);
        var textRect = Box("Legend label", rect, Vector2.zero, Vector2.one, new Vector2(27f, 0f),
            new Vector2(-4f, 0f));
        var label = Label(textRect, series.Name, 13f, Text);
        button.onClick.AddListener(() =>
        {
            // 图例改变实际系列的可见性，而非直接隐藏某块网格。
            series.Visible = !series.Visible;
            markerImage.color = series.Visible ? color : new Color32(85, 101, 118, 255);
            label.color = series.Visible ? Text : Muted;
        });
    }

    /// <summary>按锚点和局部边距创建一个 UI 节点。</summary>
    /// <param name="name">场景中的可读名称。</param>
    /// <param name="parent">节点父级。</param>
    /// <param name="anchorMin">最小锚点。</param>
    /// <param name="anchorMax">最大锚点。</param>
    /// <param name="offsetMin">最小布局偏移。</param>
    /// <param name="offsetMax">最大布局偏移。</param>
    /// <returns>配置完毕的 UI 矩形。</returns>
    private static RectTransform Box(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax,
        Vector2 offsetMin, Vector2 offsetMax)
    {
        // 所有样例节点沿 Canvas 使用独立的锚点和边距。
        var host = new GameObject(name, typeof(RectTransform));
        var rect = (RectTransform)host.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = offsetMin;
        rect.offsetMax = offsetMax;
        return rect;
    }

    /// <summary>为节点添加纯色 UI 背景。</summary>
    /// <param name="rect">要填色的布局。</param>
    /// <param name="color">填充颜色。</param>
    /// <returns>可由按钮和画布继续配置的 Image。</returns>
    private static Image Fill(RectTransform rect, Color32 color)
    {
        // 普通背景留给前方的图例处理指针。
        var image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    /// <summary>为节点添加样例标签。</summary>
    /// <param name="rect">文字所在的矩形。</param>
    /// <param name="content">标签内容。</param>
    /// <param name="size">字体尺寸。</param>
    /// <param name="color">文字颜色。</param>
    /// <returns>可随交互更新的 TMP 标签。</returns>
    private TextMeshProUGUI Label(RectTransform rect, string content, float size, Color32 color)
    {
        // 样例沿用 Unity Package Manager 验证工程中的 TMP Essential 资源。
        var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
        if (sampleFont) label.font = sampleFont;
        label.text = content;
        label.fontSize = size;
        label.color = color;
        label.alignment = TextAlignmentOptions.MidlineLeft;
        label.raycastTarget = false;
        return label;
    }
}

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using JH;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>在同一场景切换各个图种的实际绘制与拾取示例。</summary>
public sealed class ChartGallerySample : MonoBehaviour
{
    /// <summary>画廊窗口底色。</summary>
    private static readonly Color32 Background = new Color32(13, 19, 29, 255);

    /// <summary>主展示卡片使用的颜色。</summary>
    private static readonly Color32 Panel = new Color32(21, 32, 47, 255);

    /// <summary>标题与选中项文字。</summary>
    private static readonly Color32 Foreground = new Color32(230, 240, 249, 255);

    /// <summary>帮助和详情文字。</summary>
    private static readonly Color32 Muted = new Color32(159, 182, 205, 255);

    /// <summary>从不变日期格式读取的英文月份缩写。</summary>
    private static readonly string[] MonthAbbreviations = CultureInfo.InvariantCulture.DateTimeFormat.AbbreviatedMonthNames;

    /// <summary>从不变日期格式读取的英文星期缩写。</summary>
    private static readonly string[] WeekdayAbbreviations = CultureInfo.InvariantCulture.DateTimeFormat.AbbreviatedDayNames;

    /// <summary>与不变日期格式的星期顺序对应的中文标签。</summary>
    private static readonly string[] WeekdayLabels = { "周日", "周一", "周二", "周三", "周四", "周五", "周六" };

    /// <summary>画廊和运行时图层使用的示例中文字体。</summary>
    [SerializeField] private TMP_FontAsset sampleFont;

    /// <summary>各页面从真实编辑对象编译得到的配置。</summary>
    [SerializeField] private GalleryPageDefinition[] pageDefinitions = Array.Empty<GalleryPageDefinition>();

    /// <summary>用于设置当前绘图区标签字体的复用列表。</summary>
    private readonly List<TMP_Text> _plotLabels = new List<TMP_Text>();

    /// <summary>图种页及其显示顺序。</summary>
    private readonly List<GalleryPage> _pages = new List<GalleryPage>();

    /// <summary>各页按钮的背景，用于选中态更新。</summary>
    private readonly List<Image> _buttons = new List<Image>();

    /// <summary>当前图种的布局区域。</summary>
    private RectTransform _plotHost;

    /// <summary>当前图种的标题标签。</summary>
    private TextMeshProUGUI _title;

    /// <summary>当前图种的单位或操作说明。</summary>
    private TextMeshProUGUI _description;

    /// <summary>图表拾取显示区。</summary>
    private TextMeshProUGUI _details;

    /// <summary>当前显示并接收交互的绘图区。</summary>
    private PlotChart _plot;

    /// <summary>当前页面在列表中的位置。</summary>
    private int _current = -1;

    /// <summary>上一次填入详情行的命中记录。</summary>
    private ChartHit? _lastHit;

    /// <summary>当前已显示页面的固定身份。</summary>
    public string ActivePage => _current < 0 ? null : _pages[_current].Id;

    /// <summary>当前可打开的图种页数量。</summary>
    public int PageCount => _pages.Count;

    /// <summary>初始化独立场景与所有已注册的示例页。</summary>
    private void Awake()
    {
        // 设置独立的相机、Canvas 和事件系统。
        CreateDisplay();

        // 图种文件分别登记页面和数据搭建方法。
        RegisterPages();
        BuildNavigation();

        // 首先显示一个有明确几何与交互的样例。
        if (_pages.Count != 0) Select(_pages[0].Id);
    }

    /// <summary>登记画廊可打开的页面及其初始数据。</summary>
    private void RegisterPages()
    {
        // 同一页面列表供编辑器初始化和 Player 导航使用。
        if (_pages.Count != 0) return;
        RegisterBasicPages();
        RegisterRadialAndScatterPages();
        RegisterCartesianDetailPages();
        RegisterDimensionPages();
        RegisterCoordinatePages();
        RegisterIndicatorPages();
        RegisterTopologyPages();
        RegisterSpatialPages();
    }

#if UNITY_EDITOR
    /// <summary>将每页的起始配置提供给编辑器的样例搭建工具。</summary>
    /// <param name="visit">接收页面身份、标题和起始数据的操作。</param>
    public void VisitAuthoringPages(Action<string, string, GalleryChartRecipe> visit)
    {
        // 从当前样例的公开导航取得相同的顺序和记录。
        RegisterPages();
        foreach (var page in _pages)
            visit(page.Id, page.Name, CreateRecipe(page));
    }
#endif

    /// <summary>为指定页面准备相应的起始配置。</summary>
    /// <param name="page">用于显示的页面资料。</param>
    /// <returns>已经写入该页面轴、系列和数据的配置。</returns>
    private static GalleryChartRecipe CreateRecipe(GalleryPage page)
    {
        // 这个入口同时用于首次创建实际可编辑的示例。
        var recipe = new GalleryChartRecipe();
        page.Build(recipe);
        return recipe;
    }

    /// <summary>把已编译的页面配置安装到当前绘图区。</summary>
    /// <param name="page">准备显示的画廊页面。</param>
    private void ApplyPage(GalleryPage page)
    {
        // 首先使用随场景保存的编辑产物，改动会体现在下一次打开页面时。
        foreach (var entry in pageDefinitions)
        {
            // 页面导航始终通过固定 ID 匹配对应配置。
            if (entry.Id != page.Id || !entry.Definition) continue;
            _plot.ApplyDefinition(entry.Definition);
            return;
        }

        // 通过样例脚本独立创建画廊时，用同一配置入口建立初始图形。
        var definition = CreateRecipe(page).CreateDefinition();
        try
        {
            // 安装后系列拥有自己的配置结果和运行数据。
            _plot.ApplyDefinition(definition);
        }
        finally
        {
            // 只有随场景保存的配置是持久化资产。
            Destroy(definition);
        }
    }

    /// <summary>注册绘图区的中文标签显示处理。</summary>
    private void OnEnable()
    {
        // 在 Canvas 构建前处理本帧创建的图表标签。
        Canvas.preWillRenderCanvases += ApplyPlotLabels;
    }

    /// <summary>停止处理画廊的中文标签。</summary>
    private void OnDisable()
    {
        // 解除注册，避免关闭画廊后继续访问图表。
        Canvas.preWillRenderCanvases -= ApplyPlotLabels;
    }

    /// <summary>为当前图表的刻度和数据标签使用示例字体。</summary>
    private void ApplyPlotLabels()
    {
        // 标签可能随切页或刷新产生，范围始终限定在当前绘图区。
        if (!_plot || !sampleFont) return;
        _plot.GetComponentsInChildren(false, _plotLabels);
        string page = ActivePage;
        bool hasDateTicks = page == "calendar" || page == "gantt";

        // 复用当前字体，按需翻译日期图种生成的星期和月份文字。
        foreach (var label in _plotLabels)
        {
            // 让图表动态生成的标签直接使用示例字体。
            if (label.font != sampleFont) label.font = sampleFont;

            // 历史标签可能已经处理过，只替换需要转换的日期文本。
            if (!hasDateTicks) continue;
            string text = LocalizeDateTick(label.text);
            if (label.text != text) label.text = text;
        }
    }

    /// <summary>将日历和甘特图的英文日期标签转换成中文。</summary>
    /// <param name="text">图表生成的标签文本。</param>
    /// <returns>中文星期、月份或原有文本。</returns>
    private static string LocalizeDateTick(string text)
    {
        // 只处理英文星期、月份和带数字日期的标签。
        if (string.IsNullOrEmpty(text) || text.Length < 3 || text[0] < 'A' || text[0] > 'Z') return text;
        // 日历纵轴使用不带日期的星期缩写。
        int weekday = Array.IndexOf(WeekdayAbbreviations, text);
        if (weekday >= 0) return WeekdayLabels[weekday];

        // 甘特图需要保留英文月份后面的日数。
        bool hasDay = text.Length > 4 && text[3] == ' ';
        if (text.Length != 3 && !hasDay) return text;

        // 以月份的固定顺序解释缩写，保留甘特图已有的日数。
        for (int month = 0; month < 12; month++)
        {
            // 命中完整的月份缩写后才对文本进行转换。
            if (string.CompareOrdinal(text, 0, MonthAbbreviations[month], 0, 3) != 0) continue;
            return hasDay ? $"{month + 1}月{text.Substring(4)}日" : $"{month + 1}月";
        }

        // 其他说明或数据标签继续使用其原始文本。
        return text;
    }

    /// <summary>按稳定标识打开一个图种示例。</summary>
    /// <param name="id">图种页面标识。</param>
    /// <returns>存在该页面并已打开时返回 true。</returns>
    public bool Select(string id)
    {
        // 页面身份对自动验收和普通按钮都保持稳定。
        int index = _pages.FindIndex(candidate => candidate.Id == id);
        if (index < 0) return false;
        if (index == _current) return true;

        // 先隐藏旧图表再释放资源，避免画面中同时出现两套轴。
        if (_plot)
        {
            // 已被移除的图表不再接收悬停和动画刷新。
            _plot.gameObject.SetActive(false);
            Destroy(_plot.gameObject);
        }

        // 为当前页面创建独立图表并填入可解释的数据。
        var page = _pages[index];
        var holder = Box("Current plot", _plotHost, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        _plot = holder.gameObject.AddComponent<PlotChart>();
        _plot.LabelFont = sampleFont;
        ApplyPage(page);
        BindSpatialPage();

        // 显示与当前图种对应的标题和交互信息。
        _current = index;
        _title.text = page.Name;
        _description.text = page.Description;
        ResetDetails();
        for (int buttonIndex = 0; buttonIndex < _buttons.Count; buttonIndex++)
        {
            // 非选中页保留较低的背景强调。
            _buttons[buttonIndex].color = buttonIndex == _current
                ? new Color32(51, 96, 123, 255)
                : new Color32(32, 49, 69, 255);
        }

        // 当前页面已切换。
        return true;
    }

    /// <summary>提供测试和图例可共同使用的页面身份。</summary>
    /// <param name="index">画廊中的页面顺序。</param>
    /// <returns>对应的固定页面标识。</returns>
    public string PageIdAt(int index)
    {
        // 用列表自身的范围检查报告无效配置。
        return _pages[index].Id;
    }

    /// <summary>添加一个可以切换和测试的实际图种页面。</summary>
    /// <param name="id">稳定页面标识。</param>
    /// <param name="name">用于导航和标题的名称。</param>
    /// <param name="description">当前图的单位或可展示行为。</param>
    /// <param name="build">为绘图区配置轴、系列和样例数据的操作。</param>
    private void Register(string id, string name, string description, Action<GalleryChartRecipe> build)
    {
        // 构建时只存放配置，打开页面时才生成具体图形。
        _pages.Add(new GalleryPage(id, name, description, build));
    }

    /// <summary>显示鼠标当前命中的原始记录。</summary>
    private void Update()
    {
        // 覆盖 Canvas 不需要把指定相机传入图表拾取。
        if (!_plot || Mouse.current == null) return;
        if (HandleSpatialInput(Mouse.current)) return;
        if (_plot.TryHitScreen(Mouse.current.position.ReadValue(), null, 11f, out var hit))
        {
            // 同一原始记录也可能命中不同维度或拥有更新后的显示值。
            if (_lastHit is ChartHit previous && hit.SeriesId == previous.SeriesId && hit.Label == previous.Label &&
                hit.RecordId == previous.RecordId && hit.DepthValue.Equals(previous.DepthValue) &&
                hit.Value.Equals(previous.Value)) return;
            _lastHit = hit;
            string source = hit.Label ?? _plot.GetSeries(hit.SeriesId)?.Name ?? "当前系列";
            string record = hit.RecordId.HasValue ? $"   ·   记录 {hit.RecordId}" : string.Empty;
            string depth = hit.DepthValue.HasValue ? $" / {hit.DepthValue.Value:0.##}" : string.Empty;
            _details.text = $"{source}   ·   {hit.Value.x:0.##} / {hit.Value.y:0.##}{depth}{record}";
            return;
        }

        // 指针离开可视图形时恢复当前页的操作说明。
        if (_lastHit.HasValue) ResetDetails();
    }

    /// <summary>清理上一次选择点的详情。</summary>
    private void ResetDetails()
    {
        // 等待下一次实际命中。
        _lastHit = null;
        _details.text = "将鼠标移到图上查看原始记录。";
    }

    /// <summary>建立独立样例场景所需的画面与布局。</summary>
    private void CreateDisplay()
    {
        // 独立场景用一个背景相机进行画面提交。
        var camera = new GameObject("Gallery camera", typeof(Camera));
        camera.transform.SetParent(transform, false);
        var view = camera.GetComponent<Camera>();
        view.clearFlags = CameraClearFlags.SolidColor;
        view.backgroundColor = Background;
        view.cullingMask = 0;

        // 画廊使用原生 Unity Canvas 和分辨率缩放。
        var canvas = new GameObject("Gallery canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler),
            typeof(GraphicRaycaster));
        canvas.transform.SetParent(transform, false);
        canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvas.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1440, 900);
        scaler.matchWidthOrHeight = 0.5f;

        // 使用标准 Input System 事件接收导航点击和滚轮。
#if UNITY_2022_2_OR_NEWER
        var eventSystem = FindAnyObjectByType<EventSystem>();
#else
        var eventSystem = FindObjectOfType<EventSystem>();
#endif
        if (!eventSystem)
        {
            // 样例完整场景自带唯一的事件系统。
            var events = new GameObject("Gallery events", typeof(EventSystem), typeof(InputSystemUIInputModule));
            events.transform.SetParent(transform, false);
        }

        // 页面卡片保留常驻导航外的清晰绘图区。
        var surface = Box("Gallery backdrop", canvas.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        Fill(surface, Background);
        var card = Box("Chart card", surface, Vector2.zero, Vector2.one, new Vector2(286, 42), new Vector2(-42, -42));
        Fill(card, Panel);
        _title = Label(Box("Chart title", card, Vector2.up, Vector2.one, new Vector2(28, -59), new Vector2(-28, -14)),
            "", 31, Foreground);
        _description = Label(Box("Chart description", card, Vector2.up, Vector2.one, new Vector2(32, -85), new Vector2(-28, -57)),
            "", 15, Muted);
        _plotHost = Box("Plot host", card, Vector2.zero, Vector2.one, new Vector2(18, 54), new Vector2(-18, -100));
        _details = Label(Box("Current record", card, Vector2.zero, Vector2.right, new Vector2(32, 13), new Vector2(-28, 43)),
            "", 14, Muted);
    }

    /// <summary>创建支持滚动的图种导航列表。</summary>
    private void BuildNavigation()
    {
        // 导航位于卡片左侧，增长后沿纵向滚动。
        var surface = _plotHost.parent.parent;
        var nav = Box("Chart navigation", surface, Vector2.zero, Vector2.up, new Vector2(42, 42), new Vector2(262, -42));
        Fill(nav, Panel);
        Label(Box("Navigation title", nav, Vector2.up, Vector2.one, new Vector2(17, -63), new Vector2(-16, -16)),
            "JChart 图表画廊", 22, Foreground);
        var view = Box("Page list viewport", nav, Vector2.zero, Vector2.one, new Vector2(12, 12), new Vector2(-12, -74));
        view.gameObject.AddComponent<RectMask2D>();
        var scroll = nav.gameObject.AddComponent<ScrollRect>();
        var content = Box("Page entries", view, Vector2.up, Vector2.one, Vector2.zero, Vector2.zero);
        content.pivot = new Vector2(0.5f, 1f);
        content.sizeDelta = new Vector2(0f, _pages.Count * 46f);
        scroll.content = content;
        scroll.viewport = view;
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;

        // 将稳定页面身份绑定到对应按钮。
        for (int index = 0; index < _pages.Count; index++)
        {
            // 每个图种拥有便于键盘访问的原生 Unity 按钮。
            var page = _pages[index];
            var rect = Box(page.Name, content, Vector2.up, Vector2.one,
                new Vector2(0, -index * 46 - 39), new Vector2(0, -index * 46));
            var image = Fill(rect, new Color32(32, 49, 69, 255));
            image.raycastTarget = true;
            _buttons.Add(image);
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.selectedColor = new Color32(235, 248, 255, 255);
            colors.highlightedColor = new Color32(217, 234, 247, 255);
            colors.pressedColor = new Color32(168, 191, 208, 255);
            button.colors = colors;
            button.onClick.AddListener(() => Select(page.Id));
            Label(Box("Entry label", rect, Vector2.zero, Vector2.one, new Vector2(13, 0), new Vector2(-12, 0)),
                page.Name, 14, Foreground);
        }
    }

    /// <summary>为示例创建一个由锚点定位的矩形。</summary>
    /// <param name="name">层级名称。</param>
    /// <param name="parent">父节点。</param>
    /// <param name="anchorMin">最小锚点。</param>
    /// <param name="anchorMax">最大锚点。</param>
    /// <param name="offsetMin">锚点最小偏移。</param>
    /// <param name="offsetMax">锚点最大偏移。</param>
    /// <returns>配置完成的布局矩形。</returns>
    private static RectTransform Box(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax,
        Vector2 offsetMin, Vector2 offsetMax)
    {
        // 所有画廊部件使用 Canvas 局部尺寸完成布局。
        var child = new GameObject(name, typeof(RectTransform));
        var rect = (RectTransform)child.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = offsetMin;
        rect.offsetMax = offsetMax;
        return rect;
    }

    /// <summary>设置矩形背景并保留按钮配置入口。</summary>
    /// <param name="rect">需要着色的部件。</param>
    /// <param name="color">实际背景颜色。</param>
    /// <returns>新建的 UI 图形。</returns>
    private static Image Fill(RectTransform rect, Color32 color)
    {
        // 装饰背景不遮挡鼠标事件。
        var image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    /// <summary>创建一种画廊文字样式。</summary>
    /// <param name="rect">文字占用的矩形。</param>
    /// <param name="content">要显示的文字。</param>
    /// <param name="size">字体大小。</param>
    /// <param name="color">文字颜色。</param>
    /// <returns>可在图种切换或命中查询时更新的文字。</returns>
    private TextMeshProUGUI Label(RectTransform rect, string content, float size, Color32 color)
    {
        // 文字依赖项目导入的 TMP Essential 资源。
        var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
        if (sampleFont) label.font = sampleFont;
        label.text = content;
        label.fontSize = size;
        label.color = color;
        label.alignment = TextAlignmentOptions.MidlineLeft;
        label.raycastTarget = false;
        return label;
    }

    /// <summary>导航和自动验收共用的一页图形配置。</summary>
    private sealed class GalleryPage
    {
        /// <summary>用于选择此页面的固定 ID。</summary>
        internal readonly string Id;

        /// <summary>显示给用户的图种名称。</summary>
        internal readonly string Name;

        /// <summary>数据含义或可观察的行为。</summary>
        internal readonly string Description;

        /// <summary>当前绘图区的示例数据工厂。</summary>
        internal readonly Action<GalleryChartRecipe> Build;

        /// <summary>创建一页能独立绘制的配置。</summary>
        /// <param name="id">页面的固定 ID。</param>
        /// <param name="name">导航标题。</param>
        /// <param name="description">数据使用说明。</param>
        /// <param name="build">为当前页面添加坐标轴和系列的回调。</param>
        internal GalleryPage(string id, string name, string description, Action<GalleryChartRecipe> build)
        {
            // 始终通过同一配置组合当页图表与数据。
            Id = id;
            Name = name;
            Description = description;
            Build = build;
        }
    }

    #region 基础折线和柱图

    /// <summary>登记真实阶梯、平滑面积与基础组合柱示例。</summary>
    private void RegisterBasicPages()
    {
        // 同一条业务信号可以采用不同插值和面积方式。
        Register("line-basic", "折线图", "传感器读数中的缺测位置显示为断点", chart => BuildLinePage(chart, ChartLineInterpolation.Straight));
        Register("line-step", "阶梯折线图", "每次读数保持到下一次采样",
            chart => BuildLinePage(chart, ChartLineInterpolation.StepAfter));
        Register("line-area", "平滑面积图", "用单调插值连接读数，面积填充至零线",
            chart => BuildLinePage(chart, ChartLineInterpolation.Smooth));

        // 与原独立柱图样例使用相同的共享轴和柱槽概念。
        Register("bar-basic", "正负柱状图", "按类目对比两组数据，共用同一条零线", BuildBarPage);
    }

    /// <summary>用指定连接方式解释同一段信号记录。</summary>
    /// <param name="chart">当前画廊绘图区。</param>
    /// <param name="interpolation">相邻记录之间的路径样式。</param>
    private static void BuildLinePage(GalleryChartRecipe chart, ChartLineInterpolation interpolation)
    {
        // 固定范围使不同的连接方式可以直接比较。
        chart.AddAxis(new ChartAxis("time", ChartAxisSide.Bottom) { FixedRange = new Vector2(0, 22), TickCount = 6 });
        chart.AddAxis(new ChartAxis("height", ChartAxisSide.Left) { FixedRange = new Vector2(-4, 8), TickCount = 7 });
        var series = chart.AddSeries(new LineSeriesDefinition()
        {
            HorizontalAxis = "time", VerticalAxis = "height", Color = new Color32(113, 231, 214, 255),
            Width = 3.5f, Interpolation = interpolation, ShowArea = interpolation == ChartLineInterpolation.Smooth
        }, "signal", "传感器读数");

        // 中间无效读数让三种样式都保留相同的真实缺失区。
        series.AddPoints(new[]
        {
            new Vector2(1, 1), new Vector2(3, 5.2f), new Vector2(5, 3), new Vector2(7.5f, 6.1f),
            new Vector2(9, 2.8f), new Vector2(10, float.NaN), new Vector2(12, -1.8f),
            new Vector2(14, -2.9f), new Vector2(16, 3.2f), new Vector2(18, 5.1f), new Vector2(21, 2.7f)
        }.Select(point => new LineRecord(2900 + (long)point.x, point)));
    }

    /// <summary>显示两个业务系列在同类槽位上的正负占用。</summary>
    /// <param name="chart">当前画廊绘图区。</param>
    private static void BuildBarPage(GalleryChartRecipe chart)
    {
        // 类目标识按照实际展示顺序配置，并由两条系列共享。
        var categories = new ChartAxis("port", ChartAxisSide.Bottom);
        categories.SetCategories(new[] { new ChartCategory("east", "东区"), new ChartCategory("west", "西区"),
            new ChartCategory("north", "北区"), new ChartCategory("dock", "码头") });
        chart.AddAxis(categories);
        chart.AddAxis(new ChartAxis("count", ChartAxisSide.Left) { FixedRange = new Vector2(-16, 32), TickCount = 7 });
        var actual = chart.AddSeries(new BarSeriesDefinition(), "logged", "实际");
        var forecast = chart.AddSeries(new BarSeriesDefinition(), "planned", "计划");
        actual.SetLayout("port", "count");
        forecast.SetLayout("port", "count");

        // 数值正负保留各自方向，每一根柱仍能查到原业务记录。
        actual.SetRecords(new Color32(105, 210, 205, 245), new[] { new ChartBarRecord(2941, "east", 25), new ChartBarRecord(2942, "west", -9),
            new ChartBarRecord(2943, "north", 19), new ChartBarRecord(2944, "dock", 14) });
        forecast.SetRecords(new Color32(144, 168, 245, 245), new[] { new ChartBarRecord(2951, "east", 28), new ChartBarRecord(2952, "west", -5),
            new ChartBarRecord(2953, "north", 11), new ChartBarRecord(2954, "dock", 21) });
    }

    #endregion

    #region 饼图、圆环和散点图

    /// <summary>登记径向与点标记图种的独立页面。</summary>
    private void RegisterRadialAndScatterPages()
    {
        // 同一数据可以通过不同的比例或半径规则表达。
        Register("pie", "饼图", "按配送方式查看占比", chart => BuildPie(chart, PieLayout.Proportional, 0f));
        Register("donut", "环形图", "在中心留空的环形图中查看配送占比", chart => BuildPie(chart, PieLayout.Proportional, 0.58f));
        Register("rose", "玫瑰图", "各扇区角度相等，面积随订单量变化", chart => BuildPie(chart, PieLayout.RoseArea, 0.17f));
        Register("rings", "进度环", "对比各项工作相对于共同目标的完成率", BuildRings);

        // 显示固定标记、数据控制的大小与可选光环。
        Register("scatter", "散点图", "观察响应耗时（毫秒）随负载指标的变化", chart => BuildScatter(chart, false, false));
        Register("bubble", "气泡图", "气泡越大，事件量越高", chart => BuildScatter(chart, true, false));
        Register("pulse", "涟漪散点图", "涟漪动画突出数据点，拾取范围保持固定", chart => BuildScatter(chart, true, true));
    }

    /// <summary>绘制实心、空心或玫瑰扇区。</summary>
    /// <param name="chart">当前画廊绘图区。</param>
    /// <param name="layout">角度与半径的计算方式。</param>
    /// <param name="hole">中心留空比例。</param>
    private static void BuildPie(GalleryChartRecipe chart, PieLayout layout, float hole)
    {
        // 扇区使用同源记录，切换只改变几何映射方式。
        var series = chart.AddSeries(new PieSeriesDefinition { Mode = layout, InnerRadiusRatio = hole, GapAngle = 2.2f }, "shipping", "配送方式");
        series.AddPoints(new[]
        {
            new ChartValue("自行车", 34, 101),
            new ChartValue("铁路", 28, 102),
            new ChartValue("电动货车", 19, 103),
            new ChartValue("自提点", 11, 104),
            new ChartValue("水路", 8, 105)
        });
    }

    /// <summary>展示三个具有同一参考上限的独立圆环。</summary>
    /// <param name="chart">当前画廊绘图区。</param>
    private static void BuildRings(GalleryChartRecipe chart)
    {
        // 各条圆环画出自己的进度，背景保留尚未完成的量。
        var series = chart.AddSeries(new RingSeriesDefinition { Maximum = 100f, HoleRatio = 0.34f }, "targets", "完成进度");
        series.AddPoints(new[]
        {
            new ChartValue("构建完成", 82, 201),
            new ChartValue("检查通过", 65, 202),
            new ChartValue("资源发布", 43, 203)
        });
    }

    /// <summary>建立带不同大小和强调方式的散点示例。</summary>
    /// <param name="chart">当前画廊绘图区。</param>
    /// <param name="bubble">是否按点数据改变大小。</param>
    /// <param name="pulse">是否启用扩散光环。</param>
    private static void BuildScatter(GalleryChartRecipe chart, bool bubble, bool pulse)
    {
        // 有限值轴保留适量边距，让大标记仍能完全看见。
        chart.AddAxis(new ChartAxis("load", ChartAxisSide.Bottom) { FixedRange = new Vector2(0, 100) });
        chart.AddAxis(new ChartAxis("response", ChartAxisSide.Left)
        {
            FixedRange = new Vector2(0, 60)
        }, "0' 毫秒'");
        var series = chart.AddSeries(new ScatterSeriesDefinition()
        {
            HorizontalAxis = "load", VerticalAxis = "response",
            Marker = bubble ? ScatterMarker.Circle : ScatterMarker.Diamond,
            MarkerRadius = 6f, PulsePeriod = pulse ? 2.1f : 0f
        }, "nodes", "样本点群");

        // 业务点的显示大小、名称和原始标识彼此独立。
        for (int index = 0; index < 18; index++)
        {
            // 使用确定性数据展示方向趋势和局部分布。
            float x = 11f + index * 4.25f;
            float y = 10f + x * 0.38f + Mathf.Sin(index * 1.2f) * 7f;
            float radius = bubble ? 5f + 5f * (index % 4) : 0f;
            Color32 color = index % 3 == 0 ? new Color32(249, 174, 99, 224) : new Color32(87, 213, 208, 217);
            series.AddPoint(new ScatterValue(new Vector2(x, y), radius, $"节点 {index + 1:00}", 500 + index, color));
        }
    }

    #endregion

    #region K 线、成交量和热力图

    /// <summary>登记开高低收与热力网格的样例。</summary>
    private void RegisterCartesianDetailPages()
    {
        // 同一种金融数据可单独展示，也可与成交量共用横轴。
        Register("candlestick", "K 线图", "查看各交易日的开盘、最高、最低和收盘价",
            chart => BuildCandlestick(chart, false));
        Register("candlestick-volume", "量价组合图", "共用交易日横轴，价格与成交量各用一条纵轴",
            chart => BuildCandlestick(chart, true));
        Register("heatmap", "热力图", "按站点和星期查看响应延迟（毫秒）", BuildHeatmap);
    }

    /// <summary>生成一段确定性的日线行情及可选成交量叠加。</summary>
    /// <param name="chart">画廊绘图区。</param>
    /// <param name="showVolume">是否同时展示独立轴上的成交量。</param>
    private static void BuildCandlestick(GalleryChartRecipe chart, bool showVolume)
    {
        // 使用独立类目和价格轴保留每个交易日的稳定位置。
        const int count = 14;
        var categories = new ChartCategory[count];
        var samples = new CandlestickValue[count];
        var volume = new ChartValue[count];
        float previous = 102f;
        for (int index = 0; index < count; index++)
        {
            // 周期名称与 OHLC 的正负变化使用确定性数据。
            string day = $"第 {index + 1:00} 日";
            categories[index] = new ChartCategory(day, day);
            float next = previous + Mathf.Sin(index * 1.18f + 0.3f) * 4.3f + 0.7f;
            float high = Mathf.Max(previous, next) + 0.8f + index % 3;
            float low = Mathf.Min(previous, next) - 1.05f - index % 2;
            samples[index] = new CandlestickValue(index, previous, high, low, next, 700 + index, day);
            volume[index] = new ChartValue(day, 450 + index % 5 * 120, 800 + index);
            previous = next;
        }

        // 价格和成交量可独立缩放，轴通过稳定标识重用。
        var sessions = new ChartAxis("session", ChartAxisSide.Bottom) { TickCount = 7 };
        sessions.SetCategories(categories);
        chart.AddAxis(sessions);
        chart.AddAxis(new ChartAxis("price", ChartAxisSide.Left), "0.0");
        if (showVolume)
        {
            // 成交量为底层半透明矩形，仍有独立的实际图形与拾取。
            chart.AddAxis(new ChartAxis("volume", ChartAxisSide.Right), "0' 手'");
            var series = chart.AddSeries(new BarSeriesDefinition(), "volume", "成交量");
            series.SetLayout("session", "volume", widthRatio: 0.62f);
            series.SetRecords(new Color32(93, 129, 222, 97), volume.Select(point =>
                new ChartBarRecord(point.RecordId.GetValueOrDefault(), point.Label, point.Value)).ToArray());
        }

        // OHLC 图层在柱形之上保持明显的涨跌色。
        var prices = chart.AddSeries(new CandlestickSeriesDefinition { HorizontalAxis = "session", VerticalAxis = "price" }, "price", "交易行情");
        prices.AddPoints(samples);
    }

    /// <summary>构建按星期和站点组织的响应时间着色网格。</summary>
    /// <param name="chart">画廊的共享绘图区。</param>
    private static void BuildHeatmap(GalleryChartRecipe chart)
    {
        // 在每行每列各放一根独立的类目轴。
        var horizontal = new ChartAxis("weekday", ChartAxisSide.Bottom) { TickCount = 7 };
        horizontal.SetCategories(new[]
        {
            new ChartCategory("mon", "周一"), new ChartCategory("tue", "周二"), new ChartCategory("wed", "周三"),
            new ChartCategory("thu", "周四"), new ChartCategory("fri", "周五"), new ChartCategory("sat", "周六"),
            new ChartCategory("sun", "周日")
        });
        var vertical = new ChartAxis("station", ChartAxisSide.Left);
        vertical.SetCategories(new[]
        {
            new ChartCategory("n", "北区"), new ChartCategory("c", "中心"),
            new ChartCategory("e", "东区"), new ChartCategory("w", "西区"), new ChartCategory("s", "南区")
        });
        chart.AddAxis(horizontal);
        chart.AddAxis(vertical);
        var series = chart.AddSeries(new HeatmapSeriesDefinition()
        {
            HorizontalAxis = "weekday", VerticalAxis = "station",
            UseFixedIntensityRange = true, IntensityRange = new Vector2(20, 140)
        }, "latency", "响应延迟");

        // 使用可重复的数据形态展示各站点和时间的强度变化。
        for (int row = 0; row < vertical.Categories.Count; row++)
        {
            // 每行应用自己的背景强度差。
            for (int col = 0; col < horizontal.Categories.Count; col++)
            {
                // 可视化值、记录位置和业务标题互相独立。
                float latency = 45f + 45f * Mathf.Abs(Mathf.Sin(col * 0.63f + row * 1.21f)) + row * 7f;
                string label = $"{vertical.Categories[row].Label} / {horizontal.Categories[col].Label}";
                series.AddPoint(new HeatmapValue(new Vector2(col, row), latency, 900 + row * 7 + col, label));
            }
        }
    }

    #endregion

    #region 雷达图和平行坐标图

    /// <summary>登记闭合雷达与开放平行坐标的示例。</summary>
    private void RegisterDimensionPages()
    {
        // 同组业务记录既能比较总体轮廓，也能逐指标查看数值。
        Register("radar", "雷达图", "对比五项服务指标", BuildRadar);
        Register("parallel", "平行坐标图", "在各自的轴范围内对比成本、延迟、吞吐量和可靠性", BuildParallel);
    }

    /// <summary>在雷达轴上显示多个对象的同组指标。</summary>
    /// <param name="chart">当前画廊绘图区。</param>
    private static void BuildRadar(GalleryChartRecipe chart)
    {
        // 指标共享相同满分，但每个方向都有独立的业务名称。
        var dimensions = new[]
        {
            new ChartDimensionDefinition("可用性", new Vector2(0f, 100f)),
            new ChartDimensionDefinition("效率", new Vector2(0f, 100f)),
            new ChartDimensionDefinition("覆盖率", new Vector2(0f, 100f)),
            new ChartDimensionDefinition("响应能力", new Vector2(0f, 100f)),
            new ChartDimensionDefinition("可靠性", new Vector2(0f, 100f))
        };
        var radar = chart.AddSeries(new RadarSeriesDefinition { Dimensions = dimensions }, "profiles", "服务表现");
        radar.AddPoints(new[]
        {
            new ChartDimensionValue(new[] { 91f, 66f, 74f, 86f, 77f }, "北区方案", 1001, new Color32(95, 218, 204, 255)),
            new ChartDimensionValue(new[] { 75f, 87f, 81f, 61f, 93f }, "南区方案", 1002, new Color32(248, 171, 99, 255))
        });
    }

    /// <summary>在不同数值范围的轴上显示多维业务记录。</summary>
    /// <param name="chart">当前画廊绘图区。</param>
    private static void BuildParallel(GalleryChartRecipe chart)
    {
        // 不同单位各自归一化，路径详情保留完整原始数值。
        var dimensions = new[]
        {
            new ChartDimensionDefinition("日成本", new Vector2(0, 2400)),
            new ChartDimensionDefinition("延迟（毫秒）", new Vector2(170, 0)),
            new ChartDimensionDefinition("吞吐量", new Vector2(0, 900)),
            new ChartDimensionDefinition("可靠性", new Vector2(80, 100))
        };
        var parallel = chart.AddSeries(new ParallelSeriesDefinition { Dimensions = dimensions }, "routes", "线路方案");
        parallel.AddPoints(new[]
        {
            new ChartDimensionValue(new[] { 1150f, 54f, 810f, 96f }, "主线路", 1101, new Color32(95, 218, 204, 255)),
            new ChartDimensionValue(new[] { 1490f, 88f, 630f, 99f }, "备用线路", 1102, new Color32(250, 176, 101, 255)),
            new ChartDimensionValue(new[] { 810f, 36f, 470f, 88f }, "快速", 1103, new Color32(123, 146, 237, 255))
        });
    }

    #endregion

    #region 极坐标、单轴和日历热力图

    /// <summary>登记极坐标、单一数值轴和连续日历页面。</summary>
    private void RegisterCoordinatePages()
    {
        // 极坐标使用方向和径向值，另外两种使用各自的独立布局。
        Register("polar", "极坐标轨迹", "角度表示方位，半径表示信号强度",
            chart => BuildPolar(chart, true));
        Register("polar-scatter", "极坐标散点图", "按方位和距离展示独立的雷达观测",
            chart => BuildPolar(chart, false));
        Register("single-axis", "单轴图", "按经过的分钟数排列事件", BuildSingleAxis);
        Register("calendar", "日历热力图", "按周排列站点的每日活动量", BuildCalendar);
    }

    /// <summary>构建有方向的观测点或轨迹。</summary>
    /// <param name="chart">当前画廊的绘图区。</param>
    /// <param name="connect">是否连接同一片段的观测点。</param>
    private static void BuildPolar(GalleryChartRecipe chart, bool connect)
    {
        // 参考网与实际图点使用相同的强度上限和角度定义。
        var series = chart.AddSeries(new PolarSeriesDefinition()
        {
            UseFixedMaximum = true, Maximum = 100f, ShowLine = connect,
            Color = connect ? new Color32(106, 220, 199, 255) : new Color32(252, 184, 103, 255)
        }, "signal", "方位观测");

        // 生成不同方向上的测量，并保留便于区分的记录名称。
        for (int index = 0; index <= 20; index++)
        {
            // 使用确定性组合让极坐标形状随方向产生自然起伏。
            float angle = index * 18f;
            float strength = 61f + Mathf.Sin(index * 0.9f) * 16f + Mathf.Cos(index * 1.9f) * 7f;
            series.AddPoint(new PolarValue(angle, strength, 1200 + index, $"方位 {angle:0}°"));
        }
    }

    /// <summary>展示一串沿单根轴排列的业务事件。</summary>
    /// <param name="chart">当前画廊绘图区。</param>
    private static void BuildSingleAxis(GalleryChartRecipe chart)
    {
        // 事件轴没有第二个数值变量，原始名称由该系列提供。
        var series = chart.AddSeries(new SingleAxisSeriesDefinition { UseFixedRange = true, Range = new Vector2(0f, 120f) }, "events", "事件记录");
        series.AddPoints(new[]
        {
            new ChartValue("发运", 8f, 1301), new ChartValue("到达", 29f, 1302),
            new ChartValue("扫描", 52f, 1303), new ChartValue("转运", 77f, 1304),
            new ChartValue("结束", 106f, 1305)
        });
    }

    /// <summary>按星期和月份展示日常记录。</summary>
    /// <param name="chart">当前画廊绘图区。</param>
    private static void BuildCalendar(GalleryChartRecipe chart)
    {
        // 使用固定显示期，间歇缺测仍显示其对应日期格。
        var first = new DateTime(2026, 2, 2);
        const int days = 140;
        var series = chart.AddSeries(new CalendarHeatmapSeriesDefinition()
        {
            FirstDay = first.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), Days = days
        }, "usage", "每日活动量");
        for (int index = 0; index < days; index++)
        {
            // 周末背景和少量缺测共同展示了真实日历定位。
            if (index % 13 == 0) continue;
            float quantity = 18f + Mathf.Max(0f, Mathf.Sin(index * 0.2f)) * 23f + index % 7 * 5f;
            series.AddPoint(new CalendarHeatValue(first.AddDays(index), quantity, 1400 + index));
        }
    }

    #endregion

    #region 漏斗、仪表盘、水位、象形柱和甘特图

    /// <summary>登记各类独立业务和数值图种。</summary>
    private void RegisterIndicatorPages()
    {
        // 各页面保留独立的布局和实际业务单位。
        Register("funnel", "漏斗图", "查看运输许可在四个审核阶段的剩余数量", BuildFunnel);
        Register("gauge", "仪表盘", "以千帕显示压力，区分三段工作范围", BuildGauge);
        Register("liquid", "水位图", "用动态液面显示水箱的液位高度", BuildLiquid);
        Register("pictorial", "象形柱状图", "每个完整图标表示十箱，剩余数量用部分图标表示", BuildPictorial);
        Register("gantt", "甘特图", "查看港口投运计划中的任务和里程碑", BuildGantt);
    }

    /// <summary>显示按原顺序通过审查流程的数量。</summary>
    /// <param name="chart">样例当前的绘图区。</param>
    private static void BuildFunnel(GalleryChartRecipe chart)
    {
        // 每个阶段拥有实际独立的数据身份。
        var funnel = chart.AddSeries(new FunnelSeriesDefinition { NeckRatio = 0.58f, Gap = 6f }, "permits", "许可数量");
        funnel.AddPoints(new[]
        {
            new ChartValue("已提交", 124, 1501), new ChartValue("已审核", 91, 1502),
            new ChartValue("已批准", 64, 1503), new ChartValue("已签发", 47, 1504)
        });
    }

    /// <summary>显示当前压力在正常与警戒区域中的位置。</summary>
    /// <param name="chart">样例当前的绘图区。</param>
    private static void BuildGauge(GalleryChartRecipe chart)
    {
        // 使用同一压力单位定义阈值带和仪表指示。
        var gauge = chart.AddSeries(new GaugeSeriesDefinition { Range = new Vector2(20, 120) }, "pressure", "储罐压力");
        gauge.Bands = new[] { new GaugeBandDefinition(0.58f, new Color32(85, 192, 176, 255)),
            new GaugeBandDefinition(0.83f, new Color32(225, 176, 101, 255)), new GaugeBandDefinition(1f, new Color32(221, 113, 129, 255)) };
        gauge.AddPoint(new ChartValue("分流管 A", 84, 1601, new Color32(240, 246, 254, 255)));
    }

    /// <summary>展示封闭容器中的实时液面示意。</summary>
    /// <param name="chart">样例当前的绘图区。</param>
    private static void BuildLiquid(GalleryChartRecipe chart)
    {
        // 同一记录的高度、实际读数和波动都可独立查看。
        var liquid = chart.AddSeries(new LiquidSeriesDefinition { Amplitude = 0.1f, Period = 3.4f }, "level", "液位");
        liquid.AddPoint(new ChartValue("水箱 A（%）", 63.5f, 1701, new Color32(55, 151, 199, 255)));
    }

    /// <summary>用四种重复符号分别展示四个站点的交付箱数。</summary>
    /// <param name="chart">样例当前的绘图区。</param>
    private static void BuildPictorial(GalleryChartRecipe chart)
    {
        // 象形柱接入同一套类目、轴和普通柱槽。
        var categories = new ChartAxis("station", ChartAxisSide.Bottom);
        categories.SetCategories(new[]
        {
            new ChartCategory("east", "东区"), new ChartCategory("dock", "码头"),
            new ChartCategory("market", "市场"), new ChartCategory("hill", "山站")
        });
        chart.AddAxis(categories);
        chart.AddAxis(new ChartAxis("units", ChartAxisSide.Left) { FixedRange = new Vector2(0f, 84f) });
        var series = chart.AddSeries(new PictorialBarSeriesDefinition(), "deliveries", "交付箱数");

        // 东区使用默认的六边形，其余站点分别使用不同形状。
        series.SetLayout("station", "units", widthRatio: 0.53f);
        series.SetSymbols(PictorialSymbol.Hexagon, 10f, 0.16f, new[]
        {
            new PictorialCategoryShape("dock", PictorialSymbol.Diamond),
            new PictorialCategoryShape("market", PictorialSymbol.Block),
            new PictorialCategoryShape("hill", PictorialSymbol.Triangle)
        });

        // 四种图符使用同一数量单位，保留各站点的原始箱数。
        series.SetRecords(new Color32(109, 205, 238, 247), new[]
        {
            new ChartBarRecord(1801, "east", 77), new ChartBarRecord(1802, "dock", 53),
            new ChartBarRecord(1803, "market", 31), new ChartBarRecord(1804, "hill", 64)
        });
    }

    /// <summary>展示固定范围中重叠或前后衔接的执行任务。</summary>
    /// <param name="chart">样例当前的绘图区。</param>
    private static void BuildGantt(GalleryChartRecipe chart)
    {
        // 固定显示期独立于原始任务起止时间。
        var start = new DateTime(2026, 7, 6);
        var series = chart.AddSeries(new GanttSeriesDefinition()
        {
            Lanes = new[] { new ChartCategoryDefinition("works", "码头工程"),
                new ChartCategoryDefinition("systems", "系统工程"),
                new ChartCategoryDefinition("operations", "运营"), new ChartCategoryDefinition("release", "投运") },
            WindowStart = start.ToString("s", CultureInfo.InvariantCulture),
            WindowEnd = start.AddDays(22).ToString("s", CultureInfo.InvariantCulture)
        }, "launch", "港口投运");
        series.AddPoints(new[]
        {
            new GanttInterval("works", "设备安装", start.AddDays(-2), start.AddDays(7), 1901, new Color32(111, 190, 240, 255)),
            new GanttInterval("systems", "信号调试", start.AddDays(3), start.AddDays(12), 1902),
            new GanttInterval("operations", "试运行", start.AddDays(10), start.AddDays(18), 1903, new Color32(240, 185, 119, 255)),
            new GanttInterval("release", "正式通航", start.AddDays(19), start.AddDays(19), 1904, new Color32(228, 142, 181, 255))
        });
    }

    #endregion

    #region 矩形树图、关系图和桑基图

    /// <summary>登记树、相连网络和有向流量的独立页面。</summary>
    private void RegisterTopologyPages()
    {
        // 树形矩聚焦页与关系图布局变化都使用相同的原始业务数据。
        Register("treemap", "矩形树图", "按服务和用途划分仓库面积", chart => BuildTreemap(chart, null));
        Register("treemap-focus", "矩形树图详情", "展开货运分区，保留原始记录标识",
            chart => BuildTreemap(chart, "freight"));
        Register("graph", "关系图", "展示固定站点及有方向的线路",
            chart => BuildGraph(chart, true));
        Register("graph-force", "力导向关系图", "用固定的力导向布局展示同一组线路",
            chart => BuildGraph(chart, false));
        Register("sankey", "桑基图", "展示电力从发电端经电网流向各个用电点的过程", BuildSankey);
    }

    /// <summary>以具体站场功能和业务空间展示仓库面积。</summary>
    /// <param name="chart">画廊当前图层。</param>
    /// <param name="focus">可选的业务子树身份。</param>
    private static void BuildTreemap(GalleryChartRecipe chart, string focus)
    {
        // 可持续更新的业务树与显示层选择分别设置。
        var tree = chart.AddSeries(new TreemapSeriesDefinition { FocusId = focus }, "warehouse", "仓库面积");
        tree.AddPoints(new[]
        {
            new TreemapValue("freight", null, "货运", 0, 2101, new Color32(76, 167, 194, 255)),
            new TreemapValue("dock", "freight", "装卸区", 62, 2102, new Color32(54, 129, 154, 255)),
            new TreemapValue("consolidation", "freight", "集货区", 45, 2103, new Color32(64, 151, 177, 255)),
            new TreemapValue("dispatch", "freight", "发运区", 33, 2104, new Color32(76, 141, 172, 255)),
            new TreemapValue("repair", null, "维修区", 0, 2151, new Color32(171, 101, 130, 255)),
            new TreemapValue("workshop", "repair", "车间", 32, 2152, new Color32(158, 82, 121, 255)),
            new TreemapValue("inspection", "repair", "检验区", 26, 2153, new Color32(150, 83, 142, 255)),
            new TreemapValue("admin", null, "办公区", 24, 2201, new Color32(137, 119, 173, 255))
        });
    }

    /// <summary>在固定站点位置或自动分布位置显示路线网络。</summary>
    /// <param name="chart">画廊当前绘图区。</param>
    /// <param name="usePositions">是否使用业务地图中的固定位置。</param>
    private static void BuildGraph(GalleryChartRecipe chart, bool usePositions)
    {
        // 相同的节点与关系记录可以选择不同布局来解释。
        var graph = chart.AddSeries(new GraphSeriesDefinition { Layout = usePositions ? GraphLayout.Circular : GraphLayout.ForceDirected }, "transit", "区域线路");
        if (usePositions)
        {
            // 有固定业务位置时，关系只影响边显示与节点尺度。
            graph.SetPositions(new Dictionary<string, Vector2>
            {
                ["north"] = new Vector2(0.14f, 0.77f), ["terminal"] = new Vector2(0.43f, 0.64f), ["hill"] = new Vector2(0.77f, 0.84f),
                ["west"] = new Vector2(0.08f, 0.27f), ["dock"] = new Vector2(0.66f, 0.52f), ["east"] = new Vector2(0.89f, 0.38f),
                ["park"] = new Vector2(0.34f, 0.2f), ["yard"] = new Vector2(0.62f, 0.09f)
            });
        }

        // 节点色别表示承担的交通功能，边身份对应独立的业务路段。
        var core = new Color32(100, 224, 215, 255);
        var transfer = new Color32(241, 179, 103, 255);
        graph.AddPoints(new[]
        {
            new NetworkNode("north", "北通道", 2301), new NetworkNode("terminal", "中心站", 2302, core),
            new NetworkNode("hill", "山站码头", 2303, transfer), new NetworkNode("west", "西站", 2304),
            new NetworkNode("dock", "渡口", 2305, transfer), new NetworkNode("east", "东门", 2306),
            new NetworkNode("park", "市民公园", 2307), new NetworkNode("yard", "车场", 2308, core)
        });
        graph.SetLinks(new[]
        {
            new NetworkLink("north", "terminal", 11, "北线快车", 2351),
            new NetworkLink("terminal", "hill", 8, "山站支线", 2352), new NetworkLink("west", "terminal", 9, recordId: 2353),
            new NetworkLink("terminal", "dock", 13, recordId: 2354), new NetworkLink("dock", "terminal", 7, recordId: 2355),
            new NetworkLink("dock", "east", 5, recordId: 2356), new NetworkLink("west", "park", 6, recordId: 2357),
            new NetworkLink("park", "terminal", 10, recordId: 2358), new NetworkLink("park", "yard", 4, recordId: 2359),
            new NetworkLink("yard", "dock", 9, recordId: 2360), new NetworkLink("yard", "east", 4, recordId: 2361)
        });
    }

    /// <summary>以独立关系记录解释产生、分配和最后接收的电量。</summary>
    /// <param name="chart">画廊当前绘图区。</param>
    private static void BuildSankey(GalleryChartRecipe chart)
    {
        // 各列由拓扑深度决定，同一流量在两端拥有一致带宽。
        var flow = chart.AddSeries(new SankeySeriesDefinition(), "power", "电力分配");
        flow.AddPoints(new[]
        {
            new NetworkNode("wind", "风电", 2401, new Color32(94, 211, 182, 255)),
            new NetworkNode("solar", "光伏", 2402, new Color32(245, 184, 105, 255)),
            new NetworkNode("reserve", "备用电源", 2403, new Color32(178, 157, 233, 255)),
            new NetworkNode("north", "北部电网", 2404, new Color32(86, 169, 226, 255)),
            new NetworkNode("south", "南部电网", 2405, new Color32(89, 187, 197, 255)),
            new NetworkNode("homes", "居民用电", 2406, new Color32(112, 188, 227, 255)),
            new NetworkNode("port", "港口", 2407, new Color32(108, 205, 168, 255)),
            new NetworkNode("storage", "储能", 2408, new Color32(229, 143, 168, 255))
        });
        flow.SetLinks(new[]
        {
            new NetworkLink("wind", "north", 30, recordId: 2451), new NetworkLink("wind", "south", 10, recordId: 2452),
            new NetworkLink("solar", "north", 14, recordId: 2453), new NetworkLink("solar", "south", 20, recordId: 2454),
            new NetworkLink("reserve", "south", 11, recordId: 2455),
            new NetworkLink("north", "homes", 27, recordId: 2456), new NetworkLink("north", "port", 10, recordId: 2457),
            new NetworkLink("north", "storage", 7, recordId: 2458), new NetworkLink("south", "homes", 8, recordId: 2459),
            new NetworkLink("south", "port", 23, recordId: 2460), new NetworkLink("south", "storage", 10, recordId: 2461)
        });
    }

    #endregion

    #region 三维图表

    /// <summary>当前页可能具有的空间观察接口。</summary>
    private IChartSpatialView _spatial;

    /// <summary>当前左键动作是否从可旋转的绘图区开始。</summary>
    private bool _orbiting;

    /// <summary>登记空间柱、饼、轨迹及分层棱锥。</summary>
    private void RegisterSpatialPages()
    {
        // 每页用不同业务方向，鼠标拖动可核对真实深度。
        Register("bar3d", "三维柱状图", "按班次和线路查看产量 · 左键拖动旋转 · 右键切换投影", BuildBar3D);
        Register("line3d", "三维轨迹", "测量轨迹包含缺测段 · 左键拖动旋转 · 右键切换投影", BuildLine3D);
        Register("pie3d", "三维环形图", "带立体侧壁的货运占比 · 左键拖动旋转 · 右键切换投影", BuildPie3D);
        Register("pyramid", "三维金字塔图", "按各层体积展示容量 · 左键拖动旋转 · 右键切换投影", BuildPyramid);
    }

    /// <summary>将当前页和空间交互关联。</summary>
    private void BindSpatialPage()
    {
        // 旧视图随页面关闭，继续访问当前绘图区的实际系列。
        _spatial = null;
        _orbiting = false;
        foreach (var series in _plot.Series)
        {
            // 每个空间页独立演示一套可编辑的观察配置。
            if (!(series is IChartSpatialView view)) continue;
            _spatial = view;
            break;
        }
    }

    /// <summary>以普通鼠标拖动操作在同一三维数据之间切换观察方向。</summary>
    /// <param name="mouse">当前样例输入的鼠标设备。</param>
    /// <returns>正在操作空间画面时返回 true。</returns>
    private bool HandleSpatialInput(Mouse mouse)
    {
        // 二维页面只使用普通鼠标拾取。
        if (_spatial == null) return false;
        bool inside = RectTransformUtility.RectangleContainsScreenPoint(_plotHost, mouse.position.ReadValue());
        var view = _spatial.View;
        if (inside && mouse.rightButton.wasPressedThisFrame)
        {
            // 换投影方式时角度和源数据保持一致。
            _spatial.View = new ChartView3D(view.Yaw, view.Pitch, !view.Perspective);
            ResetDetails();
            return true;
        }

        // 从绘图区开始的拖动可延续到边缘，松手后恢复正常悬停。
        if (!mouse.leftButton.isPressed) _orbiting = false;
        if (mouse.leftButton.wasPressedThisFrame) _orbiting = inside;
        if (!_orbiting) return false;
        var delta = mouse.delta.ReadValue();
        if (!mouse.leftButton.wasPressedThisFrame && delta.sqrMagnitude > 0.001f)
        {
            // 观察旋转只重新提交已有图种的数据几何。
            _spatial.View = new ChartView3D(view.Yaw - delta.x * 0.31f,
                Mathf.Clamp(view.Pitch + delta.y * 0.25f, -85f, 85f), view.Perspective);
        }
        if (_lastHit.HasValue) ResetDetails();
        return true;
    }

    /// <summary>显示多路线在不同班次中的正负空间柱。</summary>
    /// <param name="chart">画廊当前绘图区。</param>
    private static void BuildBar3D(GalleryChartRecipe chart)
    {
        // 水平两个方向独立确定柱槽，垂直方向保留正负业务幅值。
        var series = chart.AddSeries(new Bar3DSeriesDefinition()
        {
            XAxisLabel = "班次", YAxisLabel = "产量", ZAxisLabel = "线路", UseFixedRange = true,
            RangeMinimum = new Vector3(-0.5f, -15f, -0.5f), RangeMaximum = new Vector3(3.5f, 60f, 2.5f),
            Footprint = new Vector2(0.18f, 0.21f)
        }, "shift", "线路产量");
        var colors = new[] { new Color32(87, 195, 217, 255), new Color32(126, 210, 175, 255), new Color32(243, 177, 113, 255) };

        // 每条路线使用不同颜色，原始记录仍携带实际三维读数。
        for (int route = 0; route < 3; route++)
        {
            // 各班次生成可辨认的高低变化和一个负向测量。
            for (int shift = 0; shift < 4; shift++)
            {
                // 色值着色与业务深度位置保持独立。
                float value = 27f + 19f * Mathf.Sin(1.3f * shift + route) + 5f * route;
                if (shift == 3 && route == 0) value = -8f;
                series.AddPoint(new ChartPoint3D(new Vector3(shift, value, route),
                    $"线路 {route + 1}，班次 {shift + 1}", 2500 + route * 4 + shift, colors[route]));
            }
        }
    }

    /// <summary>用三维坐标解释一条空间测量路径。</summary>
    /// <param name="chart">画廊当前绘图区。</param>
    private static void BuildLine3D(GalleryChartRecipe chart)
    {
        // 坐标由路径记录提供，缺测点保留轨迹断裂。
        var series = chart.AddSeries(new Line3DSeriesDefinition()
        {
            XAxisLabel = "东向", YAxisLabel = "海拔", ZAxisLabel = "北向", UseFixedRange = true,
            RangeMinimum = new Vector3(-3f, 0f, -3f), RangeMaximum = new Vector3(3f, 4.8f, 3f)
        }, "survey", "测量轨迹");
        for (int index = 0; index <= 28; index++)
        {
            // 两条缺测记录中间不会建立任意空间连接。
            float angle = index * 0.42f;
            var point = index == 13 ? new Vector3(float.NaN, 0, 0) :
                new Vector3(Mathf.Cos(angle) * 2.3f, 0.45f + index * 0.141f, Mathf.Sin(angle) * 2.15f);
            series.AddPoint(new ChartPoint3D(point, $"测点 {index + 1:00}", 2600 + index));
        }
    }

    /// <summary>展示空心份额的顶面、侧面与间隔。</summary>
    /// <param name="chart">画廊当前绘图区。</param>
    private static void BuildPie3D(GalleryChartRecipe chart)
    {
        // 饼面的实体厚度和内孔会随观察角改变可见轮廓。
        var series = chart.AddSeries(new Pie3DSeriesDefinition()
        {
            View = new ChartViewDefinition(15f, -48f, true), Thickness = 0.27f, Hole = 0.44f, Gap = 3.5f
        }, "tonnage", "运输吨位");
        series.AddPoints(new[]
        {
            new ChartValue("铁路", 38, 2701), new ChartValue("公路", 31, 2702),
            new ChartValue("港运", 19, 2703), new ChartValue("本地配送", 12, 2704)
        });
    }

    /// <summary>按业务量分配四层棱锥的理论体积。</summary>
    /// <param name="chart">画廊当前绘图区。</param>
    private static void BuildPyramid(GalleryChartRecipe chart)
    {
        // 每个阶段真实占据不同大小的方形截面。
        var series = chart.AddSeries(new Pyramid3DSeriesDefinition()
        {
            View = new ChartViewDefinition(-32f, -18f, true), Measure = PyramidStageMeasure.Volume, Gap = 0.024f
        }, "capacity", "车场容量");
        series.AddPoints(new[]
        {
            new ChartValue("快速", 9, 2801), new ChartValue("优先", 18, 2802),
            new ChartValue("区域", 29, 2803), new ChartValue("散货", 44, 2804)
        });
    }

    #endregion
}

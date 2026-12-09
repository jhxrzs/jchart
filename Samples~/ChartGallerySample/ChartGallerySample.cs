using System;
using System.Collections.Generic;
using JH;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>在同一场景切换各个图种的实际绘制与拾取示例。</summary>
public sealed partial class ChartGallerySample : MonoBehaviour
{
    /// <summary>画廊窗口底色。</summary>
    private static readonly Color32 Background = new Color32(13, 19, 29, 255);

    /// <summary>主展示卡片使用的颜色。</summary>
    private static readonly Color32 Panel = new Color32(21, 32, 47, 255);

    /// <summary>标题与选中项文字。</summary>
    private static readonly Color32 Foreground = new Color32(230, 240, 249, 255);

    /// <summary>帮助和详情文字。</summary>
    private static readonly Color32 Muted = new Color32(159, 182, 205, 255);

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
        RegisterBasicPages();
        RegisterRadialAndScatterPages();
        RegisterCartesianDetailPages();
        RegisterDimensionPages();
        RegisterCoordinatePages();
        RegisterIndicatorPages();
        RegisterTopologyPages();
        RegisterSpatialPages();
        BuildNavigation();

        // 首先显示一个有明确几何与交互的样例。
        if (_pages.Count != 0) Select(_pages[0].Id);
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
        page.Build(_plot);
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
    private void Register(string id, string name, string description, Action<PlotChart> build)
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
            string source = hit.Label ?? _plot.GetSeries(hit.SeriesId)?.Name ?? hit.SeriesId;
            string record = hit.RecordId.HasValue ? $"   ·   record {hit.RecordId}" : string.Empty;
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
        _details.text = "Hover over the plot to inspect its source record.";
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
            "JChart gallery", 22, Foreground);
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
    private static TextMeshProUGUI Label(RectTransform rect, string content, float size, Color32 color)
    {
        // 文字依赖项目导入的 TMP Essential 资源。
        var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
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
        internal readonly Action<PlotChart> Build;

        /// <summary>创建一页能独立绘制的配置。</summary>
        /// <param name="id">页面的固定 ID。</param>
        /// <param name="name">导航标题。</param>
        /// <param name="description">数据使用说明。</param>
        /// <param name="build">为当前页面添加坐标轴和系列的回调。</param>
        internal GalleryPage(string id, string name, string description, Action<PlotChart> build)
        {
            // 始终通过同一配置组合当页图表与数据。
            Id = id;
            Name = name;
            Description = description;
            Build = build;
        }
    }
}

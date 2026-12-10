#if UNITY_EDITOR
using JH;
using TMPro;
using UnityEngine;

/// <summary>记录画廊当前在 Scene 视图中浏览的可编辑图表页。</summary>
[ExecuteAlways]
public sealed class GalleryAuthoringPreview : MonoBehaviour
{
    /// <summary>每一个带有持久编辑树的图表页。</summary>
    [SerializeField] private ChartAuthoring[] pages;

    /// <summary>当前图表标题使用的文字。</summary>
    [SerializeField] private TMP_Text title;

    /// <summary>当前选中页面的顺序。</summary>
    [SerializeField] private int selected;

    /// <summary>用来显示轴、刻度与数据名称的随包字体。</summary>
    [SerializeField] private TMP_FontAsset font;

    /// <summary>各个实际存放于场景中的绘图页。</summary>
    public ChartAuthoring[] Pages => pages;

    /// <summary>当前选中页面的顺序。</summary>
    public int Selected => selected;

    /// <summary>为此预览入口安排页面、标题和初始选项。</summary>
    /// <param name="pages">编辑树对应的场景图表。</param>
    /// <param name="title">显示当前预览页面名称的文本。</param>
    /// <param name="font">用于提供中文刻度及标签的样例字体。</param>
    /// <param name="selected">初次打开时显示的页面。</param>
    public void Configure(ChartAuthoring[] pages, TMP_Text title, TMP_FontAsset font, int selected)
    {
        // 所有页面的层级仍然可以展开，预览仅激活当前页。
        this.pages = pages;
        this.title = title;
        this.font = font;
        Select(selected);
    }

    /// <summary>切换在 Scene 视图实际显示的绘图页。</summary>
    /// <param name="index">希望在编辑器中浏览的页面编号。</param>
    public void Select(int index)
    {
        // 关闭其他页的预览图层，提高大型画廊在编辑器中的浏览速度。
        if (pages == null || pages.Length == 0) return;
        selected = Mathf.Clamp(index, 0, pages.Length - 1);
        for (int page = 0; page < pages.Length; page++)
            if (pages[page] && pages[page].Chart) pages[page].Chart.gameObject.SetActive(page == selected);

        // 保持标题和预览页一致，并为轴标签安排一次刷新。
        var active = pages[selected];
        if (!active) return;
        if (title) title.text = active.Chart.name;
        active.NotifyChanged();
    }

    /// <summary>在 Canvas 更新时为预览页的各个标签设置字体。</summary>
    private void OnEnable()
    {
        // 编辑模式和导入后的 Scene 视图使用同一个 Canvas 生命周期。
        Canvas.preWillRenderCanvases += ApplyFont;
    }

    /// <summary>停止访问当前预览页已释放的绘图标签。</summary>
    private void OnDisable()
    {
        // 始终成对解除注册，切换场景不会积累回调。
        Canvas.preWillRenderCanvases -= ApplyFont;
    }

    /// <summary>将画廊使用的样例字体应用到预览系列和坐标轴标签。</summary>
    private void ApplyFont()
    {
        // 仅查找当前激活页面中的标签。
        if (!font || pages == null || (uint)selected >= (uint)pages.Length || !pages[selected]) return;
        foreach (var text in pages[selected].Chart.GetComponentsInChildren<TMP_Text>())
            if (text.font != font) text.font = font;
    }
}
#endif

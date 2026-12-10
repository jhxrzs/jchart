using System;
using System.Linq;
using JH;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>升级四套真实样例中的图元组件并验证保存后的 Hierarchy。</summary>
public static class JChartElementSampleMigration
{
    /// <summary>独立验证工程和包管理器解包后的样例目录。</summary>
    private const string Samples = "Assets/Samples";

    /// <summary>把各个配置驱动样例保存成真实的原生绘制层级。</summary>
    public static void Upgrade()
    {
        // 先在 Unity 对象层级上升级，保留原场景、图元及预制体序列化身份。
        InspectSamples(true);
    }

    /// <summary>检查升级后的随包样例在当前编辑器中能够直接预览。</summary>
    public static void Verify()
    {
        // 使用随包实际资产读取每页已保存的 Unity 组件。
        InspectSamples(false);
    }

    /// <summary>逐页打开场景，检查所有图元均由自己身上的组件绘制。</summary>
    /// <param name="upgrade">是否把操作结果保存到当前安装目录。</param>
    private static void InspectSamples(bool upgrade)
    {
        // 四套示例使用与包清单一致的文件路径。
        string samples = Environment.GetEnvironmentVariable("JCHART_SAMPLE_ROOT") ?? Samples;
        var names = new[] { "LineChartSample", "BarChartSample", "CompositeChartSample", "ChartGallerySample" };
        int pages = 0;
        int total = 0;
        foreach (string name in names)
        {
            // 从磁盘读取真实组件，逐页激活现有的配置驱动绘图区。
            var scene = EditorSceneManager.OpenScene($"{samples}/{name}/{name}.unity");
            var roots = scene.GetRootGameObjects();
            var sources = roots.SelectMany(root => root.GetComponentsInChildren<ChartAuthoring>(true)).ToArray();
            var gallery = roots.Select(root => root.GetComponentInChildren<GalleryAuthoringPreview>(true)).FirstOrDefault(view => view);
            foreach (var source in sources)
            {
                // 每页的场景资产上已经保存了可选择的对象和各自的绘制组件。
                if (!upgrade)
                {
                    // 在投影或编辑迁移执行前核对实际反序列化出的组件。
                    var saved = source.GetComponentsInChildren<ChartElementAuthoring>(true);
                    Require(saved.Length != 0 && saved.All(element => FindGraphic(element)), $"{source.AuthoringId} 有未保存的原生图元。");
                }

                // 用实际图表导航激活每一页并通过共同的图表入口刷新。
                if (gallery) gallery.Select(Array.IndexOf(gallery.Pages, source));
                ChartAuthoringPreview.Refresh(source);
                var error = ChartAuthoringPreview.GetError(source);
                Require(string.IsNullOrEmpty(error), $"{source.AuthoringId}: {error}");

                // 除库存的预留对象外，实际投影的图元应绑定且有非空布局。
                var elements = source.GetComponentsInChildren<ChartElementAuthoring>(true);
                int visible = 0;
                int images = 0;
                foreach (var element in elements)
                {
                    // 只能从选择的对象读到承担绘制的真实 Unity 组件。
                    var native = FindGraphic(element);
                    Require(native && element.transform is RectTransform && element.GetComponent<CanvasRenderer>(),
                        $"{source.AuthoringId}/{element.name} 没有自己的绘制组件或 CanvasRenderer。");
                    if (!source.Chart.TryGetElementGraphic(element.Key, out var drawing)) continue;
                    Require(drawing == native, $"{source.AuthoringId}/{element.name} 实际由另一对象绘制。");
                    Require(drawing.rectTransform.rect.width > 0f && drawing.rectTransform.rect.height > 0f,
                        $"{source.AuthoringId}/{element.name} 没有实际绘制区域。");

                    // 标准矩形柱真正使用 Unity 的 Image，而不是自定义模拟组件。
                    if (element.Key.Role == ChartElementRole.Column)
                        Require(drawing.GetType() == typeof(Image), $"{source.AuthoringId}/{element.name} 不是原生 Image。");
                    if (drawing is Image) images++;
                    visible++;
                }

                // 每个场景和画廊页都需要至少有一个正在绘制的数据对象。
                Require(visible > 0, $"{source.AuthoringId} 没有显示独立图元。");
                total += visible;
                pages++;
                Debug.Log($"JCHART NATIVE ELEMENT PAGE {source.AuthoringId} visible={visible} images={images}");
            }

            // 恢复初次打开的象形柱页并重新预览，其他页只保留可展开的真实对象。
            if (gallery)
            {
                // 以现有页面身份定位，独立于导航顺序。
                int initial = Array.FindIndex(gallery.Pages, page => page.AuthoringId == "gallery-pictorial");
                Require(initial >= 0, "画廊缺少象形柱页面。");
                gallery.Select(initial);
                ChartAuthoringPreview.Refresh(gallery.Pages[initial]);
            }

            // 新绘制组件随样例场景保存后，刷新可供 Player 使用的实际定义。
            if (upgrade)
            {
                // 按标准场景保存路径编译，保留随包产物原有 GUID。
                Require(EditorSceneManager.SaveScene(scene), $"无法保存 {name}。");
                ChartAuthoringSave.Flush();
            }
            ChartCompiledAssets.ValidateScene(scene);
        }

        // 三个独立图表加上画廊全部 34 页。
        Require(pages == 37, $"预期 37 个可编辑绘图区，实际 {pages}。");
        Debug.Log($"JCHART NATIVE ELEMENT EDITOR PASS unity={Application.unityVersion} pages={pages} visible={total}");
    }

    /// <summary>读取图元自己的实际绘制组件。</summary>
    /// <param name="element">与原始业务记录关联的持久编辑对象。</param>
    /// <returns>拥有标准 CanvasRenderer 的原生组件。</returns>
    private static Graphic FindGraphic(ChartElementAuthoring element)
    {
        // 各图元只从同一个对象读取实际提交画面的那个组件。
        return (Graphic)element.GetComponent<Image>() ??
            (Graphic)element.GetComponent<TMPro.TextMeshProUGUI>() ?? element.GetComponent<ChartElementGraphic>();
    }

    /// <summary>中止存在缺失组件、错误归属或保存失败的验收。</summary>
    /// <param name="condition">必须成立的真实场景结果。</param>
    /// <param name="message">定位具体样例及问题的日志。</param>
    private static void Require(bool condition, string message)
    {
        // 批处理失败时由 Unity 返回非零退出码。
        if (!condition) throw new InvalidOperationException(message);
    }
}

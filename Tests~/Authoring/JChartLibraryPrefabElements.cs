using System;
using System.Linq;
using JH;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>用真实包预制体检验独立柱、折线、面积和轴文字在编辑器中的层级。</summary>
public static class JChartLibraryPrefabElements
{
    /// <summary>隔离导入两个随包预制体的编辑器路径。</summary>
    private const string AssetRoot = "Assets/JChartLibraryPrefabs";

    /// <summary>为随包预制体保存真正的可编辑预览组件。</summary>
    public static void Prepare()
    {
        // 在项目的独立副本上更新场景图元，保存后再重新打开检验。
        PrepareOne(AssetRoot + "/Line.prefab", true);
        PrepareOne(AssetRoot + "/Bar.prefab", true);
        AssetDatabase.SaveAssets();
        Verify();
    }

    /// <summary>打开已经保存的正式预制体并确认实际绘制组件随资产加载。</summary>
    public static void Verify()
    {
        // 不创建替代组件，先检查磁盘保存的原生对象。
        PrepareOne(AssetRoot + "/Line.prefab", false);
        PrepareOne(AssetRoot + "/Bar.prefab", false);
        Debug.Log($"JCHART LIBRARY PREFAB ELEMENTS PASS unity={Application.unityVersion}");
    }

    /// <summary>检查或保存单个图表预制体中的独立绘制对象。</summary>
    /// <param name="path">实际由 Unity 打开的预制体资源。</param>
    /// <param name="prepare">是否写入当前能够直接编辑的真实对象。</param>
    private static void PrepareOne(string path, bool prepare)
    {
        // 预制体在隔离场景中使用正常的 Canvas 和真实 uGUI 组件。
        var root = PrefabUtility.LoadPrefabContents(path);
        var host = new GameObject("JChart prefab UI preview", typeof(RectTransform), typeof(Canvas));
        SceneManager.MoveGameObjectToScene(host, root.scene);
        var canvas = host.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        ((RectTransform)host.transform).sizeDelta = new Vector2(800f, 440f);
        var rect = (RectTransform)root.transform;
        var offsetMin = rect.offsetMin;
        var offsetMax = rect.offsetMax;
        var anchorMin = rect.anchorMin;
        var anchorMax = rect.anchorMax;

        // 预览无论成功与否都要卸载隔离的场景与 Canvas。
        try
        {
            // 先确认序列化对象自身已经包含实际 UI 组件。
            if (!prepare) AssertSaved(root);
            rect.SetParent(host.transform, false);

            // 准备图表自己的业务数据，柱图把这些数据保存为编辑器预览点。
            var line = root.GetComponent<Vector2LineChart>();
            var bars = root.GetComponent<Vector2BarChart>();
            if (line)
            {
                // 折线沿用预制体随附的初始编辑坐标。
                line.AddPoints(new[] { new Vector2(-500f, 0f), new Vector2(500f, 500f), new Vector2(1000f, 300f) });
            }
            else if (bars)
            {
                // 柱图使用三个便于直接选择和区分的独立预览柱。
                var points = new[] { new Vector2(0f, 2f), new Vector2(1f, 3f), new Vector2(2f, -1f) };
                if (prepare) SaveEditorPoints(bars, points);
                bars.AddPoints(points);
            }
            else throw new InvalidOperationException($"{path} 缺少图表根组件。");

            // 使用与实际 UI 界面一致的提交顺序生成几何和材质。
            Canvas.ForceUpdateCanvases();
            Canvas.ForceUpdateCanvases();
            AssertSaved(root);
            if (!prepare) InspectInteraction(root);

            // 只有准备独立资产时才保存本轮实际生成的组件和布局。
            if (prepare)
            {
                // 撤下验收 Canvas 并恢复 prefab 自己的布局设置。
                rect.SetParent(null, false);
                rect.anchorMin = anchorMin;
                rect.anchorMax = anchorMax;
                rect.offsetMin = offsetMin;
                rect.offsetMax = offsetMax;
                Require(PrefabUtility.SaveAsPrefabAsset(root, path), $"未能保存真实图元到 {path}。");
            }
        }
        finally
        {
            // 无论成功或失败，都释放临时预制体场景和验证 Canvas。
            if (rect && rect.parent == host.transform) rect.SetParent(null, false);
            UnityEngine.Object.DestroyImmediate(host);
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    /// <summary>填入仅用于编辑器显示的柱状图数据。</summary>
    /// <param name="chart">预制体自己的柱状图组件。</param>
    /// <param name="points">数据区域应至少显示的三个独立柱子。</param>
    private static void SaveEditorPoints(Vector2BarChart chart, Vector2[] points)
    {
        // 保存的是普通图表编辑数据，运行时数据仍由 API 提供。
        var serialized = new SerializedObject(chart);
        var stored = serialized.FindProperty("editorPoint");
        stored.arraySize = points.Length;
        for (int index = 0; index < points.Length; index++)
            stored.GetArrayElementAtIndex(index).vector2Value = points[index];
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    /// <summary>确认层级中的对象各自承担真实 Unity UI 绘制。</summary>
    /// <param name="root">打开的原始图表预制体。</param>
    private static void AssertSaved(GameObject root)
    {
        // 在刷新前后都验证序列化绑定，可以拆开对象查看其真实材质和颜色。
        var views = root.GetComponentsInChildren<ChartElementView>(true);
        Require(views.Length >= 3 && views.All(view => view.Graphic && view.Graphic.gameObject == view.gameObject &&
            view.GetComponent<CanvasRenderer>()), $"{root.name} 缺少独立原生绘制对象。");

        // 柱使用真正的 Image，线身和面积使用各自拥有网格的 Graphic。
        if (root.GetComponent<Vector2BarChart>())
        {
            // 同一个柱系列中的图元可以通过原始类目坐标区分。
            Require(views.Count(view => view.Key.Role == ChartElementRole.Column && view.Graphic.GetType() == typeof(Image))
                == 3, "柱图没有三个可单独选中的原生图像。");
        }
        else
        {
            // 折线每一段都有与之对应的独立渐变区域。
            Require(views.Count(view => view.Key.Role == ChartElementRole.Segment && view.Graphic is ChartElementGraphic)
                == 2 && views.Count(view => view.Key.Role == ChartElementRole.Area && view.Graphic is ChartElementGraphic)
                == 2, "折线没有为线身和面积分别建立绘制对象。");
        }

        // 坐标轴刻度使用这两个真实 UI 组件，而不是整张图表的共享绘制层。
        var ticks = root.GetComponentsInChildren<BasicDivisionLine>(true);
        Require(ticks.Length > 0 && ticks.Any(tick => tick.GetComponent<Image>() &&
            tick.GetComponentInChildren<TextMeshProUGUI>(true)), $"{root.name} 缺少真实轴线和刻度文本。");
    }

    /// <summary>用实际原生对象核对编辑态的材质独立性与刷新行为。</summary>
    /// <param name="root">已经由正常 Canvas 完成一次提交的图表预制体。</param>
    private static void InspectInteraction(GameObject root)
    {
        // 读取同类、同层的两个真实绘制组件来检查邻近对象。
        var shapes = root.GetComponentsInChildren<ChartElementView>()
            .Where(view => view.Key.Role == ChartElementRole.Column || view.Key.Role == ChartElementRole.Segment)
            .OrderBy(view => view.Key.RecordId).Take(2).ToArray();
        Require(shapes.Length == 2, $"{root.name} 缺少可以分别编辑的两个图元。");
        var neighbor = shapes[1].Graphic.material;
        var distinct = new Material(Shader.Find("UI/Default"));

        // 样式验证使用的临时材质必须在关闭预制体前释放。
        try
        {
            // 只修改被选中的实际 UI 组件，布局刷新会继续使用同一个对象。
            shapes[0].Graphic.material = distinct;
            shapes[0].Graphic.color = Color.magenta;
            root.GetComponent<IChart>().Refresh();
            Canvas.ForceUpdateCanvases();
            Require(shapes[0].Graphic.material == distinct && shapes[1].Graphic.material == neighbor &&
                shapes[0].Graphic.color == Color.magenta, $"{root.name} 的独立材质或颜色被图表刷新覆盖。");

            // 用户直接停用单个 Graphic 时不会停止邻居的绘制。
            shapes[0].Graphic.enabled = false;
            root.GetComponent<IChart>().Refresh();
            Canvas.ForceUpdateCanvases();
            Require(!shapes[0].Graphic.enabled && shapes[1].Graphic.isActiveAndEnabled,
                $"{root.name} 的组件启用状态没有独立保留。");
        }
        finally
        {
            // 临时项目材质只用于验证，不糅合到正式包资产。
            UnityEngine.Object.DestroyImmediate(distinct);
        }
    }

    /// <summary>检查真实资产和组件预期，不让失败的工程继续发布。</summary>
    /// <param name="condition">应当成立的编辑场景或保存结果。</param>
    /// <param name="message">定位失败图表或操作的消息。</param>
    private static void Require(bool condition, string message)
    {
        // 向 Unity 批处理报告足以定位源码和资产的问题。
        if (!condition) throw new InvalidOperationException(message);
    }
}

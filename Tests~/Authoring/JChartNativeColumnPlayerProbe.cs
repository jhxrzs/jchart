using System;
using System.Collections;
using System.Reflection;
using JH;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>在 Windows Player 核对各柱形实际使用的 Unity 组件和绘制资产。</summary>
public sealed class JChartNativeColumnPlayerProbe : MonoBehaviour
{
    /// <summary>编辑验证保存给运行样例的原生 Image 颜色。</summary>
    private static readonly Color32 ExpectedColor = new Color32(72, 217, 142, 255);

    /// <summary>针对专用构建启动实际显示检查。</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Launch()
    {
        // 普通打开组合示例时由自己的场景提供交互。
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-jchart-native-column") < 0) return;
        Application.runInBackground = true;

        // 验证独立原生对象，留给 Canvas 最终提交这些 Image。
        var probe = new GameObject("JChart 原生柱形验收");
        DontDestroyOnLoad(probe);
        probe.AddComponent<JChartNativeColumnPlayerProbe>();
    }

    /// <summary>逐个打开按不同原生组件状态保存的场景。</summary>
    /// <returns>等待各图表完成当次提交的协程。</returns>
    private IEnumerator Start()
    {
        // 核对经过保存与构建的材质和精灵，以及相邻柱保持独立。
        yield return new WaitForSecondsRealtime(0.5f);
        bool shown = VerifyScene(true);
        yield return SceneManager.LoadSceneAsync("NativeColumnHidden");

        // 核对其中一根柱保存为停用时其他原生图像正常显示。
        yield return new WaitForSecondsRealtime(0.5f);
        bool hidden = VerifyScene(false);
        Debug.Log($"JCHART NATIVE COLUMN PLAYER PASS={shown && hidden} unity={Application.unityVersion}");
        Application.Quit(shown && hidden ? 0 : 1);
    }

    /// <summary>核对当前组合图的原生对象、材质、精灵、填充模式和剥离结果。</summary>
    /// <param name="shown">核对的第一根柱在编辑场景保存时是否启用。</param>
    /// <returns>所有单图元绘制和加载检查成立时返回 true。</returns>
    private static bool VerifyScene(bool shown)
    {
        // 从实际加载的样例按数据身份读取要检查的两根柱。
        PlotChart plot = null;
        int authoringObjects = 0;
        foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects())
        {
            // 保存的编辑树已经被构建剥离，运行时容器由图表自己创建。
            if (!plot) plot = root.GetComponentInChildren<PlotChart>();
            foreach (var node in root.GetComponentsInChildren<Transform>(true))
                if (node.CompareTag("EditorOnly")) authoringObjects++;
        }

        // 素材均由实际 Assets 中的 Image 引用，经场景、定义和构建进入当前 Canvas。
        var material = Resources.Load<Material>("JChartNativeColumn/ColumnMaterial");
        var adjacent = Resources.Load<Material>("JChartNativeColumn/NeighborMaterial");
        var sprite = Resources.Load<Sprite>("JChartNativeColumn/ColumnSprite");
        var image = GetColumn(plot, 303);
        var neighbor = GetColumn(plot, 304);
        if (!image || !neighbor || !material || !adjacent || !sprite || authoringObjects != 0) return false;

        // 核对独立 Image 实际使用了给定的模式，并保持两根柱分别读自己的材质。
        bool matches = image != neighbor && image.material == material && neighbor.material == adjacent &&
            image.sprite == sprite && ((Color32)image.color).Equals(ExpectedColor) &&
            image.preserveAspect && image.type == Image.Type.Filled && image.fillMethod == Image.FillMethod.Vertical &&
            Mathf.Approximately(image.fillAmount, 0.65f) && image.enabled == shown &&
            neighbor.isActiveAndEnabled && neighbor.canvasRenderer.materialCount > 0;

        // 编辑态自带的填充方式必须真正写入可用的原生网格。
        bool meshValid = !shown || HasFilledMesh(image);
        bool hitRespectsVisibility = HitsColumn(plot, image) == shown;

        // 变化由真正的运行时对象持有，即使图表完整刷新也会保留。
        image.material = adjacent;
        var color = new Color(0.9f, 0.7f, 0.4f);
        image.color = color;
        plot.Refresh();
        bool independent = GetColumn(plot, 303) == image && image.material == adjacent &&
            image.color == color && neighbor.color != color && neighbor.material == adjacent;
        Debug.Log($"JCHART NATIVE COLUMN SCENE shown={shown} settings={matches} fillMesh={meshValid} " +
            $"hit={hitRespectsVisibility} independent={independent} editorObjects={authoringObjects}");
        return matches && meshValid && hitRespectsVisibility && independent;
    }

    /// <summary>从绘图区读取负责单根柱实际绘制的标准图像。</summary>
    /// <param name="plot">已经安装组合图定义的真实图表。</param>
    /// <param name="record">运力数据中的柱形记录。</param>
    /// <returns>该记录持有的带 CanvasRenderer 的原生 Image。</returns>
    private static Image GetColumn(PlotChart plot, long record)
    {
        // 不需要依赖层级对象名称或一个共享的系列网格。
        return plot && plot.TryGetElementGraphic(new ChartElementKey("capacity", record, ChartElementRole.Column),
            out var graphic) ? graphic as Image : null;
    }

    /// <summary>核对当前运行时 Image 以配置的填充量生成了实际网格。</summary>
    /// <param name="image">带垂直填充和非正方形精灵的实际柱形。</param>
    /// <returns>网格有三角形且未占满整个 Image 矩形时返回 true。</returns>
    private static bool HasFilledMesh(Image image)
    {
        // Unity 2019 和 Unity 6 均通过标准 Image 自己的网格入口生成。
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var populate = typeof(Image).GetMethod("OnPopulateMesh", flags, null, new[] { typeof(VertexHelper) }, null);
        using (var vertices = new VertexHelper())
        using (var draft = new MeshScope())
        {
            // 核对有真实索引、已绑定 Canvas 材质，并验证填充确实限制了顶部。
            populate.Invoke(image, new object[] { vertices });
            vertices.FillMesh(draft.Mesh);
            return image.canvasRenderer.materialCount > 0 && vertices.currentIndexCount >= 3 &&
                draft.Mesh.bounds.size.y < image.rectTransform.rect.height * 0.8f;
        }
    }

    /// <summary>当指针位于柱身时检查具体业务记录是否可命中。</summary>
    /// <param name="plot">当前显示柱子的组合图。</param>
    /// <param name="image">要测试其可见性的真实柱形 Image。</param>
    /// <returns>命中当前柱的业务记录时返回 true。</returns>
    private static bool HitsColumn(PlotChart plot, Image image)
    {
        // 采用 Image 矩形内部的点，其他重叠系列不能代替当前柱的拾取结果。
        var screen = RectTransformUtility.WorldToScreenPoint(null, image.transform.position);
        return plot.TryHitScreen(screen, null, 0f, out var hit) && hit.RecordId == 303;
    }

    /// <summary>验证时用于保存实际 uGUI 网格的临时 Unity 资源。</summary>
    private sealed class MeshScope : IDisposable
    {
        /// <summary>承接实际 Image 顶点并暴露几何尺寸的网格。</summary>
        internal readonly Mesh Mesh = new Mesh();

        /// <summary>归还临时验证用的 Unity 网格。</summary>
        public void Dispose()
        {
            // 每次验证结束后归还原生网格内存。
            Destroy(Mesh);
        }
    }
}

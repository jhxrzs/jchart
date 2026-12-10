using System;
using System.Collections;
using System.Reflection;
using JH;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>在 Windows Player 中核对原生柱形编译后提交的真实网格和绘制资源。</summary>
public sealed class JChartNativeColumnPlayerProbe : MonoBehaviour
{
    /// <summary>编辑验证保存给运行样例的原生 Image 颜色。</summary>
    private static readonly Color32 ExpectedColor = new Color32(72, 217, 142, 255);

    /// <summary>针对专用构建启动实际显示检查。</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Launch()
    {
        // 普通打开组合示例时继续由场景自身提供交互。
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-jchart-native-column") < 0) return;

        // 核查原始素材和真实网格时使用直接提交的图层。
        Application.runInBackground = true;
        ChartCanvasAntialiasing.OffscreenMultisamplingEnabled = false;
        var probe = new GameObject("JChart 原生柱形验收");
        DontDestroyOnLoad(probe);
        probe.AddComponent<JChartNativeColumnPlayerProbe>();
    }

    /// <summary>逐个打开按不同原生组件状态保存的场景。</summary>
    /// <returns>等待各图表完成当次提交的协程。</returns>
    private IEnumerator Start()
    {
        // 先读取带颜色、材质和精灵的真实柱形。
        yield return new WaitForSecondsRealtime(0.4f);
        bool shown = VerifyScene(true);
        yield return SceneManager.LoadSceneAsync("NativeColumnHidden");

        // 第二个场景的原生 Image 已停用，其他六根柱继续绘制。
        yield return new WaitForSecondsRealtime(0.4f);
        bool hidden = VerifyScene(false);
        Debug.Log($"JCHART NATIVE COLUMN PLAYER PASS={shown && hidden} unity={Application.unityVersion}");
        Application.Quit(shown && hidden ? 0 : 1);
    }

    /// <summary>核对当前组合图的网格批次、材质、纹理和剥离结果。</summary>
    /// <param name="shown">本场景中的柱形原生 Image 在保存时是否启用。</param>
    /// <returns>真实 Canvas 已收到符合配置的图形时返回 true。</returns>
    private static bool VerifyScene(bool shown)
    {
        // 查找普通 Player 真正建立的 PlotChart，并遍历场景内所有保留对象。
        PlotChart plot = null;
        int authoringObjects = 0;
        foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects())
        {
            // 已剥离的编辑树不能在 Player 里残留一份独立柱形。
            if (!plot) plot = root.GetComponentInChildren<PlotChart>();
            foreach (var node in root.GetComponentsInChildren<Transform>(true))
                if (node.CompareTag("EditorOnly") || node.name.StartsWith("柱形 ", StringComparison.Ordinal)) authoringObjects++;
        }

        // 使用场景实际发布的系列节点，检查全部活动的 Canvas 批次。
        var layer = plot ? plot.transform.Find("计划运力") : null;
        var material = Resources.Load<Material>("JChartNativeColumn/ColumnMaterial");
        var sprite = Resources.Load<Sprite>("JChartNativeColumn/ColumnSprite");
        int vertices = 0;
        int overrides = 0;
        if (layer)
        {
            // 统计六根普通柱和带精灵柱提交的真实顶点数。
            foreach (var graphic in layer.GetComponentsInChildren<ChartGeometryGraphic>())
            {
                // 只核对已经绑定到 Canvas 并且有可见几何的批次。
                var mesh = ReadMesh(graphic);
                if (!mesh || graphic.canvasRenderer.materialCount == 0) continue;
                vertices += mesh.vertexCount;
                if (graphic.material != material || !sprite || graphic.mainTexture != sprite.texture ||
                    mesh.vertexCount != 4) continue;

                // 原生 Image 的颜色和保持比例选项都必须实际写入批量几何。
                var size = mesh.bounds.size;
                if (mesh.colors32[0].Equals(ExpectedColor) && size.y > 0f &&
                    Mathf.Abs(size.x / size.y - sprite.rect.width / sprite.rect.height) < 0.002f) overrides++;
            }
        }

        // 保持将实际检查结果写入日志，便于比较各 Unity 版本的相同输入。
        bool passed = layer && material && sprite && authoringObjects == 0 &&
            vertices == (shown ? 28 : 24) && overrides == (shown ? 1 : 0);
        Debug.Log($"JCHART NATIVE COLUMN SCENE shown={shown} vertices={vertices} overrides={overrides} " +
            $"editorObjects={authoringObjects} passed={passed}");
        return passed;
    }

    /// <summary>从图层实际上传的资源读取本批次网格。</summary>
    /// <param name="graphic">当前处于可见状态的绘制批次。</param>
    /// <returns>运行时已经准备完成的 Canvas 网格。</returns>
    private static Mesh ReadMesh(ChartGeometryGraphic graphic)
    {
        // Unity 2019.4 没有公开的 CanvasRenderer 网格读取入口。
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var upload = typeof(ChartGeometryGraphic).GetField("_upload", flags)?.GetValue(graphic);
        return upload?.GetType().GetProperty("UploadedMesh", flags)?.GetValue(upload) as Mesh;
    }
}

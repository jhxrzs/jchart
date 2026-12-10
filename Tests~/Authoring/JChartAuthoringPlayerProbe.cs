using System;
using System.Collections;
using System.Reflection;
using JH;
using UnityEngine;

/// <summary>在独立的 Windows Player 中检查运行时图元的实际绘制。</summary>
public sealed class JChartAuthoringPlayerProbe : MonoBehaviour
{
    /// <summary>从带材质覆盖的变体导出的运行版预制体。</summary>
    [SerializeField] private GameObject runtimePrefab;

    /// <summary>需要在首张图和动态实例里实际提交的材质。</summary>
    [SerializeField] private Material overriddenMaterial;

    /// <summary>将编译后的预制体和要核对的材质写入真实场景。</summary>
    /// <param name="prefab">Player 使用的运行版预制体。</param>
    /// <param name="material">两张图表都使用的测试材质。</param>
    public void Configure(GameObject prefab, Material material)
    {
        // 配置由普通 Unity 组件引用，和业务代码运行时加载的路径一致。
        runtimePrefab = prefab;
        overriddenMaterial = material;
    }

    /// <summary>等待实际 Canvas 提交后检查视图，再退出自动验证 Player。</summary>
    /// <returns>运行到首帧绘制结果稳定的协程。</returns>
    private IEnumerator Start()
    {
        // 同一个构建可以由用户直接打开检查画面。
        bool test = Array.IndexOf(Environment.GetCommandLineArgs(), "-jchart-authoring") >= 0;
        // 直接校验原 Canvas 批次，确保两个图表确实用了项目材质。
        if (test) ChartCanvasAntialiasing.OffscreenMultisamplingEnabled = false;
        var clone = Instantiate(runtimePrefab, transform);
        ((RectTransform)clone.transform).anchoredPosition = new Vector2(120f, -170f);
        yield return new WaitForSecondsRealtime(0.4f);
        if (!test) yield break;

        // 两个真实图表应同时使用网格图层和原有材质引用。
        int authoredObjects = 0;
        int styledBatches = 0;
        int visible = 0;
        foreach (var item in GetComponentsInChildren<Transform>(true))
        {
            // 在运行程序中统计全部对象，不能依赖只在编辑器存在的组件类型。
            if (item.gameObject.CompareTag("EditorOnly")) authoredObjects++;
        }
        foreach (var chart in GetComponentsInChildren<PlotChart>())
        {
            // 展示出来的系列必须可以追溯到编译的定义。
            if (chart.Definition && chart.Series.Count == 1) visible++;
            foreach (var graphic in chart.GetComponentsInChildren<ChartGeometryGraphic>())
                if (graphic.material == overriddenMaterial && HasMesh(graphic)) styledBatches++;
        }

        // 统一记录实际图表和材质数，供两种 Unity 版本的外部脚本对照。
        bool passed = authoredObjects == 0 && visible == 2 && styledBatches >= 2;
        Debug.Log($"JCHART AUTHORING PLAYER charts={visible} materialBatches={styledBatches} editorObjects={authoredObjects} passed={passed}");
        Application.Quit(passed ? 0 : 1);
    }

    /// <summary>检查该图层确实已提交包含有效顶点的网格。</summary>
    /// <param name="graphic">当前实际处于活动状态的渲染组件。</param>
    /// <returns>图表分批网格含有可绘制顶点时返回 true。</returns>
    private static bool HasMesh(ChartGeometryGraphic graphic)
    {
        // 旧版 Unity 通过库实际持有的上传网格验证顶点。
#if UNITY_2021_3_OR_NEWER
        var mesh = graphic.canvasRenderer.GetMesh();
#else
        const BindingFlags members = BindingFlags.Instance | BindingFlags.NonPublic;
        var upload = typeof(ChartGeometryGraphic).GetField("_upload", members)?.GetValue(graphic);
        var mesh = upload?.GetType().GetProperty("UploadedMesh", members)?.GetValue(upload) as Mesh;
#endif
        return mesh && mesh.vertexCount >= 3;
    }
}

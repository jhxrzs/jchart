using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using JChart;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
///  在独立 Unity Player 验证网格对象、几何缓冲和 uGUI 扩展。
/// </summary>
public sealed class JChartMeshValidation : MonoBehaviour
{
    /// <summary>当前回归是否失败。</summary>
    private bool _failed;

    /// <summary>在命令行请求时启动独立回归。</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Launch()
    {
        // 普通示例入口保留原有行为。
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-verify-jchart-mesh") == -1) return;

        // 初始化运行态检查。
        new GameObject("JChart mesh runtime validation").AddComponent<JChartMeshValidation>();
    }

    /// <summary>比较动态网格和 uGUI 原有路径，并验证销毁。</summary>
    /// <returns>等待 Canvas 重建并验证网格生命周期的协程。</returns>
    private IEnumerator Start()
    {
        // 让样例完成布局，并停用样例数据生成器。
        yield return null;
        var producer = FindAnyObjectByType<TestChart>();
        producer.enabled = false;
        var chart = FindAnyObjectByType<Vector2LineChart>();
        var line = chart.GetComponentInChildren<Vector2LineRender>();
        var area = chart.GetComponentInChildren<LinAreaRender>();
        chart.Clear();
        chart.AddPoints(new[] { new Vector2(0, -0.7f), new Vector2(1, 0.66f), new Vector2(2, 0.3f), new Vector2(3, -0.43f) });
        yield return new WaitForSecondsRealtime(0.12f);

        // 动态网格以点对存储，并拥有与旧路径相同数量的三角形。
        var lineMesh = OwnedMesh(line, "_lineMesh");
        var areaMesh = OwnedMesh(area, "_areaMesh");
        var submittedLine = line.canvasRenderer.GetMesh();
        var submittedArea = area.canvasRenderer.GetMesh();
        Check(lineMesh && areaMesh && lineMesh.name == "JChart UI Mesh" && areaMesh.name == "JChart UI Mesh"
            && lineMesh != areaMesh && lineMesh.vertexCount == 8 && areaMesh.vertexCount == 8
            && lineMesh.GetIndexCount(0) == 18 && areaMesh.GetIndexCount(0) == 18
            && submittedLine && submittedLine.vertexCount == 8 && submittedArea && submittedArea.vertexCount == 8,
            "折线和面积各持有自己的索引网格");
        if (_failed) { Application.Quit(1); yield break; }

        // 记录旧画面，等点数相同的新数据交给原网格。
        var firstStroke = lineMesh.vertices;
        chart.AddPoint(new Vector2(2, -0.33f));
        yield return new WaitForSecondsRealtime(0.12f);
        Check(OwnedMesh(line, "_lineMesh") == lineMesh && OwnedMesh(area, "_areaMesh") == areaMesh
            && !firstStroke.SequenceEqual(lineMesh.vertices) && line.canvasRenderer.GetMesh().vertices.SequenceEqual(lineMesh.vertices),
            "点数相同的更新复用网格但替换顶点");

        // 空网格特效使 uGUI 使用 VertexHelper，便于比较原始三角形顺序和材质坐标。
        var indexedLine = Flatten(lineMesh);
        var indexedArea = Flatten(areaMesh);
        var lineEffect = line.gameObject.AddComponent<Shadow>();
        var areaEffect = area.gameObject.AddComponent<Shadow>();
        lineEffect.enabled = false;
        areaEffect.enabled = false;
        line.SetVerticesDirty();
        area.SetVerticesDirty();
        yield return new WaitForEndOfFrame();
        var legacyLine = line.canvasRenderer.GetMesh();
        var legacyArea = area.canvasRenderer.GetMesh();
        Check(LineMatches(indexedLine, Flatten(legacyLine)) && LineMatches(indexedArea, Flatten(legacyArea)),
            "折线与面积的三角形位置、UV、颜色和法线与 VertexHelper 一致");

        // 阴影实际打开后应追加用于阴影的三角形。
        lineEffect.enabled = true;
        yield return new WaitForEndOfFrame();
        Check(line.canvasRenderer.GetMesh().GetIndexCount(0) == 36, "uGUI Shadow 继续处理同一折线的几何");

        // 创建一个保持布局的遮罩容器，让折线使用 uGUI 的模板材质。
        var rect = new GameObject("Mesh regression mask", typeof(RectTransform), typeof(Image), typeof(Mask));
        var oldParent = chart.transform.parent;
        rect.transform.SetParent(oldParent, false);
        var maskRect = (RectTransform)rect.transform;
        maskRect.anchorMin = Vector2.zero;
        maskRect.anchorMax = Vector2.one;
        maskRect.offsetMin = Vector2.zero;
        maskRect.offsetMax = Vector2.zero;
        rect.GetComponent<Mask>().showMaskGraphic = false;
        chart.transform.SetParent(maskRect, false);
        Destroy(lineEffect);
        Destroy(areaEffect);
        yield return null;
        line.SetVerticesDirty();
        area.SetVerticesDirty();
        yield return new WaitForEndOfFrame();
        Check(OwnedMesh(line, "_lineMesh") == lineMesh && line.canvasRenderer.GetMesh().vertexCount == 8
            && line.materialForRendering.GetInt("_Stencil") > 0,
            "移除网格特效后恢复动态网格，并继承父级 Mask 材质");

        // 验证急转能生成补面，并且能在不改变点数时翻转补面方向。
        yield return VerifySharpJoin(chart, line, lineMesh);

        // 更新被排队后销毁图表，检查两个运行时网格都释放。
        chart.AddPoint(new Vector2(5, 0.44f));
        Destroy(chart.gameObject);
        yield return null;
        yield return new WaitForEndOfFrame();
        Check(!lineMesh && !areaMesh, "销毁图表释放两个 Mesh 对象");

        // 使用非零退出码报告回归失败。
        Debug.Log($"JCHART MESH DONE failed={_failed}");
        Application.Quit(_failed ? 1 : 0);
    }

    /// <summary>验证左右急转的真实补面和 uGUI 兼容路径。</summary>
    /// <param name="chart">具有样例预制体的原折线图。</param>
    /// <param name="line">持有动态描边的组件。</param>
    /// <param name="lineMesh">进入测试时组件已拥有的网格。</param>
    /// <returns>等待两种转向和网格特效提交。</returns>
    private IEnumerator VerifySharpJoin(Vector2LineChart chart, Vector2LineRender line, Mesh lineMesh)
    {
        // 两端的宽横坐标范围让中心的两段形成真实的急转。
        var points = new[] { new Vector2(-4f, 0f), new Vector2(-0.06f, -2f), new Vector2(0f, 2f),
            new Vector2(0.06f, -2f), new Vector2(4f, 0f) };
        chart.Clear();
        chart.AddPoints(points);
        yield return new WaitForSecondsRealtime(0.14f);
        Check(OwnedMesh(line, "_lineMesh") == lineMesh && lineMesh.vertexCount == 11 &&
            lineMesh.GetIndexCount(0) == 27, "独立折线急转额外提交一个补面三角形");

        // 镜像顶点让补面切换到另一侧，点数、顶点数和索引数保持一致。
        var firstIndices = lineMesh.GetTriangles(0);
        foreach (var point in points)
        {
            // 沿原有数据入口原位更新同一横坐标。
            chart.AddPoint(new Vector2(point.x, -point.y));
        }
        yield return new WaitForSecondsRealtime(0.14f);
        Check(OwnedMesh(line, "_lineMesh") == lineMesh && lineMesh.vertexCount == 11 &&
            lineMesh.GetIndexCount(0) == 27 && !firstIndices.SequenceEqual(lineMesh.GetTriangles(0)),
            "镜像急转重新上传绕序，继续复用动态网格");

        // 即使由 uGUI 接管网格，也应读取同样的补面和公共顶点。
        var mirrored = Flatten(lineMesh);
        var effect = line.gameObject.AddComponent<Shadow>();
        effect.enabled = false;
        line.SetVerticesDirty();
        yield return new WaitForEndOfFrame();
        Check(LineMatches(mirrored, Flatten(line.canvasRenderer.GetMesh())),
            "独立折线急转的 VertexHelper 几何和动态网格一致");
        Destroy(effect);
    }

    /// <summary>读取组件持有的 Mesh，独立于 CanvasRenderer 返回的网格。</summary>
    /// <param name="graphic">持有动态网格的 uGUI 组件。</param>
    /// <param name="fieldName">组件中网格持有器字段的名称。</param>
    /// <returns>组件实际拥有的 Mesh 实例。</returns>
    private static Mesh OwnedMesh(Graphic graphic, string fieldName)
    {
        // 回归代码通过反射检查所有权，不向运行时包暴露调试接口。
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var owner = graphic.GetType().GetField(fieldName, flags).GetValue(graphic);
        return (Mesh)owner.GetType().GetField("_mesh", flags).GetValue(owner);
    }

    /// <summary>用三角形顺序展开顶点，核对共享索引和逐段顶点。</summary>
    /// <param name="mesh">需要展开三角形的待测网格。</param>
    /// <returns>按三角形索引顺序排列的顶点属性。</returns>
    private static (Vector3 pos, Vector2 uv, Color32 color, Vector3 normal)[] Flatten(Mesh mesh)
    {
        // 将原始顶点属性套用到同一个三角形索引顺序。
        var positions = mesh.vertices;
        var uvs = mesh.uv;
        var colors = mesh.colors32;
        var normals = mesh.normals;
        return mesh.GetTriangles(0).Select(i => (positions[i], uvs[i], colors[i], normals[i])).ToArray();
    }

    /// <summary>比较浮点几何与精确的颜色值。</summary>
    /// <param name="expected">作为基准的三角形顶点属性。</param>
    /// <param name="actual">需要对照检查的三角形顶点属性。</param>
    /// <returns>三角形顺序和顶点属性都符合检查条件时返回 true。</returns>
    private static bool LineMatches((Vector3 pos, Vector2 uv, Color32 color, Vector3 normal)[] expected,
        (Vector3 pos, Vector2 uv, Color32 color, Vector3 normal)[] actual)
    {
        // 浮点允许最后一位舍入差异。
        return expected.Length == actual.Length && expected.Zip(actual, (a, b) =>
            Vector3.Distance(a.pos, b.pos) < 0.005f && Vector2.Distance(a.uv, b.uv) < 0.0001f
            && a.color.Equals(b.color) && a.normal == b.normal).All(equal => equal);
    }

    /// <summary>记录一行可由 Player 日志读取的回归结果。</summary>
    /// <param name="passed">本项检查是否通过。</param>
    /// <param name="description">写入 Player 日志的检查说明。</param>
    private void Check(bool passed, string description)
    {
        // 继续其他检查，以保留失败上下文。
        _failed |= !passed;
        if (passed) Debug.Log($"JCHART MESH PASS {description}");
        else Debug.LogError($"JCHART MESH FAIL {description}");
    }
}

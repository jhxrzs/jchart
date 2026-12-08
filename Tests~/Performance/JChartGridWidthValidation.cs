using System;
using System.Collections;
using System.Reflection;
using JH;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
///  确认屏幕像素下限能保住细网格线，并验证曲线边距。
/// </summary>
public sealed class JChartGridWidthValidation : MonoBehaviour
{
    /// <summary>用于读取网格线覆盖率的正方形渲染目标大小。</summary>
    private const int TargetSize = 128;

    /// <summary>给独立测试摄像机使用的图层。</summary>
    private const int GridLayer = 30;

    /// <summary>当前回归是否观察到问题。</summary>
    private bool _failed;

    /// <summary>在命令行请求时运行网格线回归。</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Launch()
    {
        // 普通样例运行只显示原有图表。
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-verify-jchart-grid-width") == -1) return;
        Application.runInBackground = true;
        new GameObject("JChart grid width verification").AddComponent<JChartGridWidthValidation>();
    }

    /// <summary>运行屏幕缩放采样和图表上下边界检查。</summary>
    /// <returns>等待样例和网格线完成重建的协程。</returns>
    private IEnumerator Start()
    {
        // 等待样例生成轴线实例后停止生产者，保留真实预制体的材质配置。
        yield return null;
        yield return null;
        FindAnyObjectByType<TestChart>().enabled = false;
        var chart = FindAnyObjectByType<Vector2LineChart>();
        yield return new WaitForSecondsRealtime(0.12f);

        // 确认样例实际使用了带像素下限的水平网格线材质。
        var grid = chart.GetComponentsInChildren<BasicDividingLineRender>();
        var axis = Array.Find(grid, item => item.GetType() == typeof(BasicDividingLineRender));
        var divisionLine = axis ? axis.GetComponentInChildren<BasicDivisionLine>() : null;
        var graphic = divisionLine ? divisionLine.GetComponent<Image>() : null;
        var material = graphic ? graphic.material : null;
        bool configured = material && material.HasProperty("_MinPixelWidth") &&
            Mathf.Approximately(material.GetFloat("_MinPixelWidth"), 1.5f);
        Check(configured, "预制体默认启用 1.5 屏幕像素的网格线材质");
        if (configured)
            CheckRasterCoverage(material.shader);

        // 在真实图表中比较零边距和预留一倍线宽时的描边包围盒。
        yield return CheckStrokeMargin(chart);

        // 用独立进程的退出状态向运行脚本报告验证结果。
        Debug.Log($"JCHART GRID WIDTH DONE failed={_failed}");
        Application.Quit(_failed ? 1 : 0);
    }

    /// <summary>读取不同缩放和像素位置下的实际着色覆盖率。</summary>
    /// <param name="shader">样例使用的网格线着色器。</param>
    private void CheckRasterCoverage(Shader shader)
    {
        // 使用独立图层的正交摄像机模拟 Scene 视图缩放和像素位置变化。
        var cameraObject = new GameObject("Grid Width Camera", typeof(Camera));
        var camera = cameraObject.GetComponent<Camera>();
        camera.transform.position = new Vector3(0f, 0f, -10f);
        camera.orthographic = true;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Color.black;
        camera.cullingMask = 1 << GridLayer;
        camera.allowHDR = false;
        camera.allowMSAA = false;
        var target = RenderTexture.GetTemporary(TargetSize, TargetSize, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
        camera.targetTexture = target;
        var readback = new Texture2D(TargetSize, TargetSize, TextureFormat.RGB24, false, true);

        // 构造与预制体 Image 等价的白色网格线，其他内容不进入此摄像机。
        var canvasObject = new GameObject("Grid Width Canvas", typeof(RectTransform), typeof(Canvas));
        canvasObject.layer = GridLayer;
        canvasObject.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        var lineObject = new GameObject("Grid Width Image", typeof(RectTransform), typeof(Image));
        lineObject.layer = GridLayer;
        lineObject.transform.SetParent(canvasObject.transform, false);
        var image = lineObject.GetComponent<Image>();
        var material = new Material(shader);
        image.material = material;

        // 同一组资源用于所有光栅结果，出现异常时也统一释放。
        try
        {
            // 横向和纵向都在三个缩放等级及不同的亚像素相位下采样。
            foreach (bool vertical in new[] { false, true })
            {
                // 两种方向跟随材质的本地关键字，复用同一组像素判定。
                material.SetFloat("_Vertical", vertical ? 1f : 0f);
                if (vertical) material.EnableKeyword("_VERTICAL_ON");
                else material.DisableKeyword("_VERTICAL_ON");

                // 极细的原始 Image 提供能漏掉整条线的对照组。
                image.rectTransform.sizeDelta = vertical ? new Vector2(0.05f, 100f) : new Vector2(100f, 0.05f);
                float smallestWithoutFloor = float.PositiveInfinity;
                float smallestWithFloor = float.PositiveInfinity;
                foreach (float zoom in new[] { 32f, 64f, 128f })
                {
                    // 将线条中心逐次移动四分之一画面像素。
                    camera.orthographicSize = zoom;
                    for (int phase = 0; phase < 4; phase++)
                    {
                        float position = phase * 0.25f * 2f * zoom / TargetSize;
                        image.rectTransform.localPosition = vertical ? new Vector3(position, 0f) : new Vector3(0f, position);

                        // 同一像素相位分别读取关闭和开启像素下限的输出。
                        material.SetFloat("_MinPixelWidth", 0f);
                        smallestWithoutFloor = Mathf.Min(smallestWithoutFloor, ReadCoverage(camera, readback, vertical));
                        material.SetFloat("_MinPixelWidth", 1.5f);
                        smallestWithFloor = Mathf.Min(smallestWithFloor, ReadCoverage(camera, readback, vertical));
                    }
                }

                // 对照组至少有一次近乎消失；启用下限后，所有相位都至少覆盖约一个像素。
                Check(smallestWithoutFloor < 0.25f && smallestWithFloor >= 1.1f,
                    $"{(vertical ? "竖线" : "横线")}最弱覆盖率由 {smallestWithoutFloor:F2} 提高为 {smallestWithFloor:F2} 像素");

                // 检查下限不会覆盖原本已足够粗的线宽设定。
                camera.orthographicSize = 64f;
                image.rectTransform.localPosition = Vector3.zero;
                image.rectTransform.sizeDelta = vertical ? new Vector2(4f, 100f) : new Vector2(100f, 4f);
                material.SetFloat("_MinPixelWidth", 0f);
                float nativeCoverage = ReadCoverage(camera, readback, vertical);
                material.SetFloat("_MinPixelWidth", 1.5f);
                float adjustedCoverage = ReadCoverage(camera, readback, vertical);
                Check(Mathf.Abs(nativeCoverage - adjustedCoverage) <= 0.15f,
                    $"{(vertical ? "竖线" : "横线")}原有 {nativeCoverage:F2} 像素线宽保持为 {adjustedCoverage:F2} 像素");
            }

            // 每个虚线周期短于一个像素时，剩下按覆盖率计算的连续亮度。
            image.rectTransform.sizeDelta = new Vector2(8f, 0.05f);
            material.SetFloat("_Vertical", 0f);
            material.DisableKeyword("_VERTICAL_ON");
            material.SetFloat("_DotCount", 30f);
            float dashCoverage = ReadCoverage(camera, readback, false);
            Check(dashCoverage > 0.5f && dashCoverage < 1f,
                $"亚像素虚线覆盖 {dashCoverage:F2} 像素，保留半占空比的可见性");

            // 给同一条恢复为实线的细线加矩形遮罩，确认扩张仍遵守裁切。
            var mask = new GameObject("Grid Rect Mask", typeof(RectTransform), typeof(RectMask2D));
            mask.layer = GridLayer;
            var maskRect = (RectTransform)mask.transform;
            maskRect.SetParent(canvasObject.transform, false);
            maskRect.sizeDelta = new Vector2(24f, 24f);
            image.rectTransform.SetParent(maskRect, false);
            image.rectTransform.localPosition = Vector3.zero;
            image.rectTransform.sizeDelta = new Vector2(100f, 0.05f);
            material.SetFloat("_DotCount", 0f);
            float inside = ReadCoverage(camera, readback, false);
            float outside = ReadCoverage(camera, readback, false, 20);
            Check(inside >= 1.1f && outside < 0.05f, $"矩形遮罩内覆盖 {inside:F2} 像素，外侧覆盖 {outside:F2} 像素");
        }
        finally
        {
            // 释放测试用摄像机、材质和纹理，原样例保留自己的资源。
            camera.targetTexture = null;
            RenderTexture.ReleaseTemporary(target);
            Destroy(readback);
            Destroy(material);
            Destroy(canvasObject);
            Destroy(cameraObject);
        }
    }

    /// <summary>从屏幕中心横切线条，累计颜色覆盖量。</summary>
    /// <param name="camera">用于渲染独立网格的测试摄像机。</param>
    /// <param name="readback">读回目标纹理时复用的缓冲。</param>
    /// <param name="vertical">是否读取竖线的横向截面。</param>
    /// <param name="offsetAlong">沿线条长度方向相对于中心的取样偏移。</param>
    /// <returns>颜色覆盖量折算成的屏幕像素数。</returns>
    private static float ReadCoverage(Camera camera, Texture2D readback, bool vertical, int offsetAlong = 0)
    {
        // 完成 uGUI 重建后读取同一渲染目标。
        Canvas.ForceUpdateCanvases();
        camera.Render();
        var previous = RenderTexture.active;
        RenderTexture.active = camera.targetTexture;
        readback.ReadPixels(new Rect(0, 0, TargetSize, TargetSize), 0, 0);
        RenderTexture.active = previous;

        // 在选定的长轴位置取样，沿线条厚度方向累计颜色。
        var colors = readback.GetPixels32();
        int center = TargetSize / 2;
        int position = center + offsetAlong;
        float coverage = 0f;
        for (int index = center - 8; index <= center + 8; index++)
            coverage += colors[vertical ? position * TargetSize + index : index * TargetSize + position].r / 255f;
        return coverage;
    }

    /// <summary>比较零边距和实际预留空白时的曲线超出量。</summary>
    /// <param name="chart">独立验证工程样例中的折线图。</param>
    /// <returns>等待两组边界投影提交的协程。</returns>
    private IEnumerator CheckStrokeMargin(Vector2LineChart chart)
    {
        // 让两个端点位于固定 Y 范围的最上边缘。
        var boundary = chart.GetComponent<BoundaryHandler>();
        var line = chart.GetComponentInChildren<Vector2LineRender>();
        var top = typeof(BoundaryHandler).GetField("top", BindingFlags.Instance | BindingFlags.NonPublic);
        var width = typeof(Vector2LineRender).GetField("lineWidth", BindingFlags.Instance | BindingFlags.NonPublic);
        boundary.customYRange = true;
        boundary.yCustomRange = new Vector2(-1.5f, 1.5f);
        top.SetValue(boundary, 0f);
        chart.Clear();
        chart.AddPoints(new[] { new Vector2(0f, 1.5f), new Vector2(1f, 1.5f) });
        yield return new WaitForSecondsRealtime(0.12f);
        var unpaddedMesh = line.canvasRenderer.GetMesh();
        float unpaddedY = unpaddedMesh ? unpaddedMesh.bounds.max.y : float.NaN;

        // 预留一倍线宽，覆盖描边允许的最大连接偏移。
        float margin = (float)width.GetValue(line);
        top.SetValue(boundary, margin);
        chart.Refresh();
        yield return new WaitForSecondsRealtime(0.12f);
        var paddedMesh = line.canvasRenderer.GetMesh();
        float paddedY = paddedMesh ? paddedMesh.bounds.max.y : float.NaN;
        float height = line.rectTransform.rect.height;
        Check(unpaddedY > height && paddedY <= height,
            $"顶部边距 {margin:F1} 让描边从超出 {unpaddedY - height:F2} 变为留出 {height - paddedY:F2} 局部单位");
    }

    /// <summary>记录网格回归中的一项断言。</summary>
    /// <param name="passed">该项断言是否通过。</param>
    /// <param name="description">写入 Player 日志的说明。</param>
    private void Check(bool passed, string description)
    {
        // 记录失败并继续检查其余角度和边界配置。
        _failed |= !passed;
        if (passed) Debug.Log($"JCHART GRID WIDTH PASS {description}");
        else Debug.LogError($"JCHART GRID WIDTH FAIL {description}");
    }
}

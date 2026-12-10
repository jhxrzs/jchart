using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>从真实 Player 中捕获画廊所有页面的图形和文字。</summary>
public sealed class JChartGalleryVisualProbe : MonoBehaviour
{
    /// <summary>比较使用的实际输出宽度。</summary>
    private const int Width = 1440;

    /// <summary>比较使用的实际输出高度。</summary>
    private const int Height = 900;

    /// <summary>在明确选择对照时切换到正式画廊场景。</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Launch()
    {
        // 其他验证或用户直接打开 Player 时不写入图像文件。
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-jchart-gallery-visual") < 0) return;
        var probe = new GameObject("JChart Gallery Visual Probe").AddComponent<JChartGalleryVisualProbe>();
        DontDestroyOnLoad(probe.gameObject);
    }

    /// <summary>按独立场景的正常导航绘制并记录全部页面。</summary>
    /// <returns>等待真实图表完成 Canvas 重建的协程。</returns>
    private IEnumerator Start()
    {
        // 输出目录由当前对照实验的环境变量给出。
        Application.runInBackground = true;
        string directory = Environment.GetEnvironmentVariable("JCHART_GALLERY_CAPTURES");
        if (string.IsNullOrWhiteSpace(directory)) throw new InvalidOperationException("缺少 JCHART_GALLERY_CAPTURES。");
        Directory.CreateDirectory(directory);
        yield return SceneManager.LoadSceneAsync("ChartGallerySample");
        yield return new WaitForSecondsRealtime(0.2f);

        // 让同一个真实画廊 Canvas 绘制到指定像素大小的相机目标。
#if UNITY_2022_2_OR_NEWER
        var gallery = FindAnyObjectByType<ChartGallerySample>();
#else
        var gallery = FindObjectOfType<ChartGallerySample>();
#endif
        var canvas = gallery.GetComponentInChildren<Canvas>();
        var camera = gallery.GetComponentInChildren<Camera>();
        camera.renderingPath = RenderingPath.Forward;
        camera.cullingMask = -1;
        camera.enabled = false;
        camera.allowMSAA = true;
        QualitySettings.antiAliasing = 4;
        var target = new RenderTexture(Width, Height, 24) { antiAliasing = 4 };
        var resolved = new RenderTexture(Width, Height, 0);
        var screenshot = new Texture2D(Width, Height, TextureFormat.RGB24, false);
        camera.targetTexture = target;
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = camera;
        canvas.planeDistance = 1f;

        // 通过与用户点击按钮相同的入口打开每一页。
        for (int index = 0; index < gallery.PageCount; index++)
        {
            // 等到轴标签、数据和图形全部提交后读取实际相机像素。
            string id = gallery.PageIdAt(index);
            if (!gallery.Select(id)) throw new InvalidOperationException($"无法打开样例 {id}。");
            yield return new WaitForSecondsRealtime(0.11f);
            Capture(camera, target, resolved, screenshot, Path.Combine(directory, id + ".rgb"));
        }

        // 对照程序不保留此次采样除图像外的渲染资源。
        camera.targetTexture = null;
        Destroy(target);
        Destroy(resolved);
        Destroy(screenshot);
        Debug.Log($"JCHART AUTHORING VISUAL pages={gallery.PageCount}");
        Application.Quit(gallery.PageCount == 34 ? 0 : 1);
    }

    /// <summary>将当前页面提交到指定的相机目标并导出像素。</summary>
    /// <param name="camera">画廊自带的实际显示相机。</param>
    /// <param name="target">实际颜色和深度渲染目标。</param>
    /// <param name="resolved">读取 RGB 像素之前用于解析的单采样目标。</param>
    /// <param name="image">各页复用的像素读取纹理。</param>
    /// <param name="path">当前页面的输出文件。</param>
    private static void Capture(Camera camera, RenderTexture target, RenderTexture resolved, Texture2D image, string path)
    {
        // 即使验证窗口在后台，也主动提交并读取实际相机画面。
        var previous = RenderTexture.active;
        try
        {
            // 先完成 UI 重建，再解析相机所在的绘制目标。
            Canvas.ForceUpdateCanvases();
            camera.Render();
            Graphics.Blit(target, resolved);
            RenderTexture.active = resolved;
            image.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            // 原始 RGB24 像素在对照工具中统一转换，不改变 Player 的包依赖。
            File.WriteAllBytes(path, image.GetRawTextureData());
        }
        finally
        {
            // 每页捕获后恢复原来的渲染目标。
            RenderTexture.active = previous;
        }
    }
}

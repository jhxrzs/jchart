#if UNITY_2020_2_OR_NEWER
using System;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>构建专门用于整帧 CPU 和 GPU 对照的 Windows Player。</summary>
public static class JChartAuthoringBenchmarkBuild
{
    /// <summary>准备同一独立压力测试场景并构建实际 Player。</summary>
    public static void Build()
    {
        // 所有产物均由独立工程提供，测试时开启 Unity 的实际帧计时。
        string output = Environment.GetEnvironmentVariable("JCHART_BENCH_PLAYER");
        if (string.IsNullOrEmpty(output)) throw new InvalidOperationException("缺少 JCHART_BENCH_PLAYER。");
        PlayerSettings.enableFrameTimingStats = true;
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var camera = new GameObject("Benchmark camera", typeof(Camera)).GetComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.cullingMask = 0;
        camera.backgroundColor = new Color32(18, 27, 40, 255);
        new GameObject("Benchmark", typeof(JChartAuthoringBenchmarkProbe));

        // 让两版 Player 测试用完全相同的图、分辨率和渲染入口。
        const string path = "Assets/JChartAuthoringBenchmark/JChartAuthoringBenchmark.unity";
        EditorSceneManager.SaveScene(scene, path);
        var report = BuildPipeline.BuildPlayer(new[] { path }, output, BuildTarget.StandaloneWindows64,
            BuildOptions.Development);
        if (report.summary.result != BuildResult.Succeeded)
            throw new InvalidOperationException($"压力测试构建结果 {report.summary.result}。");
    }
}
#endif

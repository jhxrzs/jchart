using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;

/// <summary>
///  在独立验证工程中检查样例并生成对应提交的 Windows Player。
/// </summary>
public static class JChartValidationEditor
{
    /// <summary>Package Manager 导入示例后的场景路径。</summary>
    private const string ScenePath = "Assets/Samples/JH_Chart/1.0.0/LineChartSample/LineChartSample.unity";

    /// <summary>打开示例并检查场景的脚本引用。</summary>
    public static void Open()
    {
        // 检查整个场景的组件，包含默认不激活的子对象。
        var scene = EditorSceneManager.OpenScene(ScenePath);
        var missing = scene.GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<UnityEngine.Transform>(true))
            .Sum(item => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(item.gameObject));

        // 有缺失脚本的场景不能用于基准。
        if (missing != 0) throw new InvalidOperationException($"The sample has {missing} missing scripts.");
        UnityEngine.Debug.Log($"JCHART IMPORT PASS {scene.path}, missing scripts = {missing}");
    }

    /// <summary>构建使用相同诊断设置的 Windows Player。</summary>
    public static void Build()
    {
        // 构建前检查独立工程已导入场景。
        Open();

        // 批处理为每个提交指定不同的输出路径。
        string output = Environment.GetEnvironmentVariable("JCHART_VALIDATION_BUILD");
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = string.IsNullOrEmpty(output) ? "ValidationBuild/JChartValidation.exe" : output,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.Development
        });

        // 将构建失败传递给批处理，让后续基准停止。
        if (report.summary.result != BuildResult.Succeeded)
            throw new InvalidOperationException($"Player build failed: {report.summary.result}");
        UnityEngine.Debug.Log("JCHART BUILD PASS");
    }
}

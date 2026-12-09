using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UpmPackageInfo = UnityEditor.PackageManager.PackageInfo;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>从安装包的实际文件构建跨版本验证 Player。</summary>
public static class JChartCompatibilityBuild
{
    /// <summary>包含核查入口和按包清单导入的样例的临时目录。</summary>
    private const string AssetRoot = "Assets/JChartCompatibility";

    /// <summary>向批处理报告当前已解析的 TMP Essential Resources 包的位置。</summary>
    public static void LocateEssentials()
    {
        // Unity 6 的 TMP 迁移包没有资源，实际文件位于 uGUI 包内。
        var essentials = new[] { "com.unity.textmeshpro", "com.unity.ugui" }
            .Select(name => UpmPackageInfo.FindForAssetPath($"Packages/{name}/package.json"))
            .Where(info => info != null)
            .Select(info => Path.Combine(info.resolvedPath, "Package Resources", "TMP Essential Resources.unitypackage"))
            .FirstOrDefault(File.Exists);
        if (essentials == null) throw new FileNotFoundException("TMP Essential Resources");
        Debug.Log($"JCHART TMP ESSENTIALS {essentials}");
    }

    /// <summary>在独立工程中验证资源并构建四个样例。</summary>
    public static void Run()
    {
        // 先验证 TMP Settings 已实际进入 Resources，缺失资源不能用于运行时测试。
        var tmp = Resources.Load<TMPro.TMP_Settings>("TMP Settings");
        if (!tmp || !TMPro.TMP_Settings.defaultFontAsset)
            throw new FileNotFoundException("TMP Settings or default font asset");

        // 预制体和场景应随包内容原样导入，缺失组件视为安装失败。
        var names = new[] { "LineChartSample", "BarChartSample", "CompositeChartSample", "ChartGallerySample" };
        var scenes = names.Select(name => $"{AssetRoot}/Samples/{name}/{name}.unity").ToArray();
        foreach (string path in scenes)
        {
            // 打开实际样例 YAML，检查当前 Unity 反序列化得到的所有组件。
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            int missing = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Transform>(true))
                .Sum(node => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(node.gameObject));
            if (missing != 0) throw new InvalidOperationException($"{path}: {missing} missing scripts");
        }

        // 在所有验证用编辑器上使用同一 Windows Mono 和图形配置。
#if UNITY_2021_2_OR_NEWER
        PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
#else
        PlayerSettings.SetScriptingBackend(BuildTargetGroup.Standalone, ScriptingImplementation.Mono2x);
#endif
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = Environment.GetEnvironmentVariable("JCHART_COMPAT_PLAYER"),
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.Development
        });

        // 构建失败或 Unity 记录的警告都应进入矩阵核对。
        if (report.summary.result != BuildResult.Succeeded)
            throw new InvalidOperationException($"Build failed: {report.summary.result}");
        // 将构建报告中的每条警告带进日志，避免只看到无法归因的总数。
        foreach (var step in report.steps)
        {
            // Unity 的底层构建步骤也可能提供额外诊断。
            foreach (var message in step.messages)
                if (message.type == LogType.Warning) Debug.Log($"JCHART BUILD WARNING [{step.name}] {message.content}");
        }

        // 保存 Unity 记录的构建结果和总数。
        Debug.Log($"JCHART BUILD PASS unity={Application.unityVersion} warnings={report.summary.totalWarnings}");
    }
}

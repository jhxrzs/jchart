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

    /// <summary>在独立工程中验证资源，并使用选定的脚本后端构建四个样例。</summary>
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

        // 读取独立工程当前的 Windows 脚本后端与裁剪级别。
#if UNITY_2021_2_OR_NEWER
        var standalone = UnityEditor.Build.NamedBuildTarget.Standalone;
#else
        const BuildTargetGroup standalone = BuildTargetGroup.Standalone;
#endif
        var previousBackend = PlayerSettings.GetScriptingBackend(standalone);
        var previousStripping = PlayerSettings.GetManagedStrippingLevel(standalone);

        // 命令行可以指定后端。从编辑器直接运行时使用工程当前设置。
        var backend = previousBackend;
        var backendName = Environment.GetEnvironmentVariable("JCHART_COMPAT_BACKEND");
        if (!string.IsNullOrEmpty(backendName) &&
            (!Enum.TryParse(backendName, true, out backend) ||
             (backend != ScriptingImplementation.Mono2x && backend != ScriptingImplementation.IL2CPP)))
        {
            throw new ArgumentException($"不支持的 Windows 脚本后端 {backendName}。");
        }

        // 通过指定的脚本后端构建包含四个原始场景的 Windows Player。
        BuildReport report;
        try
        {
            // 将脚本后端的切换限定到这一次构建。
            if (backend != previousBackend) PlayerSettings.SetScriptingBackend(standalone, backend);

            // 剔除未使用的框架程序集，并保留工程已经启用的裁剪级别。
            if (PlayerSettings.GetManagedStrippingLevel(standalone) == ManagedStrippingLevel.Disabled)
            {
#if UNITY_2021_2_OR_NEWER
                PlayerSettings.SetManagedStrippingLevel(standalone, ManagedStrippingLevel.Minimal);
#else
                PlayerSettings.SetManagedStrippingLevel(standalone, ManagedStrippingLevel.Low);
#endif
            }

            // 以相同的场景顺序和构建目标验证两个后端。
            report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = Environment.GetEnvironmentVariable("JCHART_COMPAT_PLAYER"),
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.Development
            });
        }
        finally
        {
            // 先恢复脚本后端，再恢复该后端原来的裁剪级别。
            if (PlayerSettings.GetScriptingBackend(standalone) != previousBackend)
                PlayerSettings.SetScriptingBackend(standalone, previousBackend);
            if (PlayerSettings.GetManagedStrippingLevel(standalone) != previousStripping)
                PlayerSettings.SetManagedStrippingLevel(standalone, previousStripping);
        }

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
        Debug.Log($"JCHART BUILD PASS unity={Application.unityVersion} backend={backend} warnings={report.summary.totalWarnings}");
    }
}

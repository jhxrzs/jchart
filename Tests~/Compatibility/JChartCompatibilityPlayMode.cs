using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>用真实的 Unity Play Mode 复用安装包的场景回归。</summary>
[InitializeOnLoad]
public static class JChartCompatibilityPlayMode
{
    /// <summary>使验证跨过 Unity 进入或退出 Play Mode 时的程序集重新加载。</summary>
    private const string ExitKey = "JChartCompatibilityPlayMode.Exit";

    /// <summary>让编辑器启动时登记的导入和搜索任务先用完当前更新周期。</summary>
    private static double _enterAfter;

    /// <summary>在测试进程内自动接收运行时回归的日志和模式变化。</summary>
    static JChartCompatibilityPlayMode()
    {
        // 独立的命令行开关只影响本次实际验收工程。
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-jchart-compatibility-playmode") < 0) return;
        Application.logMessageReceived += Observe;
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
    }

    /// <summary>从原始折线样例进入 Play Mode，后续场景由运行时测试切换。</summary>
    public static void Run()
    {
        // 用与 Windows Player 相同的路径注册四套随包场景。
        var names = new[] { "LineChartSample", "BarChartSample", "CompositeChartSample", "ChartGallerySample" };
        var scenes = new EditorBuildSettingsScene[names.Length];
        for (int index = 0; index < scenes.Length; index++)
        {
            // 默认安装位置与兼容性检查脚本的样例目录一致。
            string name = names[index];
            scenes[index] = new EditorBuildSettingsScene($"Assets/JChartCompatibility/Samples/{name}/{name}.unity", true);
        }

        // 等待首次 Play Mode 逻辑执行，退出状态随程序集重载保留。
        EditorBuildSettings.scenes = scenes;
        EditorSceneManager.OpenScene(scenes[0].path);
        SessionState.SetInt(ExitKey, -1);

        // 编辑器启动索引完成后再让验证组件接管场景日志。
        _enterAfter = EditorApplication.timeSinceStartup + 2d;
        EditorApplication.update += EnterAfterStartup;
    }

    /// <summary>等待正常的编辑器更新和资产处理完成后进入 Play Mode。</summary>
    private static void EnterAfterStartup()
    {
        // 预留启动队列完成时间，避免把 Unity 自身的搜索初始化计入样例运行。
        if (EditorApplication.timeSinceStartup < _enterAfter || EditorApplication.isUpdating || EditorApplication.isCompiling)
            return;
        EditorApplication.update -= EnterAfterStartup;
        EditorApplication.EnterPlaymode();
    }

    /// <summary>接收四套样例全部运行完毕后报告的真实结果。</summary>
    /// <param name="message">运行时回归日志正文。</param>
    /// <param name="stackTrace">由 Unity 附加的调用栈。</param>
    /// <param name="type">当前消息级别。</param>
    private static void Observe(string message, string stackTrace, LogType type)
    {
        // 只响应处于 Play Mode 的测试结束标记。
        if (!EditorApplication.isPlaying || !message.StartsWith("JCHART COMPATIBILITY DONE", StringComparison.Ordinal)) return;
        int exitCode = message.Contains("failed=False") ? 0 : 1;
        SessionState.SetInt(ExitKey, exitCode);
        EditorApplication.ExitPlaymode();
    }

    /// <summary>在退出 Play Mode 后报告结果并结束独立进程。</summary>
    /// <param name="change">Unity 当前已完成的模式转换。</param>
    private static void OnPlayModeChanged(PlayModeStateChange change)
    {
        // 等编辑时场景恢复完毕再结束测试进程。
        if (change != PlayModeStateChange.EnteredEditMode) return;
        int exitCode = SessionState.GetInt(ExitKey, -1);
        if (exitCode < 0) return;
        SessionState.SetInt(ExitKey, -1);
        Debug.Log($"JCHART EDITOR PLAY MODE {(exitCode == 0 ? "PASS" : "FAIL")} unity={Application.unityVersion}");
        EditorApplication.Exit(exitCode);
    }
}

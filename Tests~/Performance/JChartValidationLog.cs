using System;
using JChart;
using UnityEngine;

/// <summary>收集各个 Player 验证模式发生的 Unity 运行时错误。</summary>
internal static class JChartValidationLog
{
    /// <summary>在场景加载前订阅所有线程的运行时诊断。</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ObservePlayer()
    {
        // 给验证脚本提供独立于日志内容和系统语言的错误标记。
        Application.logMessageReceivedThreaded += MarkFailure;

        // 网格回归检验直绘路径的实际 Canvas 数据，兼容性场景另行检验多采样合成。
        foreach (string argument in Environment.GetCommandLineArgs())
        {
            // 性能基准保持默认的绘制路径。
            if (!argument.StartsWith("-verify-jchart", StringComparison.Ordinal) && argument != "-jchart-end-to-end")
                continue;

            // 验证工具也会编译历史基线，旧包没有离屏设置时沿用它原有的网格路径。
            var chartType = typeof(Vector2LineChart);
            var policy = chartType.Assembly.GetType(chartType.Namespace + ".ChartCanvasAntialiasing");
            policy?.GetProperty("OffscreenMultisamplingEnabled")?.SetValue(null, false);
            break;
        }
    }

    /// <summary>标识需要影响验证进程结论的日志类型。</summary>
    /// <param name="message">Unity 提交的原始诊断。</param>
    /// <param name="stackTrace">调用栈，由 Unity 保留在原始日志中。</param>
    /// <param name="type">诊断级别。</param>
    private static void MarkFailure(string message, string stackTrace, LogType type)
    {
        // 标记使用普通日志，避免递归记录同一条错误。
        if (type is LogType.Error or LogType.Assert or LogType.Exception)
            Debug.Log($"JCHART RUNTIME FAILURE [{type}] {message}");
    }
}

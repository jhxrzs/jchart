using System;
using System.Collections;
using System.Linq;
using JH;
using UnityEngine;

/// <summary>
///  独立验证图表目标刷新率、实时数据视图和组件生命周期。
/// </summary>
public sealed class JChartTimingValidation : MonoBehaviour
{
    /// <summary>
    ///  測试中的固定时间窗口。
    /// </summary>
    private const float SampleSeconds = 1.75f;

    /// <summary>
    ///  测试是否已观察到错误或异常。
    /// </summary>
    private bool _failed;

    /// <summary>
    ///  运行命令行选择的时钟验证。
    /// </summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Launch()
    {
        // 普通运行保留样例行为。
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-verify-jchart-timing") < 0) return;

        // 让应用帧率明显高于图表的两个测试目标。
        Application.runInBackground = true;
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = 120;

        // 将测试生命周期与图表根节点分开。
        new GameObject("JChart timing validation").AddComponent<JChartTimingValidation>();
    }

    /// <summary>
    ///  在测试期间订阅 Unity 错误日志。
    /// </summary>
    private void OnEnable()
    {
        // 让未捕获的组件错误也参与通过判定。
        Application.logMessageReceived += TrackError;
    }

    /// <summary>
    ///  测试结束后注销日志监听。
    /// </summary>
    private void OnDisable()
    {
        // 清理订阅，避免后续重复运行时收到旧回调。
        Application.logMessageReceived -= TrackError;
    }

    /// <summary>
    ///  记录 Unity 中出现的错误。
    /// </summary>
    /// <param name="message">日志文本。</param>
    /// <param name="stack">错误堆栈。</param>
    /// <param name="type">日志级别。</param>
    private void TrackError(string message, string stack, LogType type)
    {
        // 警告与信息继续保留在日志中，但只有错误、断言和异常判为失败。
        if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
            _failed = true;
    }

    /// <summary>
    ///  按顺序检查实时读取、目标刷新率、尺寸变化和重复启停。
    /// </summary>
    /// <returns>驱动时序用例并等待各次刷新提交的协程。</returns>
    private IEnumerator Start()
    {
        // 让样例完成初始化后接管输入。
        yield return null;
        yield return null;
        FindAnyObjectByType<TestChart>().enabled = false;
        var chart = FindAnyObjectByType<Vector2LineChart>();
        var line = chart.GetComponentInChildren<Vector2LineRender>();
        var sort = chart.GetProcessor<SortByX>();
        var view = sort.SortedData;

        // 旧场景序列化数据仍然采用 30 FPS 默认值。
        Check(chart.TargetRenderFrameRate == 30, "现有场景的刷新率默认值为 30 FPS");

        // 捕获监听视图后写入倒序、重复和相邻待删除的点。
        chart.Clear();
        chart.AddPoints(new[]
        {
            new Vector2(5, 50), new Vector2(1, 10), new Vector2(2, 20), new Vector2(3, 30)
        });
        chart.AddPoint(new Vector2(2, 21));
        Check(view.Select(vertex => vertex.x).SequenceEqual(new[] { 1f, 2f, 3f, 5f }) && view[1].y == 21,
            "缓存排序视图同步读到最新乱序和重复写入");
        chart.RemovePoints(point => point.x <= 2);
        Check(view.Select(vertex => vertex.x).SequenceEqual(new[] { 3f, 5f }),
            "按条件批量删除能移除相邻匹配项");

        // timeScale 为零时，目标时钟仍然使用真实时间。
        Time.timeScale = 0f;
        yield return CheckRate(chart, 30);
        chart.TargetRenderFrameRate = 15;
        yield return CheckRate(chart, 15);
        chart.TargetRenderFrameRate = 30;
        Time.timeScale = 1f;

        // 没有新样本时，也要由尺寸变化触发一次正确的重绘。
        var rect = (RectTransform)chart.transform;
        int beforeResize = JChartTimingProbe.Count;
        float oldWidth = line.rectTransform.rect.width;
        rect.sizeDelta += new Vector2(40f, 0f);
        yield return new WaitForSecondsRealtime(0.14f);
        Check(JChartTimingProbe.Count > beforeResize && line.rectTransform.rect.width > oldWidth + 1f,
            "静止图表缩放后提交新尺寸");

        // 将多次取消与重启压入相同的 Unity 帧。
        for (int iteration = 0; iteration < 1000; iteration++)
        {
            // 旧任务取消后，最后一个启用周期应显示最新写入。
            chart.AddPoint(new Vector2(20000 + iteration, 1f));
            chart.enabled = false;
            chart.enabled = true;
        }
        yield return new WaitForSecondsRealtime(0.12f);
        Check(line.NoWidthVertexList[^1].OriginPoint.x == 20999f,
            "一千次快速启停后只保留当前周期的最新画面");

        // 销毁有待刷新请求的图表后确认没有延迟发布。
        Destroy(chart.gameObject);
        yield return null;
        int afterDestroy = JChartTimingProbe.Count;
        yield return new WaitForSecondsRealtime(0.1f);
        Check(!chart && JChartTimingProbe.Count == afterDestroy,
            "销毁后没有额外网格提交");

        // 以独立进程状态汇总验证。
        Debug.Log($"JCHART TIMING DONE failed={_failed}");
        Application.Quit(_failed ? 1 : 0);
    }

    /// <summary>
    ///  连续输入下，测量刷新频率和应用帧数。
    /// </summary>
    /// <param name="chart">被持续写点的图表。</param>
    /// <param name="expected">预计的目标 FPS。</param>
    /// <returns>跨多帧采样的协程。</returns>
    private IEnumerator CheckRate(Vector2LineChart chart, int expected)
    {
        // 开始前记录版本和真实时间。
        double started = Time.realtimeSinceStartupAsDouble;
        int firstRefresh = JChartTimingProbe.Count;
        int frames = 0;

        // 在整个采样窗口内每个应用帧都向图表写点。
        while (Time.realtimeSinceStartupAsDouble < started + SampleSeconds)
        {
            chart.AddPoint(new Vector2(10000 + Time.frameCount, frames));
            frames++;
            yield return null;
        }

        // 容差覆盖真实游戏帧的采样边界。
        double elapsed = Time.realtimeSinceStartupAsDouble - started;
        double rate = (JChartTimingProbe.Count - firstRefresh) / elapsed;
        Check(frames / elapsed > expected && Math.Abs(rate - expected) < 2d,
            $"目标 {expected} FPS，实际 {rate:F2} FPS，Unity 循环 {frames / elapsed:F1} FPS");
    }

    /// <summary>
    ///  将单项结果写入独立 Player 日志。
    /// </summary>
    /// <param name="passed">当前项是否通过。</param>
    /// <param name="description">该项的可读说明。</param>
    private static void Check(bool passed, string description)
    {
        // 错误经统一监听器进入最终判定。
        if (passed) Debug.Log($"JCHART TIMING PASS {description}");
        else Debug.LogError($"JCHART TIMING FAIL {description}");
    }
}

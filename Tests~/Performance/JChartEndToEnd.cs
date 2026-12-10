using System;
using System.Collections;
using System.Reflection;
using JH;
using UnityEngine;
using Stopwatch = System.Diagnostics.Stopwatch;

/// <summary>
///  测量同一批点从写入到 Canvas 接收网格的主线程工作量。
/// </summary>
public sealed class JChartEndToEnd : MonoBehaviour
{
    /// <summary>每个刷新周期写入的样本数。</summary>
    private const int BurstSize = 30;

    /// <summary>每组负载的重复次数。</summary>
    private const int Trials = 17;

    /// <summary>计时前预热的次数。</summary>
    private const int Warmup = 3;

    /// <summary>
    ///  仅在明确请求端到端测量时运行。
    /// </summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Launch()
    {
        // 历史性能回归使用同一份旧折线预制体，其他方式启动仍显示可编辑样例。
        var arguments = Environment.GetCommandLineArgs();
        if (Array.Exists(arguments, argument => argument == "-jchart-end-to-end" ||
            argument == "-jchart-mixed-benchmark" || argument.StartsWith("-verify-jchart", StringComparison.Ordinal)))
            ActivateLegacyFixture();

        // 其余回归由各自的运行入口驱动。
        if (Array.IndexOf(arguments, "-jchart-end-to-end") < 0) return;

        // 固定应用测试环境，图表刷新仍使用包内设置。
        Application.runInBackground = true;
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = 120;

        // 创建独立的运行计时组件。
        new GameObject("End-to-end chart workload").AddComponent<JChartEndToEnd>();
    }

    /// <summary>在测试开始前激活独立折线，使历史基准继续使用正式样例引用的预制体。</summary>
    private static void ActivateLegacyFixture()
    {
        // 两个包版本都从原样例场景查找唯一的数据源组件。
        var sample = FindAnyObjectByType<TestChart>();
        if (!sample) return;
        const BindingFlags fields = BindingFlags.Instance | BindingFlags.NonPublic;
        var legacy = typeof(TestChart).GetField("chart", fields)?.GetValue(sample) as Vector2LineChart;
        if (!legacy) return;

        // 关闭仅当前包提供的编译图表，让标准样例数据源从 Start 写入旧预制体。
        var authored = typeof(TestChart).GetField("authoredChart", fields)?.GetValue(sample) as Component;
        if (authored) authored.gameObject.SetActive(false);
        legacy.gameObject.SetActive(true);
    }

    /// <summary>
    ///  等待画布完成布局后执行各组负载。
    /// </summary>
    /// <returns>驱动各组负载并等待 Canvas 提交的协程。</returns>
    private IEnumerator Start()
    {
        // 等待样例进入稳定运行状态。
        yield return null;
        yield return null;

        // 保留真实样例场景，改用可重复的输入。
        FindAnyObjectByType<TestChart>().enabled = false;
        var chart = FindAnyObjectByType<Vector2LineChart>();
        var line = chart.GetComponentInChildren<Vector2LineRender>();

        // 覆盖小窗口、大窗口降采样和大窗口全量绘制。
        yield return Measure(chart, line, 241, false);
        yield return Measure(chart, line, 10000, false);
        yield return Measure(chart, line, 10000, true);

        // 将全部试验完成写入日志。
        Debug.Log("JCHART E2E DONE");
        Application.Quit(0);
    }

    /// <summary>
    ///  对一组固定窗口与显示配置分别计时。
    /// </summary>
    /// <param name="chart">待测的折线图。</param>
    /// <param name="line">用于验证最终网格内容的折线组件。</param>
    /// <param name="capacity">滚动窗口容量。</param>
    /// <param name="fullRendering">是否绘制全量点。</param>
    /// <returns>逐轮写入数据、确认网格并记录耗时的协程。</returns>
    private static IEnumerator Measure(Vector2LineChart chart, Vector2LineRender line, int capacity, bool fullRendering)
    {
        // 只在测试里改动原有预制体字段。
        typeof(FixedBasicChart<Vector2>).GetField("maxSize", BindingFlags.Instance | BindingFlags.NonPublic)
            .SetValue(chart, capacity);
        typeof(Vector2LineRender).GetField("isFullRendering", BindingFlags.Instance | BindingFlags.NonPublic)
            .SetValue(line, fullRendering);

        // 为各组负载预填相同的窗口。
        var initial = new Vector2[capacity];
        for (int index = 0; index < capacity; index++)
            initial[index] = Point(index);
        chart.Clear();
        chart.AddPoints(initial);
        float next = capacity;

        // 将初始化与预热放在正式测试之前。
        yield return new WaitForSecondsRealtime(0.1f);
        var input = new double[Trials];
        var prepare = new double[Trials];
        var canvas = new double[Trials];
        var combined = new double[Trials];
        var latency = new double[Trials];
        var batch = new Vector2[BurstSize];

        // 预热和正式采样使用相同的写入节奏与网格检查。
        for (int iteration = -Warmup; iteration < Trials; iteration++)
        {
            // 每批使用独立的样本，保持窗口持续淘汰最早的点。
            for (int index = 0; index < batch.Length; index++)
                batch[index] = Point(next++);

            // 记录版本，以便等待真正处理到这一批输入的画面。
            JChartTimingProbe.MeasureCanvas = true;
            int before = JChartTimingProbe.Count;
            long started = Stopwatch.GetTimestamp();
            foreach (var point in batch)
                chart.AddPoint(point);
            long written = Stopwatch.GetTimestamp();

            // 晚于 PreLateUpdate 恢复，在提交后检查曲线包含本批最后一个点。
            float deadline = Time.realtimeSinceStartup + 3f;
            while (JChartTimingProbe.Count == before && Time.realtimeSinceStartup < deadline)
                yield return null;
            JChartTimingProbe.MeasureCanvas = false;
            if (JChartTimingProbe.Count == before || line.NoWidthVertexList.Count == 0 ||
                line.NoWidthVertexList[^1].OriginPoint.x != batch[^1].x)
            {
                // 将未更新或数据版本不正确的帧视为失败。
                Debug.LogError($"JCHART E2E FAIL latest sample {batch[^1].x} was not rendered");
                Application.Quit(1);
                yield break;
            }

            // 确认 CanvasRenderer 确实收到非空曲线网格。
            var mesh = line.canvasRenderer.GetMesh();
            if (!mesh || mesh.vertexCount < 4)
            {
                // 画面缺失时不接受较低的性能数字。
                Debug.LogError("JCHART E2E FAIL canvas mesh is empty");
                Application.Quit(1);
                yield break;
            }

            // 只在正式采样中记录主线程各区间和端到端延迟。
            if (iteration >= 0)
            {
                input[iteration] = Milliseconds(written - started);
                prepare[iteration] = Milliseconds(JChartTimingProbe.Ticks);
                canvas[iteration] = Milliseconds(JChartTimingProbe.CanvasTicks);
                combined[iteration] = input[iteration] + prepare[iteration] + canvas[iteration];
                latency[iteration] = Milliseconds(JChartTimingProbe.Finished - started);
            }

            // 让下一批数据以同样的时间间隔进入两个版本。
            yield return new WaitForSecondsRealtime(1f / 30f);
        }

        // 输出分段中位数、总耗时和实际交付延迟。
        Debug.Log($"JCHART E2E window={capacity} full={fullRendering} input_p50={Median(input):F3} prepare_p50={Median(prepare):F3} canvas_p50={Median(canvas):F3} cpu_p50={Median(combined):F3} cpu_p95={combined[(int)Math.Ceiling(Trials * 0.95) - 1]:F3} latency_p50={Median(latency):F3}");
    }

    /// <summary>生成时间递增且 Y 值变化的确定性点。</summary>
    /// <param name="index">采样索引。</param>
    /// <returns>图表测试点。</returns>
    private static Vector2 Point(float index)
    {
        // 保持与已有微基准同类的变动范围。
        return new Vector2(index, (((long)index * 1741L % 100003) - 50001) / 100003f);
    }

    /// <summary>计算样本中位数。</summary>
    /// <param name="values">当前组的样本。</param>
    /// <returns>排序后位于中间的样本。</returns>
    private static double Median(double[] values)
    {
        // 各组试验次数均为奇数。
        Array.Sort(values);
        return values[values.Length / 2];
    }

    /// <summary>将 Stopwatch 数据转换为毫秒。</summary>
    /// <param name="ticks">Stopwatch 计数。</param>
    /// <returns>耗时的毫秒值。</returns>
    private static double Milliseconds(long ticks)
    {
        // Stopwatch 的频率以秒计。
        return ticks * 1000d / Stopwatch.Frequency;
    }
}

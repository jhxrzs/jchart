#if UNITY_2020_2_OR_NEWER
using System;
using System.Collections;
using System.Reflection;
using JH;
using Unity.Profiling;
using UnityEngine;

/// <summary>以相同输入对照二十张高速刷新图表的实际 Player 性能。</summary>
public sealed class JChartAuthoringBenchmarkProbe : MonoBehaviour, IBarPointMapper<ChartValue>
{
    /// <summary>同时更新的活跃图表数量。</summary>
    private const int ChartCount = 20;

    /// <summary>图表接收采样与提交画面的目标频率。</summary>
    private const int Rate = 30;

    /// <summary>每次测试按帧记录的指标限额。</summary>
    private const int MaxFrames = 64000;

    /// <summary>复用每个压力窗口的帧间隔采样，避免把测试数组算入稳定分配。</summary>
    private readonly double[] _frameTimes = new double[MaxFrames];

    /// <summary>复用每个压力窗口的主线程采样。</summary>
    private readonly double[] _cpuTimes = new double[MaxFrames];

    /// <summary>复用每个压力窗口的真实 GPU 查询采样。</summary>
    private readonly double[] _gpuTimes = new double[MaxFrames];

    /// <summary>加载新配置后可选的材质压力场景创建入口。</summary>
    public static Func<PlotChart, string, Action<float>> StyledChart { get; set; }

    /// <summary>解读 Player 参数并执行一个完整的基准窗口。</summary>
    /// <returns>等待真实 Canvas 和 GPU 完成一帧的协程。</returns>
    private IEnumerator Start()
    {
        // 分别运行默认配置、共享覆盖材质、每个图符独立材质三种场景。
        string[] args = Environment.GetCommandLineArgs();
        int argument = Array.IndexOf(args, "-jchart-authoring-bench");
        string mode = argument >= 0 && argument + 1 < args.Length ? args[argument + 1] : "default";
        Application.runInBackground = true;
        QualitySettings.vSyncCount = 0;
        // 移除帧率上限，让 CPU 或 GPU 的真实开销反映在时间统计中。
        Application.targetFrameRate = -1;

        // 使用可后台绘制的真实相机和固定像素渲染目标。
        var camera = new GameObject("Offscreen benchmark camera").AddComponent<Camera>();
        camera.enabled = false;
        camera.cullingMask = -1;
        camera.allowMSAA = false;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.targetTexture = new RenderTexture(1600, 900, 24);
        var canvas = new GameObject("Twenty charts", typeof(RectTransform), typeof(Canvas)).GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = camera;
        canvas.planeDistance = 1f;
        Debug.Log($"JCHART AUTHORING BENCH GRAPHICS {SystemInfo.graphicsDeviceName} {SystemInfo.graphicsDeviceType}");
        var samples = new Action<float>[ChartCount];
        var charts = new PlotChart[ChartCount];
        for (int index = 0; index < samples.Length; index++)
        {
            // 一张图表使用自己的调度周期及实际渲染组件。
            var chart = CreateChart(canvas.transform, index);
            charts[index] = chart;
            samples[index] = mode == "default" ? CreateDefault(chart) : StyledChart?.Invoke(chart, mode);
            if (samples[index] == null) throw new InvalidOperationException($"无法启动压力测试模式 {mode}。");
        }

        // 将首次动态更新与预热后的持续运行分开计量，复用 GPU 句柄。
        var gpu = new JChartBenchmarkGpu();
        yield return Measure(camera, charts, samples, gpu, 2f, mode, "startup", 0);
        yield return Measure(camera, charts, samples, gpu, 10f, mode, "steady", 2 * Rate);

        // 测量结束时先释放独立的纹理目标。
        Destroy(camera.targetTexture);
        Application.Quit(0);
    }

    /// <summary>建立一个真实的屏幕 Canvas 图表区域。</summary>
    /// <param name="parent">用于提交二十张图的 Canvas。</param>
    /// <param name="index">当前图表选取的网格单元。</param>
    /// <returns>带有独立刷新目标的绘图区。</returns>
    private static PlotChart CreateChart(Transform parent, int index)
    {
        // 4 行 5 列共用相同的实际像素面积。
        int column = index % 5;
        int row = index / 5;
        var chart = new GameObject($"Chart {index + 1}", typeof(RectTransform), typeof(PlotChart)).GetComponent<PlotChart>();
        var rect = (RectTransform)chart.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = new Vector2(column / 5f, row / 4f);
        rect.anchorMax = new Vector2((column + 1) / 5f, (row + 1) / 4f);
        rect.offsetMin = new Vector2(4, 4);
        rect.offsetMax = new Vector2(-4, -4);
        chart.TargetRenderFrameRate = Rate;
        return chart;
    }

    /// <summary>使用旧版和新版均可用的公开接口建立默认的对照图表。</summary>
    /// <param name="chart">实际绘图的目标区域。</param>
    /// <returns>用复用数组持续写入四根柱数据的操作。</returns>
    private Action<float> CreateDefault(PlotChart chart)
    {
        // 两个被测版本用完全一样的公开入口和绘图设置。
        var axis = new ChartAxis("station", ChartAxisSide.Bottom) { TickCount = 4 };
        axis.SetCategories(new[] { new ChartCategory("east", "E"), new ChartCategory("west", "W"),
            new ChartCategory("north", "N"), new ChartCategory("south", "S") });
        chart.AddAxis(axis);
        chart.AddAxis(new ChartAxis("value", ChartAxisSide.Left) { FixedRange = new Vector2(0f, 90f), TickCount = 4 });
        var group = new BarSeriesGroup(new ChartAxisBinding("station", "value"), widthRatio: 0.53f);
        var series = chart.AddSeries(new PictorialBarSeries<ChartValue>("values", "Readings", group, this,
            new Color32(109, 205, 238, 247), point => point.RecordId.GetValueOrDefault()));
        series.SetSymbol(PictorialSymbol.Hexagon, 10f, 0.16f);

        // 数据提供方每次只更新值，继续复用已注册的图表和记录缓冲。
        var data = new ChartValue[4];
        return phase =>
        {
            // 四个类目具有相同的频率与不同基准位置。
            data[0] = new ChartValue("east", 77f + phase, 1);
            data[1] = new ChartValue("west", 53f + phase, 2);
            data[2] = new ChartValue("north", 31f + phase, 3);
            data[3] = new ChartValue("south", 64f + phase, 4);
            series.SetPoints(data);
        };
    }

    /// <summary>按真实帧测量 CPU、GPU 和渲染统计。</summary>
    /// <param name="camera">在后台真正绘制整张画布的相机。</param>
    /// <param name="charts">按照创建次序保存的实际被测图表。</param>
    /// <param name="samples">二十张图分别执行的定时输入写入。</param>
    /// <param name="gpu">记录真实 GPU 绘制区间的计时器。</param>
    /// <param name="seconds">以真实时间计量的测量长度。</param>
    /// <param name="mode">图表所采用的材质模式。</param>
    /// <param name="window">首次更新或稳定运行两个窗口之一。</param>
    /// <param name="initialTick">使对照 Player 产生相同输入的起始采样序号。</param>
    /// <returns>持续绘制和记录数据，直到测量窗口结束的协程。</returns>
    private IEnumerator Measure(Camera camera, PlotChart[] charts, Action<float>[] samples, JChartBenchmarkGpu gpu,
        float seconds, string mode, string window, int initialTick)
    {
        // 压力窗口仅开启实际要使用的 Unity 记录器。
        var end = new WaitForEndOfFrame();
        using (var bytes = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame"))
        using (var main = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Main Thread"))
        {
            // 两秒内收集初次填充缓冲的成本，十秒窗口覆盖随后帧。
            double first = Time.realtimeSinceStartupAsDouble;
            double next = first;
            int frames = 0;
            int cpuCount = 0;
            int gpuCount = 0;
            int ticks = 0;
            long allocated = 0;
            ulong primitives = 0;
            while (Time.realtimeSinceStartupAsDouble - first < seconds && frames < MaxFrames)
            {
                // 各图共享 30 Hz 数据节奏，图表内部继续独立安排提交。
                double now = Time.realtimeSinceStartupAsDouble;
                while (now >= next)
                {
                    // 按采样序号补齐输入，两版收到完全相同的柱值。
                    float phase = Mathf.Sin((initialTick + ticks) * (1.4f / Rate)) * 1.9f;
                    foreach (var sample in samples) sample(phase);
                    next += 1d / Rate;
                    ticks++;
                }

                // 在实际 Canvas 提交前开始 GPU 计时，含框架的多采样和解析命令。
                gpu.Begin();
                yield return end;
                Canvas.ForceUpdateCanvases();
                camera.Render();
                gpu.End();

                // 使用上一完整帧的 CPU 主线程、GPU 样本和渲染统计。
                _frameTimes[frames++] = Time.unscaledDeltaTime * 1000d;
                if (main.Valid && main.LastValue > 0) _cpuTimes[cpuCount++] = main.LastValue / 1000000d;
                if (gpu.TryRead(out double milliseconds, out ulong framePrimitives))
                {
                    // 同时保留实际输入管线的数量，区分空画面和有真实图表的样本。
                    _gpuTimes[gpuCount++] = milliseconds;
                    primitives += framePrimitives;
                }
                // 读取真实 Player 本帧完成的全部托管分配。
                if (bytes.Valid) allocated += bytes.LastValue;

                // 返回正常的 Player 循环，下一帧重新读取刷新时间。
                yield return null;
            }

            // 报告及时率、绘制开销及实际 GPU 计时样本数。
            double duration = Time.realtimeSinceStartupAsDouble - first;
            Debug.Log($"JCHART AUTHORING BENCH {mode}/{window} frames={frames} fps={frames / duration:F1} " +
                $"updatesHz={ticks / duration:F1} frameP95={Percentile(_frameTimes, frames):F3} " +
                $"cpuP95={Percentile(_cpuTimes, cpuCount):F3} gpuP95={Percentile(_gpuTimes, gpuCount):F3} " +
                $"gpuSamples={gpuCount} gcKiBps={allocated / duration / 1024d:F1} " +
                $"batches={CountBatches(charts)} gpuPrimitives={(gpuCount > 0 ? primitives / (double)gpuCount : 0d):F1}");
        }
    }

    /// <summary>统计各图表已经提交的实际图层网格批次。</summary>
    /// <param name="plots">本轮已经实际绘制的图表。</param>
    /// <returns>每个真实绘图区包含的系列批次总量。</returns>
    private static int CountBatches(PlotChart[] plots)
    {
        // 读取图层已发布的几何，统计结果不依赖绘制调用被 Canvas 合并的方式。
        const BindingFlags members = BindingFlags.Instance | BindingFlags.NonPublic;
        var displayed = typeof(ChartGeometryGraphic).GetField("_displayed", members);
        int count = 0;
        foreach (var plot in plots)
        {
            // 两个对照 Player 都用同一公开图表入口和实际系列图层。
            foreach (var series in plot.Series)
            {
                // 忽略坐标轴和 UI 文字，保留绘图区自身实际产生的批次。
                var layer = plot.transform.Find(series.Name)?.GetComponent<ChartGeometryGraphic>();
                object geometry = layer ? displayed?.GetValue(layer) : null;
                count += geometry?.GetType().GetProperty("BatchCount", members)?.GetValue(geometry) as int? ?? 0;
            }
        }
        return count;
    }

    /// <summary>取得某一项实际采样数据的第 95 百分位。</summary>
    /// <param name="values">实际收集的毫秒数。</param>
    /// <param name="count">已经写入数组的样本数量。</param>
    /// <returns>覆盖 95% 有效样本的耗时。</returns>
    private static double Percentile(double[] values, int count)
    {
        // 缺少有效帧计时的设备显示未测量。
        if (count == 0) return double.NaN;
        Array.Sort(values, 0, count);
        return values[Math.Max(0, Mathf.CeilToInt(count * 0.95f) - 1)];
    }

    /// <summary>将具名样例数据解释为柱形使用的类目和数值。</summary>
    /// <param name="point">具名数值记录。</param>
    /// <param name="category">记录对应的轴类目。</param>
    /// <param name="value">用于布局的实际数值。</param>
    /// <returns>原记录提供所需字段时返回 true。</returns>
    bool IBarPointMapper<ChartValue>.TryMap(in ChartValue point, out string category, out float value)
    {
        // 两版位于同一类目范围，且接收完全相同的数值。
        category = point.Label;
        value = point.Value;
        return true;
    }
}
#endif

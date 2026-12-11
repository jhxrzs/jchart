using System;
using System.Collections;
using System.Collections.Generic;
using JChart;
using UnityEngine;

/// <summary>验证动画不会重建无关系列，并测量实际多绘图区的负载。</summary>
public sealed class JChartAnimationValidation : MonoBehaviour
{
    /// <summary>当前独立运行是否处于对照计时模式。</summary>
    private bool _benchmark;

    /// <summary>各项验证的合并失败状态。</summary>
    private bool _failed;

    /// <summary>按指定参数启用专项验证或 20 图基准。</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Launch()
    {
        // 日常运行样例不启用本项测试。
        var args = Environment.GetCommandLineArgs();
        bool benchmark = Array.IndexOf(args, "-jchart-mixed-benchmark") >= 0;
        if (!benchmark && Array.IndexOf(args, "-verify-jchart-animation") < 0) return;
        var test = new GameObject("Plot animation validation").AddComponent<JChartAnimationValidation>();
        test._benchmark = benchmark;
    }

    /// <summary>使用同一个 Unity Canvas 运行选择的验证。</summary>
    /// <returns>等待当前测试结束并关闭独立 Player。</returns>
    private IEnumerator Start()
    {
        // 使用实际示例的 UI 运行时，禁用默认样例的自动写入。
        yield return null;
        var canvas = FindAnyObjectByType<Vector2LineChart>().GetComponentInParent<Canvas>();
        FindAnyObjectByType<TestChart>().enabled = false;
        foreach (Transform child in canvas.transform) child.gameObject.SetActive(false);

        // 标记和应用退出状态分别让验证脚本检查两种独立入口。
        if (_benchmark)
        {
            // 计时包含真实 Canvas、图表和动画。
            yield return Measure(canvas);
            Debug.Log($"JCHART MIXED BENCHMARK DONE failed={_failed}");
        }
        else
        {
            // 专项用探针检查轴合并和实际网格的更新顺序。
            yield return Verify(canvas);
            Debug.Log($"JCHART ANIMATION DONE failed={_failed}");
        }
        Application.Quit(_failed ? 1 : 0);
    }

    /// <summary>核对仅动态时钟、真实写入、尺寸变化和禁用启用的不同边界。</summary>
    /// <param name="canvas">独立验收工程中的 Canvas。</param>
    /// <returns>等待各次真实提交。</returns>
    private IEnumerator Verify(Canvas canvas)
    {
        // 静态和动态探针共用同一个绘图区和真实 Canvas。
        var chart = CreatePlot(canvas, Vector2.zero, Vector2.one);
        var still = chart.AddSeries(new Probe("static", false));
        var moving = chart.AddSeries(new Probe("animation", true));
        yield return new WaitForSecondsRealtime(0.22f);
        int initialStill = still.PresentCount;
        int initialMoving = moving.PresentCount;
        int initialRanges = still.CollectionCount;
        var initialRect = still.LastRect;
        yield return new WaitForSecondsRealtime(0.22f);
        Check(initialStill > 0 && moving.PresentCount >= initialMoving + 4 && still.PresentCount == initialStill &&
            still.CollectionCount == initialRanges, "只有时钟变化时跳过静态网格和自动范围准备");

        // 动画系列的数据变化也必须与静态范围及其他系列一起重新提交。
        moving.AddPoint(39f);
        yield return new WaitForSecondsRealtime(0.15f);
        Check(still.PresentCount > initialStill && still.CollectionCount > initialRanges && moving.LastValue == 39f,
            "数据更新按整图重新汇总范围，并与动画画面同步");
        int afterWrite = still.PresentCount;
        ((RectTransform)chart.transform).offsetMax = new Vector2(-46, -31);
        yield return new WaitForSecondsRealtime(0.15f);
        Check(still.PresentCount > afterWrite && !still.LastRect.Equals(initialRect) && still.LastRect.Equals(moving.LastRect),
            "尺寸变化后静态和动画使用同一个新绘图区");

        // 禁用期间不提交，重新启用时处理当前所有等待的修改。
        chart.gameObject.SetActive(false);
        int closed = moving.PresentCount;
        moving.AddPoint(64f);
        yield return new WaitForSecondsRealtime(0.14f);
        bool paused = moving.PresentCount == closed;
        chart.gameObject.SetActive(true);
        yield return new WaitForSecondsRealtime(0.16f);
        Check(paused && moving.PresentCount > closed && moving.LastValue == 64f,
            "禁用期间的更新由重新启用后的完整刷新接管");
        Destroy(chart.gameObject);
    }

    /// <summary>用二十个图表测试静态曲线与持续写入两种实际负载。</summary>
    /// <param name="canvas">实际 Canvas 用于建造二十个绘图区。</param>
    /// <returns>完成预热、真实刷新和帧计时。</returns>
    private IEnumerator Measure(Canvas canvas)
    {
        // 使用实际 Player 的无垂直同步帧循环并给两组留出相同时间。
        Application.runInBackground = true;
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = 120;
        const int chartCount = 20;
        const int capacity = 10000;
        var plots = new PlotChart[chartCount];
        var staticCounters = new Probe[chartCount];
        var animationCounters = new Probe[chartCount];
        var lines = new LineSeries<Vector2>[chartCount];
        var initial = new Vector2[capacity];
        for (int index = 0; index < initial.Length; index++) initial[index] = Sample(index);
        var mapper = new Mapper();
        for (int index = 0; index < chartCount; index++)
        {
            // 每图有一条真曲线、一条实际水位动画及仅用于计数的探针。
            int column = index % 5;
            int row = index / 5;
            var plot = CreatePlot(canvas, new Vector2(column / 5f, row / 4f), new Vector2((column + 1) / 5f, (row + 1) / 4f));
            plots[index] = plot;
            plot.AddAxis(new ChartAxis("x", ChartAxisSide.Bottom) { TickCount = 3 });
            plot.AddAxis(new ChartAxis("y", ChartAxisSide.Left) { FixedRange = new Vector2(-1, 1), TickCount = 3 });
            var line = plot.AddSeries(new LineSeries<Vector2>("line", "Line", new("x", "y"), mapper,
                new Color32(115, 210, 237, 255), storage: new FixedUniqueArray<Vector2>(capacity)));
            line.SetPoints(initial);
            lines[index] = line;
            var animation = plot.AddSeries(new LiquidSeries<ChartValue>("liquid", "Liquid", mapper));
            animation.AddPoint(new ChartValue("Level", 56f, index, new Color32(57, 120, 157, 165)));
            staticCounters[index] = plot.AddSeries(new Probe("stable probe", false));
            animationCounters[index] = plot.AddSeries(new Probe("animation probe", true));
        }

        // 两个版本都报告实际静态及动态提交次数，排除输出空图的误判。
        yield return new WaitForSecondsRealtime(0.9f);
        yield return MeasureWindow(plots, staticCounters, animationCounters, lines, capacity, false);
        yield return new WaitForSecondsRealtime(0.4f);
        yield return MeasureWindow(plots, staticCounters, animationCounters, lines, capacity, true);
        foreach (var plot in plots) Destroy(plot.gameObject);
    }

    /// <summary>在固定时间内采集包含真实绘制的所有帧。</summary>
    /// <param name="plots">二十个正式计时绘图区。</param>
    /// <param name="staticCounters">检查静态层实际提交的探针。</param>
    /// <param name="animationCounters">检查动画实际提交的探针。</param>
    /// <param name="lines">摄入批量滚动采样的真实折线。</param>
    /// <param name="index">原始样本编号起点。</param>
    /// <param name="activeData">是否同时给所有折线批量写入点。</param>
    /// <returns>等待完整测量窗口。</returns>
    private IEnumerator MeasureWindow(PlotChart[] plots, Probe[] staticCounters, Probe[] animationCounters,
        LineSeries<Vector2>[] lines, int index, bool activeData)
    {
        // 计时前创建所有本轮的测量集合和批输入缓冲。
        var samples = new List<float>(800);
        var batch = new Vector2[30];
        long baseStatic = Sum(staticCounters);
        long baseAnimation = Sum(animationCounters);
        double start = Time.realtimeSinceStartupAsDouble;
        double next = start;
        double last = start;
        int writes = 0;
        do
        {
            // 按约定输入速率向所有实际折线提供同样的确定性数据。
            if (activeData)
            {
                // 帧率降低时补上已经到达的批次，避免因减少实际输入而高报性能。
                while (next < start + 4d && next <= last)
                {
                    // 档位为每秒三十批，每批三十点、每图保留一万点。
                    for (int i = 0; i < batch.Length; i++) batch[i] = Sample(index++);
                    foreach (var line in lines) line.AddPoints(batch);
                    writes++;
                    next = start + writes / 30d;
                }
            }

            // 真实帧时间以不受缩放影响的 Unity 实时时钟为准。
            yield return null;
            double now = Time.realtimeSinceStartupAsDouble;
            samples.Add((float)((now - last) * 1000d));
            last = now;
        } while (last < start + 4d);

        // 验证各图确实提交了折线及水位的真实网格。
        int valid = 0;
        foreach (var plot in plots)
        {
            // 当前绘图区必须同时包含两类非空几何。
            var lineMesh = plot.transform.Find("Line").GetComponent<ChartGeometryGraphic>().canvasRenderer.GetMesh();
            var liquidMesh = plot.transform.Find("Liquid").GetComponent<ChartGeometryGraphic>().canvasRenderer.GetMesh();
            if (lineMesh && lineMesh.vertexCount >= 4 && liquidMesh && liquidMesh.vertexCount >= 4) valid++;
        }
        long active = Sum(animationCounters) - baseAnimation;
        Check(valid == plots.Length && active != 0 && (!activeData || writes >= 115),
            "二十个绘图区均有实际曲线和水位网格，并处理了测量窗口内的批量输入");

        // 使用相同时间窗口跑同类负载以对照静态图层重建次数。
        samples.Sort();
        float p95 = samples[Mathf.CeilToInt(samples.Count * 0.95f) - 1];
        Debug.Log($"JCHART MIXED BENCHMARK live={activeData} fps={samples.Count / (last - start):F2} " +
            $"p95_ms={p95:F2} plots={valid} writes_per_plot={writes} static_submits={Sum(staticCounters) - baseStatic} " +
            $"animated_submits={active}");
    }

    /// <summary>建立标准图表和可验证布局。</summary>
    /// <param name="canvas">外层样例 Canvas。</param>
    /// <param name="minimum">布局锚点的左下角。</param>
    /// <param name="maximum">布局锚点的右上角。</param>
    /// <returns>挂在真实 Canvas 下的绘图区。</returns>
    private static PlotChart CreatePlot(Canvas canvas, Vector2 minimum, Vector2 maximum)
    {
        // 图的位置在横纵两个方向都随着实际窗口大小调整。
        var host = new GameObject("Animation cases", typeof(RectTransform));
        var rect = (RectTransform)host.transform;
        rect.SetParent(canvas.transform, false);
        rect.anchorMin = minimum;
        rect.anchorMax = maximum;
        rect.offsetMin = new Vector2(2, 2);
        rect.offsetMax = new Vector2(-2, -2);
        return host.AddComponent<PlotChart>();
    }

    /// <summary>汇总各探针的实际提交计数。</summary>
    /// <param name="items">纳入本次测量的所有图层。</param>
    /// <returns>该类型图层的提交总量。</returns>
    private static long Sum(Probe[] items)
    {
        // 统计量不改变图层和提交行为。
        long total = 0;
        foreach (var item in items) total += item.PresentCount;
        return total;
    }

    /// <summary>用确定性数据产生一个指定采样。</summary>
    /// <param name="index">从初始负载开始的时间序号。</param>
    /// <returns>供所有折线使用的单个源记录。</returns>
    private static Vector2 Sample(int index)
    {
        // 时钟单调变化，振幅可以覆盖小范围波形。
        return new Vector2(index, Mathf.Sin(index * 0.077f) * 0.72f + Mathf.Cos(index * 0.027f) * 0.21f);
    }

    /// <summary>写下本次特定时序行为。</summary>
    /// <param name="condition">是否行为正确。</param>
    /// <param name="message">断言内容。</param>
    private void Check(bool condition, string message)
    {
        // 保留全部运行结果以便定位回归阶段。
        _failed |= !condition;
        if (condition) Debug.Log("JCHART ANIMATION PASS " + message);
        else Debug.LogError("JCHART ANIMATION FAIL " + message);
    }

    /// <summary>仅对图层生命周期计数的可选择动画探针。</summary>
    private sealed class Probe : PointSeries<float>
    {
        /// <summary>是否每次时钟推移时都请求重新呈现。</summary>
        private readonly bool _animated;

        /// <summary>数据准备后可供显示阶段使用的值。</summary>
        private float _prepared;

        /// <summary>最近一次绘制接收的值。</summary>
        internal float LastValue { get; private set; }

        /// <summary>最近一次绘制接收的局部矩形。</summary>
        internal Rect LastRect { get; private set; }

        /// <summary>系列提交次数。</summary>
        internal int PresentCount { get; private set; }

        /// <summary>自动范围准备次数。</summary>
        internal int CollectionCount { get; private set; }

        /// <summary>按照设定决定是否生成纯动画请求。</summary>
        protected override bool IsAnimating => _animated;

        /// <summary>为测试建立独立系列身份。</summary>
        /// <param name="id">测试系列标识。</param>
        /// <param name="animated">是否持续随时钟推进提交。</param>
        internal Probe(string id, bool animated) : base(id, id)
        {
            // 运行模式由测试开始时固定。
            _animated = animated;
        }

        /// <summary>读取最新应当出现在提交结果中的原始值。</summary>
        protected override void PrepareData()
        {
            // 当前只需要比较最后一次真实数据写入。
            _prepared = Data.Count == 0 ? 0f : Data[^1];
        }

        /// <summary>记录图表何时进入范围收集。</summary>
        /// <param name="collector">本轮的范围收集器。</param>
        protected override void CollectRanges(ChartRangeCollector collector)
        {
            // 不修改真实坐标轴，记录实际调用次数。
            CollectionCount++;
        }

        /// <summary>记录当前系列实际进入绘制阶段的状态。</summary>
        /// <param name="frame">真正传给系列的共享绘图区。</param>
        protected override void Present(ChartFrame frame)
        {
            // 返回同一版本的已准备数据与尺寸。
            LastValue = _prepared;
            LastRect = frame.PlotRect;
            PresentCount++;
        }
    }

    /// <summary>为实际折线和实时液位提供可解释的业务值。</summary>
    private sealed class Mapper : ILinePointMapper<Vector2>, IValuePointMapper<ChartValue>
    {
        /// <summary>用于折线的数值直接由压力测试产生。</summary>
        /// <param name="point">滚动信号数据。</param>
        /// <param name="axisPoint">当前用于绘制的业务坐标。</param>
        /// <returns>能够输出坐标时返回 true。</returns>
        public bool TryMap(in Vector2 point, out Vector2 axisPoint)
        {
            // 显示范围由折线和轴真实处理。
            axisPoint = point;
            return true;
        }

        /// <summary>用于水位动画的可读业务值。</summary>
        /// <param name="point">原始水位读数。</param>
        /// <param name="result">实际用于图形的水位。</param>
        /// <returns>能够获取业务值时返回 true。</returns>
        public bool TryMap(in ChartValue point, out ChartValue result)
        {
            // 值在容器范围内，液面拥有可持续动画。
            result = point;
            return true;
        }
    }
}

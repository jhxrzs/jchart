using System.Collections.Generic;
using System.Globalization;
using JH;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>持续给滚动折线样例提供模拟信号。</summary>
public class TestChart : MonoBehaviour
{
    /// <summary>滚动窗口保留的采样点数量。</summary>
    public const int WindowSampleCount = 241;

    /// <summary>相邻两次采样之间的秒数。</summary>
    private const float SampleInterval = 0.05f;

    /// <summary>显示模拟信号的折线图。</summary>
    [SerializeField] private Vector2LineChart chart;

    /// <summary>从场景编辑树编译的滚动折线图。</summary>
    [SerializeField] private PlotChart authoredChart;

    /// <summary>显示悬停位置的数据读数。</summary>
    [SerializeField] private TMP_Text hoverValue;

    /// <summary>接收实时采样的、配置内已有的折线系列。</summary>
    private LineSeries<LineRecord> _series;

    /// <summary>用于把已有样例字体应用到轴标签的重复使用列表。</summary>
    private readonly List<TMP_Text> _axisLabels = new List<TMP_Text>();

    /// <summary>上一次显示的命中记录。</summary>
    private long? _hoverId;

    /// <summary>从场景编辑树编译的滚动折线图。</summary>
    public PlotChart AuthoredChart => authoredChart;

    /// <summary>显示最新采样值的标签。</summary>
    [SerializeField] private TMP_Text latestValue;

    /// <summary>最近一次写入的采样序号。</summary>
    private int _sampleIndex;

    /// <summary>距离下一次采样的剩余秒数。</summary>
    private float _timeUntilSample;

    /// <summary>构建并显示示例的初始滚动曲线窗口。</summary>
    private void Start()
    {
        // 正式样例从 Inspector 已经配置过的初始记录继续采样。
        if (authoredChart && authoredChart.isActiveAndEnabled)
        {
            // 保留作者设置的初始曲线，新的业务记录从最后一个标识向后追加。
            _series = authoredChart.GetSeries("signal") as LineSeries<LineRecord>;
            if (_series != null)
            {
                // 用已有数据启动滚动窗口及最新值标签。
                int count = _series.Data.Count;
                _sampleIndex = count == 0 ? -1 : (int)_series.Data[count - 1].Id;
                _timeUntilSample = SampleInterval;
                if (count != 0) ShowLatestValue(_series.Data[count - 1].Position);
                Canvas.preWillRenderCanvases += ApplyAxisFont;
                return;
            }
        }

        // 旧场景以原来的公开数据入口生成完整初始窗口。
        if (!chart) return;
        chart.Clear();
        var points = new Vector2[WindowSampleCount];
        for (int i = 0; i < points.Length; i++)
            points[i] = CreateWaveSample(i);

        // 从初始窗口的最后一个点开始继续采样。
        chart.AddPoints(points);
        _sampleIndex = points.Length - 1;
        _timeUntilSample = SampleInterval;
        ShowLatestValue(points[points.Length - 1]);
    }

    /// <summary>补齐本帧到期的采样点并更新最新值标签。</summary>
    private void Update()
    {
        // 已配置的图表接收实际指针位置和持续到达的模拟采样。
        if (_series != null) UpdateHover();
        if (_series == null && !chart) return;
        _timeUntilSample -= Time.deltaTime;
        if (_timeUntilSample > 0f) return;

        // 帧耗时超过一次采样间隔时补齐所有到期点。
        Vector2 point;
        do
        {
            point = CreateWaveSample(++_sampleIndex);
            if (_series != null) _series.AddPoint(new LineRecord(_sampleIndex, point));
            else chart.AddPoint(point);
            _timeUntilSample += SampleInterval;
        } while (_timeUntilSample <= 0f);

        // 标签只显示最后写入的点。
        ShowLatestValue(point);
    }

    /// <summary>生成一条模拟信号采样。</summary>
    /// <param name="index">未经过窗口裁剪的连续采样序号。</param>
    /// <returns>以秒为 X 坐标、信号幅度为 Y 坐标的点。</returns>
    public static Vector2 CreateWaveSample(int index)
    {
        // 连续业务序号同时决定时间轴位置和模拟信号相位。
        float time = index * SampleInterval;
        float signal = 0.78f * Mathf.Sin(time * 1.45f)
                       + 0.27f * Mathf.Sin(time * 3.3f + 0.8f)
                       + 0.10f * Mathf.Sin(time * 9.1f);
        return new Vector2(time, signal);
    }

    /// <summary>使用与已有界面统一的中文字体绘制当前轴的文字。</summary>
    private void ApplyAxisFont()
    {
        // 使用可复用列表，而不是每次为坐标轴标签分配数组。
        if (!authoredChart || !latestValue || !latestValue.font) return;
        authoredChart.GetComponentsInChildren(false, _axisLabels);
        foreach (var label in _axisLabels)
            if (label.font != latestValue.font) label.font = latestValue.font;
    }

    /// <summary>离开场景时解除对 Canvas 更新的监听。</summary>
    private void OnDestroy()
    {
        // 即使走的是旧版样例路径，解除一个未注册的回调也是安全的。
        Canvas.preWillRenderCanvases -= ApplyAxisFont;
    }

    /// <summary>将鼠标所在曲线位置的轴值写入样例读数。</summary>
    private void UpdateHover()
    {
        // 场景使用覆盖 Canvas，可直接读取设备的屏幕位置。
        if (!hoverValue || !authoredChart) return;
        if (Mouse.current != null &&
            authoredChart.TryHitScreen(Mouse.current.position.ReadValue(), null, 10f, out var hit))
        {
            // 相同的记录继续使用已经生成的提示文字。
            if (_hoverId == hit.RecordId) return;
            _hoverId = hit.RecordId;
            hoverValue.text = $"{hit.Value.x:0.00} 秒   ·   {hit.Value.y:0.00}";
        }
        else if (_hoverId.HasValue)
        {
            // 指针离开可见线条后清除悬停读数。
            _hoverId = null;
            hoverValue.text = string.Empty;
        }
    }

    /// <summary>在标签中显示最新采样值。</summary>
    /// <param name="point">最近写入折线图的采样点。</param>
    private void ShowLatestValue(Vector2 point)
    {
        if (latestValue)
            latestValue.text = point.y.ToString("0.00", CultureInfo.InvariantCulture);
    }

    /// <summary>在示例没有显式绑定图表时补齐场景引用。</summary>
    private void OnValidate()
    {
        // 优先保留场景内已经序列化的图表引用。
        if (chart) return;

        // 选择编辑器版本提供的场景查找接口。
#if UNITY_2022_2_OR_NEWER
        chart = FindAnyObjectByType<Vector2LineChart>();
#else
        chart = FindObjectOfType<Vector2LineChart>();
#endif
    }
}

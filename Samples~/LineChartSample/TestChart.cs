using System.Globalization;
using JChart;
using TMPro;
using UnityEngine;

/// <summary>持续给滚动折线样例提供模拟信号。</summary>
public class TestChart : MonoBehaviour
{
    /// <summary>滚动窗口保留的采样点数量。</summary>
    public const int WindowSampleCount = 241;

    /// <summary>相邻两次采样之间的秒数。</summary>
    private const float SampleInterval = 0.05f;

    /// <summary>显示模拟信号的折线图。</summary>
    [SerializeField] private Vector2LineChart chart;

    /// <summary>显示最新采样值的标签。</summary>
    [SerializeField] private TMP_Text latestValue;

    /// <summary>最近一次写入的采样序号。</summary>
    private int _sampleIndex;

    /// <summary>距离下一次采样的剩余秒数。</summary>
    private float _timeUntilSample;

    /// <summary>构建并显示示例的初始滚动曲线窗口。</summary>
    private void Start()
    {
        // 先生成整个初始窗口，再一次写入图表。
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
        _timeUntilSample -= Time.deltaTime;
        if (_timeUntilSample > 0f) return;

        // 帧耗时超过一次采样间隔时补齐所有到期点。
        Vector2 point;
        do
        {
            point = CreateWaveSample(++_sampleIndex);
            chart.AddPoint(point);
            _timeUntilSample += SampleInterval;
        } while (_timeUntilSample <= 0f);

        // 标签只显示最后写入的点。
        ShowLatestValue(point);
    }

    /// <summary>生成一条模拟信号采样。</summary>
    /// <param name="index">未经过窗口裁剪的连续采样序号。</param>
    /// <returns>以秒为 X 坐标、信号幅度为 Y 坐标的点。</returns>
    private static Vector2 CreateWaveSample(int index)
    {
        float time = index * SampleInterval;
        float signal = 0.78f * Mathf.Sin(time * 1.45f)
                       + 0.27f * Mathf.Sin(time * 3.3f + 0.8f)
                       + 0.10f * Mathf.Sin(time * 9.1f);
        return new Vector2(time, signal);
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

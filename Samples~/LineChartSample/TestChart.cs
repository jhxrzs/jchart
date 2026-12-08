using System.Globalization;
using JH;
using TMPro;
using UnityEngine;

public class TestChart : MonoBehaviour
{
    public const int WindowSampleCount = 241;
    private const float SampleInterval = 0.05f;

    [SerializeField] private Vector2LineChart chart;
    [SerializeField] private TMP_Text latestValue;
    private int _sampleIndex;
    private float _timeUntilSample;

    private void Start()
    {
        chart.Clear();
        var points = new Vector2[WindowSampleCount];
        for (int i = 0; i < points.Length; i++)
            points[i] = CreatePoint(i);

        chart.AddPoints(points);
        _sampleIndex = points.Length - 1;
        _timeUntilSample = SampleInterval;
        ShowLatest(points[^1]);
    }

    private void Update()
    {
        _timeUntilSample -= Time.deltaTime;
        if (_timeUntilSample > 0f) return;

        Vector2 point;
        do
        {
            point = CreatePoint(++_sampleIndex);
            chart.AddPoint(point);
            _timeUntilSample += SampleInterval;
        } while (_timeUntilSample <= 0f);

        ShowLatest(point);
    }

    private static Vector2 CreatePoint(int index)
    {
        float time = index * SampleInterval;
        float signal = 0.78f * Mathf.Sin(time * 1.45f)
                       + 0.27f * Mathf.Sin(time * 3.3f + 0.8f)
                       + 0.10f * Mathf.Sin(time * 9.1f);
        return new Vector2(time, signal);
    }

    private void ShowLatest(Vector2 point)
    {
        if (latestValue)
            latestValue.text = point.y.ToString("0.00", CultureInfo.InvariantCulture);
    }

    private void OnValidate()
    {
        if (!chart) chart = FindAnyObjectByType<Vector2LineChart>();
    }
}

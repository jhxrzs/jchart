using System.Globalization;
using JH;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
///  用同一组有正有负的数据演示分组、堆叠、百分比和横向柱状图。
/// </summary>
public sealed class BarChartSample : MonoBehaviour
{
    /// <summary>电池系列在图例和柱子中使用的颜色。</summary>
    private static readonly Color BatteryColor = new Color32(251, 176, 105, 255);

    /// <summary>整数类别对应的三小时时段起点。</summary>
    private static readonly string[] CategoryLabels =
        { "00:00", "03:00", "06:00", "09:00", "12:00", "15:00", "18:00", "21:00" };

    /// <summary>主系列的基准功率。</summary>
    private static readonly float[] GridProfile = { -48f, -25f, 16f, 35f, 56f, 39f, -15f, -32f };

    /// <summary>电池系列的基准功率。</summary>
    private static readonly float[] BatteryProfile = { -14f, 12f, 18f, 30f, 28f, 16f, -24f, -16f };

    /// <summary>用于切换布局和追加批次的柱状图。</summary>
    [SerializeField] private Vector2BarChart chart;

    /// <summary>暂停按钮的当前文字。</summary>
    [SerializeField] private TMP_Text pauseLabel;

    /// <summary>显示当前数值轴单位。</summary>
    [SerializeField] private TMP_Text unitLabel;

    /// <summary>显示下一次方向切换的目标。</summary>
    [SerializeField] private TMP_Text orientationLabel;

    /// <summary>展示主系列在中午时段的最新幅值。</summary>
    [SerializeField] private TMP_Text latestValue;

    /// <summary>三个布局按钮，按分组、普通堆叠、百分比排列。</summary>
    [SerializeField] private Button[] layoutButtons;

    /// <summary>自动更新两组数据的间隔，单位秒。</summary>
    [SerializeField] [Min(0.05f)] private float refreshInterval = 0.45f;

    /// <summary>避免为每轮更新重新创建点数组。</summary>
    private readonly Vector2[] _grid = new Vector2[CategoryLabels.Length];

    /// <summary>重用电池系列的输入缓冲。</summary>
    private readonly Vector2[] _battery = new Vector2[CategoryLabels.Length];

    /// <summary>当前是否停止自动更新。</summary>
    private bool _paused;

    /// <summary>下一次更新距当前的时间。</summary>
    private float _remaining;

    /// <summary>累计动画相位，决定固定时段内的模拟波动。</summary>
    private float _phase;

    /// <summary>准备类别标签和首批真实柱子。</summary>
    private void Start()
    {
        // 设置固定类别并提交第一批值，让首屏与图例同时出现。
        if (!chart) return;
        chart.SetCategoryLabels(CategoryLabels);
        PublishValues();
        UpdateControls();
    }

    /// <summary>定期修改两组模拟数据。</summary>
    private void Update()
    {
        // 暂停后保留当前画面，继续时从原相位开始。
        if (_paused || !chart) return;
        _remaining -= Time.unscaledDeltaTime;
        if (_remaining > 0f) return;

        // 每轮给两个系列各送一批数据，由图表合并绘制。
        _remaining = refreshInterval;
        _phase += 0.42f;
        PublishValues();
    }

    /// <summary>显示并列的柱子。</summary>
    public void ShowGrouped() => SetLayout(BarChartLayout.Grouped);

    /// <summary>按数值大小堆叠同一类别的正负数据。</summary>
    public void ShowStacked() => SetLayout(BarChartLayout.Stacked);

    /// <summary>将同一类别的正负部分分别显示为百分比。</summary>
    public void ShowPercentStacked() => SetLayout(BarChartLayout.PercentStacked);

    /// <summary>暂停或继续自动模拟数据。</summary>
    public void TogglePaused()
    {
        // 暂停状态只影响数据生产者，布局按钮仍可使用。
        _paused = !_paused;
        UpdateControls();
    }

    /// <summary>在竖向柱状图与横向条形图之间切换。</summary>
    public void ToggleOrientation()
    {
        // 交换数值轴与类别轴后，图表按相同数据重新绘制。
        if (!chart) return;
        chart.Orientation = chart.Orientation == BarChartOrientation.Vertical
            ? BarChartOrientation.Horizontal
            : BarChartOrientation.Vertical;
        UpdateControls();
    }

    /// <summary>修改展示模式并同步按钮与单位。</summary>
    /// <param name="layout">要展示的布局方式。</param>
    private void SetLayout(BarChartLayout layout)
    {
        // 标签颜色和百分比单位与当前模式保持一致。
        if (!chart) return;
        chart.Layout = layout;
        UpdateControls();
    }

    /// <summary>根据固定时间段生成模拟数据，并更新最新读数。</summary>
    private void PublishValues()
    {
        // 中间几个时段随相位轻微变化，首尾极值稳定，便于观察堆叠效果。
        for (int index = 0; index < CategoryLabels.Length; index++)
        {
            // 为两个系列使用不同相位，保持类别位置固定。
            float gridVariation = (index == 0 || index == 4) ? 0f : Mathf.Sin(_phase + index * 0.67f) * 5f;
            float batteryVariation = (index == 0 || index == 4) ? 0f : Mathf.Sin(_phase * 0.8f + index * 0.94f) * 4f;
            _grid[index] = new Vector2(index, GridProfile[index] + gridVariation);
            _battery[index] = new Vector2(index, BatteryProfile[index] + batteryVariation);
        }

        // 主系列调用标准数据入口，附加系列按索引批量替换。
        chart.AddPoints(_grid);
        chart.SetSeries(1, "Battery", BatteryColor, _battery);

        // 报告实际功率，百分比模式也保留这一原始数值。
        if (latestValue)
            latestValue.text = _grid[3].y.ToString("+0.0;-0.0;0.0", CultureInfo.InvariantCulture) + " kW";
    }

    /// <summary>让示例的按钮和数值轴说明与实际状态一致。</summary>
    private void UpdateControls()
    {
        // 状态文字描述下一次动作，数值轴单位反映实际计算方式。
        if (pauseLabel) pauseLabel.text = _paused ? "Resume" : "Pause";
        if (!chart) return;
        if (orientationLabel)
            orientationLabel.text = chart.Orientation == BarChartOrientation.Vertical ? "Horizontal" : "Vertical";
        if (unitLabel)
            unitLabel.text = chart.Layout == BarChartLayout.PercentStacked ? "Share of positive / negative total (%)" : "Power (kW)";

        // 当前模式保持可见的选中状态，避免额外增加状态标签。
        if (layoutButtons == null) return;
        for (int index = 0; index < layoutButtons.Length; index++)
        {
            // 按当前模式取配色，保持浅色文字在悬停和取得焦点时可读。
            var button = layoutButtons[index];
            if (!button) continue;
            bool isCurrent = index == (int)chart.Layout;

            // 用绿色标识当前模式，用深蓝标识其他模式的交互状态。
            var colors = button.colors;
            colors.normalColor = isCurrent ? new Color32(47, 82, 73, 255) : new Color32(32, 47, 64, 255);
            colors.highlightedColor = isCurrent ? new Color32(58, 96, 85, 255) : new Color32(53, 74, 98, 255);
            colors.pressedColor = isCurrent ? new Color32(39, 66, 60, 255) : new Color32(69, 95, 123, 255);
            colors.selectedColor = isCurrent ? new Color32(58, 96, 85, 255) : new Color32(54, 78, 103, 255);
            button.colors = colors;
        }
    }
}

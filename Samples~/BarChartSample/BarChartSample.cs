using System;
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

    /// <summary>从 Inspector 数据编译得到的可编辑柱状图。</summary>
    [SerializeField] private PlotChart authoredChart;

    /// <summary>主电网对应的可编辑柱形系列。</summary>
    private BarSeries<ChartBarRecord> _authoredGrid;

    /// <summary>电池对应的可编辑柱形系列。</summary>
    private BarSeries<ChartBarRecord> _authoredBattery;

    /// <summary>主网系列实际从场景定义取得的初始数据。</summary>
    private ChartBarRecord[] _initialGrid;

    /// <summary>电池系列实际从场景定义取得的初始数据。</summary>
    private ChartBarRecord[] _initialBattery;

    /// <summary>主网系列重复使用的实时更新缓冲。</summary>
    private ChartBarRecord[] _nextGrid;

    /// <summary>电池系列重复使用的实时更新缓冲。</summary>
    private ChartBarRecord[] _nextBattery;

    /// <summary>样例当前用于显示的可编辑图表。</summary>
    public PlotChart AuthoredChart => authoredChart;

    /// <summary>可编辑柱图是否启用并已初始化。</summary>
    private bool UsesAuthoredChart => authoredChart && authoredChart.isActiveAndEnabled && _authoredGrid != null;

    /// <summary>用于显示场景按钮的当前柱形布局。</summary>
    private BarChartLayout CurrentLayout => UsesAuthoredChart ? _authoredGrid.LayoutGroup.Mode : chart.Layout;

    /// <summary>用于显示下一次可切换方向的当前柱形方向。</summary>
    private BarChartOrientation CurrentOrientation =>
        UsesAuthoredChart ? _authoredGrid.LayoutGroup.Orientation : chart.Orientation;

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
        // 新样例使用场景里保存的起始系列和实际类目。
        if (authoredChart && authoredChart.isActiveAndEnabled)
        {
            // 每个实时系列可以使用自己的一组业务标识和基准记录。
            _authoredGrid = authoredChart.GetSeries("grid") as BarSeries<ChartBarRecord>;
            _authoredBattery = authoredChart.GetSeries("battery") as BarSeries<ChartBarRecord>;
            if (_authoredGrid != null) PrepareBuffers(_authoredGrid, out _initialGrid, out _nextGrid);
            if (_authoredBattery != null) PrepareBuffers(_authoredBattery, out _initialBattery, out _nextBattery);
        }

        // 通过旧场景的独立 API 使用同一组示例时间段。
        if (!UsesAuthoredChart)
        {
            // 可编辑图未启用时，原序列化组件用于回归和编程式示例。
            if (!chart) return;
            chart.SetCategoryLabels(CategoryLabels);
        }
        PublishValues();
        UpdateControls();
    }

    /// <summary>定期修改两组模拟数据。</summary>
    private void Update()
    {
        // 暂停后保留当前画面，继续时从原相位开始。
        if (_paused || (!UsesAuthoredChart && !chart)) return;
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
        if (!UsesAuthoredChart && !chart) return;
        var orientation = CurrentOrientation == BarChartOrientation.Vertical
            ? BarChartOrientation.Horizontal
            : BarChartOrientation.Vertical;
        ApplyLayout(CurrentLayout, orientation);
        UpdateControls();
    }

    /// <summary>修改展示模式并同步按钮与单位。</summary>
    /// <param name="layout">要展示的布局方式。</param>
    private void SetLayout(BarChartLayout layout)
    {
        // 标签颜色和百分比单位与当前模式保持一致。
        if (!UsesAuthoredChart && !chart) return;
        ApplyLayout(layout, CurrentOrientation);
        UpdateControls();
    }

    /// <summary>将同一份数据切换到指定的排列和方向。</summary>
    /// <param name="layout">所有柱形组共享的排列规则。</param>
    /// <param name="orientation">数值轴对应的方向。</param>
    private void ApplyLayout(BarChartLayout layout, BarChartOrientation orientation)
    {
        // 兼顾仍使用独立柱状图脚本的样例副本。
        if (!UsesAuthoredChart)
        {
            // 原组件拥有自己的轴和渲染器。
            chart.Layout = layout;
            chart.Orientation = orientation;
            return;
        }

        // 以系列已有绑定找回业务类目轴及数值轴。
        var group = _authoredGrid.LayoutGroup;
        bool wasHorizontal = group.Orientation == BarChartOrientation.Horizontal;
        var category = authoredChart.GetAxis(wasHorizontal ? group.Axes.Vertical : group.Axes.Horizontal);
        var value = authoredChart.GetAxis(wasHorizontal ? group.Axes.Horizontal : group.Axes.Vertical);
        if (category == null || value == null) return;

        // 变换轴位置后沿用每条记录及其已经设置的图元材质。
        bool horizontal = orientation == BarChartOrientation.Horizontal;
        category.SetSide(horizontal ? ChartAxisSide.Left : ChartAxisSide.Bottom);
        value.SetSide(horizontal ? ChartAxisSide.Bottom : ChartAxisSide.Left);
        var binding = horizontal ? new ChartAxisBinding(value.Id, category.Id) : new ChartAxisBinding(category.Id, value.Id);
        group.SetLayout(binding, layout, orientation);
        if (_authoredBattery != null && _authoredBattery.LayoutGroup != group)
            _authoredBattery.LayoutGroup.SetLayout(binding, layout, orientation);

        // 刻度使用与当前模式相同的数值含义。
        value.Formatter = layout == BarChartLayout.PercentStacked ? (Func<float, string>)FormatPercent : null;
        authoredChart.Refresh();
    }

    /// <summary>将规范化的坐标轴值显示为百分比。</summary>
    /// <param name="value">同一方向归一化后的坐标值。</param>
    /// <returns>包含百分号的刻度文字。</returns>
    private static string FormatPercent(float value)
    {
        // 柱形共享布局输出同向占比。
        return value.ToString("0'%'", CultureInfo.InvariantCulture);
    }

    /// <summary>从已配置的系列读取初始记录并创建更新缓冲。</summary>
    /// <param name="series">需要持续接收数据的系列。</param>
    /// <param name="initial">保留编辑器数据的初始基准。</param>
    /// <param name="next">每次实时更新写入的缓冲。</param>
    private static void PrepareBuffers(BarSeries<ChartBarRecord> series, out ChartBarRecord[] initial,
        out ChartBarRecord[] next)
    {
        // 各系列拥有独立的类目和业务 ID。
        initial = new ChartBarRecord[series.Data.Count];
        next = new ChartBarRecord[initial.Length];
        for (int index = 0; index < initial.Length; index++) initial[index] = series.Data[index];
    }

    /// <summary>按实际作者记录生成一批新的读数。</summary>
    /// <param name="series">接收更新后的具体柱形系列。</param>
    /// <param name="initial">初次进入 Play 时从配置读取的记录。</param>
    /// <param name="next">由这个系列复用的当轮读数缓冲。</param>
    /// <param name="phase">当前数据动画相位。</param>
    /// <param name="amplitude">当前系列可变化的幅度。</param>
    private static void PublishSeries(BarSeries<ChartBarRecord> series, ChartBarRecord[] initial,
        ChartBarRecord[] next, float phase, float amplitude)
    {
        // 每次更新保留记录标识和类目，仅改变数值。
        for (int index = 0; index < initial.Length; index++)
        {
            // 正负极值保持稳定，其余数据以重复可见的方式变化。
            var record = initial[index];
            float variation = index == 0 || index == 4 ? 0f : Mathf.Sin(phase + index * 0.67f) * amplitude;
            next[index] = new ChartBarRecord(record.Id, record.Category, record.Value + variation);
        }
        series.SetPoints(next);
    }

#if UNITY_EDITOR
    /// <summary>生成可放入场景编辑树的两组模拟功率及其坐标轴。</summary>
    /// <param name="addAxis">接收新建坐标轴的操作。</param>
    /// <param name="addSeries">接收新建系列的操作。</param>
    public static void CreateAuthoringData(Action<ChartAxisDefinition> addAxis, Action<ChartSeriesDefinition> addSeries)
    {
        // 时间段使用可独立变更标签的稳定编号。
        var categories = new ChartCategoryDefinition[CategoryLabels.Length];
        var grid = new ChartBarRecord[categories.Length];
        var battery = new ChartBarRecord[categories.Length];
        for (int index = 0; index < categories.Length; index++)
        {
            // 两组业务数据共享类目，但各自拥有稳定的记录编号。
            string category = "time-" + index;
            categories[index] = new ChartCategoryDefinition(category, CategoryLabels[index]);
            grid[index] = new ChartBarRecord(index + 1, category, GridProfile[index]);
            battery[index] = new ChartBarRecord(index + 101, category, BatteryProfile[index]);
        }

        // 由同一个类目轴和同一个布局组排列两条不同数据系列。
        addAxis(new ChartAxisDefinition("time", ChartAxisSide.Bottom, categories: categories));
        addAxis(new ChartAxisDefinition("power", ChartAxisSide.Left));
        var mainSeries = new BarSeriesDefinition();
        mainSeries.SetIdentity("grid", "电网");
        mainSeries.SetLayout("time", "power");
        mainSeries.SetRecords(new Color32(100, 202, 196, 255), grid);
        var batterySeries = new BarSeriesDefinition();
        batterySeries.SetIdentity("battery", "电池");
        batterySeries.SetLayout("time", "power");
        batterySeries.SetRecords(BatteryColor, battery);
        addSeries(mainSeries);
        addSeries(batterySeries);
    }
#endif

    /// <summary>根据固定时间段生成模拟数据，并更新最新读数。</summary>
    private void PublishValues()
    {
        // 从场景设置为当前两个系列分别更新实际的数据记录。
        if (UsesAuthoredChart)
        {
            // 数量和记录身份保持与 Inspector 中的输入对应。
            PublishSeries(_authoredGrid, _initialGrid, _nextGrid, _phase, 5f);
            if (_authoredBattery != null)
                PublishSeries(_authoredBattery, _initialBattery, _nextBattery, _phase * 0.8f, 4f);
            if (latestValue && _nextGrid.Length != 0)
                latestValue.text = _nextGrid[Math.Min(3, _nextGrid.Length - 1)].Value.ToString(
                    "+0.0;-0.0;0.0", CultureInfo.InvariantCulture) + " 千瓦";
            return;
        }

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
        chart.SetSeries(1, "电池", BatteryColor, _battery);

        // 报告实际功率，百分比模式也保留这一原始数值。
        if (latestValue)
            latestValue.text = _grid[3].y.ToString("+0.0;-0.0;0.0", CultureInfo.InvariantCulture) + " 千瓦";
    }

    /// <summary>让示例的按钮和数值轴说明与实际状态一致。</summary>
    private void UpdateControls()
    {
        // 状态文字描述下一次动作，数值轴单位反映实际计算方式。
        if (pauseLabel) pauseLabel.text = _paused ? "继续" : "暂停";
        if (!UsesAuthoredChart && !chart) return;
        if (orientationLabel)
            orientationLabel.text = CurrentOrientation == BarChartOrientation.Vertical ? "横向" : "纵向";
        if (unitLabel)
            unitLabel.text = CurrentLayout == BarChartLayout.PercentStacked ? "同向功率占比（%）" : "功率（千瓦）";

        // 当前模式保持可见的选中状态，避免额外增加状态标签。
        if (layoutButtons == null) return;
        for (int index = 0; index < layoutButtons.Length; index++)
        {
            // 按当前模式取配色，保持浅色文字在悬停和取得焦点时可读。
            var button = layoutButtons[index];
            if (!button) continue;
            bool isCurrent = index == (int)CurrentLayout;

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

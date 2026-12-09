using System;
using System.Collections.Generic;
using UnityEngine;

namespace JH
{
    /// <summary>可同时排列多个相同坐标轴的柱形系列。</summary>
    public sealed class BarSeriesGroup : IChartSeriesLayout
    {
        /// <summary>本轮参与柱槽分配的系列。</summary>
        private readonly List<IBarLayoutMember> _members = new List<IBarLayoutMember>();

        /// <summary>当前类目中可用的各系列数值。</summary>
        private readonly List<BarValue?> _values = new List<BarValue?>();

        /// <summary>柱形共享的两根轴。</summary>
        public ChartAxisBinding Axes { get; }

        /// <summary>决定柱形按组排列或进行堆叠。</summary>
        public BarChartLayout Mode { get; }

        /// <summary>决定类目和数值分别出现在哪个方向。</summary>
        public BarChartOrientation Orientation { get; }

        /// <summary>柱形组在一个类目槽内占用的比例。</summary>
        public float WidthRatio { get; }

        /// <summary>创建可以由多个柱形系列共用的布局。</summary>
        /// <param name="axes">同一布局中所有柱形使用的轴。</param>
        /// <param name="mode">分组、堆叠或正负百分比布局。</param>
        /// <param name="orientation">类目轴是水平或垂直。</param>
        /// <param name="widthRatio">一个类目槽内的柱形整体占比。</param>
        public BarSeriesGroup(ChartAxisBinding axes, BarChartLayout mode = BarChartLayout.Grouped,
            BarChartOrientation orientation = BarChartOrientation.Vertical, float widthRatio = 0.76f)
        {
            // 宽度不足或超出类目槽会让布局失去可见边界。
            if (!ChartRuntimeCompatibility.IsFinite(widthRatio) || widthRatio <= 0f || widthRatio > 1f)
                throw new ArgumentOutOfRangeException(nameof(widthRatio));
            Axes = axes;
            Mode = mode;
            Orientation = orientation;
            WidthRatio = widthRatio;
        }

        /// <summary>在范围解析之前计算参与布局的全部柱段。</summary>
        /// <param name="chart">当前绘图区。</param>
        /// <param name="ranges">接收组合后轴范围的当前收集器。</param>
        void IChartSeriesLayout.Prepare(PlotChart chart, ChartRangeCollector ranges)
        {
            // 各系列持有自己的布局结果，共用布局只协调当前画面。
            _members.Clear();
            var seriesList = chart.Series;
            for (int index = 0; index < seriesList.Count; index++)
            {
                // 当前图表中可见且属于同一组的系列参与槽位分配。
                var series = seriesList[index];
                if (!series.Visible || !(series is IBarLayoutMember member) || member.Group != this) continue;
                member.ClearLayout();
                _members.Add(member);
            }

            // 没有成对的轴或类目时仍移除了旧的布局结果。
            if (_members.Count == 0 || !ranges.HasAxes(Axes)) return;
            bool horizontal = Orientation == BarChartOrientation.Horizontal;
            var categories = chart.GetAxis(horizontal ? Axes.Vertical : Axes.Horizontal);
            var valueAxis = horizontal ? Axes.Horizontal : Axes.Vertical;
            if (categories.Categories.Count == 0) return;

            // 数值轴由所有实际组合的柱段端点决定。
            double minimum = 0d;
            double maximum = 0d;
            for (int index = 0; index < categories.Categories.Count; index++)
            {
                // 以独立类目身份对齐不同类型的系列。
                PrepareCategory(categories.Categories[index].Id, index, horizontal, ref minimum, ref maximum);
            }

            // 不含非零值时保留一个可辨识的数值轴。
            ranges.Include(valueAxis, minimum == maximum ? new Vector2(0f, 1f) :
                new Vector2(ClampValue(minimum), ClampValue(maximum)));
        }

        /// <summary>准备一个类目中的多个柱槽或堆叠端点。</summary>
        /// <param name="key">类目轴上的业务身份。</param>
        /// <param name="category">类目轴上的槽位置。</param>
        /// <param name="horizontal">柱形是否横向绘制。</param>
        /// <param name="minimum">当前绘制结果的最小数值。</param>
        /// <param name="maximum">当前绘制结果的最大数值。</param>
        private void PrepareCategory(string key, int category, bool horizontal, ref double minimum, ref double maximum)
        {
            // 一次查找每个系列的原始值，供分槽和百分比布局共用。
            _values.Clear();
            double totalPositive = 0d;
            double totalNegative = 0d;
            foreach (var member in _members)
            {
                // 没有该类目的系列保留它的槽位。
                if (!member.TryGetBar(key, out var value))
                {
                    // 用空值区分真实零值和缺测值。
                    _values.Add(null);
                    continue;
                }

                // 百分比布局使用各自正负方向的总量。
                totalPositive += Math.Max(0d, value.Value);
                totalNegative += Math.Max(0d, -(double)value.Value);
                _values.Add(value);
            }

            // 按系列顺序写入独立柱段，堆叠对正负值分别累计。
            double positive = 0d;
            double negative = 0d;
            bool grouped = Mode == BarChartLayout.Grouped;
            float slotWidth = grouped ? WidthRatio / _members.Count : WidthRatio;
            for (int index = 0; index < _members.Count; index++)
            {
                // 零值和缺测都没有几何面积。
                var origin = _values[index];
                if (!origin.HasValue || origin.Value.Value == 0f) continue;
                double value = origin.Value.Value;
                if (Mode == BarChartLayout.PercentStacked)
                    value = 100d * value / (value > 0d ? totalPositive : totalNegative);

                // 每组柱的完整宽度以类目整数位置为中心。
                float low = category - WidthRatio * 0.5f + (grouped ? index * slotWidth : 0f);
                float high = low + slotWidth;
                float gap = grouped ? slotWidth * 0.08f : 0f;
                double start = grouped ? 0d : value > 0d ? positive : negative;
                double end = start + value;
                if (value > 0d) positive = end;
                else negative = end;

                // 用最终端点确定轴范围，编码类目槽的实际位置。
                minimum = Math.Min(minimum, end);
                maximum = Math.Max(maximum, end);
                var first = new Vector2(low + gap, ClampValue(start));
                var second = new Vector2(high - gap, ClampValue(end));
                if (horizontal)
                {
                    // 横向柱交换类目轴和数值轴。
                    first = new Vector2(first.y, first.x);
                    second = new Vector2(second.y, second.x);
                }

                // 保留柱子的原始记录，交互可以解释堆叠之前的数值。
                _members[index].AddColumn(new BarColumn(category, origin.Value, first, second));
            }
        }

        /// <summary>把累计双精度端点约束在可投影的数值范围内。</summary>
        /// <param name="value">计算出的柱形端点。</param>
        /// <returns>用于现有二维投影的有限数值。</returns>
        private static float ClampValue(double value)
        {
            // 保留正负方向，同时规避单精度溢出。
            return (float)Math.Max(-float.MaxValue, Math.Min(float.MaxValue, value));
        }
    }

    /// <summary>柱形共用布局从各系列读取数据的接口。</summary>
    internal interface IBarLayoutMember
    {
        /// <summary>系列选择的柱槽组织方式。</summary>
        BarSeriesGroup Group { get; }

        /// <summary>清除上轮的组合几何。</summary>
        void ClearLayout();

        /// <summary>读取指定类目的原始柱值。</summary>
        /// <param name="category">类目的稳定身份。</param>
        /// <param name="value">源记录和对应数值。</param>
        /// <returns>系列包含该类目时返回 true。</returns>
        bool TryGetBar(string category, out BarValue value);

        /// <summary>保存本轮计算出的柱段。</summary>
        /// <param name="column">类目槽与数值起止位置。</param>
        void AddColumn(BarColumn column);
    }

    /// <summary>一个柱子区间所对应的原始记录。</summary>
    internal readonly struct BarValue
    {
        /// <summary>原始未归一化数值。</summary>
        internal readonly float Value;

        /// <summary>在本次提交中的原始记录位置。</summary>
        internal readonly int Index;

        /// <summary>业务记录的可选身份。</summary>
        internal readonly long? Id;

        /// <summary>保存柱值及其原始记录来源。</summary>
        /// <param name="value">原始数值。</param>
        /// <param name="index">原位置。</param>
        /// <param name="id">可选的稳定身份。</param>
        internal BarValue(float value, int index, long? id)
        {
            // 交互阶段可以读取组合布局之前的实际数值。
            Value = value;
            Index = index;
            Id = id;
        }
    }

    /// <summary>共用柱形布局输出的数值矩形。</summary>
    internal readonly struct BarColumn
    {
        /// <summary>类目槽的实际轴值。</summary>
        internal readonly float Category;

        /// <summary>该柱形对应的业务记录。</summary>
        internal readonly BarValue Origin;

        /// <summary>数值矩形的一角。</summary>
        internal readonly Vector2 Start;

        /// <summary>数值矩形的对角。</summary>
        internal readonly Vector2 End;

        /// <summary>建立一个按类目排列的数值柱段。</summary>
        /// <param name="category">类目位置。</param>
        /// <param name="origin">源记录。</param>
        /// <param name="start">数值矩形第一角。</param>
        /// <param name="end">数值矩形对角。</param>
        internal BarColumn(float category, BarValue origin, Vector2 start, Vector2 end)
        {
            // 将绘制数值与原始记录一起保存到本轮柱槽。
            Category = category;
            Origin = origin;
            Start = start;
            End = end;
        }
    }
}

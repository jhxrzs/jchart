using System;
using System.Collections.Generic;
using UnityEngine;

namespace JH
{
    /// <summary>
    ///  柱状图，数据的 X 是类别位置，Y 是系列的幅值。
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public class Vector2BarChart : Vector2CartesianChart
    {
        /// <summary>一个柱状图可以同时显示的柱段总数上限。</summary>
        public const int MaximumBarCount = 16000;

        /// <summary>附加系列数量的上限，用于保留每个类别的有效柱槽。</summary>
        public const int MaximumAdditionalSeries = 15;

        /// <summary>附加系列的 Inspector 配置，主系列沿用图表数据接口。</summary>
        [SerializeField] private List<BarChartSeries> additionalSeries = new List<BarChartSeries>();

        /// <summary>对应整数类别位置的可选显示文本。</summary>
        /// <remarks>旧版 Unity 通过 SetCategoryLabels 配置，以避开播放器原生反序列化问题。</remarks>
#if UNITY_2020_3_OR_NEWER
        [SerializeField]
#endif
        private string[] categoryLabels = Array.Empty<string>();

        /// <summary>决定同类别数据的并列或堆叠方式。</summary>
        [SerializeField] private BarChartLayout layout;

        /// <summary>决定图表使用竖直柱还是横向条。</summary>
        [SerializeField] private BarChartOrientation orientation;

        /// <summary>根据参与布局的系列数量限制数据记录总量。</summary>
        protected override int CapacityLimit => MaximumBarCount / SeriesCount;

        /// <summary>缓存主系列用于当前绘制的有限值。</summary>
        private readonly Dictionary<float, float> _primaryValues = new Dictionary<float, float>();

        /// <summary>复用类别并集查找，去掉来自多个系列的同类别位置。</summary>
        private readonly HashSet<float> _categorySet = new HashSet<float>();

        /// <summary>本轮按位置排序的类别。</summary>
        private readonly List<float> _categoryPositions = new List<float>();

        /// <summary>本轮准备完成的柱段数据。</summary>
        private readonly List<BarSegment> _segments = new List<BarSegment>();

        /// <summary>取得本轮可绘制的柱段。</summary>
        internal IReadOnlyList<BarSegment> Segments => _segments;

        /// <summary>取得类别刻度的位置。</summary>
        internal IReadOnlyList<float> CategoryPositions => _categoryPositions;

        /// <summary>包含首尾半个类别槽的自动范围。</summary>
        internal Vector2 CategoryRange { get; private set; }

        /// <summary>包含正负极值和零基线的自动数值轴范围。</summary>
        internal Vector2 ValueRange { get; private set; }

        /// <summary>当前图表可以配置的系列数，含主系列。</summary>
        public int SeriesCount => Mathf.Min(additionalSeries.Count, MaximumAdditionalSeries) + 1;

        /// <summary>获取或更改同类别多个系列的显示方式。</summary>
        public BarChartLayout Layout
        {
            get => layout;
            set
            {
                // 布局切换后重新计算柱段和范围。
                if (layout == value) return;
                layout = value;
                Refresh();
            }
        }

        /// <summary>获取或更改数值所在的轴。</summary>
        public BarChartOrientation Orientation
        {
            get => orientation;
            set
            {
                // 方向切换后让几何和轴线在同一批刷新中交换坐标。
                if (orientation == value) return;
                orientation = value;
                Refresh();
            }
        }

        /// <summary>设置整数类别位置对应的标签，未设置的位置显示数字。</summary>
        /// <param name="labels">按类别位置从零排列的标签数组。</param>
        public void SetCategoryLabels(string[] labels)
        {
            // 保存独立配置，防止调用方修改数组导致标签和图形不同步。
            categoryLabels = labels == null ? Array.Empty<string>() : (string[])labels.Clone();
            Refresh();
        }

        /// <summary>指定或更新一个附加系列。</summary>
        /// <param name="index">从一开始的附加系列索引，零表示主系列。</param>
        /// <param name="title">系列名称。</param>
        /// <param name="color">系列填充颜色。</param>
        /// <param name="points">按写入顺序排列的替换数据。</param>
        public void SetSeries(int index, string title, Color color, IReadOnlyList<Vector2> points)
        {
            // 主系列已有 AddPoint、AddPoints 和 Clear 三个标准入口。
            if (index < 1 || index > MaximumAdditionalSeries)
                throw new ArgumentOutOfRangeException(nameof(index));

            // 创建缺失槽位，所有系列使用同一图表容量。
            while (additionalSeries.Count < index)
                additionalSeries.Add(new BarChartSeries());
            var series = additionalSeries[index - 1] ?? (additionalSeries[index - 1] = new BarChartSeries());
            series.SetPoints(title, color, points ?? Array.Empty<Vector2>(), MaxSize);

            // 让同一批次中的系列更新合并为一次渲染。
            Refresh();
        }

        /// <summary>清空主系列和附加系列，保留图表样式。</summary>
        public override void Clear()
        {
            // 所有系列清空后，由主系列入口合并发送一次刷新。
            foreach (var series in additionalSeries) series?.Clear();
            base.Clear();
        }

        /// <summary>获取用于类别刻度的可选自定义文本。</summary>
        /// <param name="value">类别的数值位置。</param>
        /// <returns>配置的标签，未设置时返回 null。</returns>
        internal string GetCategoryLabel(float value)
        {
            // 仅整数类别使用索引标签，连续位置沿用常规数字刻度。
            if (categoryLabels == null || value < 0f || value >= categoryLabels.Length || value != Mathf.Floor(value))
                return null;
            return categoryLabels[(int)value];
        }

        /// <summary>按类别和系列准备矩形的数值端点及自动轴范围。</summary>
        protected override void PreparePlot()
        {
            // 先建立整个图表的类别并集，并为所有系列整理可用的幅值。
            _primaryValues.Clear();
            _categorySet.Clear();
            _categoryPositions.Clear();
            _segments.Clear();
            var data = Data;
            for (int index = 0; index < data.Count; index++)
            {
                // 非有限值不会被投影进网格或参与轴范围计算。
                var point = data[index];
                if (!ChartRuntimeCompatibility.IsFinite(point.x) || !ChartRuntimeCompatibility.IsFinite(point.y)) continue;
                _primaryValues[point.x] = point.y;
                _categorySet.Add(point.x);
            }

            // 附加系列复用各自的查找表，同类别的数据共同参与布局。
            int seriesCount = SeriesCount;
            int capacity = MaxSize;
            for (int index = 1; index < seriesCount; index++)
            {
                // 空系列保留位置，方便分组数据暂时缺测。
                var series = additionalSeries[index - 1];
                if (series == null) continue;
                series.Prepare(capacity);
                foreach (var key in series.Values.Keys) _categorySet.Add(key);
            }

            // 统一按类别位置排序，空图仍提供有效的轴范围。
            _categoryPositions.AddRange(_categorySet);
            _categoryPositions.Sort();
            CategoryRange = new Vector2(0f, 1f);
            ValueRange = new Vector2(0f, 1f);
            if (_categoryPositions.Count == 0) return;

            // 自动类别范围在首尾各留半个柱槽。
            int last = _categoryPositions.Count - 1;
            CategoryRange = new Vector2(ClampCoordinate(_categoryPositions[0] - GetSlotWidth(0) * 0.5d),
                ClampCoordinate(_categoryPositions[last] + GetSlotWidth(last) * 0.5d));

            // 一次生成所有有效柱段，范围从最终显示的端点得出。
            double minimum = 0d;
            double maximum = 0d;
            for (int category = 0; category <= last; category++)
                AppendCategory(category, seriesCount, ref minimum, ref maximum);

            // 全零数据仍保留一个可辨识的数字轴。
            ValueRange = new Vector2(ClampCoordinate(minimum), minimum == maximum ? 1f : ClampCoordinate(maximum));
        }

        /// <summary>为一个类别生成并列柱或正负各自累加的堆叠柱。</summary>
        /// <param name="category">类别索引。</param>
        /// <param name="seriesCount">参与布局的系列数。</param>
        /// <param name="minimum">已准备柱段的最小幅值。</param>
        /// <param name="maximum">已准备柱段的最大幅值。</param>
        private void AppendCategory(int category, int seriesCount, ref double minimum, ref double maximum)
        {
            // 每组柱子的完整槽宽取相邻类别的最近间距。
            float coordinate = _categoryPositions[category];
            double width = GetSlotWidth(category);
            double positive = 0d;
            double negative = 0d;
            double totalPositive = 0d;
            double totalNegative = 0d;
            bool isGrouped = layout == BarChartLayout.Grouped;
            bool isPercent = layout == BarChartLayout.PercentStacked;

            // 百分比模式先分别统计正负幅值，缺测类别按零处理。
            if (isPercent)
            {
                for (int index = 0; index < seriesCount; index++)
                {
                    // 同号部分各自承担百分比的分母。
                    double value = GetValue(index, coordinate);
                    totalPositive += Math.Max(0d, value);
                    totalNegative += Math.Max(0d, -value);
                }
            }

            // 堆叠使用双精度累计，避免多个有限值相加时溢出。
            for (int index = 0; index < seriesCount; index++)
            {
                // 无数据或零幅值无需写入柱段。
                double value = GetValue(index, coordinate);
                if (value == 0d) continue;

                // 百分比模式把同号数据映射到零至一百的数值跨度。
                if (isPercent) value = value / (value > 0d ? totalPositive : totalNegative) * 100d;

                // 并列柱从零开始，堆叠柱从同号上一段的末值开始。
                double start = isGrouped ? 0d : value > 0d ? positive : negative;
                double end = start + value;
                if (value > 0d) positive = end;
                else negative = end;

                // 使用最终柱段范围计算数值轴，并记录该系列的着色来源。
                minimum = Math.Min(minimum, end);
                maximum = Math.Max(maximum, end);
                Color? fill = index == 0 ? null : additionalSeries[index - 1]?.Color;
                _segments.Add(new BarSegment(coordinate, width, ClampCoordinate(start), ClampCoordinate(end),
                    index, isGrouped ? index : 0, isGrouped ? seriesCount : 1, fill));
            }
        }

        /// <summary>读取一个系列在指定类别的值。</summary>
        /// <param name="series">零表示主系列。</param>
        /// <param name="category">类别的原始数值位置。</param>
        /// <returns>有效幅值，缺测时返回零。</returns>
        private float GetValue(int series, float category)
        {
            // 主系列和附加系列都使用同样的类别查找规则。
            var values = series == 0 ? _primaryValues : additionalSeries[series - 1]?.Values;
            return values != null && values.TryGetValue(category, out float value) ? value : 0f;
        }

        /// <summary>取得某个类别在数值坐标中的完整槽宽。</summary>
        /// <param name="index">类别的排序索引。</param>
        /// <returns>可用于居中绘制的槽宽。</returns>
        private double GetSlotWidth(int index)
        {
            // 单类别使用一个单位，大坐标时保证两侧边界具备可表示的间距。
            double category = _categoryPositions[index];
            if (_categoryPositions.Count == 1) return Math.Max(1d, Math.Abs(category) * 1e-6d);

            // 相邻距离取较小值，保证各类别的柱槽互不重叠。
            double before = index > 0 ? category - _categoryPositions[index - 1] : double.PositiveInfinity;
            double after = index + 1 < _categoryPositions.Count
                ? _categoryPositions[index + 1] - category
                : double.PositiveInfinity;
            return Math.Min(before, after);
        }

        /// <summary>将双精度计算结果限制在投影支持的坐标范围。</summary>
        /// <param name="value">柱段或类别的数值边界。</param>
        /// <returns>有限单精度坐标。</returns>
        internal static float ClampCoordinate(double value) => (float)ChartRuntimeCompatibility.Clamp(value, -float.MaxValue, float.MaxValue);

        /// <summary>渲染器使用的单个柱段布局。</summary>
        internal readonly struct BarSegment
        {
            /// <summary>该组柱子对应的类别位置。</summary>
            internal readonly float Category;
            /// <summary>该类别的完整槽宽。</summary>
            internal readonly double Width;
            /// <summary>数值方向上的起点。</summary>
            internal readonly float Start;
            /// <summary>数值方向上的终点。</summary>
            internal readonly float End;
            /// <summary>柱段所属的原始系列索引。</summary>
            internal readonly int SeriesIndex;

            /// <summary>同组柱子中的子槽索引。</summary>
            internal readonly int Slot;
            /// <summary>同组柱子的子槽数。</summary>
            internal readonly int SlotCount;
            /// <summary>附加系列颜色，主系列沿用渲染器颜色。</summary>
            internal readonly Color? Fill;

            /// <summary>保存一个柱段的类别、起止值和样式。</summary>
            /// <param name="category">类别位置。</param>
            /// <param name="width">类别槽宽。</param>
            /// <param name="start">数值起点。</param>
            /// <param name="end">数值终点。</param>
            /// <param name="seriesIndex">原始数据所属的系列索引。</param>
            /// <param name="slot">子槽索引。</param>
            /// <param name="slotCount">子槽数量。</param>
            /// <param name="fill">附加系列颜色。</param>
            internal BarSegment(float category, double width, float start, float end, int seriesIndex,
                int slot, int slotCount, Color? fill)
            {
                // 数值布局和系列样式一同提交给本轮渲染。
                Category = category;
                Width = width;
                Start = start;
                End = end;
                SeriesIndex = seriesIndex;
                Slot = slot;
                SlotCount = slotCount;
                Fill = fill;
            }
        }
    }
}

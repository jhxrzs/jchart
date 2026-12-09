using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;

namespace JH
{
    /// <summary>一个时间计划中的任务区间或零时长里程碑。</summary>
    public readonly struct GanttInterval
    {
        /// <summary>识别任务所属业务泳道。</summary>
        public string LaneId { get; }

        /// <summary>任务可读名称。</summary>
        public string Label { get; }

        /// <summary>任务实际开始日期和时间。</summary>
        public DateTime Start { get; }

        /// <summary>任务实际结束日期和时间。</summary>
        public DateTime End { get; }

        /// <summary>任务在业务数据中的可选记录 ID。</summary>
        public long? RecordId { get; }

        /// <summary>该任务实际显示的颜色。</summary>
        public Color32 Color { get; }

        /// <summary>记录使用同一时间基准的开始和结束时间。</summary>
        /// <param name="laneId">任务所在泳道的 ID。</param>
        /// <param name="label">用于交互和标签的任务名称。</param>
        /// <param name="start">任务起始时间。</param>
        /// <param name="end">任务结束时间，与起始相同时视为里程碑。</param>
        /// <param name="recordId">用于悬停查找的可选任务记录 ID。</param>
        /// <param name="color">可选的任务颜色。</param>
        public GanttInterval(string laneId, string label, DateTime start, DateTime end, long? recordId = null,
            Color32? color = null)
        {
            // 原始日期和标识完整保留到图形准备阶段。
            LaneId = laneId;
            Label = label;
            Start = start;
            End = end;
            RecordId = recordId;
            Color = color ?? new Color32(97, 204, 190, 245);
        }
    }

    /// <summary>从原始记录读取泳道、起止日期和任务 ID。</summary>
    /// <typeparam name="TPoint">系列保存的原始记录类型。</typeparam>
    public interface IGanttMapper<TPoint> where TPoint : struct
    {
        /// <summary>读取实际任务时间与元数据。</summary>
        /// <param name="point">需要绘制的原始记录。</param>
        /// <param name="interval">映射后的业务区间。</param>
        /// <returns>记录可供布局使用时返回 true。</returns>
        bool TryMap(in TPoint point, out GanttInterval interval);
    }

    /// <summary>以独立日期轴、任务泳道和里程碑呈现执行计划。</summary>
    /// <typeparam name="TPoint">项目管理业务使用的原始任务结构。</typeparam>
    public sealed class GanttSeries<TPoint> : PointSeries<TPoint> where TPoint : struct
    {
        /// <summary>轴标签和细网格的颜色。</summary>
        private static readonly Color32 Guide = new Color32(116, 158, 191, 165);

        /// <summary>交替泳道的背景色。</summary>
        private static readonly Color32 LaneShade = new Color32(69, 103, 149, 41);

        /// <summary>外部指定且已经复制的泳道模型。</summary>
        private readonly ChartCategory[] _lanes;

        /// <summary>原始的泳道业务键与显示顺序。</summary>
        private readonly Dictionary<string, int> _indices = new Dictionary<string, int>(StringComparer.Ordinal);

        /// <summary>将任务记录转换到已定义泳道的规则。</summary>
        private readonly IGanttMapper<TPoint> _mapper;

        /// <summary>已经映射到泳道的任务和里程碑。</summary>
        private readonly List<Prepared> _prepared = new List<Prepared>();

        /// <summary>当前画面内的任务与原始记录关系。</summary>
        private readonly ChartAreaHits _areas = new ChartAreaHits();

        /// <summary>当前图层用于日期和泳道显示的文字池。</summary>
        private ChartLabels _labels;

        /// <summary>自动计算时有效业务时间的起点。</summary>
        private long _autoStart;

        /// <summary>自动计算时有效业务时间的终点。</summary>
        private long _autoEnd;

        /// <summary>覆盖当前日期窗口的指定起点。</summary>
        private long? _windowStart;

        /// <summary>覆盖当前日期窗口的指定终点。</summary>
        private long _windowEnd;

        /// <summary>创建使用显式泳道顺序的甘特图。</summary>
        /// <param name="id">绘图区的系列标识。</param>
        /// <param name="name">图例可用的系列名称。</param>
        /// <param name="lanes">按从上到下顺序排列的泳道。</param>
        /// <param name="mapper">任务记录映射规则。</param>
        /// <param name="storage">可选的原始任务数据存储。</param>
        public GanttSeries(string id, string name, IReadOnlyList<ChartCategory> lanes, IGanttMapper<TPoint> mapper,
            IList<TPoint> storage = null) : base(id, name, storage)
        {
            // 只有非空且身份唯一的定义可以接受任务数据。
            if (lanes == null || lanes.Count == 0) throw new ArgumentException("甘特图至少需要一条泳道。", nameof(lanes));
            _mapper = mapper ?? throw new ArgumentNullException(nameof(mapper));
            _lanes = new ChartCategory[lanes.Count];
            for (int index = 0; index < lanes.Count; index++)
            {
                // 保留配置定义的显示顺序，不受数据写入顺序影响。
                var lane = lanes[index];
                if (string.IsNullOrEmpty(lane.Id) || _indices.ContainsKey(lane.Id))
                    throw new ArgumentException("泳道需要唯一身份。", nameof(lanes));
                _indices.Add(lane.Id, index);
                _lanes[index] = lane;
            }
        }

        /// <summary>用指定时间范围代替根据任务自动计算的可见区间。</summary>
        /// <param name="start">可见区间开始时间，空值恢复自动范围。</param>
        /// <param name="end">可见区间结束时间，必须晚于开始时间。</param>
        public void SetWindow(DateTime? start, DateTime? end)
        {
            // 仅在两个端点成对且时间方向有效时允许指定窗口。
            if (start.HasValue != end.HasValue || start.HasValue && start.Value >= end.Value)
                throw new ArgumentException("时间窗口需要有效的前后边界。", nameof(end));
            _windowStart = start?.Ticks;
            _windowEnd = end?.Ticks ?? 0L;
            RequestRefresh();
        }

        /// <summary>建立随系列负责的日期与泳道文字。</summary>
        /// <param name="layer">图表提供的图层根。</param>
        /// <returns>用于绘制甘特图的组件。</returns>
        protected override MaskableGraphic CreateGraphic(GameObject layer)
        {
            // 文字元素与任务图形共享图层生命周期。
            _labels = new ChartLabels(layer.transform);
            return base.CreateGraphic(layer);
        }

        /// <summary>索引有效泳道和任务的原始范围。</summary>
        protected override void PrepareData()
        {
            // 任务不存在或无法映射时保留空的准备状态。
            _prepared.Clear();
            _autoStart = DateTime.MaxValue.Ticks;
            _autoEnd = 0L;
            for (int index = 0; index < Data.Count; index++)
            {
                // 无法识别泳道或结束早于开始的任务不会形成可见区域。
                var point = Data[index];
                if (!_mapper.TryMap(in point, out var interval) || interval.End < interval.Start ||
                    interval.LaneId == null || !_indices.TryGetValue(interval.LaneId, out int lane)) continue;
                _prepared.Add(new Prepared(index, lane, interval));
                _autoStart = Math.Min(_autoStart, interval.Start.Ticks);
                _autoEnd = Math.Max(_autoEnd, interval.End.Ticks);
            }

            // 同一瞬时的里程碑也拥有可画出日期参考的窗口。
            if (_prepared.Count == 0)
            {
                // 没有任务且没有外部窗口时暂不输出日期刻度。
                _autoStart = _autoEnd = 0L;
            }
            else if (_autoStart == _autoEnd)
            {
                // 在 DateTime 合法边界内为单一日期保留左右空间。
                _autoStart = Math.Max(0L, _autoStart - TimeSpan.TicksPerDay);
                _autoEnd = Math.Min(DateTime.MaxValue.Ticks, _autoEnd + TimeSpan.TicksPerDay);
            }
        }

        /// <summary>在日期窗口内放置泳道、任务区间和里程碑。</summary>
        /// <param name="frame">共享绘图区和提交批次。</param>
        protected override void Present(ChartFrame frame)
        {
            // 只将完成的任务布局变成可交互画面。
            var shape = (ChartGeometryGraphic)Graphic;
            var geometry = shape.BeginFrame();
            _labels.Begin();
            _areas.Begin();
            var plot = frame.PlotRect;
            float inset = Mathf.Min(130f, plot.width * 0.24f);
            var graph = Rect.MinMaxRect(plot.xMin + inset, plot.yMin + 36f, plot.xMax - 16f, plot.yMax - 11f);
            long start = _windowStart ?? _autoStart;
            long end = _windowStart.HasValue ? _windowEnd : _autoEnd;
            if (graph.width > 4f && graph.height > 4f)
            {
                // 空时间窗口依然可以展示具有名称的泳道。
                float row = graph.height / _lanes.Length;
                DrawLanes(geometry, graph, row, inset);
                if (start < end)
                {
                    // 日期参考和任务使用同一个时间投影。
                    DrawDates(geometry, graph, start, end);
                    foreach (var item in _prepared) DrawTask(geometry, graph, row, start, end, item);
                }
            }

            // 回收上次可见的额外文本与已经移除的任务命中区域。
            shape.CommitFrame();
            _areas.Commit();
            _labels.Commit();
        }

        /// <summary>用独立显示顺序铺设任务泳道。</summary>
        /// <param name="geometry">当前输出的网格。</param>
        /// <param name="graph">实际时间图的局部范围。</param>
        /// <param name="row">单个泳道的高度。</param>
        /// <param name="inset">为泳道名称预留的横向宽度。</param>
        private void DrawLanes(ChartGeometry geometry, Rect graph, float row, float inset)
        {
            // 偶数行使用浅底色以便在多个任务之间横向追踪。
            for (int index = 0; index < _lanes.Length; index++)
            {
                // 泳道在日期改变时依然保持自己的位置。
                float y = graph.yMax - (index + 0.5f) * row;
                if ((index & 1) == 0) geometry.AddRect(new Rect(graph.xMin, y - row * 0.5f, graph.width, row), LaneShade);
                if (row >= 15f && inset >= 30f)
                    _labels.Add(_lanes[index].Label, new Vector2(graph.xMin - inset * 0.5f, y), 13f, Guide, inset - 8f);
            }
        }

        /// <summary>在当前日期窗口中放置等时间间隔的参考刻度。</summary>
        /// <param name="geometry">当前图层网格。</param>
        /// <param name="graph">时间轴的可显示范围。</param>
        /// <param name="start">实际窗口开始的时钟刻度。</param>
        /// <param name="end">实际窗口结束的时钟刻度。</param>
        private void DrawDates(ChartGeometry geometry, Rect graph, long start, long end)
        {
            // 窄面板减少刻度数量，避免大部分日期互相覆盖。
            int count = Mathf.Clamp(Mathf.FloorToInt(graph.width / 91f), 2, 8);
            long duration = end - start;
            string format = duration <= TimeSpan.TicksPerDay ? "HH:mm:ss" :
                duration <= TimeSpan.TicksPerDay * 370L ? "MMM d" : "yyyy-MM";
            for (int step = 0; step <= count; step++)
            {
                // 用整数插值到最终时钟刻度，避免极端日期越界。
                long time = start + duration / count * step + duration % count * step / count;
                float x = Mathf.Lerp(graph.xMin, graph.xMax, (float)step / count);
                geometry.AddLine(new Vector2(x, graph.yMin), new Vector2(x, graph.yMax), 1.5f, Guide);
                float labelX = Mathf.Clamp(x, graph.xMin + 26f, graph.xMax - 26f);
                if (graph.width >= 144f)
                    _labels.Add(new DateTime(time).ToString(format, CultureInfo.InvariantCulture),
                        new Vector2(labelX, graph.yMin - 17f), 12f, Guide, 74f);
            }
        }

        /// <summary>输出一个与日期窗口相交的具体任务。</summary>
        /// <param name="geometry">本轮实际场景几何。</param>
        /// <param name="graph">任务允许绘制的区域。</param>
        /// <param name="row">对应泳道的高度。</param>
        /// <param name="start">当前窗口的时间起点。</param>
        /// <param name="end">当前窗口的时间终点。</param>
        /// <param name="item">经过泳道校验的原始任务。</param>
        private void DrawTask(ChartGeometry geometry, Rect graph, float row, long start, long end, Prepared item)
        {
            // 只提交当前窗口内实际可见的区间部分。
            var task = item.Task;
            long first = Math.Max(start, task.Start.Ticks);
            long last = Math.Min(end, task.End.Ticks);
            if (first > last || first == last && task.Start != task.End) return;
            float x0 = Mathf.Lerp(graph.xMin, graph.xMax, (float)((double)(first - start) / (end - start)));
            float x1 = Mathf.Lerp(graph.xMin, graph.xMax, (float)((double)(last - start) / (end - start)));
            float y = graph.yMax - (item.Lane + 0.5f) * row;
            float half = Mathf.Min(row * 0.31f, 17f);
            var days = new Vector2((float)((task.Start.Ticks - start) / (double)TimeSpan.TicksPerDay),
                (float)((task.End.Ticks - start) / (double)TimeSpan.TicksPerDay));
            var hit = new ChartHit(Id, item.Index, days, 0f, task.RecordId, task.Label);

            // 零时长任务有菱形足迹，其他任务保留真实起止位置。
            if (task.Start == task.End)
            {
                // 菱形的两侧被限制在当前时间窗内。
                var a = new Vector2(Mathf.Max(graph.xMin, x0 - half), y);
                var b = new Vector2(x0, y + half);
                var c = new Vector2(Mathf.Min(graph.xMax, x0 + half), y);
                var d = new Vector2(x0, y - half);
                geometry.AddQuad(a, b, c, d, task.Color);
                _areas.AddQuad(a, b, c, d, hit);
            }
            else if (x0 < x1)
            {
                // 长区间可容纳外部标题，短区间仍保留原始数据拾取。
                var bounds = Rect.MinMaxRect(x0, y - half, x1, y + half);
                geometry.AddRect(bounds, task.Color);
                _areas.AddRect(bounds, hit);
                if (bounds.width >= 83f && row >= 24f)
                    _labels.Add(task.Label, bounds.center, 12f, new Color32(19, 35, 48, 255), bounds.width - 9f);
            }
        }

        /// <summary>从画面上实际显示的任务或里程碑读取业务记录。</summary>
        /// <param name="localPoint">绘图区内的局部指针。</param>
        /// <param name="radius">系列通用交互容差。</param>
        /// <param name="hit">原始任务及相对窗口开始的起止天数。</param>
        /// <returns>画面区域被一个任务实际占用时返回 true。</returns>
        protected override bool TryHit(Vector2 localPoint, float radius, out ChartHit hit)
        {
            // 背景泳道和日期刻度不对应任务。
            return _areas.TryHit(localPoint, out hit);
        }

        /// <summary>在布局前保留任务源位置与明确的泳道身份。</summary>
        private readonly struct Prepared
        {
            /// <summary>源记录索引。</summary>
            internal readonly int Index;

            /// <summary>所属泳道的显示顺序。</summary>
            internal readonly int Lane;

            /// <summary>已经验证身份及时间顺序的任务数据。</summary>
            internal readonly GanttInterval Task;

            /// <summary>将任务和其原始追踪信息保留在一起。</summary>
            /// <param name="index">源业务索引。</param>
            /// <param name="lane">对应泳道的位置。</param>
            /// <param name="task">原始任务及日期。</param>
            internal Prepared(int index, int lane, GanttInterval task)
            {
                // 布局阶段不再读取可能已经修改的源存储。
                Index = index;
                Lane = lane;
                Task = task;
            }
        }
    }
}

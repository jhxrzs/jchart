using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace JH
{
    /// <summary>一天的观察数值与原始业务来源。</summary>
    public readonly struct CalendarHeatValue
    {
        /// <summary>忽略时分秒的业务日期。</summary>
        public DateTime Date { get; }

        /// <summary>用于色阶的当天强度。</summary>
        public float Intensity { get; }

        /// <summary>业务记录的可选标识。</summary>
        public long? RecordId { get; }

        /// <summary>创建一条日历热力记录。</summary>
        /// <param name="date">该条数据实际所属的日期。</param>
        /// <param name="intensity">当天的实际强度。</param>
        /// <param name="recordId">可选的源标识。</param>
        public CalendarHeatValue(DateTime date, float intensity, long? recordId = null)
        {
            // 日历按观察日期对齐，时区转换由业务侧完成。
            Date = date.Date;
            Intensity = intensity;
            RecordId = recordId;
        }
    }

    /// <summary>取得业务记录对应的日期和强度。</summary>
    /// <typeparam name="TPoint">源业务类型。</typeparam>
    public interface ICalendarHeatMapper<TPoint> where TPoint : struct
    {
        /// <summary>将业务记录转换成单日热力信息。</summary>
        /// <param name="point">业务原始内容。</param>
        /// <param name="value">日期和数值。</param>
        /// <returns>此记录描述了可视化日期时返回 true。</returns>
        bool TryMap(in TPoint point, out CalendarHeatValue value);
    }

    /// <summary>将一个日期区间排列成按周分列、按工作日分行的热力图。</summary>
    /// <typeparam name="TPoint">原始日期记录。</typeparam>
    public sealed class CalendarHeatmapSeries<TPoint> : PointSeries<TPoint> where TPoint : struct
    {
        /// <summary>从上到下的星期标签。</summary>
        private static readonly string[] Weekdays = { "Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun" };

        /// <summary>未上报数据日期的背景。</summary>
        private static readonly Color32 Empty = new(45, 63, 85, 200);

        /// <summary>日期与月份标签的颜色。</summary>
        private static readonly Color32 Labels = new(175, 196, 218, 255);

        /// <summary>当前视图的首日。</summary>
        private readonly DateTime _firstDay;

        /// <summary>当前视图包含的连续天数。</summary>
        private readonly int _days;

        /// <summary>用于即时命中的 ISO 日期文本。</summary>
        private readonly string[] _dateLabels;

        /// <summary>业务记录到日历值的映射。</summary>
        private readonly ICalendarHeatMapper<TPoint> _mapper;

        /// <summary>以视图区间中的天数索引保存最后一条有效记录。</summary>
        private readonly Dictionary<int, Day> _data = new();

        /// <summary>当前实际显示且存在记录的日期格。</summary>
        private List<VisibleDay> _visible = new();

        /// <summary>待发布日期格的命中区域。</summary>
        private List<VisibleDay> _pending = new();

        /// <summary>当前日历的实际颜色范围。</summary>
        private Vector2 _range;

        /// <summary>重复使用的月份和工作日标签。</summary>
        private ChartLabels _labels;

        /// <summary>创建用于观察日常变化的连续日历。</summary>
        /// <param name="id">当前绘图区内的系列身份。</param>
        /// <param name="name">图例名称。</param>
        /// <param name="firstDay">绘图区间开始的日期。</param>
        /// <param name="days">可见区间包含的天数。</param>
        /// <param name="mapper">从源记录提取实际日期和数值。</param>
        /// <param name="storage">可选原始存储。</param>
        public CalendarHeatmapSeries(string id, string name, DateTime firstDay, int days, ICalendarHeatMapper<TPoint> mapper,
            IList<TPoint> storage = null) : base(id, name, storage)
        {
            // 限制到最多一年期的连贯布局，并确保所有日期可用于计算。
            _firstDay = firstDay.Date;
            if (days <= 0 || days > 366 || (DateTime.MaxValue.Date - _firstDay).Days < days - 1)
                throw new ArgumentOutOfRangeException(nameof(days));
            _days = days;
            _mapper = mapper ?? throw new ArgumentNullException(nameof(mapper));

            // 日期在系列生命周期内固定，拾取时直接复用文本。
            _dateLabels = new string[days];
            for (int day = 0; day < days; day++)
                _dateLabels[day] = _firstDay.AddDays(day).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        /// <summary>按日期合并区间内的有效记录和真实色阶范围。</summary>
        protected override void PrepareData()
        {
            // 只有当前视图内的日期参加着色和范围统计。
            _data.Clear();
            for (int index = 0; index < Data.Count; index++)
            {
                // 数据以自然日对齐，缺测日期留在空白格。
                var point = Data[index];
                if (!_mapper.TryMap(in point, out var mapped) || !float.IsFinite(mapped.Intensity)) continue;
                int day = (mapped.Date - _firstDay).Days;
                if (day >= 0 && day < _days) _data[day] = new Day(index, mapped);
            }

            // 已更新的重复日期只以最后一个有效值参加色阶统计。
            _range = new Vector2(float.PositiveInfinity, float.NegativeInfinity);
            foreach (var day in _data.Values)
            {
                // 以实际可见单元的值域解释颜色。
                _range.x = Mathf.Min(_range.x, day.Value.Intensity);
                _range.y = Mathf.Max(_range.y, day.Value.Intensity);
            }

            // 全空区间只显示日历的背景色。
            if (_data.Count == 0) _range = Vector2.zero;
        }

        /// <summary>绘制日期格、月份标注和实际可查询的颜色。</summary>
        /// <param name="frame">构建日期网格时使用的绘图区。</param>
        protected override void Present(ChartFrame frame)
        {
            // 绘图与文字共用同一个大小和左下角原点。
            var graphic = (ChartGeometryGraphic)Graphic;
            var geometry = graphic.BeginFrame();
            _labels ??= new ChartLabels(graphic.transform);
            _labels.Begin();
            _pending.Clear();
            DrawCalendar(geometry, frame.PlotRect);

            // 发布已经绘制的日期区域，空白日不进入拾取。
            _labels.Commit();
            graphic.CommitFrame();
            (_visible, _pending) = (_pending, _visible);
        }

        /// <summary>计算周行列并提交每个实际日期的网格。</summary>
        /// <param name="geometry">当前图层的几何写入目标。</param>
        /// <param name="plot">独立图层的布局矩形。</param>
        private void DrawCalendar(ChartGeometry geometry, Rect plot)
        {
            // 周一到周日由上到下排布，显示区间从首个周列开始。
            int offset = ((int)_firstDay.DayOfWeek + 6) % 7;
            int columns = (_days + offset + 6) / 7;
            float cell = Mathf.Min((plot.width - 64f) / columns, (plot.height - 52f) / 7f);
            if (cell < 1f) return;

            // 让日期图保持方格，并在较宽的布局中居中。
            var origin = new Vector2(plot.center.x - columns * cell * 0.5f + 24f,
                plot.center.y + cell * 3.5f - 8f);
            for (int row = 0; row < 7; row++)
            {
                // 工作日标签与对应行的中心对齐。
                if (row % 2 == 0)
                    _labels.Add(Weekdays[row], new Vector2(origin.x - 23f, origin.y - (row + 0.5f) * cell),
                        12f, Labels, 48f);
            }

            // 每个日期保留它实际所属的周列与星期。
            for (int day = 0; day < _days; day++)
            {
                // 内缩少量空间，区分相邻热力单元。
                int column = (day + offset) / 7;
                int row = (day + offset) % 7;
                float gap = Mathf.Min(2f, cell * 0.17f);
                var rect = new Rect(origin.x + column * cell + gap * 0.5f,
                    origin.y - (row + 1) * cell + gap * 0.5f, cell - gap, cell - gap);

                // 对有真实业务记录的日期使用强度色阶。
                var date = _firstDay.AddDays(day);
                bool present = _data.TryGetValue(day, out var record);
                if (present)
                {
                    // 颜色归一化只发生于绘制时，拾取仍输出实际数值。
                    var color = ChartColorScale.Evaluate(record.Value.Intensity, _range,
                        new Color32(51, 91, 136, 255), new Color32(66, 183, 186, 255), new Color32(249, 191, 104, 255));
                    geometry.AddRect(rect, color);
                    _pending.Add(new VisibleDay(record, rect));
                }
                else
                {
                    // 没有数据的有效日期用中性格子标明。
                    geometry.AddRect(rect, Empty);
                }

                // 首个月只剩几天时把标签位置留给同周出现的新月。
                int leftInMonth = DateTime.DaysInMonth(date.Year, date.Month) - date.Day + 1;
                if (date.Day == 1 || day == 0 && (leftInMonth >= _days || leftInMonth + offset >= 7))
                    _labels.Add(date.ToString("MMM", CultureInfo.InvariantCulture),
                        new Vector2(rect.center.x, origin.y + 14f), 12f, Labels, 48f);
            }
        }

        /// <summary>查询日期格下的业务记录。</summary>
        /// <param name="localPoint">相对于图层左下角的指针位置。</param>
        /// <param name="radius">公共拾取接口的容差。</param>
        /// <param name="hit">日期原始记录和强度。</param>
        /// <returns>位于实际着色日期的网格内时返回 true。</returns>
        protected override bool TryHit(Vector2 localPoint, float radius, out ChartHit hit)
        {
            // 仅有数据的实际日期格能够提交业务详情。
            for (int index = _visible.Count - 1; index >= 0; index--)
            {
                // 由画面边界判断相邻格子之间的空隙。
                var cell = _visible[index];
                if (!cell.Rect.Contains(localPoint)) continue;
                var day = cell.Record;
                int offset = (day.Value.Date - _firstDay).Days;
                hit = new ChartHit(Id, day.Index, new Vector2(offset, day.Value.Intensity), 0f, day.Value.RecordId,
                    _dateLabels[offset]);
                return true;
            }

            // 没有真实日期数据时无法提供记录。
            hit = default;
            return false;
        }

        /// <summary>日期对应的源索引和实际业务值。</summary>
        private readonly struct Day
        {
            /// <summary>原始记录位置。</summary>
            internal readonly int Index;

            /// <summary>当日的日期和强度。</summary>
            internal readonly CalendarHeatValue Value;

            /// <summary>保留有效日期及其来源。</summary>
            /// <param name="index">源记录位置。</param>
            /// <param name="value">有效业务日期。</param>
            internal Day(int index, CalendarHeatValue value)
            {
                // 聚合后的每一天仍能指向它实际采用的记录。
                Index = index;
                Value = value;
            }
        }

        /// <summary>当前画面中的日期格子。</summary>
        private readonly struct VisibleDay
        {
            /// <summary>实际被映射到该格的记录。</summary>
            internal readonly Day Record;

            /// <summary>经过日期定位后的可见面积。</summary>
            internal readonly Rect Rect;

            /// <summary>记录真实格子及其源值。</summary>
            /// <param name="record">日期与强度。</param>
            /// <param name="rect">显示格子局部范围。</param>
            internal VisibleDay(Day record, Rect rect)
            {
                // 拾取阶段使用当前画面的同一矩形。
                Record = record;
                Rect = rect;
            }
        }
    }
}

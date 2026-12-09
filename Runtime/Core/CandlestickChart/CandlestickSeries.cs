using System;
using System.Collections.Generic;
using UnityEngine;

namespace JH
{
    /// <summary>在一个轴值位置上的开盘、最高、最低与收盘信息。</summary>
    public readonly struct CandlestickValue
    {
        /// <summary>横轴上对应的周期位置。</summary>
        public float X { get; }

        /// <summary>周期的开盘值。</summary>
        public float Open { get; }

        /// <summary>周期内达到的最高值。</summary>
        public float High { get; }

        /// <summary>周期内达到的最低值。</summary>
        public float Low { get; }

        /// <summary>周期结束时的收盘值。</summary>
        public float Close { get; }

        /// <summary>周期可选的业务标识。</summary>
        public long? RecordId { get; }

        /// <summary>用于交互的周期名称。</summary>
        public string Label { get; }

        /// <summary>创建一根蜡烛的业务值。</summary>
        /// <param name="x">周期横向位置。</param>
        /// <param name="open">开盘值。</param>
        /// <param name="high">最高值。</param>
        /// <param name="low">最低值。</param>
        /// <param name="close">收盘值。</param>
        /// <param name="recordId">可选的原始记录标识。</param>
        /// <param name="label">提示框中的周期名称。</param>
        public CandlestickValue(float x, float open, float high, float low, float close, long? recordId = null,
            string label = null)
        {
            // 保留四个独立字段，几何生成前验证它们的关系。
            X = x;
            Open = open;
            High = high;
            Low = low;
            Close = close;
            RecordId = recordId;
            Label = label;
        }
    }

    /// <summary>从源记录中提取当前周期的金融数值。</summary>
    /// <typeparam name="TPoint">系列保存的业务结构。</typeparam>
    public interface ICandlestickMapper<TPoint> where TPoint : struct
    {
        /// <summary>取得当前周期需要绘制的实际开高低收数据。</summary>
        /// <param name="point">原始记录。</param>
        /// <param name="value">显示涉及的全部字段。</param>
        /// <returns>源记录可以映射时返回 true。</returns>
        bool TryMap(in TPoint point, out CandlestickValue value);
    }

    /// <summary>用 K 线实体与上下影线显示周期内的金融数值。</summary>
    /// <typeparam name="TPoint">金融记录的原始类型。</typeparam>
    public sealed class CandlestickSeries<TPoint> : PointSeries<TPoint> where TPoint : struct
    {
        /// <summary>系列当前绑定的横轴和纵轴。</summary>
        private readonly ChartAxisBinding _axes;

        /// <summary>从业务记录提取数值的规则。</summary>
        private readonly ICandlestickMapper<TPoint> _mapper;

        /// <summary>有效数据按周期位置排列的缓存。</summary>
        private readonly List<Sample> _prepared = new List<Sample>();

        /// <summary>已提交画面的拾取区域。</summary>
        private List<VisibleCandle> _visible = new List<VisibleCandle>();

        /// <summary>下一次画面用于拾取的数据。</summary>
        private List<VisibleCandle> _pending = new List<VisibleCandle>();

        /// <summary>当前周期样本的横向值域。</summary>
        private Vector2 _xRange;

        /// <summary>全部有效周期的最低和最高值。</summary>
        private Vector2 _yRange;

        /// <summary>上涨、下跌和持平实体的颜色。</summary>
        private Color _rise = new Color32(79, 207, 158, 255);

        /// <summary>下跌色。</summary>
        private Color _fall = new Color32(242, 112, 117, 255);

        /// <summary>持平时绘制的线色。</summary>
        private Color _flat = new Color32(172, 189, 216, 255);

        /// <summary>实体占相邻周期之间的宽度比例。</summary>
        private float _widthRatio = 0.66f;

        /// <summary>当前实体占局部周期宽度的比例。</summary>
        public float WidthRatio
        {
            // 读取有效绘制设置。
            get => _widthRatio;
            set
            {
                // 正值保留实体面积，限制宽度避免邻近周期相互盖住。
                if (!ChartRuntimeCompatibility.IsFinite(value) || value <= 0f || value > 1f) throw new ArgumentOutOfRangeException(nameof(value));
                _widthRatio = value;
                RequestRefresh();
            }
        }

        /// <summary>创建一组具有独立轴绑定和业务身份的 K 线。</summary>
        /// <param name="id">图表中的稳定系列标识。</param>
        /// <param name="name">图例名称。</param>
        /// <param name="axes">周期和数值轴的身份。</param>
        /// <param name="mapper">从业务记录取得开高低收的数据规则。</param>
        /// <param name="storage">可选原始数据存储。</param>
        public CandlestickSeries(string id, string name, ChartAxisBinding axes, ICandlestickMapper<TPoint> mapper,
            IList<TPoint> storage = null) : base(id, name, storage)
        {
            // 数据类型和可视化配置能够独立更换。
            _axes = axes;
            _mapper = mapper ?? throw new ArgumentNullException(nameof(mapper));
        }

        /// <summary>一次设置涨跌和持平颜色。</summary>
        /// <param name="rise">收高于开时使用的颜色。</param>
        /// <param name="fall">收低于开时使用的颜色。</param>
        /// <param name="flat">收开相同时使用的颜色。</param>
        public void SetColors(Color rise, Color fall, Color flat)
        {
            // 配色更新复用已有的周期排序数据。
            _rise = rise;
            _fall = fall;
            _flat = flat;
            RequestRefresh();
        }

        /// <summary>过滤畸形周期并提取完整的影线范围。</summary>
        protected override void PrepareData()
        {
            // 在准备阶段保留有效记录及其原始业务位置。
            _prepared.Clear();
            _xRange = _yRange = Vector2.zero;
            bool ordered = true;
            for (int index = 0; index < Data.Count; index++)
            {
                // 畸形开高低收仍可从原始数据视图读取。
                var sample = Data[index];
                if (!_mapper.TryMap(in sample, out var value) || !IsValid(value)) continue;
                if (_prepared.Count == 0)
                {
                    // 第一条有效记录为范围提供初始端点。
                    _yRange = new Vector2(value.Low, value.High);
                }
                else
                {
                    // 利用写入顺序检测是否实际需要重新排序。
                    ordered &= value.X >= _prepared[_prepared.Count - 1].Value.X;
                    _yRange.x = Mathf.Min(_yRange.x, value.Low);
                    _yRange.y = Mathf.Max(_yRange.y, value.High);
                }

                // 保留金融周期的原始索引。
                _prepared.Add(new Sample(index, value));
            }

            // 乱序记录仍按横轴周期呈现。
            if (!ordered) _prepared.Sort(CompareSamples);
            if (_prepared.Count == 0) return;

            // 两端各留一个周期的半槽，防止首尾实体被边缘裁切。
            float first = _prepared[0].Value.X;
            float last = _prepared[_prepared.Count - 1].Value.X;
            _xRange = new Vector2(SafeAxis((double)first - GetSlotWidth(0) * 0.5d),
                SafeAxis((double)last + GetSlotWidth(_prepared.Count - 1) * 0.5d));
        }

        /// <summary>将周期范围和完整影线值域贡献给当前轴。</summary>
        /// <param name="collector">本轮绘图区的范围收集器。</param>
        protected override void CollectRanges(ChartRangeCollector collector)
        {
            // 缺少轴绑定或可用记录时将范围留给其他系列。
            if (_prepared.Count == 0 || !collector.HasAxes(_axes)) return;
            collector.Include(_axes.Horizontal, _xRange);
            collector.Include(_axes.Vertical, _yRange);
        }

        /// <summary>按已经解析的周期轴绘制实体和影线。</summary>
        /// <param name="frame">本轮绘图区。</param>
        protected override void Present(ChartFrame frame)
        {
            // 同一画面的拾取位置与金融实体一起提交。
            var graphic = (ChartGeometryGraphic)Graphic;
            var geometry = graphic.BeginFrame();
            _pending.Clear();
            if (frame.TryGetProjection(_axes.Horizontal, _axes.Vertical, out var projection))
            {
                // 每个周期使用与相邻周期相匹配的实体宽度。
                for (int index = 0; index < _prepared.Count; index++)
                    DrawCandle(geometry, projection, _prepared[index], GetSlotWidth(index) * _widthRatio * 0.5d);
            }

            // 保留实际绘制的实体和源记录。
            graphic.CommitFrame();
            (_visible, _pending) = (_pending, _visible);
        }

        /// <summary>绘制一根 K 线并报告它实际占用的范围。</summary>
        /// <param name="geometry">用来写入实体与影线的图层。</param>
        /// <param name="projection">当前选中的轴投影。</param>
        /// <param name="sample">要显示的业务记录。</param>
        /// <param name="halfWidth">实体的数值半宽。</param>
        private void DrawCandle(ChartGeometry geometry, ChartProjection projection, Sample sample, double halfWidth)
        {
            // 颜色由当前周期的开收关系决定。
            var value = sample.Value;
            Color32 color = value.Close > value.Open ? _rise : value.Close < value.Open ? _fall : _flat;
            bool wick = projection.TryProjectSegment(new Vector2(value.X, value.Low),
                new Vector2(value.X, value.High), out var bottom, out var top) &&
                (top - bottom).sqrMagnitude >= 0.000001f;
            if (wick) geometry.AddLine(bottom, top, 1.5f, color);

            // 实体 X 边界在投影前保留双精度，避免窄蜡烛在时间戳上缩成一个值。
            Rect body = default;
            bool hasBody = false;
            if (projection.TryProjectHorizontalInterval(value.X - halfWidth, value.X + halfWidth, out var x) &&
                projection.TryProjectVerticalInterval(value.Open, value.Close, out var y))
            {
                // 以实际显示的面积或横向实体确定可命中范围。
                if (y.x < y.y)
                {
                    // 普通蜡烛的可见实体由两轴裁剪交集组成。
                    body = Rect.MinMaxRect(x.x, y.x, x.y, y.y);
                    geometry.AddRect(body, color);
                    hasBody = true;
                }
                else if (value.Open == value.Close && x.y - x.x >= 0.001f)
                {
                    // 十字星保留实际提交的横向描边。
                    geometry.AddLine(new Vector2(x.x, y.x), new Vector2(x.y, y.x), 2f, color);
                    body = Rect.MinMaxRect(x.x, y.x - 1f, x.y, y.x + 1f);
                    hasBody = true;
                }
            }

            // 即使实体被截去，仍可命中可见的上下影线。
            if (!hasBody && !wick) return;
            var wickArea = Rect.MinMaxRect(bottom.x - 1f, Mathf.Min(bottom.y, top.y), bottom.x + 1f, Mathf.Max(bottom.y, top.y));
            _pending.Add(new VisibleCandle(sample, body, wickArea, hasBody, wick));
        }

        /// <summary>在实际实体或影线上查询对应的金融周期。</summary>
        /// <param name="localPoint">图层局部指针坐标。</param>
        /// <param name="radius">允许的本地命中容差。</param>
        /// <param name="hit">命中的原始周期位置和收盘值。</param>
        /// <returns>存在可见周期时返回 true。</returns>
        protected override bool TryHit(Vector2 localPoint, float radius, out ChartHit hit)
        {
            // 从前景到背景比较有效实体和影线的距离。
            hit = default;
            bool found = false;
            foreach (var candle in _visible)
            {
                // 分别计算两部分距离，实体之间的空白不会填进命中区域。
                float body = candle.HasBody ? Distance(candle.Body, localPoint) : float.PositiveInfinity;
                float wick = candle.HasWick ? Distance(candle.Wick, localPoint) : float.PositiveInfinity;
                float distance = Mathf.Min(body, wick);
                if (distance > radius || found && distance > hit.Distance) continue;
                var sample = candle.Source;
                hit = new ChartHit(Id, sample.Index, new Vector2(sample.Value.X, sample.Value.Close), distance,
                    sample.Value.RecordId, sample.Value.Label);
                found = true;
            }

            // 调用方可使用同一命中结果查找原始 OHLC 数据。
            return found;
        }

        /// <summary>根据当前有效邻居估算本周期的槽宽。</summary>
        /// <param name="index">已经按横向位置排列的周期索引。</param>
        /// <returns>有限的可绘制槽宽。</returns>
        private double GetSlotWidth(int index)
        {
            // 使用两侧最小正间隔，避免一个大缺口把相邻蜡烛拉宽。
            double previous = index == 0 ? 0d : (double)_prepared[index].Value.X - _prepared[index - 1].Value.X;
            double next = index == _prepared.Count - 1 ? 0d : (double)_prepared[index + 1].Value.X - _prepared[index].Value.X;
            if (previous > 0d && next > 0d) return Math.Min(previous, next);

            // 已知相邻周期时沿用其间距。
            if (previous > 0d || next > 0d) return previous > 0d ? previous : next;

            // 孤立值至少给两侧各留一个可表示的 float 间隔。
            float magnitude = Mathf.Abs(_prepared[index].Value.X);
            double spacing = ChartRuntimeCompatibility.AdjacentFloatSpacing(magnitude);
            return Math.Max(1d, spacing * 2d);
        }

        /// <summary>计算位置到实际矩形的最短距离。</summary>
        /// <param name="rect">可命中的实体区域。</param>
        /// <param name="point">当前指针。</param>
        /// <returns>局部坐标距离。</returns>
        private static float Distance(Rect rect, Vector2 point)
        {
            // 在区域内返回零，外部使用最近边缘。
            float x = Mathf.Clamp(point.x, rect.xMin, rect.xMax);
            float y = Mathf.Clamp(point.y, rect.yMin, rect.yMax);
            return (new Vector2(x, y) - point).magnitude;
        }

        /// <summary>检查一个原始周期是否具有有效 OHLC 值。</summary>
        /// <param name="value">要验证的周期值。</param>
        /// <returns>端点有限且最高最低顺序正确时返回 true。</returns>
        private static bool IsValid(CandlestickValue value)
        {
            // 最高最低包住开盘和收盘，避免产生不可解释的蜡烛。
            return ChartRuntimeCompatibility.IsFinite(value.X) && ChartRuntimeCompatibility.IsFinite(value.Open) && ChartRuntimeCompatibility.IsFinite(value.High) &&
                ChartRuntimeCompatibility.IsFinite(value.Low) && ChartRuntimeCompatibility.IsFinite(value.Close) && value.Low <= Mathf.Min(value.Open, value.Close) &&
                value.High >= Mathf.Max(value.Open, value.Close);
        }

        /// <summary>将周期计算约束在投影支持的单精度范围。</summary>
        /// <param name="value">双精度计算得到的端点。</param>
        /// <returns>可参与数值轴的有限结果。</returns>
        private static float SafeAxis(double value)
        {
            // 极值间距与端点相加时仍保持有限。
            return (float)Math.Max(-float.MaxValue, Math.Min(float.MaxValue, value));
        }

        /// <summary>根据周期和原始位置确定稳定的绘制顺序。</summary>
        /// <param name="first">第一条业务记录。</param>
        /// <param name="second">第二条业务记录。</param>
        /// <returns>当前记录的先后顺序。</returns>
        private static int CompareSamples(Sample first, Sample second)
        {
            // 重复周期沿原业务次序绘制。
            int order = first.Value.X.CompareTo(second.Value.X);
            return order == 0 ? first.Index.CompareTo(second.Index) : order;
        }

        /// <summary>准备好的 K 线数据和源记录索引。</summary>
        private readonly struct Sample
        {
            /// <summary>业务数据中的原始位置。</summary>
            internal readonly int Index;

            /// <summary>当前周期的开高低收数据。</summary>
            internal readonly CandlestickValue Value;

            /// <summary>为有效周期保留实际的原始来源。</summary>
            /// <param name="index">源记录位置。</param>
            /// <param name="value">周期数据。</param>
            internal Sample(int index, CandlestickValue value)
            {
                // 后续布局可独立排序和裁剪周期。
                Index = index;
                Value = value;
            }
        }

        /// <summary>已经提交的 K 线实体和影线。</summary>
        private readonly struct VisibleCandle
        {
            /// <summary>当前蜡烛对应的业务记录。</summary>
            internal readonly Sample Source;

            /// <summary>可见实体的局部范围。</summary>
            internal readonly Rect Body;

            /// <summary>可见影线的局部范围。</summary>
            internal readonly Rect Wick;

            /// <summary>实体实际进入绘制。</summary>
            internal readonly bool HasBody;

            /// <summary>影线实际进入绘制。</summary>
            internal readonly bool HasWick;

            /// <summary>记录两种已绘制几何的命中范围。</summary>
            /// <param name="source">业务记录。</param>
            /// <param name="body">实体位置和面积。</param>
            /// <param name="wick">影线的细矩形。</param>
            /// <param name="hasBody">实体可见时为 true。</param>
            /// <param name="hasWick">影线可见时为 true。</param>
            internal VisibleCandle(Sample source, Rect body, Rect wick, bool hasBody, bool hasWick)
            {
                // 交互与当前提交使用同一对几何区域。
                Source = source;
                Body = body;
                Wick = wick;
                HasBody = hasBody;
                HasWick = hasWick;
            }
        }
    }
}

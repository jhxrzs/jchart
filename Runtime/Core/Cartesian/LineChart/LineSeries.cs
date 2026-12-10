using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace JH
{
    /// <summary>绘制在一个复合绘图区中的强类型折线系列。</summary>
    /// <typeparam name="TPoint">原始记录的值类型。</typeparam>
    public sealed class LineSeries<TPoint> : PointSeries<TPoint> where TPoint : struct
    {
        /// <summary>内置折线默认启用的显示点数预算。</summary>
        private const int DefaultDisplayPoints = 500;

        /// <summary>系列使用的横轴和纵轴。</summary>
        private readonly ChartAxisBinding _axes;

        /// <summary>原始数据生成数值坐标的规则。</summary>
        private readonly ILinePointMapper<TPoint> _mapper;

        /// <summary>可选的原始记录绘制顺序。</summary>
        private readonly IComparer<TPoint> _order;

        /// <summary>在排序后仍保留源记录位置的索引比较器。</summary>
        private readonly IComparer<int> _indexOrder;

        /// <summary>为交互保留业务记录标识的可选规则。</summary>
        private readonly Func<TPoint, long> _identify;

        /// <summary>乱序输入使用的索引缓冲。</summary>
        private readonly List<int> _indices = new List<int>();

        /// <summary>包含原始来源和缺测信息的轴值。</summary>
        private readonly List<PreparedPoint> _points = new List<PreparedPoint>();

        /// <summary>保留峰谷和原始来源的显示点缓冲。</summary>
        private readonly List<PreparedPoint> _sampled = new List<PreparedPoint>();

        /// <summary>横轴视窗覆盖的连续源片段及交界点。</summary>
        private readonly List<PreparedPoint> _windowPoints = new List<PreparedPoint>();

        /// <summary>保留当前数据版本与横轴范围已经生成的显示点顺序。</summary>
        private List<PreparedPoint> _drawPoints;

        /// <summary>上次分配绘制预算时使用的横轴范围。</summary>
        private Vector2 _sampledRange;

        /// <summary>当前图层使用的目标显示点数，零表示完整绘制。</summary>
        private int _maxDisplayPoints = DefaultDisplayPoints;

        /// <summary>已显示画面可以命中的线段。</summary>
        private List<VisibleSegment> _displayed = new List<VisibleSegment>();

        /// <summary>下一轮图形可命中的线段。</summary>
        private List<VisibleSegment> _pending = new List<VisibleSegment>();

        /// <summary>上一段结束于真实数据路径上，可以接续下一片段。</summary>
        private bool _canJoinStroke;

        /// <summary>最近一次画面使用的二维轴范围，缺少有效轴时为空。</summary>
        private ChartProjection? _displayedProjection;

        /// <summary>密集命中线段横向递增为 1，递减为 -1，需要顺序查询时为 0。</summary>
        private int _displayedDirection;

        /// <summary>各轴的数据范围下界。</summary>
        private Vector2 _minimum;

        /// <summary>各轴的数据范围上界。</summary>
        private Vector2 _maximum;

        /// <summary>本系列的颜色。</summary>
        private Color _color;

        /// <summary>以图层局部单位表示的线宽。</summary>
        private float _width = 2f;

        /// <summary>缺测点是否允许连接前后两段。</summary>
        private bool _connectAcrossMissing;

        /// <summary>当前系列的折线颜色。</summary>
        public Color Color
        {
            // 可读配置沿用图例使用的同一颜色。
            get => _color;
            set
            {
                // 调整颜色时复用已有轴值。
                _color = value;
                RequestRefresh();
            }
        }

        /// <summary>设置图层局部单位下的折线宽度。</summary>
        public float Width
        {
            // 允许调用方读取已经校验的配置。
            get => _width;
            set
            {
                // 非有限值无法生成有效描边。
                if (!ChartRuntimeCompatibility.IsFinite(value)) throw new ArgumentOutOfRangeException(nameof(value));
                _width = Mathf.Max(0f, value);
                RequestRefresh();
            }
        }

        /// <summary>设置显示点的目标上限，零表示完整绘制，保留断点时允许超出目标。</summary>
        public int MaxDisplayPoints
        {
            // 默认密集折线只绘制能体现峰谷的缩减序列。
            get => _maxDisplayPoints;
            set
            {
                // 全量和有限预算可以在同一个数据系列上切换。
                if (value < 0) throw new ArgumentOutOfRangeException(nameof(value));
                int target = value == 0 ? 0 : Mathf.Max(2, value);
                if (target == _maxDisplayPoints) return;
                _maxDisplayPoints = target;
                _drawPoints = null;
                RequestRefresh();
            }
        }

        /// <summary>控制是否跨过映射拒收或非有限的记录继续连线。</summary>
        public bool ConnectAcrossMissing
        {
            // 默认将缺测位置转换为折线断点。
            get => _connectAcrossMissing;
            set
            {
                // 缺测决定准备结果中如何分段。
                if (_connectAcrossMissing == value) return;
                _connectAcrossMissing = value;
                InvalidateData();
            }
        }

        /// <summary>创建能独立绑定坐标轴的折线系列。</summary>
        /// <param name="id">绘图区内的唯一系列标识。</param>
        /// <param name="name">图例中显示的系列名称。</param>
        /// <param name="axes">系列绑定的轴。</param>
        /// <param name="mapper">把业务结构映射为轴值的规则。</param>
        /// <param name="color">系列的绘制颜色。</param>
        /// <param name="order">业务记录的绘制顺序，空值使用存储顺序。</param>
        /// <param name="identify">交互使用的可选稳定记录标识。</param>
        /// <param name="storage">由系列管理的可写存储策略。</param>
        public LineSeries(string id, string name, ChartAxisBinding axes, ILinePointMapper<TPoint> mapper,
            Color color, IComparer<TPoint> order = null, Func<TPoint, long> identify = null,
            IList<TPoint> storage = null) : base(id, name, storage)
        {
            // 各系列可以对同一种业务数据选择不同的显示方式。
            _axes = axes;
            _mapper = mapper ?? throw new ArgumentNullException(nameof(mapper));
            _color = color;
            _order = order;
            _identify = identify;
            if (order != null) _indexOrder = Comparer<int>.Create(CompareIndices);
        }

        /// <summary>创建绘制二维折线所用的网格层。</summary>
        /// <param name="layer">绘图区拥有的图层对象。</param>
        /// <returns>当前系列的几何图形。</returns>
        protected override MaskableGraphic CreateGraphic(GameObject layer)
        {
            // 与其他二维图种共用网格批次的 Canvas 接口。
            return layer.AddComponent<ChartGeometryGraphic>();
        }

        /// <summary>按业务顺序准备有效轴值和折线断点。</summary>
        protected override void PrepareData()
        {
            // 读取排序后的源索引，已排序时直接沿存储次序。
            bool reordered = PrepareOrder();
            _points.Clear();
            _minimum = _maximum = Vector2.zero;
            bool breakBefore = true;
            for (int offset = 0; offset < Data.Count; offset++)
            {
                // 映射拒收或有限性失败可以在画面中产生断点。
                int index = reordered ? _indices[offset] : offset;
                var sample = Data[index];
                if (!_mapper.TryMap(in sample, out var value) || !ChartRuntimeCompatibility.IsFinite(value.x) || !ChartRuntimeCompatibility.IsFinite(value.y))
                {
                    // 显式配置跨缺测连线时保留之前的有效段。
                    breakBefore |= !_connectAcrossMissing;
                    continue;
                }

                // 使用全量有效值计算自动范围并保留原始记录的来源。
                if (_points.Count == 0) _minimum = _maximum = value;
                else
                {
                    // 更新两个分量各自的范围端点。
                    _minimum = Vector2.Min(_minimum, value);
                    _maximum = Vector2.Max(_maximum, value);
                }

                // 首点和缺测后的首点各自开始新的连续段。
                _points.Add(new PreparedPoint(_points.Count, index, _identify?.Invoke(sample), value, breakBefore));
                breakBefore = false;
            }

            // 轴范围来自全部数据，绘制预算只筛选显示点。
            _drawPoints = null;
        }

        /// <summary>把当前系列的范围提供给它绑定的两根轴。</summary>
        /// <param name="collector">本轮的轴范围收集器。</param>
        protected override void CollectRanges(ChartRangeCollector collector)
        {
            // 空系列或尚未完成轴绑定的系列没有可见范围。
            if (_points.Count == 0 || !collector.HasAxes(_axes)) return;
            collector.Include(_axes.Horizontal, new Vector2(_minimum.x, _maximum.x));
            // 面积的参考值参加自动范围，固定轴继续决定实际裁切区间。
            var vertical = _fill.a == 0 ? new Vector2(_minimum.y, _maximum.y) :
                new Vector2(Mathf.Min(_minimum.y, _baseline), Mathf.Max(_maximum.y, _baseline));
            collector.Include(_axes.Vertical, vertical);
        }

        /// <summary>核对折线画面依赖的两个已解析轴范围。</summary>
        /// <param name="frame">本轮保持原尺寸和边距的绘图区。</param>
        /// <returns>两个轴都保持原范围，或仍缺少投影时返回 true。</returns>
        internal override bool CanReusePresentation(ChartFrame frame)
        {
            // 只比较自己的轴，共用绘图区内另一根独立轴可以自由更新。
            if (!frame.TryGetProjection(_axes.Horizontal, _axes.Vertical, out var projection))
                return !_displayedProjection.HasValue;

            // 轴端点反向或从缺失恢复时重新建立显示和命中数据。
            return _displayedProjection.HasValue && projection.XRange.Equals(_displayedProjection.Value.XRange)
                && projection.YRange.Equals(_displayedProjection.Value.YRange);
        }

        /// <summary>按本轮坐标范围裁剪、绘制并记录可命中的折线。</summary>
        /// <param name="frame">本轮绘图区的投影参数。</param>
        protected override void Present(ChartFrame frame)
        {
            // 在暂存区绘制完整画面，成功提交后再替换交互数据。
            var graphic = (ChartGeometryGraphic)Graphic;
            var geometry = graphic.BeginFrame();
            _pending.Clear();
            bool hasProjection = frame.TryGetProjection(_axes.Horizontal, _axes.Vertical, out var projection);
            if (hasProjection && (_width > 0f || _fill.a != 0))
            {
                // 无论采用何种绘制形式，图形只使用实际预算中的显示点。
                var points = GetDisplayPoints(projection.XRange);
                DrawPath(geometry, in projection, points);
                DrawStroke(geometry);
            }

            // Canvas 和命中测试以相同的一次提交为准。
            int direction = FindHorizontalOrder(_pending);
            graphic.CommitFrame();
            (_displayed, _pending) = (_pending, _displayed);
            _displayedDirection = direction;
            _displayedProjection = hasProjection ? projection : (ChartProjection?)null;
        }

        /// <summary>返回可见线段附近的一条业务记录。</summary>
        /// <param name="localPoint">图层左下角坐标系里的指针。</param>
        /// <param name="radius">允许命中的局部距离。</param>
        /// <param name="hit">系列标识、源记录和轴坐标。</param>
        /// <returns>可见的实际线段在指定位置附近时返回 true。</returns>
        protected override bool TryHit(Vector2 localPoint, float radius, out ChartHit hit)
        {
            // 有序密集路径仅扫描横向命中圆覆盖的候选，并保持原始遍历顺序。
            hit = default;
            float best = radius * radius;
            int first = 0;
            int end = _displayed.Count;
            if (_displayedDirection != 0)
            {
                // 两个端点都按相同方向排序，进入和离开候选区间时各做一次二分。
                first = FindCandidateBoundary(localPoint.x, best, first, end, true);
                end = FindCandidateBoundary(localPoint.x, best, first, end, false);
            }

            // 在候选中沿用真实二维距离，重叠时保留最后提交的线段。
            bool found = false;
            PreparedPoint source = default;
            for (int index = first; index < end; index++)
            {
                // 在线段范围内求指针投影，再计算实际局部距离。
                var segment = _displayed[index];
                var direction = segment.End - segment.Start;
                float fraction = Mathf.Clamp01(Vector2.Dot(localPoint - segment.Start, direction) / direction.sqrMagnitude);
                float distance = (segment.Start + direction * fraction - localPoint).sqrMagnitude;
                if (distance > best) continue;

                // 按未裁剪曲线的相对位置选择来源，避免边缘命中跳到视口外的数据。
                float original = Mathf.LerpUnclamped(segment.From, segment.To, fraction);
                source = original < 0.5f ? segment.First : segment.Second;
                best = distance;
                found = true;
            }

            // 只对最终选中的记录开方和构建结果。
            if (found) hit = new ChartHit(Id, source.Index, source.Value, Mathf.Sqrt(best), source.Id);
            return found;
        }

        /// <summary>确认可见段的横向范围能否用于二分命中查询。</summary>
        /// <param name="segments">本轮实际画面中的线段。</param>
        /// <returns>递增为 1，递减为 -1，无需建立查询范围时为 0。</returns>
        private static int FindHorizontalOrder(List<VisibleSegment> segments)
        {
            // 默认预算以内的路径直接扫描，省去提交时的顺序检测。
            if (segments.Count <= DefaultDisplayPoints) return 0;
            bool ascending = true;
            bool descending = true;
            float previousMin = segments[0].MinX;
            float previousMax = segments[0].MaxX;
            for (int index = 1; index < segments.Count; index++)
            {
                // 最小值和最大值分别有序才允许跳过任何候选。
                var segment = segments[index];
                float min = segment.MinX;
                float max = segment.MaxX;
                ascending &= min >= previousMin && max >= previousMax;
                descending &= min <= previousMin && max <= previousMax;
                if (!ascending && !descending) return 0;

                // 按可见提交顺序推进，无论是否存在缺测断点。
                previousMin = min;
                previousMax = max;
            }

            // 全等时任一方向都能覆盖同一组记录。
            return ascending ? 1 : -1;
        }

        /// <summary>按显示方向二分查找命中候选的起点或结束点。</summary>
        /// <param name="x">指针在绘图区的横向位置。</param>
        /// <param name="radiusSquared">查找命中时使用的局部距离平方。</param>
        /// <param name="first">查找区间起点。</param>
        /// <param name="end">查找区间结束位置，不含该位置。</param>
        /// <param name="entering">查找首个可能进入范围的段时为 true。</param>
        /// <returns>对应的候选区间端点。</returns>
        private int FindCandidateBoundary(float x, float radiusSquared, int first, int end, bool entering)
        {
            // 通过符号把横轴反向的路径转换到同样的搜索顺序。
            bool useMaximum = (_displayedDirection > 0) == entering;
            while (first < end)
            {
                // 横向距离在二维距离之前完成比较，边缘等距也保留。
                int middle = first + (end - first) / 2;
                var segment = _displayed[middle];
                float edge = useMaximum ? segment.MaxX : segment.MinX;
                float gap = (x - edge) * _displayedDirection;
                bool past = entering ? gap > 0f && gap * gap > radiusSquared
                    : !(gap < 0f && gap * gap > radiusSquared);
                if (past) first = middle + 1;
                else end = middle;
            }

            // 结束端点可以落在最后一条线段之后。
            return first;
        }

        /// <summary>按实际横轴视窗和连续片段分配点数预算。</summary>
        /// <param name="range">本次绘制采用的横轴边界。</param>
        /// <returns>按源顺序排列且可参与绘制的数据。</returns>
        private List<PreparedPoint> GetDisplayPoints(Vector2 range)
        {
            // 全量和小数据序列直接交给几何裁剪。
            if (_maxDisplayPoints == 0 || _points.Count <= _maxDisplayPoints) return _points;
            if (_drawPoints != null && _sampledRange.Equals(range)) return _drawPoints;

            // 横轴反向只改变投影方向，预算应覆盖同一组业务片段。
            float low = Mathf.Min(range.x, range.y);
            float high = Mathf.Max(range.x, range.y);
            var source = _points;
            if (low > _minimum.x || high < _maximum.x)
            {
                // 窄视窗仅从相交的源线段取样，包括两端均在视窗外的穿越线段。
                CollectVisibleRuns(low, high);
                source = _windowPoints;
            }

            // 先发布当前范围，再复用同一份记录处理样式与尺寸变化。
            _sampledRange = range;
            _drawPoints = source;
            if (source.Count <= _maxDisplayPoints) return source;

            // 把预算按连续区段分配，每一段保留自己的首尾与缺测边界。
            _sampled.Clear();
            int first = 0;
            for (int index = 1; index < source.Count; index++)
            {
                // 遇到断点时结束上一段，下一段单独选择峰谷。
                if (!source[index].BreakBefore) continue;
                SampleRun(source, first, index);
                first = index;
            }

            // 最后一段结束后缓存实际绘制列表。
            SampleRun(source, first, source.Count);
            _drawPoints = _sampled;
            return _drawPoints;
        }

        /// <summary>从原始路径提取与横轴视窗相交的连续片段。</summary>
        /// <param name="low">视窗较小端点。</param>
        /// <param name="high">视窗较大端点。</param>
        private void CollectVisibleRuns(float low, float high)
        {
            // 可见片段从相交线段的真实来源开始。
            _windowPoints.Clear();
            bool continuing = false;
            for (int index = 1; index < _points.Count; index++)
            {
                // 缺测或视窗外的整段切断当前片段。
                var previous = _points[index - 1];
                var current = _points[index];
                if (current.BreakBefore || Mathf.Max(previous.Value.x, current.Value.x) < low ||
                    Mathf.Min(previous.Value.x, current.Value.x) > high)
                {
                    // 下一条相交线段从自己的首点重新开始。
                    continuing = false;
                    continue;
                }

                // 新片段的首点显式记录断点，避免连接两个分开的视窗交点。
                if (!continuing)
                    _windowPoints.Add(new PreparedPoint(previous.Position, previous.Index, previous.Id, previous.Value, true));
                _windowPoints.Add(current);
                continuing = true;
            }
        }

        /// <summary>在一个连续区段内从等长桶选出峰谷。</summary>
        /// <param name="source">当前参与预算分配的源片段。</param>
        /// <param name="first">区段第一个点的索引。</param>
        /// <param name="end">区段结束的排除索引。</param>
        private void SampleRun(List<PreparedPoint> source, int first, int end)
        {
            // 短区段和独立点至少保留现有的可见边界。
            int length = end - first;
            int target = Math.Max(2, (int)((long)length * _maxDisplayPoints / source.Count));
            if (length <= target)
            {
                // 数据较少时复制这段的全部点及原始来源。
                for (int index = first; index < end; index++) _sampled.Add(source[index]);
                return;
            }

            // 区段首尾固定保留，剩余预算按每桶两个极值分配。
            _sampled.Add(source[first]);
            int buckets = (target - 2) / 2;
            int innerLength = length - 2;
            for (int bucket = 0; bucket < buckets; bucket++)
            {
                // 使用整数边界保证各桶连续衔接、不重复采样端点。
                int low = first + 1 + (int)((long)innerLength * bucket / buckets);
                int high = first + 1 + (int)((long)innerLength * (bucket + 1) / buckets);
                int minimum = low;
                int maximum = low;
                for (int index = low + 1; index < high; index++)
                {
                    // 原始业务来源随峰谷点一起保留。
                    float value = source[index].Value.y;
                    if (value < source[minimum].Value.y) minimum = index;
                    if (value > source[maximum].Value.y) maximum = index;
                }

                // 同桶极值按原绘制顺序写入以保持曲线连贯。
                _sampled.Add(source[Math.Min(minimum, maximum)]);
                if (minimum != maximum) _sampled.Add(source[Math.Max(minimum, maximum)]);
            }

            // 结束当前连续段，后续区段仍保留自己的分段标识。
            _sampled.Add(source[end - 1]);
        }

        /// <summary>在需要排序时重建按业务顺序排列的源索引。</summary>
        /// <returns>使用索引列表读取当前记录时返回 true。</returns>
        private bool PrepareOrder()
        {
            // 无排序规则时按系列选择的存储顺序绘制。
            if (_indexOrder == null) return false;
            for (int index = 1; index < Data.Count; index++)
            {
                // 发现逆序后一次建立索引，原始存储不做重排。
                if (_order.Compare(Data[index - 1], Data[index]) <= 0) continue;
                _indices.Clear();
                for (int source = 0; source < Data.Count; source++) _indices.Add(source);
                _indices.Sort(_indexOrder);
                return true;
            }

            // 已有序的流可直接读取原始索引。
            return false;
        }

        /// <summary>比较两个源记录位置的绘制顺序。</summary>
        /// <param name="first">第一条记录的索引。</param>
        /// <param name="second">第二条记录的索引。</param>
        /// <returns>绘制顺序比较结果。</returns>
        private int CompareIndices(int first, int second)
        {
            // 同排序值保留原始写入次序。
            int order = _order.Compare(Data[first], Data[second]);
            return order == 0 ? first.CompareTo(second) : order;
        }

        /// <summary>准备层输出的有效折线点。</summary>
        private readonly struct PreparedPoint
        {
            /// <summary>业务排序后的位置，用于找回视窗外的连续点。</summary>
            internal readonly int Position;

            /// <summary>源记录在本次准备中的位置。</summary>
            internal readonly int Index;

            /// <summary>可跨写入定位的业务标识。</summary>
            internal readonly long? Id;

            /// <summary>此记录对应的数值轴位置。</summary>
            internal readonly Vector2 Value;

            /// <summary>此点是新一段折线的首点。</summary>
            internal readonly bool BreakBefore;

            /// <summary>记录一个有效点及其原始来源。</summary>
            /// <param name="position">排序后的有效数据位置。</param>
            /// <param name="index">源记录位置。</param>
            /// <param name="id">可选的业务标识。</param>
            /// <param name="value">映射得到的轴值。</param>
            /// <param name="breakBefore">是否在此点开始新片段。</param>
            internal PreparedPoint(int position, int index, long? id, Vector2 value, bool breakBefore)
            {
                // 保留参与绘制和点击定位需要的信息。
                Position = position;
                Index = index;
                Id = id;
                Value = value;
                BreakBefore = breakBefore;
            }
        }

        /// <summary>实际显示并参与命中测试的折线片段。</summary>
        private readonly struct VisibleSegment
        {
            /// <summary>线段起点对应的原始记录。</summary>
            internal readonly PreparedPoint First;

            /// <summary>线段终点对应的原始记录。</summary>
            internal readonly PreparedPoint Second;

            /// <summary>裁剪后的显示起点。</summary>
            internal readonly Vector2 Start;

            /// <summary>裁剪后的显示终点。</summary>
            internal readonly Vector2 End;

            /// <summary>覆盖命中计算的横向下界。</summary>
            internal float MinX => Mathf.Min(Mathf.Min(Start.x, End.x), Start.x + (End.x - Start.x));

            /// <summary>覆盖命中计算的横向上界，包括浮点插值的舍入结果。</summary>
            internal float MaxX => Mathf.Max(Mathf.Max(Start.x, End.x), Start.x + (End.x - Start.x));

            /// <summary>当前可见起点在原始数据段中的位置。</summary>
            internal readonly float From;

            /// <summary>当前可见终点在原始数据段中的位置。</summary>
            internal readonly float To;

            /// <summary>当前片段与前一个可见片段共用一个接头。</summary>
            internal readonly bool JoinsPrevious;

            /// <summary>将实际显示线段和源记录关联。</summary>
            /// <param name="first">起点记录。</param>
            /// <param name="second">终点记录。</param>
            /// <param name="start">裁剪后的位置。</param>
            /// <param name="end">裁剪后的第二个位置。</param>
            /// <param name="from">裁剪起点对应的原始参数。</param>
            /// <param name="to">裁剪终点对应的原始参数。</param>
            /// <param name="joinsPrevious">是否与前一个可见片段连续。</param>
            internal VisibleSegment(PreparedPoint first, PreparedPoint second, Vector2 start, Vector2 end,
                float from, float to, bool joinsPrevious)
            {
                // 同时保存这次可见几何和它对应的数据来源。
                First = first;
                Second = second;
                Start = start;
                End = end;
                From = from;
                To = to;
                JoinsPrevious = joinsPrevious;
            }
        }

        #region 插值与面积绘制

#if !NET_STANDARD_2_1
        /// <summary>旧版 Unity 用于裁剪输入的可复用顶点缓冲。</summary>
        private readonly Vector2[] _clipPolygon = new Vector2[10];

        /// <summary>旧版 Unity 用于接收裁剪结果的可复用顶点缓冲。</summary>
        private readonly Vector2[] _clipBuffer = new Vector2[10];
#endif

        /// <summary>当前需要绘制的连接方式。</summary>
        private ChartLineInterpolation _interpolation;

        /// <summary>从曲线向基线铺设的可选颜色。</summary>
        private Color32 _fill;

        /// <summary>对面积区间使用的可选业务基线。</summary>
        private float _baseline;

        /// <summary>选择直线、阶梯或保持单调性的平滑插值。</summary>
        public ChartLineInterpolation Interpolation
        {
            // 读取当前布局配置以便外部重复设置。
            get => _interpolation;
            set
            {
                // 插值方式只更改几何，不重复解释业务记录。
                if (value < ChartLineInterpolation.Straight || value > ChartLineInterpolation.Smooth)
                    throw new ArgumentOutOfRangeException(nameof(value));
                if (value == _interpolation) return;
                _interpolation = value;
                RequestRefresh();
            }
        }

        /// <summary>在实际曲线与基线之间显示面积。</summary>
        /// <param name="color">面积颜色，透明时不绘制面积。</param>
        /// <param name="baseline">当前 Y 轴原始单位中的参考位置。</param>
        public void SetArea(Color32 color, float baseline = 0f)
        {
            // 基线独立于原始数据、显示范围及折线颜色。
            if (!ChartRuntimeCompatibility.IsFinite(baseline)) throw new ArgumentOutOfRangeException(nameof(baseline));
            if (_fill.Equals(color) && _baseline == baseline) return;
            _fill = color;
            _baseline = baseline;
            RequestRefresh();
        }

        /// <summary>按选定曲线形态生成可见描边片段并填充面积。</summary>
        /// <param name="geometry">当前画面的复用网格。</param>
        /// <param name="projection">已解析的双轴投影。</param>
        /// <param name="points">会出现在画面上的业务记录。</param>
        private void DrawPath(ChartGeometry geometry, in ChartProjection projection, List<PreparedPoint> points)
        {
            // 使用同一个轴范围求基线的实际可见位置，缺测不改变分段。
            var yRange = projection.YRange;
            float baseline = Mathf.Clamp(_baseline, Mathf.Min(yRange.x, yRange.y), Mathf.Max(yRange.x, yRange.y));
            _canJoinStroke = false;
            for (int index = 1; index < points.Count; index++)
            {
                // 缺测后的首点开启新路径，图形之间不插值。
                var first = points[index - 1];
                var next = points[index];
                if (next.BreakBefore)
                {
                    // 缺测边界保留两个独立端头，避免在空白处生成补面。
                    _canJoinStroke = false;
                    continue;
                }
                var pair = new LinePair(first, next, baseline);
                switch (_interpolation)
                {
                    // 同一连接规则可以同时输出可见描边与面积。
                    case ChartLineInterpolation.Straight:
                        DrawPiece(geometry, in projection, in pair, first.Value, next.Value, 0f, 1f);
                        break;
                    case ChartLineInterpolation.Smooth:
                        DrawSmooth(geometry, in projection, in pair, points, index);
                        break;
                    default:
                        DrawStep(geometry, in projection, in pair);
                        break;
                }
            }
        }

        /// <summary>绘制已经完成可见性裁剪的线身和接头。</summary>
        /// <param name="geometry">当前图层的复用网格。</param>
        private void DrawStroke(ChartGeometry geometry)
        {
            // 在连续路径中复用前一段的末端接头。
            float halfWidth = _width * 0.5f;
            var startJoin = default(ChartStrokeJoin);
            for (int index = 0; index < _pending.Count; index++)
            {
                // 裁剪或缺测产生的新路径从独立端头开始。
                var segment = _pending[index];
                var direction = segment.End - segment.Start;
                if (!segment.JoinsPrevious)
                    startJoin = ChartStrokeJoin.Create(Vector2.zero, direction, halfWidth);

                // 只有下一个片段连续时，才为同一中心点计算折线接头。
                var outgoing = Vector2.zero;
                if (index + 1 < _pending.Count && _pending[index + 1].JoinsPrevious)
                {
                    // 取同一可见路径的下一段局部方向。
                    var next = _pending[index + 1];
                    outgoing = next.End - next.Start;
                }
                var endJoin = ChartStrokeJoin.Create(direction, outgoing, halfWidth);

                // 先绘制线身再补外角，下一段共用当前计算出的接头。
                using (geometry.BeginElement(this, segment.First.Id, ChartElementRole.Segment,
                    otherRecordId: segment.Second.Id.GetValueOrDefault()))
                {
                    // 接头小三角形随进入该接头的线段绘制。
                    geometry.AddStrokePiece(segment.Start, segment.End, in startJoin, in endJoin, _color);
                    geometry.AddStrokeBevel(segment.End, in endJoin, _color);
                }
                startJoin = endJoin;
            }
        }

        /// <summary>根据当前选择在线段前部、中间或后部完成数值阶跃。</summary>
        /// <param name="geometry">这个图层的网格。</param>
        /// <param name="projection">两根轴的可见投影。</param>
        /// <param name="pair">当前的两条原始记录。</param>
        private void DrawStep(ChartGeometry geometry, in ChartProjection projection, in LinePair pair)
        {
            // 根据接收方对保持时间的选择确定唯一竖线位置。
            var a = pair.First.Value;
            var b = pair.Last.Value;
            if (_interpolation == ChartLineInterpolation.StepMiddle)
            {
                // 中间阶梯依次保留前值、竖直跃迁与后值。
                float middle = (float)(((double)a.x + b.x) * 0.5d);
                var low = new Vector2(middle, a.y);
                var high = new Vector2(middle, b.y);
                DrawPiece(geometry, in projection, in pair, a, low, 0f, 0.35f);
                DrawPiece(geometry, in projection, in pair, low, high, 0.35f, 0.65f);
                DrawPiece(geometry, in projection, in pair, high, b, 0.65f, 1f);
                return;
            }

            // 两端阶梯只需要其真正的转换拐点。
            var corner = _interpolation == ChartLineInterpolation.StepBefore ? new Vector2(a.x, b.y) : new Vector2(b.x, a.y);
            DrawPiece(geometry, in projection, in pair, a, corner, 0f, 0.5f);
            DrawPiece(geometry, in projection, in pair, corner, b, 0.5f, 1f);
        }

        /// <summary>以两端切线保证插值保留区间原始幅值范围。</summary>
        /// <param name="geometry">当前画面正在生成的网格。</param>
        /// <param name="projection">双轴固定或自动范围投影。</param>
        /// <param name="pair">需要插值的业务数据区间。</param>
        /// <param name="points">保留连续段和原始索引的数据列表。</param>
        /// <param name="index">区间末尾在显示列表中的位置。</param>
        private void DrawSmooth(ChartGeometry geometry, in ChartProjection projection, in LinePair pair,
            List<PreparedPoint> points, int index)
        {
            // 水平线与同一横坐标上的竖线直接采用真实端点。
            var a = pair.First.Value;
            var b = pair.Last.Value;
            double dx = (double)b.x - a.x;
            double dy = (double)b.y - a.y;
            if (dx == 0d || dy == 0d)
            {
                // 原有平坦段不额外增加采样或形状。
                DrawPiece(geometry, in projection, in pair, a, b, 0f, 1f);
                return;
            }

            // 在同一个有效连续段内读取两侧切线，视窗边缘继续使用原有邻点。
            double slope = dy / dx;
            Vector2? left = pair.First.BreakBefore ? AdjacentPoint(pair.First.Position, -1) : points[index - 2].Value;
            Vector2? right = index + 1 >= points.Count || points[index + 1].BreakBefore ?
                AdjacentPoint(pair.Last.Position, 1) : points[index + 1].Value;
            double first = left.HasValue ? Tangent((double)a.x - left.Value.x, (double)a.y - left.Value.y, dx, slope) : 1d;
            double last = right.HasValue ? Tangent((double)right.Value.x - b.x, (double)right.Value.y - b.y, dx, slope) : 1d;
            double length = first * first + last * last;
            if (length > 9d)
            {
                // 调整切线幅度，保证当前区间不会制造过冲。
                double scale = 3d / Math.Sqrt(length);
                first *= scale;
                last *= scale;
            }

            // 把同一个曲线定义离散为有限几何，拾取使用相同离散片段。
            const int steps = 9;
            var previous = a;
            for (int step = 1; step <= steps; step++)
            {
                // 按原始跨度的比例插值，可在反向轴同样保持正确。
                double t = step / (double)steps;
                double t2 = t * t;
                double t3 = t2 * t;
                double blend = ChartRuntimeCompatibility.Clamp(3d * t2 - 2d * t3 + first * (t3 - 2d * t2 + t) + last * (t3 - t2), 0d, 1d);
                var next = step == steps ? b : new Vector2((float)(a.x + dx * t), (float)(a.y + dy * blend));
                DrawPiece(geometry, in projection, in pair, previous, next, (step - 1f) / steps, (float)t);
                previous = next;
            }
        }

        /// <summary>取出同一原始连续路径中的相邻位置。</summary>
        /// <param name="position">当前点在排序后序列中的位置。</param>
        /// <param name="direction">前一个位置为 -1，后一个位置为 1。</param>
        /// <returns>仍在同一连续区段时返回实际邻点，否则返回空。</returns>
        private Vector2? AdjacentPoint(int position, int direction)
        {
            // 从原始路径找回视窗筛除的邻点，真实的缺测边界仍然结束插值。
            int neighbor = position + direction;
            if ((uint)neighbor >= (uint)_points.Count || _points[Math.Max(position, neighbor)].BreakBefore) return null;
            return _points[neighbor].Value;
        }

        /// <summary>从相邻区间计算相对于当前边的切线权重。</summary>
        /// <param name="neighborX">相邻区间的横向跨度。</param>
        /// <param name="neighborY">相邻区间的纵向跨度。</param>
        /// <param name="dx">当前区间的横向跨度。</param>
        /// <param name="slope">当前业务区间非零斜率。</param>
        /// <returns>可用于单调插值的相对切线。</returns>
        private static double Tangent(double neighborX, double neighborY, double dx, double slope)
        {
            // 方向返回、平坦段和局部极值都应当在共用顶点停止变化。
            if (neighborX == 0d || Math.Sign(neighborX) != Math.Sign(dx)) return 0d;
            double neighborSlope = neighborY / neighborX;
            if (Math.Sign(neighborSlope) != Math.Sign(slope)) return 0d;

            // 采用两段斜率的调和平均，归一化后直接与当前区间跨度叠加。
            return 2d * neighborSlope / (neighborSlope + slope);
        }

        /// <summary>记录裁剪后的描边片段及其源区间，并绘制这一段的面积。</summary>
        /// <param name="geometry">当前正在提交的 Canvas 几何。</param>
        /// <param name="projection">该图的轴投影。</param>
        /// <param name="pair">交互需要的源点组合及基线。</param>
        /// <param name="a">当前几何片段的原始开始位置。</param>
        /// <param name="b">当前几何片段的原始结束位置。</param>
        /// <param name="from">该小段起点在源区间中的比例。</param>
        /// <param name="to">该小段终点在源区间中的比例。</param>
        private void DrawPiece(ChartGeometry geometry, in ChartProjection projection, in LinePair pair, Vector2 a,
            Vector2 b, float from, float to)
        {
            // 面积可与绘图区相交，即使它的描边位于整个视口之外。
            if (_fill.a != 0 && a.x != b.x)
            {
                // 同一个业务区间插值得到的所有片段共用自己的面积外观。
                using (geometry.BeginElement(this, pair.First.Id, ChartElementRole.Area,
                    otherRecordId: pair.Last.Id.GetValueOrDefault()))
                    DrawFill(geometry, in projection, a, b, pair.Baseline);
            }

            // 描边继续按真实可见区间裁切。
            if (_width <= 0f || a.Equals(b)) return;
            if (!projection.TryProjectSegment(a, b, out var start, out var end,
                out double enter, out double exit) || (end - start).sqrMagnitude < 0.000001f)
            {
                // 不跨越不可见片段生成接头。
                _canJoinStroke = false;
                return;
            }

            // 裁剪后的局部段与原始插值进度同时发布。
            bool joinsPrevious = _canJoinStroke && enter == 0d &&
                (start - _pending[_pending.Count - 1].End).sqrMagnitude < 0.000001f;
            if (joinsPrevious) start = _pending[_pending.Count - 1].End;
            _pending.Add(new VisibleSegment(pair.First, pair.Last, start, end,
                Mathf.LerpUnclamped(from, to, (float)enter), Mathf.LerpUnclamped(from, to, (float)exit), joinsPrevious));

            // 出口在原片段内部时，下一个可见片段从独立端头开始。
            _canJoinStroke = exit == 1d;
        }

        /// <summary>用两个独立区域解释跨过业务基线的路径。</summary>
        /// <param name="geometry">本轮图形的网格。</param>
        /// <param name="projection">当前视口的轴值范围。</param>
        /// <param name="a">原始路径片段的首点。</param>
        /// <param name="b">原始路径片段的末点。</param>
        /// <param name="baseline">当前视口中的有效 Y 轴基线。</param>
        private void DrawFill(ChartGeometry geometry, in ChartProjection projection, Vector2 a, Vector2 b, float baseline)
        {
            // 跨越基线的四边形先按交点拆分，避免出现自交。
            if ((a.y < baseline && b.y > baseline) || (a.y > baseline && b.y < baseline))
            {
                // 同一真实交点连接基线上下的两片图形。
                double fraction = ((double)baseline - a.y) / ((double)b.y - a.y);
                var cross = new Vector2((float)(a.x + ((double)b.x - a.x) * fraction), baseline);
                DrawClippedFill(geometry, in projection, a, cross, baseline);
                DrawClippedFill(geometry, in projection, cross, b, baseline);
                return;
            }

            // 同一侧的区域直接构造一个凸轮廓。
            DrawClippedFill(geometry, in projection, a, b, baseline);
        }

        /// <summary>将曲线及基线之间的凸轮廓裁切到实际视口。</summary>
        /// <param name="geometry">当前面积形状的画布几何。</param>
        /// <param name="projection">当前折线的坐标轴投影。</param>
        /// <param name="a">位于基线一侧的路径起点。</param>
        /// <param name="b">位于基线同侧的路径终点。</param>
        /// <param name="baseline">用于面积的实际基线高度。</param>
        private void DrawClippedFill(ChartGeometry geometry, in ChartProjection projection, Vector2 a, Vector2 b,
            float baseline)
        {
            // 不为垂直边和贴合基线的区域准备退化图形。
            if (a.x == b.x || a.y == baseline && b.y == baseline) return;
#if NET_STANDARD_2_1
            Span<Vector2> polygon = stackalloc Vector2[10];
            Span<Vector2> buffer = stackalloc Vector2[10];
#else
            var polygon = _clipPolygon;
            var buffer = _clipBuffer;
#endif
            polygon[0] = a;
            polygon[1] = b;
            polygon[2] = new Vector2(b.x, baseline);
            polygon[3] = new Vector2(a.x, baseline);
            var x = projection.XRange;
            var y = projection.YRange;

            // 同时裁切数值和类目边界，兼容固定和反向的任一轴。
            int count = ChartPolygonClip.Clip(polygon, 4, buffer, 0, Mathf.Min(x.x, x.y), true);
            count = ChartPolygonClip.Clip(buffer, count, polygon, 0, Mathf.Max(x.x, x.y), false);
            count = ChartPolygonClip.Clip(polygon, count, buffer, 1, Mathf.Min(y.x, y.y), true);
            count = ChartPolygonClip.Clip(buffer, count, polygon, 1, Mathf.Max(y.x, y.y), false);
            if (count < 3) return;

            // 面积采用三角扇绘制，交互仍指向业务曲线本身。
            var root = projection.Project(polygon[0]);
            var previous = projection.Project(polygon[1]);
            for (int index = 2; index < count; index++)
            {
                // 跳过共线或重复顶点产生的空三角形。
                var next = projection.Project(polygon[index]);
                var ab = previous - root;
                var ac = next - root;
                if (Mathf.Abs(ab.x * ac.y - ab.y * ac.x) > 0.0001f)
                    geometry.AddTriangle(root, previous, next, _fill);
                previous = next;
            }
        }

        /// <summary>一个相邻区间的业务记录和当前可见基线。</summary>
        private readonly struct LinePair
        {
            /// <summary>已准备的前一条业务记录。</summary>
            internal readonly PreparedPoint First;

            /// <summary>已准备的后一条业务记录。</summary>
            internal readonly PreparedPoint Last;

            /// <summary>该系列本轮用于面积解释的参考轴值。</summary>
            internal readonly float Baseline;

            /// <summary>把源区间和当前布局基线保留在一起。</summary>
            /// <param name="first">前一条业务记录。</param>
            /// <param name="last">后一条业务记录。</param>
            /// <param name="baseline">可见业务基线。</param>
            internal LinePair(PreparedPoint first, PreparedPoint last, float baseline)
            {
                // 生成多个几何片段时保持原始业务区间一致。
                First = first;
                Last = last;
                Baseline = baseline;
            }
        }

        #endregion
    }
}

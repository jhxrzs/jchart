using System;
using System.Collections.Generic;
using UnityEngine;

namespace JH
{
    /// <summary>多维图中一根指标轴所采用的固定值域。</summary>
    public readonly struct ChartDimension
    {
        /// <summary>显示在指标轴旁的名称。</summary>
        public string Label { get; }

        /// <summary>该维度显示的两个端点。</summary>
        public Vector2 Range { get; }

        /// <summary>为当前业务维度定义名称和单位范围。</summary>
        /// <param name="label">该指标的标签。</param>
        /// <param name="range">当前维度的边界，允许反向。</param>
        public ChartDimension(string label, Vector2 range)
        {
            // 每个维度可以选择自己的有限数值范围。
            if (!ChartRuntimeCompatibility.IsFinite(range.x) || !ChartRuntimeCompatibility.IsFinite(range.y)) throw new ArgumentOutOfRangeException(nameof(range));
            Label = label;
            Range = range;
        }

        /// <summary>将有限值换算为此维度的显示比例。</summary>
        /// <param name="value">业务指标的值。</param>
        /// <returns>可用于几何绘制的有效比例。</returns>
        internal float Normalize(float value)
        {
            // 使用双精度处理很宽的取值区间与反向轴。
            return Range.x == Range.y ? 0.5f :
                Mathf.Clamp01((float)(((double)value - Range.x) / ((double)Range.y - Range.x)));
        }
    }

    /// <summary>一条记录的多维指标与独立显示信息。</summary>
    public readonly struct ChartDimensionValue
    {
        /// <summary>与当前图的维度数量和顺序对应的原始指标。</summary>
        public IReadOnlyList<float> Values { get; }

        /// <summary>显示在提示框中的记录名称。</summary>
        public string Label { get; }

        /// <summary>业务系统用于定位该记录的可选身份。</summary>
        public long? RecordId { get; }

        /// <summary>该记录专用的可选颜色。</summary>
        public Color? Color { get; }

        /// <summary>创建能够参与多个维度显示的映射结果。</summary>
        /// <param name="values">按维度排列的业务指标。</param>
        /// <param name="label">该记录的可读文本。</param>
        /// <param name="recordId">原始记录标识。</param>
        /// <param name="color">可选覆盖显示颜色。</param>
        public ChartDimensionValue(IReadOnlyList<float> values, string label, long? recordId = null, Color? color = null)
        {
            // 业务来源不会被归一化覆盖。
            Values = values;
            Label = label;
            RecordId = recordId;
            Color = color;
        }
    }

    /// <summary>提取一条业务记录中需要展现的多个维度。</summary>
    /// <typeparam name="TPoint">业务结构体类型。</typeparam>
    public interface IDimensionMapper<TPoint> where TPoint : struct
    {
        /// <summary>将源记录转换为维度值和元数据。</summary>
        /// <param name="point">原始业务记录。</param>
        /// <param name="value">在当前维度顺序下对应的显示数据。</param>
        /// <returns>业务记录可以进入绘制校验时返回 true。</returns>
        bool TryMap(in TPoint point, out ChartDimensionValue value);
    }

    /// <summary>共享多指标校验、维度投影与绘制来源的系列。</summary>
    /// <typeparam name="TPoint">完整业务结构。</typeparam>
    public abstract class DimensionSeries<TPoint> : PointSeries<TPoint> where TPoint : struct
    {
        /// <summary>固定的维度布局顺序。</summary>
        private readonly ChartDimension[] _dimensions;

        /// <summary>源业务数据转换规则。</summary>
        private readonly IDimensionMapper<TPoint> _mapper;

        /// <summary>有完整维度值的记录与元数据。</summary>
        private readonly List<Record> _records = new List<Record>();

        /// <summary>与记录索引对应的连续原始值缓冲。</summary>
        private readonly List<float> _values = new List<float>();

        /// <summary>当前显示记录及原始值的位置。</summary>
        private List<Record> _visible = new List<Record>();

        /// <summary>待提交的记录与原始值位置。</summary>
        private List<Record> _pending = new List<Record>();

        /// <summary>当前画面使用的实际顶点与原始值。</summary>
        private List<MetricPoint> _displayedPoints = new List<MetricPoint>();

        /// <summary>正在构建的顶点与原始值。</summary>
        private List<MetricPoint> _pendingPoints = new List<MetricPoint>();

        /// <summary>普通记录使用的颜色。</summary>
        private Color _lineColor = new Color32(101, 210, 204, 240);

        /// <summary>闭合图形中使用的透明填充乘数。</summary>
        private float _fillOpacity = 0.19f;

        /// <summary>已提交的画面是否仍需要内区拾取。</summary>
        private bool _visibleFill;

        /// <summary>可绘制的指标维度数据。</summary>
        protected IReadOnlyList<ChartDimension> Dimensions => _dimensions;

        /// <summary>此图种的路径是否闭合。</summary>
        protected abstract bool Closed { get; }

        /// <summary>记录没有覆盖颜色时使用的线条颜色。</summary>
        public Color LineColor
        {
            // 读取当前图层配置。
            get => _lineColor;
            set
            {
                // 映射内容保持不变，绘制时读取新样式。
                _lineColor = value;
                RequestRefresh();
            }
        }

        /// <summary>适用于闭合图种的区域透明度乘数。</summary>
        public float FillOpacity
        {
            // 使用已经校验的填充比例。
            get => _fillOpacity;
            set
            {
                // 透明度只能落在有效范围。
                if (!ChartRuntimeCompatibility.IsFinite(value)) throw new ArgumentOutOfRangeException(nameof(value));
                _fillOpacity = Mathf.Clamp01(value);
                RequestRefresh();
            }
        }

        /// <summary>构建使用固定指标顺序的图种。</summary>
        /// <param name="id">系列稳定标识。</param>
        /// <param name="name">用于图例的名称。</param>
        /// <param name="dimensions">各指标的名称和范围。</param>
        /// <param name="mapper">业务数据到多个指标的投影规则。</param>
        /// <param name="minimumDimensions">当前几何有效的最少轴数。</param>
        /// <param name="storage">可选的原始数据存储。</param>
        protected DimensionSeries(string id, string name, IReadOnlyList<ChartDimension> dimensions,
            IDimensionMapper<TPoint> mapper, int minimumDimensions, IList<TPoint> storage = null) : base(id, name, storage)
        {
            // 维度是布局的稳定定义，使用一份独立副本。
            if (dimensions == null || dimensions.Count < minimumDimensions)
                throw new ArgumentException("此图形缺少维度。", nameof(dimensions));
            _dimensions = new ChartDimension[dimensions.Count];
            for (int index = 0; index < dimensions.Count; index++) _dimensions[index] = dimensions[index];
            _mapper = mapper ?? throw new ArgumentNullException(nameof(mapper));
        }

        /// <summary>按照当前图形的布局将一个指标映射到局部位置。</summary>
        /// <param name="plot">有效绘图区面积。</param>
        /// <param name="dimension">指标的定义索引。</param>
        /// <param name="ratio">当前指标在值域中的比例。</param>
        /// <returns>图层左下角坐标系中的位置。</returns>
        protected abstract Vector2 Project(Rect plot, int dimension, float ratio);

        /// <summary>绘制各维度的参考线和标签。</summary>
        /// <param name="geometry">用于构建参考线的几何。</param>
        /// <param name="labels">图层级的可复用文本。</param>
        /// <param name="plot">实际绘图区。</param>
        protected abstract void DrawAxes(ChartGeometry geometry, ChartLabels labels, Rect plot);

        /// <summary>准备各业务记录有效的维度值。</summary>
        protected override void PrepareData()
        {
            // 维度值用独立缓冲保存，以免调用方在帧之间修改其数组。
            _records.Clear();
            _values.Clear();
            for (int index = 0; index < Data.Count; index++)
            {
                // 需要完整维度才能构造几何路径。
                var point = Data[index];
                if (!_mapper.TryMap(in point, out var value) || value.Values?.Count != _dimensions.Length) continue;
                int first = _values.Count;
                for (int dimension = 0; dimension < _dimensions.Length; dimension++)
                {
                    // 发现无效维度时回退本条记录的临时读值。
                    float metric = value.Values[dimension];
                    if (!ChartRuntimeCompatibility.IsFinite(metric)) break;
                    _values.Add(metric);
                }

                // 畸形记录留在原始缓冲中，在画面中跳过。
                if (_values.Count - first != _dimensions.Length)
                {
                    // 释放此记录已经写入的部分值。
                    _values.RemoveRange(first, _values.Count - first);
                    continue;
                }

                // 这里只保存源标识、元数据和连续数据范围。
                _records.Add(new Record(index, first, value.Label, value.RecordId, value.Color));
            }
        }

        /// <summary>按当前布局生成参考轴、指标路径和可拾取区域。</summary>
        /// <param name="frame">当前共享绘图区。</param>
        protected override void Present(ChartFrame frame)
        {
            // 当前布局内的所有记录共用相同的图层及文字池。
            var graphic = (ChartGeometryGraphic)Graphic;
            var geometry = graphic.BeginFrame();
            LayerLabels.Begin();
            _pending.Clear();
            _pendingPoints.Clear();
            var plot = frame.PlotRect;
            bool fill = Closed && _fillOpacity > 0f;
            if (plot.width > 0f && plot.height > 0f)
            {
                // 各图种独立提供参考轴的摆放规则。
                DrawAxes(geometry, LayerLabels, plot);
                foreach (var record in _records) DrawRecord(geometry, plot, record, fill);
            }

            // 标签、图形及用于交互的数据使用同一个布局提交。
            LayerLabels.Commit();
            graphic.CommitFrame();
            _visibleFill = fill;
            (_visible, _pending) = (_pending, _visible);
            (_displayedPoints, _pendingPoints) = (_pendingPoints, _displayedPoints);
        }

        /// <summary>按维度顺序绘制实际记录。</summary>
        /// <param name="geometry">当前图层的写入目标。</param>
        /// <param name="plot">当前显示空间。</param>
        /// <param name="record">一条具有完整维度的源记录。</param>
        /// <param name="fill">是否给闭合图形填充面积。</param>
        private void DrawRecord(ChartGeometry geometry, Rect plot, Record record, bool fill)
        {
            // 先构建真实顶点列表，让面积和拾取共用路径。
            int first = _pendingPoints.Count;
            for (int axis = 0; axis < _dimensions.Length; axis++)
            {
                // 原始值用于交互，归一化用于当前维度定位。
                float raw = _values[record.Offset + axis];
                var position = Project(plot, axis, _dimensions[axis].Normalize(raw));
                _pendingPoints.Add(new MetricPoint(position, raw));
            }

            // 用扇形三角形填充径向图，同时提交其实际轮廓。
            Color32 color = record.Color ?? _lineColor;
            Color32 area = color;
            area.a = (byte)(area.a * _fillOpacity);
            int segments = Closed ? _dimensions.Length : _dimensions.Length - 1;
            for (int axis = 0; axis < segments; axis++)
            {
                // 闭合与开放路径只在最后一段的连接方式上不同。
                var a = _pendingPoints[first + axis].Position;
                var b = _pendingPoints[first + (axis + 1) % _dimensions.Length].Position;
                if (fill) geometry.AddTriangle(plot.center, a, b, area);
                geometry.AddLine(a, b, 2f, color);
            }

            // 用显示索引重新记录当前源数据，和准备缓存解耦。
            _pending.Add(new Record(record.Index, first, record.Label, record.Id, record.Color));
        }

        /// <summary>比较已显示轮廓并返回记录的原始维度值。</summary>
        /// <param name="localPoint">指针在图层中的位置。</param>
        /// <param name="radius">允许的命中距离。</param>
        /// <param name="hit">实际被命中的记录。</param>
        /// <returns>命中区域或已画出的线段时返回 true。</returns>
        protected override bool TryHit(Vector2 localPoint, float radius, out ChartHit hit)
        {
            // 从上层数据开始，用实际段距比较不同记录。
            hit = default;
            bool found = false;
            int last = Closed ? _dimensions.Length : _dimensions.Length - 1;
            for (int recordIndex = _visible.Count - 1; recordIndex >= 0; recordIndex--)
            {
                // 找到该记录路径中离指针最近的维度端点。
                var record = _visible[recordIndex];
                int selected = 0;
                float best = float.PositiveInfinity;
                bool inside = false;
                for (int axis = 0; axis < last; axis++)
                {
                    // 同一条可见边提供距离及面积的交点计数。
                    var a = _displayedPoints[record.Offset + axis].Position;
                    var b = _displayedPoints[record.Offset + (axis + 1) % _dimensions.Length].Position;
                    var direction = b - a;
                    float ratio = direction.sqrMagnitude == 0f ? 0f :
                        Mathf.Clamp01(Vector2.Dot(localPoint - a, direction) / direction.sqrMagnitude);
                    float distance = (a + direction * ratio - localPoint).sqrMagnitude;
                    if (distance < best)
                    {
                        // 最靠近线段的一端提供业务原始值。
                        selected = ratio < 0.5f ? axis : (axis + 1) % _dimensions.Length;
                        best = distance;
                    }

                    // 交叉规则检测已着色的闭合内部。
                    if (_visibleFill && (a.y > localPoint.y) != (b.y > localPoint.y) &&
                        localPoint.x < a.x + (b.x - a.x) * (localPoint.y - a.y) / (b.y - a.y))
                        inside = !inside;
                }

                // 轮廓或内部命中优先保留已经显示的最近记录。
                float distanceToRecord = inside ? 0f : Mathf.Sqrt(best);
                if (distanceToRecord > radius || found && distanceToRecord >= hit.Distance) continue;
                float rawValue = _displayedPoints[record.Offset + selected].Raw;
                hit = new ChartHit(Id, record.Index, new Vector2(selected, rawValue), distanceToRecord, record.Id, record.Label);
                found = true;
            }

            // 让调用方统一显示系列与记录信息。
            return found;
        }

        /// <summary>一条指标序列的来源和连续值位置。</summary>
        private readonly struct Record
        {
            /// <summary>源数据索引。</summary>
            internal readonly int Index;

            /// <summary>连续数值或几何的起始位置。</summary>
            internal readonly int Offset;

            /// <summary>对应的可读名称。</summary>
            internal readonly string Label;

            /// <summary>原始业务身份。</summary>
            internal readonly long? Id;

            /// <summary>数据提供的覆盖配色。</summary>
            internal readonly Color? Color;

            /// <summary>将一组指标的连续位置与原始记录关联。</summary>
            /// <param name="index">源数据索引。</param>
            /// <param name="offset">第一维的数据下标。</param>
            /// <param name="label">记录名称。</param>
            /// <param name="id">原始业务标识。</param>
            /// <param name="color">可选颜色。</param>
            internal Record(int index, int offset, string label, long? id, Color? color)
            {
                // 写入分阶段读取的连续数据元信息。
                Index = index;
                Offset = offset;
                Label = label;
                Id = id;
                Color = color;
            }
        }

        /// <summary>显示点的局部几何及本轮实际原始值。</summary>
        private readonly struct MetricPoint
        {
            /// <summary>指标在局部布局中的位置。</summary>
            internal readonly Vector2 Position;

            /// <summary>对应维度的未归一化数值。</summary>
            internal readonly float Raw;

            /// <summary>构建一个同时可画和可查询的点。</summary>
            /// <param name="position">局部显示坐标。</param>
            /// <param name="raw">未归一化的源数值。</param>
            internal MetricPoint(Vector2 position, float raw)
            {
                // 保留目前显示帧的源值快照。
                Position = position;
                Raw = raw;
            }
        }
    }
}

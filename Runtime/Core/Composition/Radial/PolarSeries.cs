using System;
using System.Collections.Generic;
using UnityEngine;

namespace JH
{
    /// <summary>极坐标图中一条方向与距离记录。</summary>
    public readonly struct PolarValue
    {
        /// <summary>正上方为零、顺时针为正的角度。</summary>
        public float Angle { get; }

        /// <summary>需要显示的径向原值。</summary>
        public float Radius { get; }

        /// <summary>可选业务标识。</summary>
        public long? RecordId { get; }

        /// <summary>命中时显示的记录名称。</summary>
        public string Label { get; }

        /// <summary>创建一个具有独立方向和距离的观察记录。</summary>
        /// <param name="angle">以图形正上方为零的方向角。</param>
        /// <param name="radius">原始径向数值。</param>
        /// <param name="recordId">业务记录的可选稳定身份。</param>
        /// <param name="label">提示文字使用的记录名称。</param>
        public PolarValue(float angle, float radius, long? recordId = null, string label = null)
        {
            // 方向和径向距离分别映射到可见图形。
            Angle = angle;
            Radius = radius;
            RecordId = recordId;
            Label = label;
        }
    }

    /// <summary>把业务方向和径向指标转换为一个极坐标记录。</summary>
    /// <typeparam name="TPoint">原始记录类型。</typeparam>
    public interface IPolarMapper<TPoint> where TPoint : struct
    {
        /// <summary>读取可供极坐标图使用的方向和数据值。</summary>
        /// <param name="point">业务侧原始记录。</param>
        /// <param name="value">保留源身份的极坐标数据。</param>
        /// <returns>可以映射时返回 true。</returns>
        bool TryMap(in TPoint point, out PolarValue value);
    }

    /// <summary>在同一个极坐标绘图区显示折线、散点或二者的叠加。</summary>
    /// <typeparam name="TPoint">数据来源的业务结构体。</typeparam>
    public sealed class PolarSeries<TPoint> : PointSeries<TPoint> where TPoint : struct
    {
        /// <summary>从外部业务记录读取方向角和径向值。</summary>
        private readonly IPolarMapper<TPoint> _mapper;

        /// <summary>经校验并保留缺测断点的绘图数据。</summary>
        private readonly List<Reading> _prepared = new();

        /// <summary>已经提交的可拾取径向几何。</summary>
        private List<Marker> _shown = new();

        /// <summary>本轮正在构建的呈现位置。</summary>
        private List<Marker> _pending = new();

        /// <summary>可重复使用的极坐标标签。</summary>
        private ChartLabels _labels;

        /// <summary>原始有效记录的最大径向值。</summary>
        private float _maximum;

        /// <summary>可覆盖自动计算的径向最大值。</summary>
        private float? _fixedMaximum;

        /// <summary>是否绘制相邻观察值之间的连线。</summary>
        private bool _showLine = true;

        /// <summary>是否绘制每个实际观察点的标记。</summary>
        private bool _showMarkers = true;

        /// <summary>是否在本系列绘制极坐标参考网。</summary>
        private bool _showGrid = true;

        /// <summary>数据标记和连线颜色。</summary>
        private Color _color = new Color32(104, 218, 211, 255);

        /// <summary>范围端点与极轴文字的颜色。</summary>
        private static readonly Color32 GridColor = new(105, 140, 177, 135);

        /// <summary>用固定上限代替数据范围，空值使用有效最大值。</summary>
        public float? FixedMaximum
        {
            // 各系列可选择共同的业务径向上限。
            get => _fixedMaximum;
            set
            {
                // 上限必须足以形成有效的圆形尺度。
                if (value.HasValue && (!float.IsFinite(value.Value) || value.Value <= 0f))
                    throw new ArgumentOutOfRangeException(nameof(value));
                _fixedMaximum = value;
                RequestRefresh();
            }
        }

        /// <summary>同时设置参考网、连线与观测标记的样式。</summary>
        /// <param name="color">观测数据颜色。</param>
        /// <param name="showLine">是否绘制相邻有效点的连线。</param>
        /// <param name="showMarkers">是否绘制实际观测点的标记。</param>
        /// <param name="showGrid">是否输出本系列的参考网。</param>
        public void SetStyle(Color color, bool showLine, bool showMarkers, bool showGrid = true)
        {
            // 绘制样式变化会和当前命中区域一起提交。
            _color = color;
            _showLine = showLine;
            _showMarkers = showMarkers;
            _showGrid = showGrid;
            RequestRefresh();
        }

        /// <summary>创建不依赖于笛卡尔轴的极坐标系列。</summary>
        /// <param name="id">系列标识。</param>
        /// <param name="name">图例名称。</param>
        /// <param name="mapper">从源记录读取方向和值。</param>
        /// <param name="storage">可选的数据存储策略。</param>
        public PolarSeries(string id, string name, IPolarMapper<TPoint> mapper, IList<TPoint> storage = null)
            : base(id, name, storage)
        {
            // 显示方向与业务记录类型独立选择。
            _mapper = mapper ?? throw new ArgumentNullException(nameof(mapper));
        }

        /// <summary>读取有效方向、径向最大值和缺测间隔。</summary>
        protected override void PrepareData()
        {
            // 从零起点构造连续可视比例。
            _prepared.Clear();
            _maximum = 0f;
            bool begins = true;
            for (int index = 0; index < Data.Count; index++)
            {
                // 无效方向或负距离切断当前连线。
                var point = Data[index];
                if (!_mapper.TryMap(in point, out var value) || !float.IsFinite(value.Angle) ||
                    !float.IsFinite(value.Radius) || value.Radius < 0f)
                {
                    // 保留缺测对下一有效记录的影响。
                    begins = true;
                    continue;
                }

                // 有效记录保留业务身份、方向和径向原值。
                _maximum = Mathf.Max(_maximum, value.Radius);
                _prepared.Add(new Reading(index, value, begins));
                begins = false;
            }
        }

        /// <summary>将准备数据投影到圆形局部绘图区。</summary>
        /// <param name="frame">本轮绘图区。</param>
        protected override void Present(ChartFrame frame)
        {
            // 极坐标布局根据共享绘图区直接计算中心和半径。
            var graphic = (ChartGeometryGraphic)Graphic;
            var geometry = graphic.BeginFrame();
            _labels ??= new ChartLabels(graphic.transform);
            _labels.Begin();
            _pending.Clear();
            var center = frame.PlotRect.center;
            float radius = Mathf.Min(frame.PlotRect.width, frame.PlotRect.height) * 0.37f;
            float maximum = _fixedMaximum ?? (_maximum > 0f ? _maximum : 1f);

            // 像素空间有限时不输出退化几何。
            if (radius > 0f)
            {
                // 多个系列共用布局时可以让其中一个系列绘制网格。
                if (_showGrid) DrawGrid(geometry, center, radius, maximum);
                if (_showLine || _showMarkers) DrawValues(geometry, center, radius, maximum);
            }

            // 标签、图形和拾取段同时更新。
            _labels.Commit();
            graphic.CommitFrame();
            (_shown, _pending) = (_pending, _shown);
        }

        /// <summary>画出方向刻度及径向参考圆。</summary>
        /// <param name="geometry">当前局部网格。</param>
        /// <param name="center">极坐标中心。</param>
        /// <param name="radius">绘图外半径。</param>
        /// <param name="maximum">有效径向上限。</param>
        private void DrawGrid(ChartGeometry geometry, Vector2 center, float radius, float maximum)
        {
            // 沿等比例的径向距离构造三圈细参考线。
            for (int ring = 1; ring <= 3; ring++)
            {
                // 每圈的真实数值与几何半径一一对应。
                float outer = radius * ring / 3f;
                geometry.AddSector(center, Mathf.Max(0f, outer - 1f), outer, 0f, 360f, GridColor);
                _labels.Add($"{maximum / 3f * ring:0.#}", center + Vector2.right * outer + Vector2.up * 10f,
                    11f, GridColor, 52f);
            }

            // 以八个常用方向划分圆周，标签显示实际坐标角。
            for (int direction = 0; direction < 8; direction++)
            {
                // 方向轴与角度标签使用同一径向单位向量。
                int angle = direction * 45;
                var vector = RadialMath.Direction(90f - angle);
                geometry.AddLine(center, center + vector * radius, 1f, GridColor);
                _labels.Add($"{angle}°", center + vector * (radius + 21f), 12f, GridColor, 54f);
            }
        }

        /// <summary>画出实际观测点与有效部分的连线。</summary>
        /// <param name="geometry">接收位置和几何的缓冲。</param>
        /// <param name="center">共享极坐标中心。</param>
        /// <param name="radius">局部最大半径。</param>
        /// <param name="maximum">实际径向数值上限。</param>
        private void DrawValues(ChartGeometry geometry, Vector2 center, float radius, float maximum)
        {
            // 任何新片段都必须在一个有效点上开始。
            bool connected = false;
            Vector2 previous = default;
            foreach (var point in _prepared)
            {
                // 超出固定范围的数据不贴边生成错误位置，并切断后续连线。
                if (point.Value.Radius > maximum)
                {
                    // 跳过不在当前视窗内的记录。
                    connected = false;
                    continue;
                }

                // 把角度方向和径向比例转成实际局部位置。
                float angle = 90f - Mathf.Repeat(point.Value.Angle, 360f);
                var location = center + RadialMath.Direction(angle) * (radius * (point.Value.Radius / maximum));
                bool hasLine = _showLine && connected && !point.BreakBefore &&
                    (previous - location).sqrMagnitude > 0.000001f;
                if (hasLine) geometry.AddLine(previous, location, 2f, _color);
                if (_showMarkers) geometry.AddSector(location, 0f, 5f, 0f, 360f, _color);

                // 记录可见标记与进来的实际线段，供交互独立核对。
                _pending.Add(new Marker(point, location, hasLine, _showMarkers));
                previous = location;
                connected = true;
            }
        }

        /// <summary>在显示的标记或线段上取得对应业务数值。</summary>
        /// <param name="localPoint">指针相对于图层左下角的位置。</param>
        /// <param name="radius">允许的局部距离。</param>
        /// <param name="hit">实际观察值和源身份。</param>
        /// <returns>命中已提交的几何时返回 true。</returns>
        protected override bool TryHit(Vector2 localPoint, float radius, out ChartHit hit)
        {
            // 用已显示区域比较实际点和前一条线段。
            hit = default;
            bool found = false;
            for (int index = _shown.Count - 1; index >= 0; index--)
            {
                // 标记采用圆形距离，线段采用最近点距离。
                var mark = _shown[index];
                var reading = mark.Point;
                float distance = mark.HasMarker ? Mathf.Max(0, (localPoint - mark.Location).magnitude - 5f) :
                    float.PositiveInfinity;
                if (mark.HasLine)
                {
                    // 线段所属的起点来自上一条有效显示记录。
                    var previous = _shown[index - 1];
                    Vector2 direction = mark.Location - previous.Location;
                    float along = Mathf.Clamp01(Vector2.Dot(localPoint - previous.Location, direction) / direction.sqrMagnitude);
                    float edge = (previous.Location + direction * along - localPoint).magnitude;
                    if (edge < distance)
                    {
                        // 用靠近指针的端点作为可追踪的业务记录。
                        distance = edge;
                        if (along < 0.5f) reading = previous.Point;
                    }
                }

                // 当多个观察重叠时优先保留更近或更靠前的画面。
                if (distance > radius || found && distance >= hit.Distance) continue;
                var value = reading.Value;
                hit = new ChartHit(Id, reading.Index, new Vector2(value.Angle, value.Radius), distance, value.RecordId, value.Label);
                found = true;
            }

            // 没有画出的缺测区和参考网没有业务命中。
            return found;
        }

        /// <summary>原始业务方向和连线起点信息。</summary>
        private readonly struct Reading
        {
            /// <summary>对应源位置。</summary>
            internal readonly int Index;

            /// <summary>原始极坐标量。</summary>
            internal readonly PolarValue Value;

            /// <summary>当前点开始一段新轨迹。</summary>
            internal readonly bool BreakBefore;

            /// <summary>记录可视极坐标数据的来源。</summary>
            /// <param name="index">源记录位置。</param>
            /// <param name="value">当前方向和距离。</param>
            /// <param name="breakBefore">是否在此点开始新轨迹。</param>
            internal Reading(int index, PolarValue value, bool breakBefore)
            {
                // 布局读取原始数值与缺测信息。
                Index = index;
                Value = value;
                BreakBefore = breakBefore;
            }
        }

        /// <summary>当前显示的观测点及相邻轨迹。</summary>
        private readonly struct Marker
        {
            /// <summary>该点原始记录。</summary>
            internal readonly Reading Point;

            /// <summary>实际显示的局部位置。</summary>
            internal readonly Vector2 Location;

            /// <summary>是否绘制了从前一记录连接的线段。</summary>
            internal readonly bool HasLine;

            /// <summary>是否绘制了标记本体。</summary>
            internal readonly bool HasMarker;

            /// <summary>记录当前画面的几何和源信息。</summary>
            /// <param name="point">业务观察值。</param>
            /// <param name="location">已投影的显示位置。</param>
            /// <param name="hasLine">是否实际包含连接线。</param>
            /// <param name="hasMarker">是否实际包含点标记。</param>
            internal Marker(Reading point, Vector2 location, bool hasLine, bool hasMarker)
            {
                // 用户命中的是已提交的实际呈现。
                Point = point;
                Location = location;
                HasLine = hasLine;
                HasMarker = hasMarker;
            }
        }
    }
}

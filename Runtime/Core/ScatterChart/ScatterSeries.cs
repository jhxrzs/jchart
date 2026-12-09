using System;
using System.Collections.Generic;
using UnityEngine;

namespace JH
{
    /// <summary>散点实际绘制的轮廓类型。</summary>
    public enum ScatterMarker
    {
        /// <summary>圆形标记或气泡。</summary>
        Circle,

        /// <summary>方形标记。</summary>
        Square,

        /// <summary>菱形标记。</summary>
        Diamond
    }

    /// <summary>散点使用的二维位置和可选业务样式。</summary>
    public readonly struct ScatterValue
    {
        /// <summary>两根坐标轴上的位置。</summary>
        public Vector2 Position { get; }

        /// <summary>图层局部单位下的标记半径，零表示使用系列半径。</summary>
        public float Radius { get; }

        /// <summary>点的可选可读名称。</summary>
        public string Label { get; }

        /// <summary>原始记录可选的稳定身份。</summary>
        public long? RecordId { get; }

        /// <summary>为单个记录覆盖系列颜色。</summary>
        public Color? Color { get; }

        /// <summary>创建一个可以生成气泡或固定标记的数值点。</summary>
        /// <param name="position">数据坐标。</param>
        /// <param name="radius">标记显示半径。</param>
        /// <param name="label">提示框显示名称。</param>
        /// <param name="recordId">业务识别标识。</param>
        /// <param name="color">可选颜色。</param>
        public ScatterValue(Vector2 position, float radius = 0f, string label = null, long? recordId = null, Color? color = null)
        {
            // 将显示样式与业务身份一起保留在转换结果中。
            Position = position;
            Radius = radius;
            Label = label;
            RecordId = recordId;
            Color = color;
        }
    }

    /// <summary>读取散点和气泡所需要的坐标与显示属性。</summary>
    /// <typeparam name="TPoint">源记录结构。</typeparam>
    public interface IScatterPointMapper<TPoint> where TPoint : struct
    {
        /// <summary>将源记录转换为可绘制的散点属性。</summary>
        /// <param name="point">待映射记录。</param>
        /// <param name="result">二维位置、显示大小与记录来源。</param>
        /// <returns>有效记录应进入图形准备时返回 true。</returns>
        bool TryMap(in TPoint point, out ScatterValue result);
    }

    /// <summary>支持标记、气泡和呼吸光环的二维散点系列。</summary>
    /// <typeparam name="TPoint">原始业务数据模型。</typeparam>
    public sealed class ScatterSeries<TPoint> : PointSeries<TPoint> where TPoint : struct
    {
        /// <summary>当前散点使用的坐标轴。</summary>
        private readonly ChartAxisBinding _axes;

        /// <summary>源记录映射规则。</summary>
        private readonly IScatterPointMapper<TPoint> _mapper;

        /// <summary>有效的散点数值与原始索引。</summary>
        private readonly List<Sample> _samples = new List<Sample>();

        /// <summary>当前画面的可拾取标记。</summary>
        private List<MarkerHit> _visible = new List<MarkerHit>();

        /// <summary>当前构造中的拾取区域。</summary>
        private List<MarkerHit> _pending = new List<MarkerHit>();

        /// <summary>两轴的最小有效值。</summary>
        private Vector2 _minimum;

        /// <summary>两轴的最大有效值。</summary>
        private Vector2 _maximum;

        /// <summary>点数据未提供颜色时使用的系列色。</summary>
        private Color _color;

        /// <summary>数据未覆盖时使用的局部半径。</summary>
        private float _markerRadius = 5f;

        /// <summary>当前系列的点形状。</summary>
        private ScatterMarker _marker;

        /// <summary>呼吸光环的时长，零表示静态散点。</summary>
        private float _pulsePeriod;

        /// <summary>除数据项覆盖外的默认颜色。</summary>
        public Color Color
        {
            // 可由图例读取当前颜色。
            get => _color;
            set
            {
                // 散点位置可以在配色变化时复用。
                _color = value;
                RequestRefresh();
            }
        }

        /// <summary>没有单点大小时使用的标记半径。</summary>
        public float MarkerRadius
        {
            // 读取已校验的局部半径。
            get => _markerRadius;
            set
            {
                // 零可用于只展示带有单点尺寸的数据。
                if (!ChartRuntimeCompatibility.IsFinite(value) || value < 0f) throw new ArgumentOutOfRangeException(nameof(value));
                _markerRadius = value;
                RequestRefresh();
            }
        }

        /// <summary>当前系列采用的标记形状。</summary>
        public ScatterMarker Marker
        {
            // 展示层配置可以在运行时切换。
            get => _marker;
            set
            {
                // 拾取区域随新画面一起更新。
                _marker = value;
                RequestRefresh();
            }
        }

        /// <summary>以秒计的光环周期，零用于普通散点。</summary>
        public float PulsePeriod
        {
            // 读取当前可见动画配置。
            get => _pulsePeriod;
            set
            {
                // 无光环时保留空闲图表的按需刷新策略。
                if (!ChartRuntimeCompatibility.IsFinite(value) || value < 0f) throw new ArgumentOutOfRangeException(nameof(value));
                _pulsePeriod = value;
                RequestRefresh();
            }
        }

        /// <summary>场景里有光环且存在可绘制数据时继续申请显示。</summary>
        protected override bool IsAnimating => _pulsePeriod > 0f && _samples.Count > 0;

        /// <summary>创建一个按独立横轴和纵轴绘制的散点系列。</summary>
        /// <param name="id">绘图区内的系列身份。</param>
        /// <param name="name">图例名称。</param>
        /// <param name="axes">使用的二维坐标轴绑定。</param>
        /// <param name="mapper">提取标记位置和元数据的规则。</param>
        /// <param name="color">默认绘制颜色。</param>
        /// <param name="storage">可选业务数据存储。</param>
        public ScatterSeries(string id, string name, ChartAxisBinding axes, IScatterPointMapper<TPoint> mapper,
            Color color, IList<TPoint> storage = null) : base(id, name, storage)
        {
            // 映射可复用或为单独系列提供差异化表达。
            _axes = axes;
            _mapper = mapper ?? throw new ArgumentNullException(nameof(mapper));
            _color = color;
        }

        /// <summary>转换有限散点并保存其原始来源。</summary>
        protected override void PrepareData()
        {
            // 空数据会在本轮范围贡献时被略过。
            _samples.Clear();
            _minimum = _maximum = Vector2.zero;
            for (int index = 0; index < Data.Count; index++)
            {
                // 任何不可投影的轴值都保留在原始存储中。
                var point = Data[index];
                if (!_mapper.TryMap(in point, out var value) || !ChartRuntimeCompatibility.IsFinite(value.Position.x) ||
                    !ChartRuntimeCompatibility.IsFinite(value.Position.y)) continue;

                // 位置决定自动轴范围，标记大小只参与实际画面。
                if (_samples.Count == 0) _minimum = _maximum = value.Position;
                else
                {
                    // 同一次扫描收集完整值域。
                    _minimum = Vector2.Min(_minimum, value.Position);
                    _maximum = Vector2.Max(_maximum, value.Position);
                }

                // 索引和业务标识能由实际点拾取。
                _samples.Add(new Sample(index, value));
            }
        }

        /// <summary>向指定横轴和纵轴贡献散点的值域。</summary>
        /// <param name="collector">当前绘图区的范围收集器。</param>
        protected override void CollectRanges(ChartRangeCollector collector)
        {
            // 尚未建立的轴绑定不能绘制当前系列。
            if (_samples.Count == 0 || !collector.HasAxes(_axes)) return;
            collector.Include(_axes.Horizontal, new Vector2(_minimum.x, _maximum.x));
            collector.Include(_axes.Vertical, new Vector2(_minimum.y, _maximum.y));
        }

        /// <summary>按轴范围提交标记位置、颜色和交互区域。</summary>
        /// <param name="frame">当前绘图区以及动画时间。</param>
        protected override void Present(ChartFrame frame)
        {
            // 标记与当前命中区域在同一次提交中切换。
            var graphic = (ChartGeometryGraphic)Graphic;
            var geometry = graphic.BeginFrame();
            _pending.Clear();
            // 折叠绘图区时也提交空网格，避免残留无法拾取的标记。
            if (frame.PlotRect.width > 0f && frame.PlotRect.height > 0f &&
                frame.TryGetProjection(_axes.Horizontal, _axes.Vertical, out var projection))
            {
                // 已经投影到视窗外的点不挤压在最外侧轴线上。
                foreach (var point in _samples)
                {
                    // 点数据可覆盖单系列默认大小、颜色及交互名称。
                    var value = point.Value;
                    if (!projection.Contains(value.Position)) continue;
                    float radius = ChartRuntimeCompatibility.IsFinite(value.Radius) && value.Radius > 0f ? value.Radius : _markerRadius;
                    if (radius <= 0f) continue;
                    var center = projection.Project(value.Position);
                    Color32 color = value.Color ?? _color;

                    // 光环只是绘制强调，真实拾取范围由标记本身确定。
                    if (_pulsePeriod > 0f)
                        DrawPulse(geometry, center, radius, color, (float)((frame.TimeSeconds % _pulsePeriod) / _pulsePeriod));
                    DrawMarker(geometry, center, radius, _marker, color);
                    _pending.Add(new MarkerHit(point, center, radius, _marker));
                }
            }

            // 让 Tooltip 读取和画面一致的标记快照。
            graphic.CommitFrame();
            (_visible, _pending) = (_pending, _visible);
        }

        /// <summary>查找落在实际显示标记上的鼠标位置。</summary>
        /// <param name="localPoint">图层局部位置。</param>
        /// <param name="radius">允许点击的额外局部容差。</param>
        /// <param name="hit">被选中的具体原始记录。</param>
        /// <returns>已有可见标记被命中时返回 true。</returns>
        protected override bool TryHit(Vector2 localPoint, float radius, out ChartHit hit)
        {
            // 从最上层开始查询，并保留距离最近的实际标记。
            hit = default;
            bool found = false;
            for (int index = _visible.Count - 1; index >= 0; index--)
            {
                // 不同标记用对应几何的距离度量处理鼠标容差。
                var marker = _visible[index];
                var local = localPoint - marker.Center;
                float edge;
                switch (marker.Shape)
                {
                    // 方形边界由最大的坐标分量决定。
                    case ScatterMarker.Square:
                        edge = Mathf.Max(Mathf.Abs(local.x), Mathf.Abs(local.y));
                        break;
                    // 菱形边界由两个坐标分量的绝对值之和决定。
                    case ScatterMarker.Diamond:
                        edge = Mathf.Abs(local.x) + Mathf.Abs(local.y);
                        break;
                    // 默认圆形使用到中心的欧氏距离。
                    default:
                        edge = local.magnitude;
                        break;
                }
                float distance = Mathf.Max(0f, edge - marker.Radius);
                if (distance > radius || found && distance >= hit.Distance) continue;

                // 源名称、标识和坐标供图表上层的提示框读取。
                var point = marker.Point;
                hit = new ChartHit(Id, point.Index, point.Value.Position, distance, point.Value.RecordId, point.Value.Label);
                found = true;
            }

            // 使用统一结果让混合图中的其他系列比较命中距离。
            return found;
        }

        /// <summary>为一个点绘制指定形状的标记。</summary>
        /// <param name="geometry">当前图层几何。</param>
        /// <param name="center">标记中心。</param>
        /// <param name="radius">局部半径。</param>
        /// <param name="shape">实际绘制轮廓。</param>
        /// <param name="color">该点的颜色。</param>
        private static void DrawMarker(ChartGeometry geometry, Vector2 center, float radius, ScatterMarker shape, Color32 color)
        {
            // 方形和菱形只需要一个四边形，圆形共用径向几何。
            switch (shape)
            {
                case ScatterMarker.Square:
                    // 正方形边缘沿轴向对齐。
                    geometry.AddRect(new Rect(center - Vector2.one * radius, Vector2.one * (2f * radius)), color);
                    break;
                case ScatterMarker.Diamond:
                    // 菱形四角位于上下左右的半径位置。
                    geometry.AddQuad(center - Vector2.right * radius, center + Vector2.up * radius,
                        center + Vector2.right * radius, center - Vector2.up * radius, color);
                    break;
                default:
                    // 气泡大小由业务记录独立提供。
                    geometry.AddSector(center, 0f, radius, 0f, 360f, color);
                    break;
            }
        }

        /// <summary>绘制一点的视觉强调光环。</summary>
        /// <param name="geometry">当前图层几何。</param>
        /// <param name="center">点中心。</param>
        /// <param name="radius">常规标记半径。</param>
        /// <param name="color">光环使用的系列颜色。</param>
        /// <param name="phase">同一次提交内的动画进度。</param>
        private static void DrawPulse(ChartGeometry geometry, Vector2 center, float radius, Color32 color, float phase)
        {
            // 在一轮周期中扩展外沿并降低不透明度。
            float outer = radius * (1.15f + phase);
            color.a = (byte)(color.a * 0.55f * (1f - phase));
            geometry.AddSector(center, Mathf.Max(0f, outer - Mathf.Max(1f, radius * 0.18f)), outer, 0f, 360f, color);
        }

        /// <summary>准备完成的散点值及其原始位置。</summary>
        private readonly struct Sample
        {
            /// <summary>原始记录位置。</summary>
            internal readonly int Index;

            /// <summary>用于显示的散点数据。</summary>
            internal readonly ScatterValue Value;

            /// <summary>记录此散点的来源。</summary>
            /// <param name="index">原始记录位置。</param>
            /// <param name="value">已准备的数值。</param>
            internal Sample(int index, ScatterValue value)
            {
                // 将源记录位置跨过坐标转换边界保留下来。
                Index = index;
                Value = value;
            }
        }

        /// <summary>已经显示的标记和用于检查的局部范围。</summary>
        private readonly struct MarkerHit
        {
            /// <summary>绘制点对应的原始记录。</summary>
            internal readonly Sample Point;

            /// <summary>图层中的标记中心。</summary>
            internal readonly Vector2 Center;

            /// <summary>标记的实际半径。</summary>
            internal readonly float Radius;

            /// <summary>画面提交时的轮廓形状。</summary>
            internal readonly ScatterMarker Shape;

            /// <summary>记录标记的实际命中区域。</summary>
            /// <param name="point">业务记录及其位置。</param>
            /// <param name="center">显示中心。</param>
            /// <param name="radius">显示大小。</param>
            /// <param name="shape">实际画出的形状。</param>
            internal MarkerHit(Sample point, Vector2 center, float radius, ScatterMarker shape)
            {
                // 拾取形状和当前显示画面独立于后续系列配置变化。
                Point = point;
                Center = center;
                Radius = radius;
                Shape = shape;
            }
        }
    }
}

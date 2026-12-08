using System;
using System.Collections.Generic;
using UnityEngine;

namespace JH
{
    /// <summary>一个热力网格单元的轴值、色阶数值和原始记录身份。</summary>
    public readonly struct HeatmapValue
    {
        /// <summary>单元的轴坐标中心。</summary>
        public Vector2 Center { get; }

        /// <summary>映射到颜色的原始强度。</summary>
        public float Intensity { get; }

        /// <summary>业务记录的可选标识。</summary>
        public long? RecordId { get; }

        /// <summary>单元的可选名称。</summary>
        public string Label { get; }

        /// <summary>创建一个中心位置独立于强度的热力单元。</summary>
        /// <param name="center">当前格子位于两根轴上的位置。</param>
        /// <param name="intensity">原始颜色映射数值。</param>
        /// <param name="recordId">可选原始标识。</param>
        /// <param name="label">详情文字中的单元名称。</param>
        public HeatmapValue(Vector2 center, float intensity, long? recordId = null, string label = null)
        {
            // 原始强度保留到交互，归一化只用于绘制颜色。
            Center = center;
            Intensity = intensity;
            RecordId = recordId;
            Label = label;
        }
    }

    /// <summary>提取业务记录对应的热力位置和值。</summary>
    /// <typeparam name="TPoint">热力的原始记录。</typeparam>
    public interface IHeatmapMapper<TPoint> where TPoint : struct
    {
        /// <summary>取出一条记录对应的热力网格信息。</summary>
        /// <param name="point">原始记录。</param>
        /// <param name="cell">对应格子的数值与身份。</param>
        /// <returns>当前记录可以参加热力布局时返回 true。</returns>
        bool TryMap(in TPoint point, out HeatmapValue cell);
    }

    /// <summary>在独立的双轴网格上使用颜色显示各单元数值。</summary>
    /// <typeparam name="TPoint">字段明确的热力原始记录。</typeparam>
    public sealed class HeatmapSeries<TPoint> : PointSeries<TPoint> where TPoint : struct
    {
        /// <summary>用于定位热力网格的坐标轴。</summary>
        private readonly ChartAxisBinding _axes;

        /// <summary>源记录到热力单元的映射。</summary>
        private readonly IHeatmapMapper<TPoint> _mapper;

        /// <summary>有效单元和原始记录索引。</summary>
        private readonly List<Cell> _cells = new();

        /// <summary>当前实际可见的热力单元。</summary>
        private List<VisibleCell> _visible = new();

        /// <summary>正在构建的热力拾取区域。</summary>
        private List<VisibleCell> _pending = new();

        /// <summary>单元中心的实际二维最小值。</summary>
        private Vector2 _minimum;

        /// <summary>单元中心的实际二维最大值。</summary>
        private Vector2 _maximum;

        /// <summary>数据自动计算的颜色数值域。</summary>
        private Vector2 _intensityRange;

        /// <summary>显式配置的颜色数值域。</summary>
        private Vector2? _fixedIntensityRange;

        /// <summary>每个格子的轴值宽度和高度。</summary>
        private Vector2 _cellSize = Vector2.one;

        /// <summary>相邻格子的间隙占比。</summary>
        private float _gap = 0.1f;

        /// <summary>梯度最低端的颜色。</summary>
        private Color _low = new Color32(28, 50, 82, 255);

        /// <summary>梯度中间位置的颜色。</summary>
        private Color _middle = new Color32(40, 179, 175, 255);

        /// <summary>梯度最高端的颜色。</summary>
        private Color _high = new Color32(255, 192, 102, 255);

        /// <summary>可通过图例读取的当前色阶实际范围。</summary>
        public Vector2 IntensityRange => _fixedIntensityRange ?? _intensityRange;

        /// <summary>覆盖自动色阶的数值范围。</summary>
        public Vector2? FixedIntensityRange
        {
            // 没有覆盖时跟随有效热力数据范围。
            get => _fixedIntensityRange;
            set
            {
                // 两端都必须有限，允许反向配色。
                if (value.HasValue && (!float.IsFinite(value.Value.x) || !float.IsFinite(value.Value.y)))
                    throw new ArgumentOutOfRangeException(nameof(value));
                _fixedIntensityRange = value;
                RequestRefresh();
            }
        }

        /// <summary>设置单个格子在两轴上的完整步长。</summary>
        public Vector2 CellSize
        {
            // 类目轴通常使用整数中心和一个单位的格宽。
            get => _cellSize;
            set
            {
                // 只允许在两个方向都能形成真实单元。
                if (!float.IsFinite(value.x) || !float.IsFinite(value.y) || value.x <= 0f || value.y <= 0f)
                    throw new ArgumentOutOfRangeException(nameof(value));
                _cellSize = value;
                RequestRefresh();
            }
        }

        /// <summary>设置相邻单元之间保留的空间占比。</summary>
        public float GapRatio
        {
            // 视觉间隙独立于原始值和颜色计算。
            get => _gap;
            set
            {
                // 保留正面积的格子显示区域。
                if (!float.IsFinite(value)) throw new ArgumentOutOfRangeException(nameof(value));
                _gap = Mathf.Clamp(value, 0f, 0.9f);
                RequestRefresh();
            }
        }

        /// <summary>创建能读取业务强度和两根轴的热力图。</summary>
        /// <param name="id">当前绘图区内的系列身份。</param>
        /// <param name="name">图例显示名称。</param>
        /// <param name="axes">网格中的横轴与纵轴。</param>
        /// <param name="mapper">读取单元位置和强度的规则。</param>
        /// <param name="storage">可选的数据存储策略。</param>
        public HeatmapSeries(string id, string name, ChartAxisBinding axes, IHeatmapMapper<TPoint> mapper,
            IList<TPoint> storage = null) : base(id, name, storage)
        {
            // 映射规则与系列存储可以按业务分别选择。
            _axes = axes;
            _mapper = mapper ?? throw new ArgumentNullException(nameof(mapper));
        }

        /// <summary>设置低值、中间值和高值的三段色阶。</summary>
        /// <param name="low">最低值对应的颜色。</param>
        /// <param name="middle">中间值对应的颜色。</param>
        /// <param name="high">最高值对应的颜色。</param>
        public void SetGradient(Color low, Color middle, Color high)
        {
            // 更换色阶时原始位置和强度仍可复用。
            _low = low;
            _middle = middle;
            _high = high;
            RequestRefresh();
        }

        /// <summary>按当前色阶取得一个数值的热力颜色。</summary>
        /// <param name="intensity">当前需要显示的强度。</param>
        /// <returns>对应的插值颜色。</returns>
        public Color GetColor(float intensity)
        {
            // 用双精度计算宽色阶区间的比例。
            var range = IntensityRange;
            float ratio = range.x == range.y || !float.IsFinite(intensity) ? 0.5f :
                Mathf.Clamp01((float)(((double)intensity - range.x) / ((double)range.y - range.x)));

            // 两段梯度共用中间颜色，连续跨过色阶中心。
            return ratio <= 0.5f ? Color.Lerp(_low, _middle, ratio * 2f) : Color.Lerp(_middle, _high, ratio * 2f - 1f);
        }

        /// <summary>建立有效单元的值域、位置与来源。</summary>
        protected override void PrepareData()
        {
            // 保持源记录不变，只为本图选择可视化数据。
            _cells.Clear();
            _minimum = _maximum = Vector2.zero;
            _intensityRange = Vector2.zero;
            for (int index = 0; index < Data.Count; index++)
            {
                // 无效位置或缺失强度不产生实际颜色单元。
                var point = Data[index];
                if (!_mapper.TryMap(in point, out var value) || !float.IsFinite(value.Center.x) ||
                    !float.IsFinite(value.Center.y) || !float.IsFinite(value.Intensity)) continue;
                if (_cells.Count == 0)
                {
                    // 第一条有效记录同时初始化布局和颜色范围。
                    _minimum = _maximum = value.Center;
                    _intensityRange = Vector2.one * value.Intensity;
                }
                else
                {
                    // 一次遍历维护位置与强度各自的值域。
                    _minimum = Vector2.Min(_minimum, value.Center);
                    _maximum = Vector2.Max(_maximum, value.Center);
                    _intensityRange.x = Mathf.Min(_intensityRange.x, value.Intensity);
                    _intensityRange.y = Mathf.Max(_intensityRange.y, value.Intensity);
                }

                // 保存源位置，用于重复单元重叠时的实际命中。
                _cells.Add(new Cell(index, value));
            }
        }

        /// <summary>将完整方格边界纳入当前轴的可见范围。</summary>
        /// <param name="collector">接收当前系列范围的轴收集器。</param>
        protected override void CollectRanges(ChartRangeCollector collector)
        {
            // 只在实际可投影时贡献位置范围。
            if (_cells.Count == 0 || !collector.HasAxes(_axes)) return;
            var half = _cellSize * 0.5f;
            var low = FiniteOffset(_minimum, -half);
            var high = FiniteOffset(_maximum, half);
            collector.Include(_axes.Horizontal, new Vector2(low.x, high.x));
            collector.Include(_axes.Vertical, new Vector2(low.y, high.y));
        }

        /// <summary>按当前固定或自动色阶提交实际热力网格。</summary>
        /// <param name="frame">共享轴范围和绘图区。</param>
        protected override void Present(ChartFrame frame)
        {
            // 显示和交互从相同一组被裁剪过的格子生成。
            var graphic = (ChartGeometryGraphic)Graphic;
            var geometry = graphic.BeginFrame();
            _pending.Clear();
            if (frame.TryGetProjection(_axes.Horizontal, _axes.Vertical, out var projection))
            {
                // 视觉间隙只改变实际填色面积。
                var half = _cellSize * (0.5f * (1f - _gap));
                foreach (var cell in _cells)
                {
                    // 只给当前窗口内的位置写入颜色及命中区域。
                    var center = cell.Value.Center;
                    if (!projection.TryProjectRect(FiniteOffset(center, -half), FiniteOffset(center, half), out var rect))
                        continue;
                    geometry.AddRect(rect, GetColor(cell.Value.Intensity));
                    _pending.Add(new VisibleCell(cell, rect));
                }
            }

            // 当前位置、颜色和原始强度一起发布。
            graphic.CommitFrame();
            (_visible, _pending) = (_pending, _visible);
        }

        /// <summary>从最上层的可见单元获得真实强度。</summary>
        /// <param name="localPoint">指针相对于图层左下角的位置。</param>
        /// <param name="radius">共用交互接口的局部容差。</param>
        /// <param name="hit">当前单元的原始值和身份。</param>
        /// <returns>当前点位于实际着色的网格单元时返回 true。</returns>
        protected override bool TryHit(Vector2 localPoint, float radius, out ChartHit hit)
        {
            // 单元之间的间隔保留为不可拾取的真实空白。
            for (int index = _visible.Count - 1; index >= 0; index--)
            {
                // 重叠格子由最后绘制的记录决定详情。
                var cell = _visible[index];
                if (!cell.Rect.Contains(localPoint)) continue;
                var value = cell.Source.Value;
                hit = new ChartHit(Id, cell.Source.Index, new Vector2(value.Center.x, value.Intensity), 0f,
                    value.RecordId, value.Label);
                return true;
            }

            // 不属于任何可见单元时返回空结果。
            hit = default;
            return false;
        }

        /// <summary>对当前轴位置添加不会溢出的格子偏移。</summary>
        /// <param name="point">单元中心轴值。</param>
        /// <param name="offset">相对于中心的局部数据偏移。</param>
        /// <returns>两个范围端点均有限的实际结果。</returns>
        private static Vector2 FiniteOffset(Vector2 point, Vector2 offset)
        {
            // 先在双精度中相加，再限制在投影可处理的精度范围。
            return new Vector2((float)Math.Max(-float.MaxValue, Math.Min(float.MaxValue, (double)point.x + offset.x)),
                (float)Math.Max(-float.MaxValue, Math.Min(float.MaxValue, (double)point.y + offset.y)));
        }

        /// <summary>有效单元数值与源记录。</summary>
        private readonly struct Cell
        {
            /// <summary>当前原始记录位置。</summary>
            internal readonly int Index;

            /// <summary>可用的轴位置与颜色数据。</summary>
            internal readonly HeatmapValue Value;

            /// <summary>保留映射后的数据与原始位置。</summary>
            /// <param name="index">源记录位置。</param>
            /// <param name="value">热点的业务值。</param>
            internal Cell(int index, HeatmapValue value)
            {
                // 画面中的颜色仍可解释到原始记录。
                Index = index;
                Value = value;
            }
        }

        /// <summary>提交给 Canvas 的着色单元与来源。</summary>
        private readonly struct VisibleCell
        {
            /// <summary>当前单元的数据来源。</summary>
            internal readonly Cell Source;

            /// <summary>相对于图层左下角的矩形边界。</summary>
            internal readonly Rect Rect;

            /// <summary>将可拾取矩形和其业务记录绑定。</summary>
            /// <param name="source">对应的业务来源。</param>
            /// <param name="rect">当前实际着色矩形。</param>
            internal VisibleCell(Cell source, Rect rect)
            {
                // 命中计算与可见几何使用相同的边界。
                Source = source;
                Rect = rect;
            }
        }
    }
}

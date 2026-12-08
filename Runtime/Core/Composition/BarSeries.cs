using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace JH
{
    /// <summary>将业务记录转换为类目身份和柱形数值。</summary>
    /// <typeparam name="TPoint">系列保存的原始记录类型。</typeparam>
    public interface IBarPointMapper<TPoint> where TPoint : struct
    {
        /// <summary>为一条记录取得绘制柱形需要的字段。</summary>
        /// <param name="point">要转换的原始记录。</param>
        /// <param name="category">在类目轴上使用的业务标识。</param>
        /// <param name="value">需要展示的数值。</param>
        /// <returns>记录有效且可以参加布局时返回 true。</returns>
        bool TryMap(in TPoint point, out string category, out float value);
    }

    /// <summary>一个能与其他系列共用坐标轴和柱槽布局的柱状系列。</summary>
    /// <typeparam name="TPoint">柱形源记录的值类型。</typeparam>
    public sealed class BarSeries<TPoint> : PointSeries<TPoint>, IBarLayoutMember where TPoint : struct
    {
        /// <summary>当前柱形使用的系列布局。</summary>
        private readonly BarSeriesGroup _group;

        /// <summary>系列的业务数据转换规则。</summary>
        private readonly IBarPointMapper<TPoint> _mapper;

        /// <summary>命中后可选的业务记录标识。</summary>
        private readonly Func<TPoint, long> _identify;

        /// <summary>按类别身份索引的原始记录和值。</summary>
        private readonly Dictionary<string, BarValue> _values = new(StringComparer.Ordinal);

        /// <summary>当前布局为本系列分配的柱段。</summary>
        private readonly List<BarColumn> _columns = new();

        /// <summary>提交以后可用于拾取的柱形。</summary>
        private List<VisibleColumn> _visible = new();

        /// <summary>当前构建中的柱形拾取数据。</summary>
        private List<VisibleColumn> _pending = new();

        /// <summary>柱形区域的绘制颜色。</summary>
        private Color _color;

        /// <summary>当前系列的显示颜色。</summary>
        public Color Color
        {
            // 读取图例和绘制使用的颜色。
            get => _color;
            set
            {
                // 样式变化可复用已经映射的业务记录。
                _color = value;
                RequestRefresh();
            }
        }

        /// <summary>系列参加的横向或纵向柱槽布局。</summary>
        protected override IChartSeriesLayout Layout => _group;

        /// <summary>共用柱槽布局使用的组身份。</summary>
        BarSeriesGroup IBarLayoutMember.Group => _group;

        /// <summary>创建可以绑定到公共绘图区的柱形系列。</summary>
        /// <param name="id">图表内唯一的系列标识。</param>
        /// <param name="name">在图例中显示的文本。</param>
        /// <param name="group">使用的分组或堆叠布局。</param>
        /// <param name="mapper">类目标识与数值转换。</param>
        /// <param name="color">柱子的显示颜色。</param>
        /// <param name="identify">原始记录的可选稳定身份。</param>
        /// <param name="storage">由系列管理的原始数据存储。</param>
        public BarSeries(string id, string name, BarSeriesGroup group, IBarPointMapper<TPoint> mapper, Color color,
            Func<TPoint, long> identify = null, IList<TPoint> storage = null) : base(id, name, storage)
        {
            // 数据、轴与系列布局分别进行配置。
            _group = group ?? throw new ArgumentNullException(nameof(group));
            _mapper = mapper ?? throw new ArgumentNullException(nameof(mapper));
            _color = color;
            _identify = identify;
        }

        /// <summary>创建柱形使用的画布图层。</summary>
        /// <param name="layer">所属绘图区创建的图层对象。</param>
        /// <returns>支持分批提交的柱形图形。</returns>
        protected override MaskableGraphic CreateGraphic(GameObject layer)
        {
            // 复用其他图种使用的矩形和网格绘制路径。
            return layer.AddComponent<ChartGeometryGraphic>();
        }

        /// <summary>按业务类目建立本系列的数值索引。</summary>
        protected override void PrepareData()
        {
            // 原始记录保持不变，绘制同一类目时使用最后的有效值。
            _values.Clear();
            for (int index = 0; index < Data.Count; index++)
            {
                // 缺测或无效值不参与柱槽布局。
                var point = Data[index];
                if (_mapper.TryMap(in point, out var key, out float value) && key != null && float.IsFinite(value))
                    _values[key] = new BarValue(value, index, _identify?.Invoke(point));
            }
        }

        /// <summary>重置本轮的柱槽分配结果。</summary>
        void IBarLayoutMember.ClearLayout()
        {
            // 保留列表容量，复用之前分配的柱段缓冲。
            _columns.Clear();
        }

        /// <summary>按类目读取本系列的绘图数据。</summary>
        /// <param name="category">业务类目标识。</param>
        /// <param name="value">对应的原始记录来源与值。</param>
        /// <returns>本系列包含该类目时返回 true。</returns>
        bool IBarLayoutMember.TryGetBar(string category, out BarValue value)
        {
            // 布局层不依赖系列的原始数据类型。
            return _values.TryGetValue(category, out value);
        }

        /// <summary>保存当前共用布局计算出的柱段。</summary>
        /// <param name="column">包含轴值起止位置的柱段。</param>
        void IBarLayoutMember.AddColumn(BarColumn column)
        {
            // 保留顺序供绘制和命中查询共用。
            _columns.Add(column);
        }

        /// <summary>将有效柱段绘制到系列自己的图层。</summary>
        /// <param name="frame">图层可使用的坐标系。</param>
        protected override void Present(ChartFrame frame)
        {
            // 使用新画面的几何缓冲，绘制完成后发布实际命中区。
            var graphic = (ChartGeometryGraphic)Graphic;
            var geometry = graphic.BeginFrame();
            _pending.Clear();
            var axes = _group.Axes;
            if (frame.TryGetProjection(axes.Horizontal, axes.Vertical, out var projection))
            {
                // 对每个柱段使用所属轴范围进行矩形剪裁。
                foreach (var column in _columns)
                {
                    // 超出视窗或无面积的柱子没有可见几何。
                    if (!projection.TryProjectRect(column.Start, column.End, out var rect)) continue;
                    geometry.AddRect(rect, _color);
                    _pending.Add(new VisibleColumn(rect, column));
                }
            }

            // 保持显示画面与可命中数据一致。
            graphic.CommitFrame();
            (_visible, _pending) = (_pending, _visible);
        }

        /// <summary>返回指针实际落入的可见柱形。</summary>
        /// <param name="localPoint">图层左下角坐标系中的位置。</param>
        /// <param name="radius">允许命中的局部距离。</param>
        /// <param name="hit">当前柱子关联的原始记录。</param>
        /// <returns>存在可见柱形时返回 true。</returns>
        protected override bool TryHit(Vector2 localPoint, float radius, out ChartHit hit)
        {
            // 从最前端绘制的矩形开始查询，保证重叠时命中正确。
            for (int index = _visible.Count - 1; index >= 0; index--)
            {
                // 命中矩形时用原始幅值，而非百分比换算的显示范围。
                var bar = _visible[index];
                if (!bar.Rect.Contains(localPoint)) continue;
                var origin = bar.Column.Origin;
                hit = new ChartHit(Id, origin.Index, new Vector2(bar.Column.Category, origin.Value), 0f, origin.Id);
                return true;
            }

            // 画面中的空隙无需提供提示记录。
            hit = default;
            return false;
        }

        /// <summary>已经提交的矩形与其原始数据来源。</summary>
        private readonly struct VisibleColumn
        {
            /// <summary>当前屏幕上的实际可见柱形。</summary>
            internal readonly Rect Rect;

            /// <summary>该柱形使用的布局几何数据。</summary>
            internal readonly BarColumn Column;

            /// <summary>记录柱形的显示位置和来源。</summary>
            /// <param name="rect">裁剪后的显示矩形。</param>
            /// <param name="column">当前矩形的源数据。</param>
            internal VisibleColumn(Rect rect, BarColumn column)
            {
                // 同一画面中的数据与区域组成命中记录。
                Rect = rect;
                Column = column;
            }
        }
    }
}

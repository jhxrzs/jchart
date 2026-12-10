using System;
using System.Collections.Generic;
using UnityEngine;

namespace JH
{
    /// <summary>共享柱形业务映射、坐标轴绑定与柱槽分配的系列基类。</summary>
    /// <typeparam name="TPoint">柱形源记录的值类型。</typeparam>
    public abstract class BarLayoutSeries<TPoint> : PointSeries<TPoint>, IBarLayoutMember where TPoint : struct
    {
        /// <summary>当前柱形使用的系列布局。</summary>
        private readonly BarSeriesGroup _group;

        /// <summary>系列的业务数据转换规则。</summary>
        private readonly IBarPointMapper<TPoint> _mapper;

        /// <summary>命中后可选的业务记录标识。</summary>
        private readonly Func<TPoint, long> _identify;

        /// <summary>按类别身份索引的原始记录和值。</summary>
        private readonly Dictionary<string, BarValue> _values = new Dictionary<string, BarValue>(StringComparer.Ordinal);

        /// <summary>当前布局为本系列分配的柱段。</summary>
        private protected List<BarColumn> Columns { get; } = new List<BarColumn>();

        /// <summary>区分该系列的数值方向与类目方向。</summary>
        private protected BarSeriesGroup Group => _group;

        /// <summary>包含此系列在内的一组柱共享的实时布局设置。</summary>
        public BarSeriesGroup LayoutGroup => _group;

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
        /// <param name="identify">从原始数据点读取记录 ID 的可选回调。</param>
        /// <param name="storage">由系列管理的原始数据存储。</param>
        private protected BarLayoutSeries(string id, string name, BarSeriesGroup group, IBarPointMapper<TPoint> mapper, Color color,
            Func<TPoint, long> identify = null, IList<TPoint> storage = null) : base(id, name, storage)
        {
            // 数据、轴与系列布局分别进行配置。
            _group = group ?? throw new ArgumentNullException(nameof(group));
            _mapper = mapper ?? throw new ArgumentNullException(nameof(mapper));
            _color = color;
            _identify = identify;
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
                if (_mapper.TryMap(in point, out var key, out float value) && key != null && ChartRuntimeCompatibility.IsFinite(value))
                    _values[key] = new BarValue(value, index, _identify?.Invoke(point));
            }
        }

        /// <summary>重置本轮的柱槽分配结果。</summary>
        void IBarLayoutMember.ClearLayout()
        {
            // 保留列表容量，复用之前分配的柱段缓冲。
            Columns.Clear();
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
            Columns.Add(column);
        }
    }
}

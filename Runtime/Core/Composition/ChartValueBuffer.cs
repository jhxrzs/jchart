using System;
using System.Collections.Generic;

namespace JH
{
    /// <summary>准备有限的具名业务值，供二维和空间图共用来源规则。</summary>
    /// <typeparam name="TPoint">业务原始结构。</typeparam>
    internal sealed class ChartValueBuffer<TPoint> where TPoint : struct
    {
        /// <summary>实际的业务值转换规则。</summary>
        private readonly IValuePointMapper<TPoint> _mapper;

        /// <summary>在准备时是否只保留有正向面积的业务值。</summary>
        private readonly bool _positiveOnly;

        /// <summary>当前用于布局的已准备记录。</summary>
        private readonly List<ChartValuePoint> _values = new List<ChartValuePoint>();

        /// <summary>按写入顺序提供源数据解释。</summary>
        internal IReadOnlyList<ChartValuePoint> Values => _values;

        /// <summary>设置具名数值转换所需的规则。</summary>
        /// <param name="mapper">将原始业务值转换为显示数据的方法。</param>
        /// <param name="positiveOnly">是否仅准备正值。</param>
        internal ChartValueBuffer(IValuePointMapper<TPoint> mapper, bool positiveOnly = false)
        {
            // 可见值过滤不改变原始系列数据。
            _mapper = mapper ?? throw new ArgumentNullException(nameof(mapper));
            _positiveOnly = positiveOnly;
        }

        /// <summary>根据当前数据创建独立的布局记录和原始索引。</summary>
        /// <param name="source">实际的系列原始数据。</param>
        internal void Prepare(IReadOnlyList<TPoint> source)
        {
            // 静态外观变化和视口尺寸变化都能复用准备结果。
            _values.Clear();
            for (int index = 0; index < source.Count; index++)
            {
                // 不同图种保留相同的原始位置语义，可选择指定数值领域。
                var point = source[index];
                if (_mapper.TryMap(in point, out var mapped) && ChartRuntimeCompatibility.IsFinite(mapped.Value) &&
                    (!_positiveOnly || mapped.Value > 0f)) _values.Add(new ChartValuePoint(index, mapped));
            }
        }
    }
}

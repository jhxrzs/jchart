using System;
using System.Collections.Generic;

namespace JChart
{
    /// <summary>保存从原始记录读出的名称、数值和记录索引。</summary>
    /// <typeparam name="TPoint">业务原始结构。</typeparam>
    internal sealed class ChartValueBuffer<TPoint> where TPoint : struct
    {
        /// <summary>实际的业务值转换规则。</summary>
        private readonly IValuePointMapper<TPoint> _mapper;

        /// <summary>在准备时是否只保留有正向面积的业务值。</summary>
        private readonly bool _positiveOnly;

        /// <summary>当前可用于布局的数值记录。</summary>
        private readonly List<ChartValuePoint> _values = new List<ChartValuePoint>();

        /// <summary>按原始写入顺序排列的有效数值记录。</summary>
        internal IReadOnlyList<ChartValuePoint> Values => _values;

        /// <summary>创建读取数值记录的缓冲。</summary>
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
                // 过滤无法绘制的数值，并保留每条记录原来的索引。
                var point = source[index];
                if (_mapper.TryMap(in point, out var mapped) && ChartRuntimeCompatibility.IsFinite(mapped.Value) &&
                    (!_positiveOnly || mapped.Value > 0f)) _values.Add(new ChartValuePoint(index, mapped));
            }
        }
    }
}

using System.Collections.Generic;
using UnityEngine;

namespace JChart
{
    /// <summary>为空间饼图和棱锥保留相同的正值、比例及拾取语义。</summary>
    /// <typeparam name="TPoint">原始业务数值类型。</typeparam>
    public abstract class SpatialValueSeries<TPoint> : SpatialSeries<TPoint> where TPoint : struct
    {
        /// <summary>复用具名数值的有效性和原始索引转换。</summary>
        private readonly ChartValueBuffer<TPoint> _mapped;

        /// <summary>在原始顺序中参与形成空间图形的正值。</summary>
        protected IReadOnlyList<ChartValuePoint> Values => _mapped.Values;

        /// <summary>用于所有片段比例计算的双精度总量。</summary>
        protected double Total { get; private set; }

        /// <summary>构建支持正向份额或阶段体积分配的空间图。</summary>
        /// <param name="id">图表中的系列标识。</param>
        /// <param name="name">显示的系列名称。</param>
        /// <param name="mapper">从原始业务类型提取具名数值。</param>
        /// <param name="storage">可选原始数据存储。</param>
        protected SpatialValueSeries(string id, string name, IValuePointMapper<TPoint> mapper,
            IList<TPoint> storage = null) : base(id, name, storage)
        {
            // 只有明确正值形成有意义的可见份额。
            _mapped = new ChartValueBuffer<TPoint>(mapper, true);
        }

        /// <summary>保留原始顺序并求得所有有效值的总量。</summary>
        protected sealed override void PrepareData()
        {
            // 合计使用双精度，使多个较大有限值仍得到可解释比例。
            _mapped.Prepare(Data);
            Total = 0d;
            foreach (var point in Values) Total += point.Data.Value;
        }

        /// <summary>确定空间图中的类别或阶段基础颜色。</summary>
        /// <param name="point">正在使用的原始业务值与身份。</param>
        /// <returns>由业务字段或稳定顺序决定的颜色。</returns>
        protected static Color32 GetColor(ChartValuePoint point)
        {
            // 原始数值的颜色约定由二维和空间图共同使用。
            return ValueSeries<TPoint>.ResolveColor(point);
        }

        /// <summary>构造当前表面关联的比例、原始数值和业务身份。</summary>
        /// <param name="point">图形对应的业务记录。</param>
        /// <returns>与具体面片或切片一起提交的源记录。</returns>
        protected ChartHit Hit(ChartValuePoint point)
        {
            // 图形大小改变时仍可查询创建该区域的未归一化数值。
            return new ChartHit(Id, point.Index, new Vector2((float)(point.Data.Value / Total), point.Data.Value),
                0f, point.Data.RecordId, point.Data.Label);
        }
    }
}

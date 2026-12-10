using System;
using System.Collections.Generic;
using UnityEngine;

namespace JH
{
    /// <summary>保存只需名称和数值的系列起始记录。</summary>
    [Serializable]
    public abstract class ValueSeriesDefinition : ChartPointSeriesDefinition<ChartScalarRecord, ChartValue>,
        IValuePointMapper<ChartValue>
    {
        /// <summary>按实际输入次序保存的具名记录。</summary>
        [SerializeField] private List<ChartScalarRecord> records = new List<ChartScalarRecord>();

        /// <summary>由 Unity 持久化保存的记录集合。</summary>
        protected override List<ChartScalarRecord> SavedRecords => records;

        /// <summary>将具名数值转成可保存在图表配置内的记录。</summary>
        /// <param name="value">业务侧传入的具名数值。</param>
        /// <param name="fallbackId">原始记录缺少标识时的编号。</param>
        /// <returns>Inspector 可以编辑的数值记录。</returns>
        protected override ChartScalarRecord StoreRecord(in ChartValue value, long fallbackId)
        {
            // 识别具名量的独立数值和色彩。
            return new ChartScalarRecord(value, fallbackId);
        }

        /// <summary>读取具名数值用于绑定图元的稳定标识。</summary>
        /// <param name="record">保存于系列配置中的记录。</param>
        /// <returns>业务记录标识。</returns>
        protected override long ReadId(in ChartScalarRecord record)
        {
            // 记录顺序变化时继续沿用独立的标识。
            return record.Id;
        }

        /// <summary>将 Inspector 记录转换回标准具名数值。</summary>
        /// <param name="record">保存于系列配置中的记录。</param>
        /// <returns>系列实际收到的业务数据。</returns>
        protected override ChartValue ReadValue(in ChartScalarRecord record)
        {
            // 既有径向、仪表及三维系列共用该类型。
            return record.ToValue();
        }

        /// <summary>为现有系列提供标准具名数值。</summary>
        /// <param name="point">系列持有的原始数值。</param>
        /// <param name="result">供图表布局准备读取的数值。</param>
        /// <returns>已读取全部数据时返回 true。</returns>
        bool IValuePointMapper<ChartValue>.TryMap(in ChartValue point, out ChartValue result)
        {
            // 名称、数值、身份和颜色已经保存在输入类型中。
            result = point;
            return true;
        }
    }
}

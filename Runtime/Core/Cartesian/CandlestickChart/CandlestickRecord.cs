using System;
using UnityEngine;

namespace JH
{
    /// <summary>在图表编辑层级中保存的一条开收盘行情记录。</summary>
    [Serializable]
    public struct CandlestickRecord : IChartDefinitionRecord<CandlestickValue>
    {
        /// <summary>系列内用于保留业务关联的记录标识。</summary>
        [SerializeField] private long id;

        /// <summary>交易记录在横轴上的位置。</summary>
        [SerializeField] private float x;

        /// <summary>当前周期的开盘值。</summary>
        [SerializeField] private float open;

        /// <summary>当前周期的最高值。</summary>
        [SerializeField] private float high;

        /// <summary>当前周期的最低值。</summary>
        [SerializeField] private float low;

        /// <summary>当前周期的收盘值。</summary>
        [SerializeField] private float close;

        /// <summary>供提示框使用的名称。</summary>
        [SerializeField] private string label;

        /// <summary>系列内用于保留业务关联的记录标识。</summary>
        public long Id => id;

        /// <summary>从已有业务数据建立一条可在 Inspector 中编辑的记录。</summary>
        /// <param name="point">业务侧的原始记录。</param>
        /// <param name="fallbackId">原记录缺少稳定标识时使用的编号。</param>
        public CandlestickRecord(CandlestickValue point, long fallbackId)
        {
            // 保存已有的业务身份和图种处理所需的数据。
            id = point.RecordId ?? fallbackId;
            x = point.X;
            open = point.Open;
            high = point.High;
            low = point.Low;
            close = point.Close;
            label = point.Label;
        }

        /// <summary>创建交给图种处理的开收盘行情数据。</summary>
        /// <returns>可以传给现有系列的业务数据。</returns>
        public CandlestickValue ToValue()
        {
            // 映射回已有系列使用的原始数据类型。
            return new CandlestickValue(x, open, high, low, close, id, label);
        }
    }
}

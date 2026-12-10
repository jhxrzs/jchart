using System;
using System.Collections.Generic;
using UnityEngine;

namespace JH
{
    /// <summary>保存行情系列的起始数据、坐标和样式。</summary>
    [Serializable]
    public sealed class CandlestickSeriesDefinition : ChartPointSeriesDefinition<CandlestickRecord, CandlestickValue>,
        ICandlestickMapper<CandlestickValue>
    {
        /// <summary>Inspector 中按源顺序保存的业务记录。</summary>
        [SerializeField] private List<CandlestickRecord> records = new List<CandlestickRecord>();

        /// <summary>系列所绑定的横轴。</summary>
        public string HorizontalAxis = "x";

        /// <summary>系列所绑定的纵轴。</summary>
        public string VerticalAxis = "y";

        /// <summary>实体相对于交易间隔的宽度比例。</summary>
        public float WidthRatio = 0.66f;

        /// <summary>由 Unity 持久化的记录集合。</summary>
        protected override List<CandlestickRecord> SavedRecords => records;

        /// <summary>建立负责实际数据准备与绘制的泛型系列。</summary>
        /// <param name="context">当前图表允许使用的布局与坐标轴。</param>
        /// <returns>配置完成且等待写入数据的系列。</returns>
        protected override PointSeries<CandlestickValue> CreatePointSeries(ChartSeriesBuildContext context)
        {
            // 图种使用同一套运行时坐标映射和几何实现。
            var series = new CandlestickSeries<CandlestickValue>(Id, Label,
                context.BindAxes(HorizontalAxis, VerticalAxis), this) { WidthRatio = WidthRatio };
            return series;
        }

        /// <summary>将输入转成可在 Inspector 中调整的记录。</summary>
        /// <param name="value">原始业务数据。</param>
        /// <param name="fallbackId">原记录缺少标识时使用的编号。</param>
        /// <returns>当前数据的可序列化表示。</returns>
        protected override CandlestickRecord StoreRecord(in CandlestickValue value, long fallbackId)
        {
            // 保存此图种实际读取的字段。
            return new CandlestickRecord(value, fallbackId);
        }

        /// <summary>向现有图种提供已经具备布局字段的业务数据。</summary>
        /// <param name="point">系列中使用的业务记录。</param>
        /// <param name="result">用于实际图形布局的记录。</param>
        /// <returns>可以开始具体图种的数据检查时返回 true。</returns>
        bool ICandlestickMapper<CandlestickValue>.TryMap(in CandlestickValue point, out CandlestickValue result)
        {
            // 直接使用配置生成的有类型数据。
            result = point;
            return true;
        }
    }
}

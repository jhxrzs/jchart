using System;
using System.Collections.Generic;

namespace JH
{
    /// <summary>将 Inspector 中的类型化记录交给已有的泛型系列。</summary>
    /// <typeparam name="TRecord">可以由 Unity 持久化保存的记录。</typeparam>
    /// <typeparam name="TValue">系列实际持有和处理的业务数据。</typeparam>
    [Serializable]
    public abstract class ChartPointSeriesDefinition<TRecord, TValue> : ChartSeriesDefinition
        where TRecord : struct where TValue : struct
    {
        /// <summary>由具体图种序列化的记录列表。</summary>
        protected abstract List<TRecord> SavedRecords { get; }

        /// <summary>向系列配置写入一条业务记录。</summary>
        /// <param name="value">需要显示的实际业务数据。</param>
        public void AddPoint(TValue value)
        {
            // 起始记录在编译前保存到当前图种专用的序列化结构。
            var records = SavedRecords;
            records.Add(StoreRecord(in value, records.Count + 1));
        }

        /// <summary>按原始顺序添加一组起始记录。</summary>
        /// <param name="values">本次要添加到定义的数据。</param>
        public void AddPoints(IEnumerable<TValue> values)
        {
            // 使用共同的身份分配及持久化入口。
            if (values == null) throw new ArgumentNullException(nameof(values));
            foreach (var value in values) AddPoint(value);
        }

        /// <summary>为已有图种构建轴绑定、样式和独立的运行时数据。</summary>
        /// <param name="context">当前图表允许使用的坐标轴与共享布局。</param>
        /// <returns>准备好起始数据的系列。</returns>
        protected sealed override ChartSeries CreateSeries(ChartSeriesBuildContext context)
        {
            // 先建立配置了坐标系与样式的已有泛型系列。
            var series = CreatePointSeries(context);
            var ids = new HashSet<long>();
            foreach (var record in SavedRecords)
            {
                // 验证图元绑定使用的身份，并将 Inspector 数据转换为业务类型。
                long id = ReadId(in record);
                if (!ids.Add(id)) throw new InvalidOperationException($"系列 {Id} 的记录 {id} 重复。");
                series.AddPoint(ReadValue(in record));
            }
            return series;
        }

        /// <summary>创建符合当前图种坐标和样式约束的已有系列。</summary>
        /// <param name="context">图表可供绑定的轴与共享布局。</param>
        /// <returns>已经配置样式而尚未添加记录的系列。</returns>
        protected abstract PointSeries<TValue> CreatePointSeries(ChartSeriesBuildContext context);

        /// <summary>将业务数据转成可保存的记录。</summary>
        /// <param name="value">业务侧传来的原始数据。</param>
        /// <param name="fallbackId">业务数据缺少标识时使用的编号。</param>
        /// <returns>Inspector 可以独立编辑的记录。</returns>
        protected abstract TRecord StoreRecord(in TValue value, long fallbackId);

        /// <summary>读取此条记录用于图元绑定的稳定身份。</summary>
        /// <param name="record">保存在 Inspector 中的记录。</param>
        /// <returns>当前系列内的唯一编号。</returns>
        protected abstract long ReadId(in TRecord record);

        /// <summary>将可保存的数据转换成真实的绘图输入。</summary>
        /// <param name="record">保存在 Inspector 中的记录。</param>
        /// <returns>经过图种处理之前的原始业务数据。</returns>
        protected abstract TValue ReadValue(in TRecord record);
    }
}

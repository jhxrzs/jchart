using System;

namespace JChart
{
    /// <summary>一天的日期、色阶数值和可选记录 ID。</summary>
    public readonly struct CalendarHeatValue
    {
        /// <summary>忽略时分秒的业务日期。</summary>
        public DateTime Date { get; }

        /// <summary>用于色阶的当天强度。</summary>
        public float Intensity { get; }

        /// <summary>业务记录的可选标识。</summary>
        public long? RecordId { get; }

        /// <summary>创建一条日历热力记录。</summary>
        /// <param name="date">该条数据实际所属的日期。</param>
        /// <param name="intensity">当天的实际强度。</param>
        /// <param name="recordId">可选的源标识。</param>
        public CalendarHeatValue(DateTime date, float intensity, long? recordId = null)
        {
            // 日历按观察日期对齐，时区转换由业务侧完成。
            Date = date.Date;
            Intensity = intensity;
            RecordId = recordId;
        }
    }
}

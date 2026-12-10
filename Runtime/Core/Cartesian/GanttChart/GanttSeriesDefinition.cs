using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace JH
{
    /// <summary>保存甘特任务系列的起始数据、坐标和样式。</summary>
    [Serializable]
    public sealed class GanttSeriesDefinition : ChartPointSeriesDefinition<GanttTaskRecord, GanttInterval>,
        IGanttMapper<GanttInterval>
    {
        /// <summary>Inspector 中按源顺序保存的业务记录。</summary>
        [SerializeField] private List<GanttTaskRecord> records = new List<GanttTaskRecord>();

        /// <summary>按显示顺序排列的任务泳道。</summary>
        public ChartCategoryDefinition[] Lanes = new[] { new ChartCategoryDefinition("lane", "任务") };

        /// <summary>显示范围的开始时间，空值表示自动确定。</summary>
        public string WindowStart = null;

        /// <summary>显示范围的结束时间，空值表示自动确定。</summary>
        public string WindowEnd = null;

        /// <summary>由 Unity 持久化的记录集合。</summary>
        protected override List<GanttTaskRecord> SavedRecords => records;

        /// <summary>建立负责实际数据准备与绘制的泛型系列。</summary>
        /// <param name="context">当前图表允许使用的布局与坐标轴。</param>
        /// <returns>配置完成且等待写入数据的系列。</returns>
        protected override PointSeries<GanttInterval> CreatePointSeries(ChartSeriesBuildContext context)
        {
            // 图种使用同一套运行时坐标映射和几何实现。
            var lanes = new ChartCategory[Lanes.Length];
            for (int index = 0; index < lanes.Length; index++) lanes[index] = Lanes[index].CreateCategory();
            var series = new GanttSeries<GanttInterval>(Id, Label, lanes, this);

            // 起止时间独立设置，可根据任务内容自动确定。
            DateTime? start = string.IsNullOrWhiteSpace(WindowStart) ? (DateTime?)null :
                DateTime.Parse(WindowStart, CultureInfo.InvariantCulture);
            DateTime? end = string.IsNullOrWhiteSpace(WindowEnd) ? (DateTime?)null :
                DateTime.Parse(WindowEnd, CultureInfo.InvariantCulture);
            series.SetWindow(start, end);
            return series;
        }

        /// <summary>将输入转成可在 Inspector 中调整的记录。</summary>
        /// <param name="value">原始业务数据。</param>
        /// <param name="fallbackId">原记录缺少标识时使用的编号。</param>
        /// <returns>当前数据的可序列化表示。</returns>
        protected override GanttTaskRecord StoreRecord(in GanttInterval value, long fallbackId)
        {
            // 保存此图种实际读取的字段。
            return new GanttTaskRecord(value, fallbackId);
        }

        /// <summary>向现有图种提供已经具备布局字段的业务数据。</summary>
        /// <param name="point">系列中使用的业务记录。</param>
        /// <param name="result">用于实际图形布局的记录。</param>
        /// <returns>可以开始具体图种的数据检查时返回 true。</returns>
        bool IGanttMapper<GanttInterval>.TryMap(in GanttInterval point, out GanttInterval result)
        {
            // 直接使用配置生成的有类型数据。
            result = point;
            return true;
        }
    }
}

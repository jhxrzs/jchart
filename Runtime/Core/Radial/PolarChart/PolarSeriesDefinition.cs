using System;
using System.Collections.Generic;
using UnityEngine;

namespace JH
{
    /// <summary>保存极坐标观测的起始数据、坐标和样式。</summary>
    [Serializable]
    public sealed class PolarSeriesDefinition : ChartPointSeriesDefinition<PolarRecord, PolarValue>,
        IPolarMapper<PolarValue>
    {
        /// <summary>Inspector 中按源顺序保存的业务记录。</summary>
        [SerializeField] private List<PolarRecord> records = new List<PolarRecord>();

        /// <summary>是否使用指定的半径上限。</summary>
        public bool UseFixedMaximum = false;

        /// <summary>极坐标半径轴的显示上限。</summary>
        public float Maximum = 100f;

        /// <summary>系列的标记与线条颜色。</summary>
        public Color32 Color = new Color32(106, 220, 199, 255);

        /// <summary>是否连接连续记录。</summary>
        public bool ShowLine = true;

        /// <summary>是否显示独立观测记号。</summary>
        public bool ShowMarkers = true;

        /// <summary>是否显示极坐标网格。</summary>
        public bool ShowGrid = true;

        /// <summary>由 Unity 持久化的记录集合。</summary>
        protected override List<PolarRecord> SavedRecords => records;

        /// <summary>建立负责实际数据准备与绘制的泛型系列。</summary>
        /// <param name="context">当前图表允许使用的布局与坐标轴。</param>
        /// <returns>配置完成且等待写入数据的系列。</returns>
        protected override PointSeries<PolarValue> CreatePointSeries(ChartSeriesBuildContext context)
        {
            // 图种使用同一套运行时坐标映射和几何实现。
            var series = new PolarSeries<PolarValue>(Id, Label, this);
            if (UseFixedMaximum) series.FixedMaximum = Maximum;
            series.SetStyle(Color, ShowLine, ShowMarkers, ShowGrid);
            return series;
        }

        /// <summary>将输入转成可在 Inspector 中调整的记录。</summary>
        /// <param name="value">原始业务数据。</param>
        /// <param name="fallbackId">原记录缺少标识时使用的编号。</param>
        /// <returns>当前数据的可序列化表示。</returns>
        protected override PolarRecord StoreRecord(in PolarValue value, long fallbackId)
        {
            // 保存此图种实际读取的字段。
            return new PolarRecord(value, fallbackId);
        }

        /// <summary>读取用于保持外观对应的业务记录标识。</summary>
        /// <param name="record">Inspector 中保存的业务记录。</param>
        /// <returns>此系列内的稳定记录编号。</returns>
        protected override long ReadId(in PolarRecord record)
        {
            // 排序和视口变化沿用原有记录身份。
            return record.Id;
        }

        /// <summary>取得为实际图种准备的业务数据。</summary>
        /// <param name="record">已经持久化的记录。</param>
        /// <returns>类型与实际系列输入匹配的记录。</returns>
        protected override PolarValue ReadValue(in PolarRecord record)
        {
            // 用原始业务类型交给系列的通用入口。
            return record.ToValue();
        }

        /// <summary>向现有图种提供已经具备布局字段的业务数据。</summary>
        /// <param name="point">系列中使用的业务记录。</param>
        /// <param name="result">用于实际图形布局的记录。</param>
        /// <returns>可以开始具体图种的数据检查时返回 true。</returns>
        bool IPolarMapper<PolarValue>.TryMap(in PolarValue point, out PolarValue result)
        {
            // 直接使用配置生成的有类型数据。
            result = point;
            return true;
        }
    }
}

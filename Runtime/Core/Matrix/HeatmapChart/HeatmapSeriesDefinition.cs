using System;
using System.Collections.Generic;
using UnityEngine;

namespace JH
{
    /// <summary>保存二维热力图的起始数据、坐标和样式。</summary>
    [Serializable]
    public sealed class HeatmapSeriesDefinition : ChartPointSeriesDefinition<HeatmapRecord, HeatmapValue>,
        IHeatmapMapper<HeatmapValue>
    {
        /// <summary>Inspector 中按源顺序保存的业务记录。</summary>
        [SerializeField] private List<HeatmapRecord> records = new List<HeatmapRecord>();

        /// <summary>系列所绑定的横轴。</summary>
        public string HorizontalAxis = "x";

        /// <summary>系列所绑定的纵轴。</summary>
        public string VerticalAxis = "y";

        /// <summary>是否固定着色范围。</summary>
        public bool UseFixedIntensityRange = false;

        /// <summary>固定范围的最小和最大强度。</summary>
        public Vector2 IntensityRange = Vector2.up;

        /// <summary>由 Unity 持久化的记录集合。</summary>
        protected override List<HeatmapRecord> SavedRecords => records;

        /// <summary>建立负责实际数据准备与绘制的泛型系列。</summary>
        /// <param name="context">当前图表允许使用的布局与坐标轴。</param>
        /// <returns>配置完成且等待写入数据的系列。</returns>
        protected override PointSeries<HeatmapValue> CreatePointSeries(ChartSeriesBuildContext context)
        {
            // 图种使用同一套运行时坐标映射和几何实现。
            var series = new HeatmapSeries<HeatmapValue>(Id, Label, context.BindAxes(HorizontalAxis, VerticalAxis), this);
            if (UseFixedIntensityRange) series.FixedIntensityRange = IntensityRange;
            return series;
        }

        /// <summary>将输入转成可在 Inspector 中调整的记录。</summary>
        /// <param name="value">原始业务数据。</param>
        /// <param name="fallbackId">原记录缺少标识时使用的编号。</param>
        /// <returns>当前数据的可序列化表示。</returns>
        protected override HeatmapRecord StoreRecord(in HeatmapValue value, long fallbackId)
        {
            // 保存此图种实际读取的字段。
            return new HeatmapRecord(value, fallbackId);
        }

        /// <summary>读取用于保持外观对应的业务记录标识。</summary>
        /// <param name="record">Inspector 中保存的业务记录。</param>
        /// <returns>此系列内的稳定记录编号。</returns>
        protected override long ReadId(in HeatmapRecord record)
        {
            // 排序和视口变化沿用原有记录身份。
            return record.Id;
        }

        /// <summary>取得为实际图种准备的业务数据。</summary>
        /// <param name="record">已经持久化的记录。</param>
        /// <returns>类型与实际系列输入匹配的记录。</returns>
        protected override HeatmapValue ReadValue(in HeatmapRecord record)
        {
            // 用原始业务类型交给系列的通用入口。
            return record.ToValue();
        }

        /// <summary>向现有图种提供已经具备布局字段的业务数据。</summary>
        /// <param name="point">系列中使用的业务记录。</param>
        /// <param name="result">用于实际图形布局的记录。</param>
        /// <returns>可以开始具体图种的数据检查时返回 true。</returns>
        bool IHeatmapMapper<HeatmapValue>.TryMap(in HeatmapValue point, out HeatmapValue result)
        {
            // 直接使用配置生成的有类型数据。
            result = point;
            return true;
        }
    }
}

using System;
using System.Collections.Generic;
using UnityEngine;

namespace JH
{
    /// <summary>保存三维轨迹的起始数据、坐标和样式。</summary>
    [Serializable]
    public sealed class Line3DSeriesDefinition : ChartPointSeriesDefinition<ChartSpatialRecord, ChartPoint3D>,
        IChartPoint3DMapper<ChartPoint3D>
    {
        /// <summary>Inspector 中按源顺序保存的业务记录。</summary>
        [SerializeField] private List<ChartSpatialRecord> records = new List<ChartSpatialRecord>();

        /// <summary>三维图使用的初始观察方式。</summary>
        public ChartViewDefinition View = new ChartViewDefinition(-29f, -26f, true);

        /// <summary>是否采用下方设置的固定空间范围。</summary>
        public bool UseFixedRange = false;

        /// <summary>固定三维范围的下端点。</summary>
        public Vector3 RangeMinimum = Vector3.zero;

        /// <summary>固定三维范围的上端点。</summary>
        public Vector3 RangeMaximum = Vector3.one;

        /// <summary>横向空间轴的标题。</summary>
        public string XAxisLabel = "X";

        /// <summary>高度轴的标题。</summary>
        public string YAxisLabel = "Y";

        /// <summary>深度轴的标题。</summary>
        public string ZAxisLabel = "Z";

        /// <summary>空间轨迹的默认颜色。</summary>
        public Color32 Color = new Color32(96, 225, 203, 255);

        /// <summary>轨迹在绘图区的显示宽度。</summary>
        public float Width = 3.4f;

        /// <summary>是否绘制各条观测的位置。</summary>
        public bool ShowMarkers = true;

        /// <summary>由 Unity 持久化的记录集合。</summary>
        protected override List<ChartSpatialRecord> SavedRecords => records;

        /// <summary>建立负责实际数据准备与绘制的泛型系列。</summary>
        /// <param name="context">当前图表允许使用的布局与坐标轴。</param>
        /// <returns>配置完成且等待写入数据的系列。</returns>
        protected override PointSeries<ChartPoint3D> CreatePointSeries(ChartSeriesBuildContext context)
        {
            // 图种使用同一套运行时坐标映射和几何实现。
            var series = new Line3DSeries<ChartPoint3D>(Id, Label, this, Color) { View = View.CreateView() };
            // 轴标题和空间范围由当前定义提供给已有坐标系。
            series.SetAxisLabels(XAxisLabel, YAxisLabel, ZAxisLabel);
            if (UseFixedRange) series.FixedRange = new ChartRange3D(RangeMinimum, RangeMaximum);
            series.SetStyle(Color, Width, ShowMarkers);
            return series;
        }

        /// <summary>将输入转成可在 Inspector 中调整的记录。</summary>
        /// <param name="value">原始业务数据。</param>
        /// <param name="fallbackId">原记录缺少标识时使用的编号。</param>
        /// <returns>当前数据的可序列化表示。</returns>
        protected override ChartSpatialRecord StoreRecord(in ChartPoint3D value, long fallbackId)
        {
            // 保存此图种实际读取的字段。
            return new ChartSpatialRecord(value, fallbackId);
        }

        /// <summary>读取用于保持外观对应的业务记录标识。</summary>
        /// <param name="record">Inspector 中保存的业务记录。</param>
        /// <returns>此系列内的稳定记录编号。</returns>
        protected override long ReadId(in ChartSpatialRecord record)
        {
            // 排序和视口变化沿用原有记录身份。
            return record.Id;
        }

        /// <summary>取得为实际图种准备的业务数据。</summary>
        /// <param name="record">已经持久化的记录。</param>
        /// <returns>类型与实际系列输入匹配的记录。</returns>
        protected override ChartPoint3D ReadValue(in ChartSpatialRecord record)
        {
            // 用原始业务类型交给系列的通用入口。
            return record.ToValue();
        }

        /// <summary>向现有图种提供已经具备布局字段的业务数据。</summary>
        /// <param name="point">系列中使用的业务记录。</param>
        /// <param name="result">用于实际图形布局的记录。</param>
        /// <returns>可以开始具体图种的数据检查时返回 true。</returns>
        bool IChartPoint3DMapper<ChartPoint3D>.TryMap(in ChartPoint3D point, out ChartPoint3D result)
        {
            // 直接使用配置生成的有类型数据。
            result = point;
            return true;
        }
    }
}

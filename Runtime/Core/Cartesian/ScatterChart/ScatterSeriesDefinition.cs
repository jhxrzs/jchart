using System;
using System.Collections.Generic;
using UnityEngine;

namespace JH
{
    /// <summary>保存散点系列的起始数据、坐标和样式。</summary>
    [Serializable]
    public sealed class ScatterSeriesDefinition : ChartPointSeriesDefinition<ScatterRecord, ScatterValue>,
        IScatterPointMapper<ScatterValue>
    {
        /// <summary>Inspector 中按源顺序保存的业务记录。</summary>
        [SerializeField] private List<ScatterRecord> records = new List<ScatterRecord>();

        /// <summary>系列所绑定的横轴。</summary>
        public string HorizontalAxis = "x";

        /// <summary>系列所绑定的纵轴。</summary>
        public string VerticalAxis = "y";

        /// <summary>散点系列的默认着色。</summary>
        public Color32 Color = new Color32(100, 214, 206, 230);

        /// <summary>各点使用的标记形状。</summary>
        public ScatterMarker Marker = ScatterMarker.Circle;

        /// <summary>记录未给出半径时的标记大小。</summary>
        public float MarkerRadius = 6f;

        /// <summary>数据点扩散动画的周期。</summary>
        public float PulsePeriod = 0f;

        /// <summary>由 Unity 持久化的记录集合。</summary>
        protected override List<ScatterRecord> SavedRecords => records;

        /// <summary>建立负责实际数据准备与绘制的泛型系列。</summary>
        /// <param name="context">当前图表允许使用的布局与坐标轴。</param>
        /// <returns>配置完成且等待写入数据的系列。</returns>
        protected override PointSeries<ScatterValue> CreatePointSeries(ChartSeriesBuildContext context)
        {
            // 图种使用同一套运行时坐标映射和几何实现。
            var series = new ScatterSeries<ScatterValue>(Id, Label, context.BindAxes(HorizontalAxis, VerticalAxis),
                this, Color) { Marker = Marker, MarkerRadius = MarkerRadius, PulsePeriod = PulsePeriod };
            return series;
        }

        /// <summary>将输入转成可在 Inspector 中调整的记录。</summary>
        /// <param name="value">原始业务数据。</param>
        /// <param name="fallbackId">原记录缺少标识时使用的编号。</param>
        /// <returns>当前数据的可序列化表示。</returns>
        protected override ScatterRecord StoreRecord(in ScatterValue value, long fallbackId)
        {
            // 保存此图种实际读取的字段。
            return new ScatterRecord(value, fallbackId);
        }

        /// <summary>读取用于保持外观对应的业务记录标识。</summary>
        /// <param name="record">Inspector 中保存的业务记录。</param>
        /// <returns>此系列内的稳定记录编号。</returns>
        protected override long ReadId(in ScatterRecord record)
        {
            // 排序和视口变化沿用原有记录身份。
            return record.Id;
        }

        /// <summary>取得为实际图种准备的业务数据。</summary>
        /// <param name="record">已经持久化的记录。</param>
        /// <returns>类型与实际系列输入匹配的记录。</returns>
        protected override ScatterValue ReadValue(in ScatterRecord record)
        {
            // 用原始业务类型交给系列的通用入口。
            return record.ToValue();
        }

        /// <summary>向现有图种提供已经具备布局字段的业务数据。</summary>
        /// <param name="point">系列中使用的业务记录。</param>
        /// <param name="result">用于实际图形布局的记录。</param>
        /// <returns>可以开始具体图种的数据检查时返回 true。</returns>
        bool IScatterPointMapper<ScatterValue>.TryMap(in ScatterValue point, out ScatterValue result)
        {
            // 直接使用配置生成的有类型数据。
            result = point;
            return true;
        }
    }
}

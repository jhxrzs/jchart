using System;
using System.Collections.Generic;
using UnityEngine;

namespace JH
{
    /// <summary>保存雷达图的起始数据、坐标和样式。</summary>
    [Serializable]
    public sealed class RadarSeriesDefinition : ChartPointSeriesDefinition<ChartDimensionRecord, ChartDimensionValue>,
        IDimensionMapper<ChartDimensionValue>
    {
        /// <summary>Inspector 中按源顺序保存的业务记录。</summary>
        [SerializeField] private List<ChartDimensionRecord> records = new List<ChartDimensionRecord>();

        /// <summary>多维图所需的有序轴标签和范围。</summary>
        public ChartDimensionDefinition[] Dimensions = new[] { new ChartDimensionDefinition("X", Vector2.up),
            new ChartDimensionDefinition("Y", Vector2.up), new ChartDimensionDefinition("Z", Vector2.up) };

        /// <summary>同组记录之间的面积填充不透明度。</summary>
        public float FillOpacity = 0.19f;

        /// <summary>是否绘制各维坐标的网格。</summary>
        public bool ShowGrid = true;

        /// <summary>由 Unity 持久化的记录集合。</summary>
        protected override List<ChartDimensionRecord> SavedRecords => records;

        /// <summary>建立负责实际数据准备与绘制的泛型系列。</summary>
        /// <param name="context">当前图表允许使用的布局与坐标轴。</param>
        /// <returns>配置完成且等待写入数据的系列。</returns>
        protected override PointSeries<ChartDimensionValue> CreatePointSeries(ChartSeriesBuildContext context)
        {
            // 图种使用同一套运行时坐标映射和几何实现。
            var dimensions = Array.ConvertAll(Dimensions, dimension => dimension.CreateDimension());
            var series = new RadarSeries<ChartDimensionValue>(Id, Label, dimensions, this)
            {
                FillOpacity = FillOpacity,
                ShowGrid = ShowGrid
            };
            return series;
        }

        /// <summary>将输入转成可在 Inspector 中调整的记录。</summary>
        /// <param name="value">原始业务数据。</param>
        /// <param name="fallbackId">原记录缺少标识时使用的编号。</param>
        /// <returns>当前数据的可序列化表示。</returns>
        protected override ChartDimensionRecord StoreRecord(in ChartDimensionValue value, long fallbackId)
        {
            // 保存此图种实际读取的字段。
            return new ChartDimensionRecord(value, fallbackId);
        }

        /// <summary>向现有图种提供已经具备布局字段的业务数据。</summary>
        /// <param name="point">系列中使用的业务记录。</param>
        /// <param name="result">用于实际图形布局的记录。</param>
        /// <returns>可以开始具体图种的数据检查时返回 true。</returns>
        bool IDimensionMapper<ChartDimensionValue>.TryMap(in ChartDimensionValue point, out ChartDimensionValue result)
        {
            // 直接使用配置生成的有类型数据。
            result = point;
            return true;
        }
    }
}

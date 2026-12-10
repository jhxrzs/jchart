using System;
using System.Collections.Generic;
using UnityEngine;

namespace JH
{
    /// <summary>设置一组柱槽以及参加组内布局的一条数据系列。</summary>
    [Serializable]
    public abstract class BarLayoutSeriesDefinition : ChartSeriesDefinition, IBarPointMapper<ChartBarRecord>
    {
        /// <summary>柱形布局使用的横轴。</summary>
        [SerializeField] private string horizontalAxis = "x";

        /// <summary>柱形布局使用的纵轴。</summary>
        [SerializeField] private string verticalAxis = "y";

        /// <summary>共享柱槽和堆叠逻辑的组名。</summary>
        [SerializeField] private string groupId = "bars";

        /// <summary>在同一类目上对多个系列的排列方式。</summary>
        [SerializeField] private BarChartLayout layout;

        /// <summary>柱形沿垂直或水平方向延伸。</summary>
        [SerializeField] private BarChartOrientation orientation;

        /// <summary>整组柱形在一格类目内占据的宽度比例。</summary>
        [SerializeField, Range(0.01f, 1f)] private float widthRatio = 0.76f;

        /// <summary>这个系列的默认颜色。</summary>
        [SerializeField] private Color32 color = new Color32(109, 205, 238, 247);

        /// <summary>当前系列开始时使用的类目与数值。</summary>
        [SerializeField] private ChartBarRecord[] records = Array.Empty<ChartBarRecord>();

        /// <summary>配置一组柱形使用的轴、宽度和排列次序。</summary>
        /// <param name="horizontalAxis">柱形布局使用的横轴。</param>
        /// <param name="verticalAxis">柱形布局使用的纵轴。</param>
        /// <param name="groupId">共享布局的组名，空值表示本系列单独布局。</param>
        /// <param name="layout">多个系列在同一类目内的排列方式。</param>
        /// <param name="orientation">柱形沿哪个轴延伸。</param>
        /// <param name="widthRatio">每格类目分给柱组的总比例。</param>
        public void SetLayout(string horizontalAxis, string verticalAxis, string groupId = "bars",
            BarChartLayout layout = BarChartLayout.Grouped, BarChartOrientation orientation = BarChartOrientation.Vertical,
            float widthRatio = 0.76f)
        {
            // 在定义中保留所有影响共享柱槽的值。
            this.horizontalAxis = horizontalAxis;
            this.verticalAxis = verticalAxis;
            this.groupId = groupId;
            this.layout = layout;
            this.orientation = orientation;
            this.widthRatio = widthRatio;
        }

        /// <summary>设置系列的默认颜色与 Inspector 中的起始数据。</summary>
        /// <param name="color">系列内未覆盖材质和颜色时采用的颜色。</param>
        /// <param name="records">每个类目对应的数值。</param>
        public void SetRecords(Color32 color, ChartBarRecord[] records)
        {
            // 编译时将这些值导入每个系列自己管理的存储。
            this.color = color;
            this.records = records ?? Array.Empty<ChartBarRecord>();
        }

        /// <summary>建立一个使用图表共享柱槽的具体系列。</summary>
        /// <param name="context">当前图表的轴以及已经建立的柱形组。</param>
        /// <returns>可以立即安装到图表的柱形系列。</returns>
        protected override ChartSeries CreateSeries(ChartSeriesBuildContext context)
        {
            // 在绘图前核对此系列的记录身份和横纵轴配置。
            var axes = context.BindAxes(horizontalAxis, verticalAxis);
            string categoryAxis = orientation == BarChartOrientation.Horizontal ? axes.Vertical : axes.Horizontal;
            var ids = new HashSet<long>();
            foreach (var record in records)
            {
                // 单个记录的身份同时服务于拾取与外观覆盖。
                if (!ids.Add(record.Id))
                    throw new InvalidOperationException($"系列 {Id} 的柱形记录 {record.Id} 重复。");
                if (string.IsNullOrWhiteSpace(record.Category) || !context.HasCategory(categoryAxis, record.Category))
                    throw new InvalidOperationException($"系列 {Id} 的记录 {record.Id} 引用了轴 {categoryAxis} 中不存在的类目 {record.Category}。");
            }

            // 共享布局由同一份图表定义统一创建。
            var group = context.GetBarGroup(groupId, axes, layout, orientation, widthRatio);
            var series = CreateBarSeries(group, color);
            series.AddPoints(records);
            return series;
        }

        /// <summary>为普通柱或象形柱创建对应的泛型系列。</summary>
        /// <param name="group">这个系列使用的共享柱槽。</param>
        /// <param name="color">这个系列采用的默认颜色。</param>
        /// <returns>尚未写入数据的柱形系列。</returns>
        protected abstract PointSeries<ChartBarRecord> CreateBarSeries(BarSeriesGroup group, Color32 color);

        /// <summary>将 Inspector 记录读取成柱槽可使用的值。</summary>
        /// <param name="point">包含类目和数值的原始记录。</param>
        /// <param name="category">柱槽所在的类目。</param>
        /// <param name="value">原始记录中的柱值。</param>
        /// <returns>记录可以映射到柱槽时返回 true。</returns>
        bool IBarPointMapper<ChartBarRecord>.TryMap(in ChartBarRecord point, out string category, out float value)
        {
            // 柱形的排序和轴位置仍由实际共享布局决定。
            category = point.Category;
            value = point.Value;
            return true;
        }
    }
}

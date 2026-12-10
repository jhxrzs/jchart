using System;
using System.Collections.Generic;

namespace JH
{
    /// <summary>配置图表时提供可绑定的坐标轴和按组复用的柱槽布局。</summary>
    public sealed class ChartSeriesBuildContext
    {
        /// <summary>本次配置已经核对身份的坐标轴。</summary>
        private readonly Dictionary<string, ChartAxis> _axes;

        /// <summary>需要共享柱宽和堆叠布局的系列组。</summary>
        private readonly Dictionary<string, BarSeriesGroup> _barGroups =
            new Dictionary<string, BarSeriesGroup>(StringComparer.Ordinal);

        /// <summary>为一次配置提供允许使用的坐标轴。</summary>
        /// <param name="axes">从当前配置和图表已有成员中获得的轴。</param>
        internal ChartSeriesBuildContext(Dictionary<string, ChartAxis> axes)
        {
            // 上下文只在一个定义实例化期间存在。
            _axes = axes;
        }

        /// <summary>核对实际坐标轴并创建笛卡尔坐标的绑定。</summary>
        /// <param name="horizontal">横轴的稳定标识。</param>
        /// <param name="vertical">纵轴的稳定标识。</param>
        /// <returns>与已经存在的两根轴匹配的绑定。</returns>
        public ChartAxisBinding BindAxes(string horizontal, string vertical)
        {
            // 在修改绘图区前检查轴的方向及引用关系。
            if (horizontal == null || !_axes.TryGetValue(horizontal, out var x) || !x.IsHorizontal)
                throw new InvalidOperationException($"找不到横轴 {horizontal}。");
            if (vertical == null || !_axes.TryGetValue(vertical, out var y) || y.IsHorizontal)
                throw new InvalidOperationException($"找不到纵轴 {vertical}。");
            return new ChartAxisBinding(horizontal, vertical);
        }

        /// <summary>检查类目是否可以在指定坐标轴上按业务身份定位。</summary>
        /// <param name="axisId">已经绑定的类目轴。</param>
        /// <param name="categoryId">该轴中使用的类目。</param>
        /// <returns>此类目位于该轴时返回 true。</returns>
        internal bool HasCategory(string axisId, string categoryId)
        {
            // 使用现有轴索引，布局与编辑器校验对类目采用同一规则。
            return _axes.TryGetValue(axisId, out var axis) && axis.TryGetCategoryPosition(categoryId, out _);
        }

        /// <summary>查找或创建一组柱形共用的布局。</summary>
        /// <param name="id">为空时给当前系列创建独立的柱槽组。</param>
        /// <param name="axes">当前组共同使用的横纵轴。</param>
        /// <param name="mode">分组或堆叠方式。</param>
        /// <param name="orientation">柱子的延伸方向。</param>
        /// <param name="widthRatio">柱形占一个可用类目槽的宽度比例。</param>
        /// <returns>当前图表所属的柱形布局。</returns>
        public BarSeriesGroup GetBarGroup(string id, ChartAxisBinding axes, BarChartLayout mode,
            BarChartOrientation orientation, float widthRatio)
        {
            // 复用同名组之前检查坐标轴和所有柱形的公共布局参数。
            if (!string.IsNullOrEmpty(id) && _barGroups.TryGetValue(id, out var group))
            {
                // 有配置错误时保留当前图表并指出发生冲突的组。
                if (!group.Axes.Equals(axes) || group.Mode != mode || group.Orientation != orientation ||
                    !UnityEngine.Mathf.Approximately(group.WidthRatio, widthRatio))
                    throw new InvalidOperationException($"柱形布局组 {id} 的配置不一致。");
                return group;
            }

            // 无组名的系列拥有独立柱槽，有组名的系列参加该组的共同布局。
            var created = new BarSeriesGroup(axes, mode, orientation, widthRatio);
            if (!string.IsNullOrEmpty(id)) _barGroups.Add(id, created);
            return created;
        }
    }
}

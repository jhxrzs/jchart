using System.Collections.Generic;
using UnityEngine;

namespace JChart
{
    /// <summary>
    ///  一次刷新中各坐标轴的数值范围汇总。
    /// </summary>
    public readonly struct ChartRangeCollector
    {
        /// <summary>当前绘图区管理的轴。</summary>
        private readonly IReadOnlyDictionary<string, ChartAxis> _axes;

        /// <summary>用当前绘图区的轴建立范围收集器。</summary>
        /// <param name="axes">按标识查询的坐标轴。</param>
        internal ChartRangeCollector(IReadOnlyDictionary<string, ChartAxis> axes)
        {
            // 收集器的有效期限定在当前准备阶段。
            _axes = axes;
        }

        /// <summary>确认系列绑定的两根轴都已注册且方向正确。</summary>
        /// <param name="binding">系列的 Cartesian 轴绑定。</param>
        /// <returns>当前绘图区可以为此绑定解析范围时返回 true。</returns>
        public bool HasAxes(ChartAxisBinding binding)
        {
            // 只有能形成当前投影的系列才会贡献自己的范围。
            return _axes != null && binding.Horizontal != null && binding.Vertical != null &&
                _axes.TryGetValue(binding.Horizontal, out var horizontal) && horizontal.IsHorizontal &&
                _axes.TryGetValue(binding.Vertical, out var vertical) && !vertical.IsHorizontal;
        }

        /// <summary>向指定坐标轴贡献数据范围。</summary>
        /// <param name="axisId">系列绑定的轴标识。</param>
        /// <param name="range">两个轴值端点。</param>
        public void Include(string axisId, Vector2 range)
        {
            // 轴尚未添加时，其他已绑定系列仍正常准备范围。
            if (axisId != null && _axes != null && _axes.TryGetValue(axisId, out var axis)) axis.Include(range);
        }
    }
}

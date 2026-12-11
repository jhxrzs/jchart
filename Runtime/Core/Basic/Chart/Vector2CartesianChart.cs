using System.Collections.Generic;
using UnityEngine;

namespace JChart
{
    /// <summary>
    ///  为现有二维图表保留 Vector2 去重和处理器兼容行为。
    /// </summary>
    public abstract class Vector2CartesianChart : CartesianChart<Vector2>
    {
        /// <summary>
        ///  将相同 X 坐标的数据视为对同一位置的更新。
        /// </summary>
        protected override IEqualityComparer<Vector2> Comparer => Vector2ComparerByX.Comparer;

        /// <summary>
        ///  延迟内置排序的实际计算，同时保持外部处理器的同步调用。
        /// </summary>
        protected override void ProcessData()
        {
            // 依旧按既有优先级处理，便于自定义组件读取最新结果。
            foreach (var processor in Processors)
            {
                // 组件可能在缓存建立后被移除，已销毁的处理器不能参与刷新。
                if (processor is Object component && !component) continue;

                // 只延迟两个内置处理器，派生处理器保留自己的 Process 实现。
                var type = processor.GetType();
                if (type == typeof(SortByX) || type == typeof(SortByY))
                    ((BasicSort<Vector2>)processor).Invalidate();
                else
                    processor.Process();
            }
        }
    }
}

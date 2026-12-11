using System;

namespace JChart
{
    /// <summary>提供子组件查找失效通知的图表。</summary>
    internal interface IChartComponentChanges
    {
        /// <summary>图表清除子组件查找结果后触发。</summary>
        event Action ChildComponentsInvalidated;
    }
}

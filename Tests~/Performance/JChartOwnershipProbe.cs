using JChart;
using UnityEngine;

/// <summary>统计图表实际派发到一个组件的绘制次数。</summary>
public sealed class JChartOwnershipProbe : MonoBehaviour, IChartRender
{
    /// <summary>使用默认绘制优先级。</summary>
    public int Priority => 0;

    /// <summary>当前组件累计收到的绘制次数。</summary>
    public int RenderCount { get; private set; }

    /// <summary>记录一次所属图表的绘制。</summary>
    public void Render()
    {
        // 保留累计计数，便于区分连续两个刷新窗口。
        RenderCount++;
    }
}

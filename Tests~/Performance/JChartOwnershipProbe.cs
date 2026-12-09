using JH;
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

/// <summary>只使用旧接口的自定义图表。</summary>
internal sealed class JChartLegacyRootProbe : MonoBehaviour, IChartRoot
{
    /// <summary>通过旧图表接口收到的刷新次数。</summary>
    internal int RefreshCount { get; private set; }

    /// <summary>记录一次图表刷新请求。</summary>
    void IChartRoot.Refresh()
    {
        // 保留累计次数，以便验证旧接口的显式实现。
        RefreshCount++;
    }
}

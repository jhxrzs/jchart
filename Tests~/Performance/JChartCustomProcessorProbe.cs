using JChart;
using UnityEngine;

/// <summary>直接实现数据处理接口的自定义组件。</summary>
internal sealed class JChartCustomProcessorProbe : MonoBehaviour, IProcessor<Vector2>
{
    /// <summary>处理器的默认执行顺序。</summary>
    public int Priority => 0;

    /// <summary>此组件读取数据的折线图。</summary>
    public IChart<Vector2> Data => GetComponentInParent<Vector2LineChart>();

    /// <summary>图表调用处理器的次数。</summary>
    internal int ProcessCount { get; private set; }

    /// <summary>记录一次图表数据处理请求。</summary>
    public void Process()
    {
        // 保留调用次数，以便检查自定义处理器是否仍参与刷新。
        ProcessCount++;
    }
}

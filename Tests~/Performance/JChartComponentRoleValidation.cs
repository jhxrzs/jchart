using System;
using JH;
using UnityEngine;

/// <summary>验证图表主组件、子组件和处理器查询接口。</summary>
public sealed class JChartComponentRoleValidation : MonoBehaviour
{
    /// <summary>本轮是否有检查失败。</summary>
    private bool _failed;

    /// <summary>在组件接口验证模式启动检查。</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Launch()
    {
        // 普通示例启动时沿用自身的场景逻辑。
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-verify-jchart-component-roles") < 0) return;
        new GameObject("Chart component role validation").AddComponent<JChartComponentRoleValidation>();
    }

    /// <summary>检查嵌套图表中的组件归属和新旧处理器查询。</summary>
    private void Start()
    {
        // 把排序器和自定义处理器挂到内层图表所在的对象。
        var outer = new GameObject("Outer chart", typeof(RectTransform)).AddComponent<Vector2LineChart>();
        var innerObject = new GameObject("Inner chart", typeof(RectTransform));
        innerObject.transform.SetParent(outer.transform, false);
        var inner = innerObject.AddComponent<Vector2LineChart>();
        var sorter = innerObject.AddComponent<SortByX>();
        var customProcessor = innerObject.AddComponent<JChartLegacyProcessorProbe>();
        outer.RefreshComponents();
        inner.RefreshComponents();

        // 查找起点可以是图表本身，也可以是同一个 Unity 对象上的子组件。
        IChartRoot chart = inner;
        IChartChildComponent childComponent = sorter;
        Check(ReferenceEquals(chart.GetChart<Vector2>(), inner) &&
            ReferenceEquals(childComponent.GetChart<Vector2>(), inner) &&
            !(chart is IChartChildComponent) && !(childComponent is IChartRoot),
            "图表和子组件分别使用各自的接口，并找到同一张所属图表");

        // 渲染、布局和悬停组件也属于子组件这一支。
        Check(typeof(IChartChildComponent).IsAssignableFrom(typeof(Vector2LineRender)) &&
            typeof(IChartChildComponent).IsAssignableFrom(typeof(BoundaryHandler)) &&
            typeof(IChartChildComponent).IsAssignableFrom(typeof(EachVerticalDividingLine)) &&
            typeof(IChartChildComponent).IsAssignableFrom(typeof(PointInfoText)),
            "绘制、坐标范围、刻度和悬停都属于图表子组件");

        // 新旧接口都读取内层图表的处理器，外层图表保留自己的列表。
        IChartProcessorLookup<Vector2> lookup = inner;
        IDataProcessor<Vector2> legacyLookup = inner;
        Check(lookup.GetProcessor<SortByX>() == sorter &&
            legacyLookup.GetProcessor<SortByX>() == sorter &&
            ReferenceEquals(lookup.Processors, legacyLookup.Processors) &&
            outer.GetProcessor<SortByX>() == null,
            "新旧查询接口都能找到本图表的排序器");

        // 直接实现旧处理接口的自定义组件仍会随所属图表处理数据。
        Check(lookup.GetProcessor<JChartLegacyProcessorProbe>() == customProcessor && customProcessor.ProcessCount > 0,
            "直接实现 IProcessor 的自定义组件仍可被发现和执行");

        // 清理独立对象并返回验收状态。
        Destroy(outer.gameObject);
        Debug.Log($"JCHART COMPONENT ROLES DONE failed={_failed}");
        Application.Quit(_failed ? 1 : 0);
    }

    /// <summary>记录一次验证结果。</summary>
    /// <param name="condition">检查是否通过。</param>
    /// <param name="description">要记录的行为。</param>
    private void Check(bool condition, string description)
    {
        // 记录失败后仍继续检查其他接口。
        _failed |= !condition;
        if (condition) Debug.Log("JCHART COMPONENT ROLES PASS " + description);
        else Debug.LogError("JCHART COMPONENT ROLES FAIL " + description);
    }
}

/// <summary>直接实现原有处理接口的自定义组件。</summary>
internal sealed class JChartLegacyProcessorProbe : MonoBehaviour, IProcessor<Vector2>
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

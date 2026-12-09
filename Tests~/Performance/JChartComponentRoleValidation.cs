using System;
using System.Reflection;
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

    /// <summary>检查嵌套图表中的组件归属、处理器查询和悬停列表。</summary>
    private void Start()
    {
        // 把排序器和自定义处理器挂到内层图表所在的对象。
        var outer = new GameObject("Outer chart", typeof(RectTransform)).AddComponent<Vector2LineChart>();
        var innerObject = new GameObject("Inner chart", typeof(RectTransform));
        innerObject.transform.SetParent(outer.transform, false);
        var inner = innerObject.AddComponent<Vector2LineChart>();
        var sorter = innerObject.AddComponent<SortByX>();
        var customProcessor = innerObject.AddComponent<JChartCustomProcessorProbe>();
        outer.RefreshComponents();
        inner.RefreshComponents();

        // 查找起点可以是图表本身，也可以是同一个 Unity 对象上的子组件。
        IChart chart = inner;
        IChartChildComponent childComponent = sorter;
        Check(ReferenceEquals(chart.GetChart<Vector2>(), inner) &&
            ReferenceEquals(childComponent.GetChart<Vector2>(), inner) &&
            !(chart is IChartChildComponent) && !(childComponent is IChart),
            "图表和子组件分别使用各自的接口，并找到同一张所属图表");

        // 渲染、布局和悬停组件也属于子组件这一支。
        Check(typeof(IChartChildComponent).IsAssignableFrom(typeof(Vector2LineRender)) &&
            typeof(IChartChildComponent).IsAssignableFrom(typeof(BoundaryHandler)) &&
            typeof(IChartChildComponent).IsAssignableFrom(typeof(EachVerticalDividingLine)) &&
            typeof(IChartChildComponent).IsAssignableFrom(typeof(PointInfoText)),
            "绘制、坐标范围、刻度和悬停都属于图表子组件");

        // 两张图表分别提供自己的处理器列表和类型查询。
        IChartProcessorLookup<Vector2> innerLookup = inner;
        IChartProcessorLookup<Vector2> outerLookup = outer;
        Check(innerLookup.GetProcessor<SortByX>() == sorter &&
            Array.IndexOf(innerLookup.Processors, sorter) >= 0 &&
            outerLookup.GetProcessor<SortByX>() == null,
            "列表和类型查询都只返回所属图表的处理器");

        // 图表发现直接实现处理接口的自定义组件，并调用它处理数据。
        Check(innerLookup.GetProcessor<JChartCustomProcessorProbe>() == customProcessor && customProcessor.ProcessCount > 0,
            "自定义处理器可以被图表发现和执行");

        // 验证运行时变更能使悬停接收者列表失效。
        VerifyHoverListeners(inner);

        // 清理独立对象并返回验收状态。
        Destroy(outer.gameObject);
        Debug.Log($"JCHART COMPONENT ROLES DONE failed={_failed}");
        Application.Quit(_failed ? 1 : 0);
    }

    /// <summary>验证悬停组件复用列表，以及刷新后发现新接收者。</summary>
    /// <param name="chart">承载悬停组件的折线图。</param>
    private void VerifyHoverListeners(Vector2LineChart chart)
    {
        // 读取真实的悬停缓存，测试无需构造指针或绘图区。
        var lookup = typeof(LineChartMouseHover).GetMethod("GetHoverListeners", BindingFlags.Instance | BindingFlags.NonPublic);
        if (lookup == null)
        {
            Check(false, "悬停组件提供内部接收者查找方法");
            return;
        }

        // 先缓存一个非空列表，随后在同一对象上加组件，避免触发层级变更。
        var hover = chart.gameObject.AddComponent<LineChartMouseHover>();
        var initialListener = chart.gameObject.AddComponent<PointInfoText>();
        var arguments = new object[] { chart };
        var initial = (IMouseHoverSample[])lookup.Invoke(hover, arguments);
        var addedListener = chart.gameObject.AddComponent<PointInfoText>();
        var cached = (IMouseHoverSample[])lookup.Invoke(hover, arguments);
        Check(Array.IndexOf(initial, initialListener) >= 0 && ReferenceEquals(initial, cached) &&
            Array.IndexOf(cached, addedListener) < 0, "子组件查找结果有效时复用悬停列表");

        // 显式刷新后，悬停组件能重新发现运行时添加的接收者。
        chart.RefreshComponents();
        var refreshed = (IMouseHoverSample[])lookup.Invoke(hover, arguments);
        Check(Array.IndexOf(refreshed, initialListener) >= 0 && Array.IndexOf(refreshed, addedListener) >= 0,
            "组件查找失效后悬停能发现新接收者");

        // 禁用期间添加接收者，再启用时应重新发现列表。
        hover.enabled = false;
        var addedWhileDisabled = chart.gameObject.AddComponent<PointInfoText>();
        hover.enabled = true;
        var rebound = (IMouseHoverSample[])lookup.Invoke(hover, arguments);
        Check(Array.IndexOf(rebound, addedWhileDisabled) >= 0, "悬停组件重新启用时查找接收者");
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

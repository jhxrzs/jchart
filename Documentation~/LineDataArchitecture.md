# 折线图的数据准备与渲染

JChart 可以保存应用自己的值类型记录。同一套折线、渐变区域、坐标轴和悬停组件可以绘制内置的 `Vector2` 数据，也可以绘制经过映射的业务结构体。

## 架构图

```mermaid
flowchart TB
    A["调用方 · IChart&lt;TPoint&gt;"] --> B["FixedUniqueArray&lt;TPoint&gt;<br/>原始记录、身份更新、容量淘汰"]
    C["CartesianChart&lt;TPoint&gt;<br/>目标刷新率、主线程调度、取消"] --> D["LineDataPreparer&lt;TPoint&gt;<br/>绘制顺序、轴值映射、自动范围"]
    B --> D
    J["Vector2LineDataPreparer<br/>直接处理内置轴坐标"] --> E
    B --> J
    C --> J
    D --> E["LinePlot<br/>有序轴值、X/Y 自动范围"]
    E --> F["BoundaryHandler.Projection<br/>轴值 → UV 和局部位置"]
    E --> G["Vector2LineRender<br/>可选 LTTB、线宽、折线网格"]
    F --> G
    F --> H["坐标轴、分割线、刻度标签"]
    G --> I["LinAreaRender、鼠标悬停<br/>读取显示顶点和同一投影"]
```

数据频率由调用方决定。运行时，图表在 Unity 主线程的 `PreLateUpdate` 合并重绘请求，默认每秒最多提交 30 次。有新的数据或者布局变化时才安排提交。折线和坐标轴使用同一次准备得到的范围。渐变区域与悬停读取已绘制的折线顶点，悬停使用该次折线提交保存的投影。

## 类型与依赖关系

```mermaid
classDiagram
    class IChartRoot {
        <<interface>>
        Refresh()
    }
    class IChart {
        <<interface>>
    }
    class IChartBase {
        <<interface>>
    }
    class IChartChildComponent {
        <<interface>>
    }
    class IChartRender {
        <<interface>>
    }
    class IChartProcessorLookup~TPoint~ {
        <<interface>>
    }
    class IChart~TPoint~ {
        <<interface>>
        AddPoint(TPoint)
        AddPoints(TPoint[])
        Clear()
    }
    class CartesianChart~TPoint~
    class Vector2CartesianChart
    class Vector2LineChart
    class LineChart~TPoint~
    class LineDataPreparer~TPoint~
    class Vector2LineDataPreparer
    class IEqualityComparer~TPoint~ {
        <<interface>>
        Equals(TPoint, TPoint)
        GetHashCode(TPoint)
    }
    class IComparer~TPoint~ {
        <<interface>>
        Compare(TPoint, TPoint)
    }
    class ILinePointMapper~TPoint~ {
        <<interface>>
        TryMap(TPoint, Vector2)
    }
    class ILinePlotSource {
        <<interface>>
        Plot
    }
    class LinePlot
    class Vector2LineRender
    class BoundaryHandler
    IChartBase <|-- IChartRoot
    IChartBase <|-- IChartChildComponent
    IChartChildComponent <|-- IChartRender
    IChartChildComponent <|.. BoundaryHandler
    IChartRender <|.. Vector2LineRender
    IChartRoot <|-- IChart
    IChart <|-- IChart~TPoint~
    IChartProcessorLookup~TPoint~ <|-- IChart~TPoint~
    IChart~TPoint~ <|.. CartesianChart~TPoint~
    CartesianChart~TPoint~ <|-- Vector2CartesianChart
    CartesianChart~TPoint~ <|-- LineChart~TPoint~
    Vector2CartesianChart <|-- Vector2LineChart
    LineChart~TPoint~ ..|> ILinePlotSource
    Vector2LineChart ..|> ILinePlotSource
    CartesianChart~TPoint~ --> IEqualityComparer~TPoint~ : 存储继承的去重规则
    LineChart~TPoint~ --> LineDataPreparer~TPoint~
    Vector2LineChart --> Vector2LineDataPreparer
    LineDataPreparer~TPoint~ --> IComparer~TPoint~
    LineDataPreparer~TPoint~ --> ILinePointMapper~TPoint~
    ILinePlotSource --> LinePlot
    LineDataPreparer~TPoint~ --> LinePlot
    Vector2LineDataPreparer --> LinePlot
    Vector2LineRender ..> ILinePlotSource
    BoundaryHandler ..> ILinePlotSource
```

图中的 `CartesianChart<TPoint>` 经由 `FixedBasicChart<TPoint>` 和 `BasicChart<TPoint>` 实现输入和存储。每个子组件沿父级归属最近的一张图表。折线和坐标轴通过 `ILinePlotSource` 读取同一批折线坐标和范围。

`IChart` 表示一张图表，`IChart<TPoint>` 还提供指定点类型的数据操作。组件查找继续识别实现 `IChartRoot` 的旧图表。

`IChartChildComponent` 表示归属于一张图表的功能组件。它可以挂在图表所在的对象上，也可以挂在下级对象上。渲染、坐标范围、刻度、悬停和内置排序器都属于这一支。

`IChartProcessorLookup<TPoint>` 由图表提供，用来列出处理器或按类型查找处理器。实际处理数据的组件实现 `IProcessor<TPoint>`。原来的 `IDataProcessor<TPoint>` 查询接口仍可使用。

## 各层的职责

| 层 | 入口与产物 | 行为 |
| --- | --- | --- |
| 原始数据 | `IChart<TPoint>`、`FixedUniqueArray<TPoint>` | 保留原始字段。命中身份索引时在原槽替换；超容量时按写入顺序淘汰。 |
| 系列配置 | `LineChart<TPoint>` 的 `Comparer`、`PointOrder`、`PointMapper` | 具体图表定义记录身份、连线次序和轴值。内置 `Vector2LineChart` 继续使用 X 识别和排序。 |
| 准备 | `LineDataPreparer<TPoint>`、`Vector2LineDataPreparer` → `LinePlot` | 泛型入口按配置排序、映射和收集范围。默认入口直接扫描轴值，一次完成过滤、范围和有序检测。只有乱序才需要排序，两条路径都复用缓冲。 |
| 布局 | `BoundaryHandler.Projection` | 取同一轮的自动范围或用户设置的范围，结合绘图区和边距，将轴值转换成 UV 与局部位置。 |
| 绘制 | `Vector2LineRender`、`LinAreaRender` 和坐标轴组件 | 折线按配置降采样并生成网格；面积及悬停复用显示顶点。范围使用降采样前的点计算。 |
| 调度 | `CartesianChart<TPoint>` | 合并重绘请求，保持编辑模式同步预览，禁用时取消待执行的刷新，重新启用后从现有数据重绘。 |

`LinePlot` 的范围是值，其有序点列表引用准备层的复用缓冲。读取发生在图表本次刷新期间。折线组件会在提交给 Canvas 前生成自己的显示顶点；悬停也读取显示顶点。这样的所有权允许重用托管缓冲，并保证排队等待重绘时所见的折线与悬停匹配。

## 接入业务结构体

用具体的 Unity 组件派生 `LineChart<TPoint>`，其中 `TPoint` 是业务 `struct`。在原折线预制体的副本上，以该组件替代 `Vector2LineChart`，保留 `BoundaryHandler`、`Vector2LineRender`、面积、轴线和悬停组件。内置 `SortByX`、`SortByY` 可从这个自定义入口的副本移除，排序由 `PointOrder` 负责。在 Inspector 设置容量，然后通过类型化的 `AddPoint`、`AddPoints` 和 `Clear` 写入。

- `Comparer` 按稳定身份判断等价，并提供与等价关系匹配的哈希值。例如修正原读数时沿用记录 ID。
- `PointOrder` 按绘制顺序比较。例如时间优先，同一时刻按记录 ID 排。排序和映射组合后，绘制点的 X 需要保持非递减，现有悬停二分查找以此为依据。
- `PointMapper` 可以返回 `false` 来跳过不适合显示的记录。映射得出的非有限 X/Y 也会从绘制及自动范围排除。业务记录仍可从 `Data` 读取。
- 使用长整型绝对时间时，先以整数减去窗口起点，再转换为轴坐标。这样可以保留相邻采样之间的时间差。

可运行的测试实现见 [采样组件](../Tests~/Performance/JChartSensorLine.cs)。验证会保留同刻不同 ID 的记录，校验同 ID 修正、定长淘汰、原有线与面积网格、悬停插值，以及禁用、重新启用、清空重画和销毁。

## 柱状图的边界

现有柱状图与折线共享 `CartesianChart<TPoint>` 的调度。柱状图的数值输入继续使用 `Vector2BarChart`，已有的 `PreparePlot()` 负责类别对齐、组内分槽、正负堆叠和百分比换算。它产出的 `BarSegment` 适合作为以后泛型柱图准备层的绘制数据。类别身份和布局属于柱状图，折线的顺序与时间映射属于折线，两种图可共用存储、调度和绘图区投影。

## 验证入口

导入现有折线样例及 TMP 资源后，使用 [Windows 测试脚本](../Tests~/Performance/Invoke-JChartValidation.ps1) 验证对应 Git 提交。该脚本跑已有的样例、时序、网格、数据和轴线用例，同时在具有泛型折线入口的版本上运行自定义结构体验收。

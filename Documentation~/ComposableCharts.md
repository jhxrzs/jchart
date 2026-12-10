# 可组合图表

`PlotChart` 是由多个系列组成的图表，实现 `IChart`。它管理一个绘图区里的系列、坐标轴和刷新顺序。一张图表可以同时绑定业务类型不同的系列。已有预制体可以继续使用 `Vector2LineChart`、`LineChart<TPoint>` 和 `Vector2BarChart`。

## 一次刷新

```mermaid
flowchart TB
    A["类型化数据入口<br/>PointSeries&lt;TPoint&gt;"] --> B["独立系列<br/>ChartSeries"]
    B --> C["准备变更过的数据<br/>映射、排序、缺测与原始身份"]
    C --> D["收集可见范围<br/>ChartRangeCollector"]
    C --> E["共用系列布局<br/>IChartSeriesLayout"]
    E --> D
    D --> F["解析独立的轴范围<br/>ChartAxis"]
    F --> G["本轮绘图区<br/>ChartFrame"]
    C --> H["专用几何与实际命中结果"]
    G --> H
    H --> I["图元布局<br/>ChartElementPresenter"]
    I --> K["独立绘制对象<br/>Image、ChartElementGraphic 或 TextMeshProUGUI"]
    H --> J["系列和记录身份<br/>ChartHit"]
```

1. 写入时由系列选择存储。默认列表保留所有记录，带滚动更新语义的数据可使用原有定长存储。
2. `ChartRefreshScheduler` 在 Unity 主线程合并提交请求。目标频率默认 30 FPS，可独立于应用帧率设置。组合绘图区按创建顺序在刷新周期内轮转四个位置，把同一页面上的多图工作分散到不同的 Unity 帧。
3. 可见系列各自准备数据，改变样式或视窗时复用已有准备结果。柱形等跨系列布局此时合并对应类目并将最终堆叠端点贡献给轴。
4. 每根轴独立取固定范围、类目范围或可见系列的自动范围。系列使用自己绑定的轴进行投影。饼图、关系图等布局也可以直接从 `ChartFrame.PlotRect` 读取尺寸。
5. 每个系列拥有自己的 UI 图层。布局将每个可见图元放在对应的真实 Unity UI 对象上。图元由自身组件按投影顺序提交给 Canvas。交互读取已发布的几何和原始数据。

## 主要边界

运行时的底层接口和容器位于 `Runtime/Core/Basic`，绘图区和跨图种共用的能力位于 `Runtime/Core/Composition`。具体系列按图表族放在不同目录，例如 `Cartesian/LineChart`、`Radial/PieChart` 和 `Topology/SankeyChart`。各图种的源码入口见[图表覆盖清单](ChartCoverage.md)。

| 组件 | 负责的内容 |
| --- | --- |
| `PointSeries<TPoint>` | 独立原始数据及批量写入，接受调用方选择并交由系列管理的存储 |
| `ChartSeries` | 稳定系列标识、显隐、数据准备、所属图层和命中接口 |
| `IChartSeriesLayout` | 多个系列之间的组合布局。每种布局实例在一次提交里运行一次 |
| `ChartAxis` | 单根轴的范围、刻度、格式和类目顺序 |
| `ChartAxisBinding` | 一条系列连接的横轴、纵轴身份 |
| `ChartFrame` / `ChartProjection` | 当前绘图区与范围，局部坐标与裁剪。可以保留投影值用于当前显示帧的交互 |
| `ChartGeometryGraphic` | 系列或轴的绘图区。统一提交图元的布局并提供图层交互范围 |
| `ChartElementPresenter` | 按照稳定身份安排真实图元对象，在视口变化后更新位置和可见内容 |
| `ChartElementGraphic`、`Image`、`TextMeshProUGUI` | 各自直接绘制形状、矩形图像和文字 |
| `ChartHit` | 提交时的系列、源索引、稳定记录 ID、输入集合与可选原始 Z 值 |

## 图种如何共用基础能力

```mermaid
classDiagram
    PlotChart "1" --> "*" ChartSeries : 系列和图层归属
    PlotChart "1" --> "*" ChartAxis : 独立轴范围
    PlotChart --> ChartRefreshScheduler : 提交调度
    ChartSeries <|-- PointSeries
    ChartSeries --> ChartHit : 显示快照
    PointSeries <|-- LineSeries
    PointSeries <|-- ValueSeries
    PointSeries <|-- BarLayoutSeries
    PointSeries <|-- NetworkSeries
    PointSeries <|-- SpatialSeries
    BarLayoutSeries --> BarSeriesGroup : 共享柱槽
    BarLayoutSeries <|-- BarSeries
    BarLayoutSeries <|-- PictorialBarSeries
    NetworkSeries <|-- GraphSeries
    NetworkSeries <|-- SankeySeries
    SpatialSeries --> ChartSpatialGeometry : 投影与可见面
    SpatialSeries <|-- CartesianSeries3D
    SpatialSeries <|-- SpatialValueSeries
    ValueSeries ..> ChartValueBuffer : 具名有效值
    SpatialValueSeries ..> ChartValueBuffer : 具名正值
```

- **业务数据与映射**。系列保存调用方提供的原始类型。mapper 从原始记录中读取当前图形需要的尺寸、指标、类别或业务身份。排序、重复值与缺测由对应图形解释。例如，折线按配置保留缺测断点，柱槽和树节点按稳定业务键处理同位置的新记录。
- **布局与坐标**。二维笛卡尔图通过 `ChartAxisBinding` 引用具体轴。普通柱和象形柱共用 `BarSeriesGroup` 的类目槽位与堆叠范围。极坐标、日历和网络等系列使用各自的局部布局。
- **几何与渲染**。系列把每个可见图元写入几何缓冲。组合图和随包折线、柱状预制体共用 `ChartElementFrames` 和 `ChartElementPresenter`，同一个原生对象持续提交该图元。动画时钟单独推进有动画的系列。原始数据、轴配置、尺寸和所属关系改变时重新准备布局。
- **交互**。几何提交成功后同步发布可见拾取区。关系图和桑基图通过 `ChartHit.Source` 区分 `Data` 与 `Links` 的索引。空间折线和柱图通过 `DepthValue` 保留原始第三维。
- **空间图**。3D 柱和折线共享 `CartesianSeries3D` 的业务三轴，3D 饼和棱锥共享具名正值规则。四种图共享 `SpatialSeries` 的视角、投影、表面顺序和 Canvas 提交。每一空间系列在自己的图层内排序，适合画廊这类可旋转的封闭实体和路径。

## 组合样例

从 Unity Package Manager 导入 **CompositeChartSample**，打开场景并进入 Play Mode。该图共享星期横轴。温度系列使用左侧 °C 轴，计划运力和实际人数使用右侧人数轴。温度的缺测值形成断点。点击图例可独立显示或隐藏系列，悬停可以读取对应原始数据。样例使用项目的 TMP Essential Resources 和 Input System。

原始数据类型、类别映射、图例绑定及完整初始化代码见 [组合图表样例](../Samples~/CompositeChartSample/CompositeChartSample.cs)。

## 坐标与交互细节

- 类目排序可以改变，源记录继续通过类目 ID 归属。同列或同柱使用稳定的类目身份对齐。
- 折线映射拒收与非有限数据默认产生断点。密集数据使用连续区段内的峰谷选择，保留区段首尾和业务来源。设置 `MaxDisplayPoints = 0` 可提交全量折线。
- 固定轴范围参与实际几何裁剪。柱形不会把完全超出范围的矩形夹到边界，折线在裁剪后用可见线段做命中。
- `ChartHit.DataIndex` 对应提交画面时的源位置。输入会持续移动或覆盖时，为记录提供稳定 `RecordId`。
- 动态添加、移除系列或轴后，同一帧重新收集所有可见贡献。图例通过系列身份控制显隐。
- 定时提交、Canvas 对象以及系列配置均由 Unity 主线程管理。组合图的错峰调度在同一帧内读取一致且独立于 `timeScale` 的时间。Unity 2020.2 及更高版本使用双精度时钟，Unity 2019.4 使用该版本提供的单精度时钟。[Unity 2019.4 帧时钟](https://docs.unity3d.com/2019.4/Documentation/ScriptReference/Time-unscaledTime.html) · [Unity 2020.2 双精度时钟](https://docs.unity3d.com/2020.2/Documentation/ScriptReference/Time-unscaledTimeAsDouble.html)
- 关系系列的 `Clear()` 清空节点输入。关系数据有独立生命周期，可以通过 `SetLinks(Array.Empty<TLink>())` 一起清理。

## 回归验证

使用仓库的 [Windows 验证脚本](../Tests~/Performance/Invoke-JChartValidation.ps1)。已有预制体、泛型折线、坐标轴和网格基准仍在运行。额外测试覆盖嵌套组件归属、运行时重新绑定、不同业务类型、双轴、混合布局、缺测、原始身份、密集独立图元和无轴图形。

# JChart

**JChart 是支持 Unity 2019.4 及更高版本的 uGUI 图表包。** 预制体入口适合实时监测和仪表面板，`PlotChart` 可以在一个绘图区组合不同类型的业务系列。包内提供折线、柱、饼、散点、雷达、热力、K 线、层级、流量与三维图形等可运行样例。[全部图种及支持行为](Documentation~/ChartCoverage.md)

![JChart 在 Unity 6 Windows Player 中显示滚动曲线、渐变区域和悬停读数](Documentation~/Images/line-chart-sample.png)

上图来自随包附带的 `LineChartSample`。示例进入 Play Mode 时会预填 241 个点，覆盖 12 秒，随后每 0.05 秒追加一次采样。鼠标移到绘图区时，参考线、标记与读数随曲线位置变化。

[安装](#安装) · [快速上手](#快速上手) · [配置](#配置) · [数据 API](#数据-api) · [实现结构](#实现结构) · [常见问题](#常见问题)

## 功能

- **实时更新**。单点追加、批量追加、按 X 更新已有点，以及清空后重画。
- **固定容量**。容量满时淘汰最早插入的点，适合持续采样和滚动窗口。
- **可配置的坐标轴**。X、Y 轴可分别按数据范围缩放或使用固定范围。预制体内可调整分割线、刻度文字和绘图区边距。
- **曲线与渐变区域**。折线在数据点两侧生成描边，填充区域使用相同的采样点。线宽、颜色和材质可在预制体实例上调整。
- **悬停读数**。沿实际绘制的曲线按 X 插值，统一定位参考线、交点和数值标签。
- **按需降采样**。点数超过目标值时使用 LTTB（Largest Triangle Three Buckets）减少绘制点，保留首尾并优先保留反映形状的点。
- **可配置的刷新率**。默认每秒最多刷新约 30 次，图表在 Unity 主线程合并多笔输入，并复用折线和填充的动态网格。
- **类型化系列和坐标**。组合绘图区按稳定 ID 管理系列和坐标轴。系列可以直接读取业务结构，拾取会保留原始记录身份。
- **二维和三维画廊**。从左侧切换图种，悬停检查业务记录，拖动空间图可以旋转视角。

## 安装

### 环境与依赖

| 项目 | 版本或要求 |
| --- | --- |
| Unity | 最低支持 `2019.4`，运行时和四个随包示例使用 C# 7.3 兼容写法 |
| UPM 包名 | `com.jh.jchart` |
| Package Manager 显示名 | `JH_Chart` |
| UniTask | `2.5.10` |
| uGUI / TextMesh Pro | 包声明 `com.unity.ugui 1.0.0` 与 `com.unity.textmeshpro 2.1.6`。Unity 2019.4 使用独立 TMP 包，Unity 6 由新版 uGUI 提供 TMP |
| Input System | 包声明 `1.7.0`，由 Package Manager 根据编辑器及项目已有依赖解析。示例通过它驱动 uGUI 指针事件 |
| 验证范围 | 独立工程中的 Windows x64 Mono/D3D11 Player。见 [跨版本复现](#跨版本复现) |

包清单见 [package.json](package.json)。

### 将包加入 Unity 工程

1. 准备一个 Unity 2019.4 或更新版本的工程，并确认从 Unity 的启动环境可以找到 `git`。
2. 编辑项目的 `Packages/manifest.json`，将以下依赖合并至现有的 `dependencies` 对象。

   ```json
   {
     "dependencies": {
       "com.jh.jchart": "file:C:/Unity/Packages/jchart",
       "com.cysharp.unitask": "https://github.com/Cysharp/UniTask.git?path=src/UniTask/Assets/Plugins/UniTask#2.5.10"
     }
   }
   ```

   将 JChart 的 `file:` 路径替换成包含当前版本 `package.json` 的目录。通过 Git 安装时，可填写 `https://github.com/jhxrzs/jchart.git#master`。需要可复现的安装时，把 `master` 换成已发布的提交 SHA 或标签。

   UniTask 的 Git URL 位于项目的 `manifest.json`。其余依赖由包清单解析。已有 Input System、uGUI 或 TMP 版本要求的工程，保留与当前编辑器兼容的项目版本即可。[Unity 2019.4 Git 依赖](https://docs.unity3d.com/2019.4/Documentation/Manual/upm-git.html) · [Cysharp UniTask](https://github.com/Cysharp/UniTask)

3. 在 **Project Settings → Player → Other Settings** 中将 **Active Input Handling** 设为 **Input System Package (New)** 或 **Both**。Unity 提示重启时，完成重启。
4. 选择 **Window → TextMeshPro → Import TMP Essential Resources**，导入默认字体与 TMP 设置。[TextMesh Pro 安装说明](https://docs.unity.cn/Packages/com.unity.ugui@2.0/manual/TextMeshPro/index.html)

## 快速上手

### 运行随包示例

1. 打开 **Window → Package Manager**，在 **In Project** 中选择 **JH_Chart**。
2. 打开 **Samples**，导入 **LineChartSample**。
3. 打开 `Assets/Samples/JH_Chart/<包版本>/LineChartSample/LineChartSample.unity`，进入 Play Mode。
4. 移动鼠标查看交点和读数。示例控制器 `TestChart` 会持续写点。验证手动加点或清空行为时，可以先禁用该控制器。

示例源文件位于 [Samples~/LineChartSample](Samples~/LineChartSample)。

### 运行柱状图示例

在 Package Manager 的 **Samples** 中导入 **BarChartSample**，打开同名场景并运行。示例提供两组有正有负的数据，可以切换并列、堆叠、百分比和横向显示，也可以暂停更新。

将 [BarChart 预制体](Runtime/Core/Cartesian/BarChart/Prefabs/BarChart.prefab) 放进 Canvas 后，用 `(x, y)` 表示类别位置和幅值。主系列沿用 `AddPoint`、`AddPoints` 和 `Clear`。同一个 X 会更新原有主系列柱子，`Clear` 会清空所有系列。使用 `SetSeries` 从索引 1 开始设置附加系列。

```csharp
chart.SetCategoryLabels(new[] { "上午", "下午" });
chart.AddPoints(new[] { new Vector2(0, 12), new Vector2(1, -8) });
chart.SetSeries(1, "电池", Color.yellow, new[] { new Vector2(0, 5), new Vector2(1, -3) });
chart.Layout = BarChartLayout.Stacked;
```

所有支持的版本均可用 `SetCategoryLabels` 配置类别标签，柱图样例使用这个入口。Inspector 中直接序列化类别标签的字段从 Unity 2020.3 开启。

柱子从零基线起画，正负段在堆叠时分别累计。数值轴可固定范围。多个系列共享单图的数据容量，每个系列的有效容量可从 `MaxSize` 读取。

### 运行组合图和图表画廊

在 Package Manager 导入 `CompositeChartSample` 或 `ChartGallerySample`，打开同名场景并进入 Play Mode。组合图展示双纵轴、图例显隐、曲线缺测和业务来源。画廊提供 34 个独立页面，鼠标悬停查看当前记录，空间页用左键拖动旋转、右键切换投影。[组合样例](Samples~/CompositeChartSample) · [图表画廊](Samples~/ChartGallerySample)

### 在 Inspector 中直接搭图

通过 **GameObject → JH Chart → 可编辑图表** 创建图表，在 Hierarchy 的 **图表编辑** 下增删轴和系列并录入记录。矩形柱和热力格由各自的原生 `Image` 绘制，刻度和业务标签各有一个 `TextMeshProUGUI`，扇区、图符和曲线段各有一个支持 Unity UI 遮罩的 `ChartElementGraphic`。选中图元即可修改它身上的真实组件。保存后，Play 和 Player 中的独立对象会载入对应设置。

逐图元绘制覆盖所有图种、代码动态创建的图表和随包折线、柱状预制体。折线和柱状预制体的绘制组件下也可以展开 **图元**，直接调整某一段描边、某一块面积或某根柱。四套示例提供完整的编辑层级和初始数据。 [编辑器搭图和动态加载说明](Documentation~/ChartAuthoring.md)

### 将折线图加入自己的场景

1. 在场景中准备一个 uGUI `Canvas` 和一个 `EventSystem`。Canvas 上需要有 `GraphicRaycaster`，EventSystem 使用 `InputSystemUIInputModule` 接收鼠标事件。
2. 将包里的 [折线图预制体](Runtime/Core/Cartesian/LineChart/Prefabs/折线图.prefab) 拖到 Canvas 下。在场景实例上调整根节点的 `RectTransform` 锚点和大小，设置图表占据的区域。
3. 创建 `ChartFeed.cs`，将组件挂到场景物体上，再把预制体根节点上的 `Vector2LineChart` 绑定到 `chart` 字段。

```csharp
using JH;
using UnityEngine;

public sealed class ChartFeed : MonoBehaviour
{
    [SerializeField] private Vector2LineChart chart;

    private void Start()
    {
        chart.AddPoints(new[]
        {
            new Vector2(0f, 0.1f),
            new Vector2(1f, 0.8f),
            new Vector2(2f, -0.2f)
        });
    }

    public void AppendSample(float timeSeconds, float value)
    {
        chart.AddPoint(new Vector2(timeSeconds, value));
    }

    public void ReplaceSeries(Vector2[] points)
    {
        chart.Clear();
        chart.AddPoints(points);
    }
}
```

`X` 适合存相对时间或索引，`Y` 存采样值。对于 Unix 时间戳等绝对值，先减去基准时间再转为 `float`，可以保留小时间间隔的精度。异步 I/O 或传感器接收可以在后台运行，在调用图表 API 前将点或批次交给 Unity 主线程。

## 配置

建议在场景里的预制体实例上修改这些字段。

| 组件 | 字段 | 行为 |
| --- | --- | --- |
| `Vector2LineChart` | `maxSize` | 保留的原始点容量。示例设为 `241` |
| `Vector2LineChart` | `targetRenderFrameRate` | 图表的目标刷新率，默认 `30`。在 Inspector 的 **Target Render Frame Rate** 修改，运行时可设 `TargetRenderFrameRate` |
| `BoundaryHandler` | `customXRange` / `xCustomRange` | 启用后使用固定 X 范围。示例关闭，坐标随数据窗口滚动 |
| `BoundaryHandler` | `customYRange` / `yCustomRange` | 启用后使用固定 Y 范围。示例设为 `[-1.5, 1.5]` |
| `BoundaryHandler` | `left` / `right` / `top` / `bottom` | 绘图区四侧的内边距 |
| `Vector2LineRender` | `lineWidth` | 以局部 UI 单位设置描边宽度。默认预制体为 `3`，示例为 `4`。最终屏幕宽度随 Canvas 缩放变化 |
| `Vector2LineRender` | `isFullRendering` | 启用后绘制全部数据点 |
| `Vector2LineRender` | `targetVertexCount` | LTTB 的目标**数据点数**，默认为 `500`。最终网格顶点数由描边和填充几何决定 |
| `BasicDividingLineRender` | `splitCount` | 坐标轴的分割线数量。`0` 隐藏，`1` 显示轴最小值 |
| `BasicDividingLineRender` | `hideDividingLines` / `hideDividingLabels` | 分别设置要隐藏的分割线和标签索引 |
| 网格线、坐标轴和悬停竖线材质 | `Minimum Screen Width (px)` | 网格线默认至少 `1.5` 屏幕像素，轴线和悬停竖线至少 `2` 屏幕像素。设为 `0` 时采用原始线宽 |
| `LineChartMouseHover` | `sampleTolerance` | 曲线两端允许的悬停容差，以归一化 X 坐标计量 |

`Vector2LineRender` 提供折线的默认颜色和材质。对单条线段或面积设置效果时，在对应图元的 Graphic 上分配材质。节点由相邻数据点的横坐标标识，代码可通过 `FindElementGraphic(ChartCartesianElementKeys.Segment(x0, x1))` 找到当前节点。 [图表材质](Runtime/Core/Cartesian/LineChart/Materials)

### 边缘抗锯齿

JChart 的折线和组合图边缘着色器基于 Unity 的 `UI/Default`。材质沿用 uGUI 的纹理、颜色、模板遮罩和矩形软裁切。内置材质默认开启边缘抗锯齿。

运行时，`Screen Space - Overlay` 和未启用相机抗锯齿的 `Screen Space - Camera` 上，支持离屏解析的图表 Graphic 默认使用 4× MSAA。设备只支持 2× 时使用 2×。使用自定义轮廓的独立图元可执行各自的边缘抗锯齿，原生 `Image` 依照所属 Canvas 和项目材质绘制。遮罩、绘制顺序和颜色由各自的组件交给 uGUI。

当内置前向相机已经为其 Canvas 使用 MSAA 时，JChart 直接在相机目标绘制，并关闭相应材质的图表边缘覆盖。URP、自定义管线和 FXAA、SMAA 等后处理可以通过 `ChartCanvasAntialiasing.CameraAntialiasingOverride` 显式确认某个相机和 Canvas 已被算法覆盖。只有确定 UI 在对应处理前进入相机图像时才应返回 `true`。Overlay 不受相机设置影响。

自定义材质、场景编辑预览、World Space Canvas 和超出纹理预算的图元直接由自身的 CanvasRenderer 提交。静态图元复用解析纹理，数据、布局、材质或屏幕比例变化时更新。使用 JChart 网格材质的 Image 保留虚线和最小屏幕宽度，相机接管时关闭其边缘覆盖。

- 单个材质可在 Inspector 勾选 **Disable Edge Antialiasing**。复制内置材质后再修改，便于单独控制使用该副本的图层。
- 运行时用 `JH.ChartEdgeCoverage.Enabled = false;` 全局关闭，设回 `true` 后按各材质的设置绘制。
- 只需停用离屏目标时，设 `JH.ChartCanvasAntialiasing.OffscreenMultisamplingEnabled = false;`。保留直接绘制材质的边缘覆盖和相机自动旁路。

关闭图表抗锯齿后，Canvas 直接使用原网格。材质颜色、纹理缩放偏移和独立折线的 `_ChartEffectAmount` 都继续使用当前值。

持续写点时，图表在目标刷新时刻用最近的数据重绘。图表刷新依赖 Unity 的帧循环，每帧最多刷新一次，空闲时停止重建。该设置适用于当前图表实例，应用的目标帧率继续由 Unity 的全局设置控制。

曲线的描边以数据点坐标为中心向两侧展开。绘图区贴近遮罩边缘时，可以通过 `BoundaryHandler` 的 `top` 和 `bottom` 在矩形内部留空，默认预制体在上下各留一倍 `lineWidth`。如果加粗曲线，可同步增加边距。示例中的 `Signal panel outline` 用于绘制面板外框。

## 数据 API

主要入口为 `JH.Vector2LineChart`，继承 [IChart&lt;TPoint&gt;](Runtime/Core/Basic/Chart/IChart.cs) 所定义的操作。请从 Unity 主线程调用。

| API | 行为 |
| --- | --- |
| `AddPoint(Vector2 point)` | 写入一个点。已有相同 X 时，在原插入位置更新该点 |
| `AddPoints(Vector2[] points)` | 写完整个数组后统一通知处理器并请求刷新 |
| `AddPoints(IEnumerable<Vector2> points)` | 接收可枚举的点集合，写完整批后刷新 |
| `RemovePoint(Vector2 point)` | 按 X 匹配并删除指定点 |
| `RemovePoints(IEnumerable<Vector2> points)` | 读取输入集合后，按 X 批量删除 |
| `RemovePoints(Predicate<Vector2> predicate)` | 批量删除符合条件的全部数据点 |
| `Clear()` | 清空原始数据并请求刷新。点数少于两个时会清除曲线和渐变区域网格 |
| `Refresh()` | 通知处理器数据有变并请求刷新。切换轴范围等运行时设置后可以手动调用 |
| `Data` | 当前数据的只读视图，按保留的插入顺序索引。需要跨次修改保留数据时，可先复制 |
| `MaxSize` | 当前图表的容量，使用 Inspector 中的 `maxSize` 配置 |
| `TargetRenderFrameRate` | 读取或调整当前图表的目标刷新率，设置值最小为 `1` |

存储按插入顺序淘汰点，绘制时按 X 排序。因此可以加入乱序点，容量满时淘汰的仍是最早插入的点。运行时缩小容量会保留仍然放得下的最新点。

```csharp
using JH;

public static class ChartMaintenance
{
    public static void RemoveBefore(Vector2LineChart chart, float cutoff)
    {
        chart.RemovePoints(point => point.x < cutoff);
    }
}
```

## 实现结构

```mermaid
flowchart TD
    A["AddPoint / AddPoints / Clear"] --> B["FixedUniqueArray：容量与按 X 去重"]
    B --> R["合并刷新请求，默认 30 FPS"]
    R --> C["SortByX / SortByY：按需更新排序和范围"]
    C --> D["BoundaryHandler：轴范围、边距和坐标映射"]
    D --> E["Vector2LineRender：按需采样和描边"]
    D --> G["坐标轴：分割线和标签"]
    E --> F["LinAreaRender：渐变区域"]
    E --> H["LineChartMouseHover：曲线插值和读数"]
    E --> I["复用索引 Mesh"]
    F --> I
    I --> U["uGUI Canvas 提交"]
```

- 数据先写入固定容量的环形列表，哈希索引直接定位重复 X。内置处理器在读取时更新排序和范围，供同一批数据的多个读取者共用。自定义处理器仍在数据操作时按优先级同步运行。[数据容器](Runtime/Core/Basic/Data/FixedUniqueArray.cs) · [排序缓存](Runtime/Core/Basic/Data/Sorting/BasicSort.cs)
- UniTask 在 Unity 主线程的 `PreLateUpdate` 合并绘制请求。折线、渐变区域和悬停共用一次读取的布局与轴范围。连续调用 `Clear()` 和 `AddPoints()` 后，下一次绘制使用最后写入的数据。[图表调度](Runtime/Core/Basic/Chart/CartesianChart.cs) · [坐标映射](Runtime/Core/Cartesian/LineChart/Axes/BoundaryHandler.cs)
- 折线和填充各持有一个动态 Mesh，相邻线段共享边缘顶点，点数稳定时复用索引。运行时在 uGUI 的几何重建阶段提交。挂有 `Shadow`、`Outline` 等 `IMeshModifier` 的组件以及自定义渲染器子类继续使用 `VertexHelper`。[动态网格](Runtime/Core/Cartesian/LineChart/Rendering/ChartMesh.cs)
- 禁用图表会取消待处理的刷新，启用后按当前数据绘制。销毁渲染组件会释放它持有的 Mesh。要连同曲线、轴和悬停一起隐藏，可以停用挂有图表组件的 GameObject。

### 扩展悬停显示

实现 [IMouseHoverSample](Runtime/Core/Cartesian/LineChart/Interaction/IMouseHoverSample.cs)，将组件挂在图表子层级并绑定自己的文本节点。内置图表会发现该组件。回调收到的是**实际绘制曲线**的采样结果，开启降采样时按显示线段插值。

```csharp
using JH;
using TMPro;
using UnityEngine;

public sealed class HoverReadout : MonoBehaviour, IMouseHoverSample
{
    [SerializeField] private TMP_Text label;

    private void Awake()
    {
        OnHoverStateChanged(false);
    }

    public void OnHoverStateChanged(bool visible)
    {
        label.enabled = visible;
    }

    public void OnSample(LineVertexInfo sample)
    {
        label.text = $"X {sample.OriginPoint.x:0.00}  Y {sample.OriginPoint.y:0.00}";
    }
}
```

## 自定义折线数据结构

需要在图表中保留业务记录时，可以派生 `LineChart<TPoint>` 并使用自己的结构体。具体组件分别指定去重、绘制顺序和轴值映射，原有折线、渐变、坐标轴和悬停组件直接使用准备好的绘制数据。[架构与接入指南](Documentation~/LineDataArchitecture.md)

## 可组合图表

`PlotChart` 让不同数据类型的折线和柱形共享绘图区，并可给各系列选择不同的坐标轴。导入 `CompositeChartSample` 可以查看双纵轴、缺测断点、系列图例和业务记录拾取。导入 `ChartGallerySample` 可逐页查看已实现图种。[组合架构](Documentation~/ComposableCharts.md) · [图种覆盖清单](Documentation~/ChartCoverage.md)

## 性能与验证

- 已经形成一批的数据可直接交给 `AddPoints`，把处理器通知合并为一次。高频单点写入也会复用内置排序缓存，并合并绘制。
- 原始缓存容量和绘制点数是两个设置。通过 `maxSize` 控制持有的数据量，通过 `targetVertexCount` 控制降采样。LTTB 只影响用于画线的点，`Data` 仍保留窗口内的原始采样。
- 高密度全量绘制会增加每次刷新提交到 uGUI 的顶点数。下表同时列出全量与降采样工况。
- 内置动态网格使用 16 位索引，每个实际绘制的数据点占两个顶点，直接提交路径最多处理 32,767 个点。使用 `VertexHelper` 的兼容路径时，uGUI 要求单个网格少于 65,000 个顶点，阴影和描边也会占用顶点。搭配大容量历史窗口时，可开启降采样来控制实际绘制点数。

### 主线程基准

Windows Development Player，Unity `6000.4.5f1`，D3D11，`1280×720`，Intel Core i9-14900KF。每轮向相同的滚动窗口调用 30 次 `AddPoint`，预热 3 轮并采集 17 轮。CPU 时间包含写入、准备图表和让 Canvas 接收网格。

| 工作负载 | 基线 `f61ed37` CPU 中位数 | 优化后 CPU 中位数 | 加速倍数 |
| --- | ---: | ---: | ---: |
| 241 点，默认设置 | 2.515 ms | 0.369 ms | 6.8× |
| 10,000 点，默认降采样 | 237.573 ms | 1.094 ms | 217× |
| 10,000 点，绘制全量 | 265.141 ms | 6.439 ms | 41× |

默认降采样的万点窗口，第 95 百分位由 240.979 ms 降至 1.230 ms。

样例刷新使用实时钟。在应用约 120 FPS 的测试中，将目标从 30 调到 15，图表实测约为 30.2 和 15.4 次每秒。

### 20 图混合压力对照

Unity `6000.4.5f1` Windows D3D11 Player，1920×1080，应用目标 120 FPS。每个绘图区含一条保留 10,000 个原始点、采样为最多约 500 个显示点的折线，以及一个持续运动的水位图。前后版本各交错运行三轮，每个工况测量四秒。

| 工况 | 调整前 `8f3a246` | 错峰提交 `f320283` |
| --- | --- | --- |
| 只有水位动画，静态系列提交次数 | 2,401–2,405 | 0 |
| 只有水位动画，应用帧率 | 约 120 FPS | 约 120 FPS |
| 20 条折线同时写入，帧率中位数 | 114.03 FPS | 119.79 FPS |
| 20 条折线同时写入，各次帧时间 P95 的中位数 | 11.02 ms | 8.43 ms |

持续输入工况每图每秒 30 批、每批 30 点，三轮均验证了 20 份非空曲线和水位网格。120 FPS 是该次测试的应用上限，图表仍以各自的目标刷新率提交。

```powershell
pwsh -File './Tests~/Performance/Invoke-JChartValidation.ps1' `
  -ProjectPath 'D:/Unity/JChartValidation' `
  -UnityExe 'C:/Program Files/Unity/Hub/Editor/6000.4.5f1/Editor/Unity.exe' `
  -Revision f320283 -Baseline 8f3a246 -AnimationBenchmark
```

### 跨版本复现

[兼容性验证脚本](Tests~/Compatibility/Invoke-JChartCompatibility.ps1) 在指定的独立工程中解析包依赖和对应版本的 TMP 资源，导入四个场景，构建并运行 Windows x64 Mono/D3D11 Player。覆盖首屏、折线清空重画和悬停、柱图布局切换、复合图网格以及画廊的全部图种。

```powershell
pwsh -File './Tests~/Compatibility/Invoke-JChartCompatibility.ps1' `
  -UnityExe 'C:/Program Files/Unity/Hub/Editor/2019.4.41f2/Editor/Unity.exe' `
  -UnityVersion '2019.4.41f2' `
  -ProjectPath 'D:/Unity/JChart-2019-Compatibility'
```

已验证的编辑器包括 `2019.4.23f1c1`、`2019.4.41f2`、`2020.3.49f1`、`2021.3.15f1c1`、`2022.3.17f1c1`、`2022.3.62f3` 和 `6000.4.5f1`。

验证脚本使用 Windows 上的 PowerShell 7、Git 和 `tar`。日志保存在独立工程的 `JChartCompatibility` 目录。使用其他编辑器时，同时替换可执行文件、版本号和工程路径。

### 性能与完整回归

性能工具使用 Unity 6。按安装步骤在独立 Unity 工程导入 `LineChartSample` 和 TMP 资源，关闭该工程的 Unity Editor。在 Windows PowerShell 7 中用以下命令构建当前提交和基线。

```powershell
pwsh -File './Tests~/Performance/Invoke-JChartValidation.ps1' `
  -ProjectPath 'D:/Unity/JChartValidation' `
  -UnityExe 'C:/Program Files/Unity/Hub/Editor/6000.4.5f1/Editor/Unity.exe' `
  -Baseline f61ed37
```

脚本从引用导出临时 UPM 包，在其中安装计时探针。构建日志、结果和截图位于验证工程的 `JChartValidationRuns`。在两个版本的计时中，脚本会检查最新点确实写入当前画面。

独立 Unity `6000.4.5f1` 工程通过 Package Manager 导入示例并构建 Windows Player。两种测试分辨率均覆盖了以下行为。

- 首屏显示完整窗口，连续追加时保持 241 个点并滚动。
- 曲线获得指针事件，悬停交点和指针沿显示曲线对齐，移出后隐藏读数。
- `Clear` 清除线条与渐变区域网格，重新加入数据后恢复绘制。
- 自动轴范围下，值恒定的数据可画出居中的水平线。
- 禁用、重新启用或销毁图表时，待处理的刷新按组件状态处理。
- 运行中改变刷新率、调整容量、重配坐标轴分割数，以及一千次快速启停。缩放后等待重绘期间，悬停交点与当前显示的曲线对齐。
- 动态网格与 `VertexHelper` 路径的三角形、颜色和 UV 匹配，验证了阴影、Mask 和网格生命周期。
- 在不同缩放等级和像素位置下检查横向与纵向网格线的覆盖率，并检查曲线顶部边距、悬停竖线的首次显示及对齐。

## 常见问题

### 能看到坐标轴，为什么没有曲线

折线至少需要两个不同 X 的点。若同一个 X 被重复写入，现有值会更新。也可以检查 `lineWidth` 是否大于零，以及固定轴范围是否适合当前数据。

### 曲线被压扁或挤在边缘

检查 `BoundaryHandler` 的固定范围和实际数据范围。对于滚动信号，可让 X 轴跟随数据，并用与信号振幅相符的区间固定 Y 轴。若两轴都使用自动范围，极值变化会带动已显示点重新映射。

### 曲线正常显示，悬停没有反应

检查场景是否有 `EventSystem`、`InputSystemUIInputModule` 和 Canvas 上的 `GraphicRaycaster`。确认图表的悬停 Graphic 保留了 **Raycast Target**。覆盖绘图区的背景或装饰图片宜关闭 **Raycast Target**。

### 刻度文字或读数缺失

导入 **TMP Essential Resources**。若项目使用自定义字体，再检查分割线预制体和悬停读数绑定的 TMP 字体资源。

## 仓库结构

在 Unity 的 Project 面板展开 **Packages → JH_Chart → Runtime → Core**，可以先展开图表族，再找到具体图种。折线和柱图的预制体与源码都在各自的图种目录。完整索引见[图表覆盖清单](Documentation~/ChartCoverage.md)。

`Editor/` 为 Project 目录树里的图表族、图种和常用功能目录提供固定中文显示名。`Basic` 沿用原名，源码链接仍使用磁盘上的英文目录名。

```text
Runtime/
  Core/
    Basic/                         基础接口、刷新调度、数据容器和排序
    Composition/                   组合绘图区、坐标轴、布局、渲染和拾取
    Cartesian/                     折线、柱状、K 线、散点、甘特、象形柱和单轴图
    Radial/                        饼图、环图和极坐标图
    Matrix/                        普通热力图和日历热力图
    Multivariate/                  雷达图和平行坐标图
    Indicators/                    仪表盘、水位图和漏斗图
    Topology/                      关系图、桑基图和矩形树图
    Spatial/                       3D 柱、3D 折线、3D 饼和 3D 金字塔图
  com.jh.chart.runtime.asmdef      运行时程序集定义
Samples~/
  LineChartSample/                 实时滚动折线与渐变面积
  BarChartSample/                  并列、堆叠、百分比和横向柱状图
  CompositeChartSample/            类型化系列、双纵轴和图例
  ChartGallerySample/               可切换的 2D、拓扑和 3D 图种画廊
Documentation~/
  Images/                          README 中的实跑截图
Tests~/
  Compatibility/                   多版本导入、构建与样例验证
  Performance/                     Windows Player 基准与功能回归
package.json                      Unity Package Manager 包清单
```

## 许可证

本项目采用 [MIT 许可证](LICENSE)。

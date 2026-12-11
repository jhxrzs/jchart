# JChart 使用指南

[返回项目首页](../README.md)

## 接入折线图

先按项目首页完成安装，再将折线预制体放入 Canvas。[安装与最小示例](../README.md#快速上手)

升级已有工程时，将图表脚本的命名空间引用改为 `using JChart;`，带完整命名空间的类型引用也改用 `JChart`。如果项目已导入旧版示例，可以重新导入，或在自行修改过的示例脚本中更新引用。

`X` 适合存相对时间或索引，`Y` 存采样值。对于 Unix 时间戳等绝对值，先减去基准时间再转为 `float`，可以保留小时间间隔的精度。异步 I/O 或传感器接收可以在后台运行，在调用图表 API 前将点或批次交给 Unity 主线程。

## 接入柱状图

在 Package Manager 的 **Samples** 中导入 **BarChartSample**，打开同名场景并运行。示例提供两组有正有负的数据，可以切换并列、堆叠、百分比和横向显示，也可以暂停更新。

将 [BarChart 预制体](../Runtime/Core/Cartesian/BarChart/Prefabs/BarChart.prefab) 放进 Canvas 后，用 `(x, y)` 表示类别位置和幅值。主系列沿用 `AddPoint`、`AddPoints` 和 `Clear`。同一个 X 会更新原有主系列柱子，`Clear` 会清空所有系列。使用 `SetSeries` 从索引 1 开始设置附加系列。

```csharp
chart.SetCategoryLabels(new[] { "上午", "下午" });
chart.AddPoints(new[] { new Vector2(0, 12), new Vector2(1, -8) });
chart.SetSeries(1, "电池", Color.yellow, new[] { new Vector2(0, 5), new Vector2(1, -3) });
chart.Layout = BarChartLayout.Stacked;
```

所有支持的版本均可用 `SetCategoryLabels` 配置类别标签，柱图样例使用这个入口。Inspector 中直接序列化类别标签的字段从 Unity 2020.3 开启。

柱子从零基线起画，正负段在堆叠时分别累计。数值轴可固定范围。多个系列共享单图的网格预算，每个系列的有效容量可从 `MaxSize` 读取。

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

折线颜色来自 `Vector2LineRender` 的 Graphic 颜色，渐变和虚线样式可以从 [图表材质](../Runtime/Core/Cartesian/LineChart/Materials) 调整。要独立修改某个图表的材质，可以复制相应材质并分配给该实例。

持续写点时，图表在目标刷新时刻用最近的数据重绘。图表刷新依赖 Unity 的帧循环，每帧最多刷新一次，空闲时停止重建。该设置适用于当前图表实例，应用的目标帧率继续由 Unity 的全局设置控制。

曲线的描边以数据点坐标为中心向两侧展开。绘图区贴近遮罩边缘时，可以通过 `BoundaryHandler` 的 `top` 和 `bottom` 在矩形内部留空，默认预制体在上下各留一倍 `lineWidth`。如果加粗曲线，可同步增加边距。示例中的 `Signal panel outline` 用于绘制面板外框。

### 边缘抗锯齿

JChart 的折线和组合图边缘着色器基于 Unity 的 `UI/Default`。材质沿用 uGUI 的纹理、颜色、模板遮罩和矩形软裁切。内置材质默认开启边缘抗锯齿。

运行时，`Screen Space - Overlay` 和未使用相机抗锯齿的 `Screen Space - Camera` 默认在绘图图层使用 4× MSAA。设备只支持 2× 时按实际能力使用 2×。折线、柱形、扇区、多边形和投影到 UI 的 3D 图表都走相同路径。图层的网格批次在同一目标中绘制，解析结果在原 Graphic 位置合成，现有遮罩、绘制顺序和拾取入口仍由 uGUI 处理。

当内置前向相机已经为其 Canvas 使用 MSAA 时，JChart 直接在相机目标绘制，并关闭相应材质的图表边缘覆盖。URP、自定义管线和 FXAA、SMAA 等后处理可以通过 `ChartCanvasAntialiasing.CameraAntialiasingOverride` 显式确认某个相机和 Canvas 已被算法覆盖。只有确定 UI 在对应处理前进入相机图像时才应返回 `true`。Overlay 不受相机设置影响。

自定义渲染材质、场景编辑预览、World Space Canvas 或超出纹理预算的图层可以继续使用原绘制路径。静态图层复用解析纹理，数据、布局、材质或屏幕比例变化时更新。旧版 Image 网格线保留虚线和最小屏幕宽度，相机接管时关闭其解析覆盖。

- 单个材质可在 Inspector 勾选 **Disable Edge Antialiasing**。复制内置材质后再修改，便于单独控制使用该副本的图层。
- 运行时用 `JChart.ChartEdgeCoverage.Enabled = false;` 全局关闭，设回 `true` 后按各材质的设置绘制。
- 只需停用离屏目标时，设 `JChart.ChartCanvasAntialiasing.OffscreenMultisamplingEnabled = false;`。保留直接绘制材质的边缘覆盖和相机自动旁路。

关闭图表抗锯齿后，Canvas 直接使用原网格。材质颜色、纹理缩放偏移和独立折线的 `_ChartEffectAmount` 都继续使用当前值。

## 数据 API

主要入口为 `JChart.Vector2LineChart`，继承 [IChart&lt;TPoint&gt;](../Runtime/Core/Basic/Chart/IChart.cs) 所定义的操作。请从 Unity 主线程调用。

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
using JChart;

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

- 数据先写入固定容量的环形列表，哈希索引直接定位重复 X。内置处理器在读取时更新排序和范围，供同一批数据的多个读取者共用。自定义处理器仍在数据操作时按优先级同步运行。[数据容器](../Runtime/Core/Basic/Data/FixedUniqueArray.cs) · [排序缓存](../Runtime/Core/Basic/Data/Sorting/BasicSort.cs)
- UniTask 在 Unity 主线程的 `PreLateUpdate` 合并绘制请求。折线、渐变区域和悬停共用一次读取的布局与轴范围。连续调用 `Clear()` 和 `AddPoints()` 后，下一次绘制使用最后写入的数据。[图表调度](../Runtime/Core/Basic/Chart/ChartRefreshScheduler.cs) · [坐标映射](../Runtime/Core/Cartesian/LineChart/Axes/BoundaryHandler.cs)
- 折线和填充各持有一个动态 Mesh，相邻线段复用边缘顶点，尖角按需增加顶点并补面，填充网格在点数稳定时复用索引。运行时在 uGUI 的几何重建阶段提交。挂有 `Shadow`、`Outline` 等 `IMeshModifier` 的组件以及自定义渲染器子类继续使用 `VertexHelper`。[动态网格](../Runtime/Core/Cartesian/LineChart/Rendering/ChartMesh.cs)
- 禁用图表会取消待处理的刷新，启用后按当前数据绘制。销毁渲染组件会释放它持有的 Mesh。要连同曲线、轴和悬停一起隐藏，可以停用挂有图表组件的 GameObject。

### 扩展悬停显示

实现 [IMouseHoverSample](../Runtime/Core/Cartesian/LineChart/Interaction/IMouseHoverSample.cs)，将组件挂在图表子层级并绑定自己的文本节点。内置图表会发现该组件。回调收到的是**实际绘制曲线**的采样结果，开启降采样时按显示线段插值。

```csharp
using JChart;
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

需要在图表中保留业务记录时，可以派生 `LineChart<TPoint>` 并使用自己的结构体。具体组件分别指定去重、绘制顺序和轴值映射，原有折线、渐变、坐标轴和悬停组件直接使用准备好的绘制数据。[架构与接入指南](LineDataArchitecture.md)

## 可组合图表

`PlotChart` 让不同数据类型的折线和柱形共享绘图区，并可给各系列选择不同的坐标轴。导入 `CompositeChartSample` 可以查看双纵轴、缺测断点、系列图例和业务记录拾取。导入 `ChartGallerySample` 可逐页查看已实现图种。[组合架构](ComposableCharts.md) · [图种覆盖清单](ChartCoverage.md)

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

在 Unity 的 Project 面板展开 **Packages → JH_Chart → Runtime → Core**，可以先展开图表族，再找到具体图种。折线和柱图的预制体与源码都在各自的图种目录。完整索引见[图表覆盖清单](ChartCoverage.md)。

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

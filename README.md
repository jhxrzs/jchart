# JChart

**JChart 是面向 Unity 6 的 uGUI 实时折线图包。** 它把连续到达的 `(x, y)` 数据绘制成带渐变填充的滚动曲线，并提供坐标轴、悬停参考线、交点标记和读数。可以用它展示传感器信号、模拟数据或游戏内调试指标。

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
- **合并绘制请求**。运行时通过 UniTask 把等待中的渲染请求合并到 Unity 主线程，随后由 uGUI 提交网格。

## 安装

### 环境与依赖

| 项目 | 版本或要求 |
| --- | --- |
| Unity | 包声明从 `6000.0` 起。实际验证使用 Unity `6000.4.5f1` |
| UPM 包名 | `com.jh.jchart` |
| Package Manager 显示名 | `JH_Chart` |
| UniTask | `2.5.10` |
| uGUI / TextMesh Pro | `com.unity.ugui 2.0.0`。TextMesh Pro 随该包提供 |
| Input System | 包声明 `1.14.0`。复现工程直接指定 `1.19.0`，示例通过它驱动 uGUI 指针事件 |
| 验证平台 | Windows Player，`1280×720` 与 `1024×768` |

包清单见 [package.json](package.json)。

### 将包加入 Unity 工程

1. 将 JChart 仓库下载或检出到本机。准备一个 Unity 6 工程，并确认从 Unity 的启动环境可以找到 `git`。
2. 编辑项目的 `Packages/manifest.json`，将以下依赖合并至现有的 `dependencies` 对象。把 JChart 路径改为本机目录，目录根部应包含 `package.json`。

   ```json
   {
     "dependencies": {
       "com.jh.jchart": "file:C:/Unity/Packages/jchart",
       "com.cysharp.unitask": "https://github.com/Cysharp/UniTask.git?path=src/UniTask/Assets/Plugins/UniTask#2.5.10",
       "com.unity.inputsystem": "1.19.0"
     }
   }
   ```

   UniTask 的 Git URL 位于项目的 `manifest.json`。JChart 的 `package.json` 使用包版本声明依赖。已统一管理 Input System 的项目可以使用项目解析出的兼容版本。[Unity Git 依赖](https://docs.unity.com/en-us/engine/6000.0/manual/packages-list/upm-git) · [Cysharp UniTask](https://github.com/Cysharp/UniTask)

3. 在 **Project Settings → Player → Other Settings** 中将 **Active Input Handling** 设为 **Input System Package (New)** 或 **Both**。Unity 提示重启时，完成重启。
4. 选择 **Window → TextMeshPro → Import TMP Essential Resources**，导入默认字体与 TMP 设置。[TextMesh Pro 安装说明](https://docs.unity.cn/Packages/com.unity.ugui@2.0/manual/TextMeshPro/index.html)

## 快速上手

### 运行随包示例

1. 打开 **Window → Package Manager**，在 **In Project** 中选择 **JH_Chart**。
2. 打开 **Samples**，导入 **LineChartSample**。
3. 打开 `Assets/Samples/JH_Chart/1.0.0/LineChartSample/LineChartSample.unity`，进入 Play Mode。
4. 移动鼠标查看交点和读数。示例控制器 `TestChart` 会持续写点。验证手动加点或清空行为时，可以先禁用该控制器。

示例源文件位于 [Samples~/LineChartSample](Samples~/LineChartSample)。

### 将折线图加入自己的场景

1. 在场景中准备一个 uGUI `Canvas` 和一个 `EventSystem`。Canvas 上需要有 `GraphicRaycaster`，EventSystem 使用 `InputSystemUIInputModule` 接收鼠标事件。
2. 将包里的 [折线图预制体](Runtime/Core/LineChart/Prefabs/折线图.prefab) 拖到 Canvas 下。在场景实例上调整根节点的 `RectTransform` 锚点和大小，设置图表占据的区域。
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
| `BoundaryHandler` | `customXRange` / `xCustomRange` | 启用后使用固定 X 范围。示例关闭，坐标随数据窗口滚动 |
| `BoundaryHandler` | `customYRange` / `yCustomRange` | 启用后使用固定 Y 范围。示例设为 `[-1.5, 1.5]` |
| `BoundaryHandler` | `left` / `right` / `top` / `bottom` | 绘图区四侧的内边距 |
| `Vector2LineRender` | `lineWidth` | 描边宽度。最终屏幕宽度随 Canvas 缩放变化 |
| `Vector2LineRender` | `isFullRendering` | 启用后绘制全部数据点 |
| `Vector2LineRender` | `targetVertexCount` | LTTB 的目标**数据点数**，默认为 `500`。最终网格顶点数由描边和填充几何决定 |
| `BasicDividingLineRender` | `splitCount` | 坐标轴的分割线数量。设为 `0` 可关闭分割线。启用时请至少设为 `2` |
| `BasicDividingLineRender` | `hideDividingLines` / `hideDividingLabels` | 分别设置要隐藏的分割线和标签索引 |
| `LineChartMouseHover` | `sampleTolerance` | 曲线两端允许的悬停容差，以归一化 X 坐标计量 |

折线颜色来自 `Vector2LineRender` 的 Graphic 颜色，渐变和虚线样式可以从 [图表材质](Runtime/Core/LineChart/Materials) 调整。要独立修改某个图表的材质，可以复制相应材质并分配给该实例。

## 数据 API

主要入口为 `JH.Vector2LineChart`，继承 [IChart&lt;TPoint&gt;](Runtime/Core/Basic/Chart/IChart.cs) 所定义的操作。请从 Unity 主线程调用。

| API | 行为 |
| --- | --- |
| `AddPoint(Vector2 point)` | 写入一个点。已有相同 X 时，在原插入位置更新该点 |
| `AddPoints(Vector2[] points)` | 写完整个数组后执行一次数据处理和刷新请求 |
| `AddPoints(IEnumerable<Vector2> points)` | 接收可枚举的点集合，写完整批后刷新 |
| `RemovePoint(Vector2 point)` | 按 X 匹配并删除指定点 |
| `RemovePoints(IEnumerable<Vector2> points)` | 按 X 删除输入集合中的点。使用与图表数据分离的集合 |
| `Clear()` | 清空原始数据并请求刷新。点数少于两个时会清除曲线和渐变区域网格 |
| `Refresh()` | 重新运行数据处理器并请求刷新。切换轴范围等运行时设置后可以手动调用 |
| `Data` | 当前数据的只读视图，按保留的插入顺序索引。需要跨次修改保留数据时，可先复制 |
| `MaxSize` | 当前图表的容量，使用 Inspector 中的 `maxSize` 配置 |

存储按插入顺序淘汰点，绘制时按 X 排序。因此可以加入乱序点，容量满时淘汰的仍是最早插入的点。当前版本的 `RemovePoints(Predicate<Vector2>)` 在枚举中删除，连续匹配时可能跳过元素。按条件删除时，先建立快照，再调用集合重载。

```csharp
using System.Linq;
using JH;

public static class ChartMaintenance
{
    public static void RemoveBefore(Vector2LineChart chart, float cutoff)
    {
        var pointsToRemove = chart.Data.Where(point => point.x < cutoff).ToArray();
        chart.RemovePoints(pointsToRemove);
    }
}
```

## 实现结构

```mermaid
flowchart TD
    A["AddPoint / AddPoints / Clear"] --> B["FixedUniqueArray：容量与按 X 去重"]
    B --> C["SortByX / SortByY：排序和数据范围"]
    C --> D["BoundaryHandler：轴范围、边距和坐标映射"]
    D --> E["Vector2LineRender：按需采样和描边"]
    D --> G["坐标轴：分割线和标签"]
    E --> F["LinAreaRender：渐变区域"]
    E --> H["LineChartMouseHover：曲线插值和读数"]
    E --> I["uGUI Canvas 网格"]
    F --> I
```

- **数据容器独立维护容量和唯一性。** [FixedUniqueArray](Runtime/Core/Basic/Chart/FixedCount/FixedUniqueArray.cs) 保留插入顺序，[BasicChart](Runtime/Core/Basic/Chart/BasicChart.cs) 执行数据操作、安排处理器，并按优先级刷新渲染器。
- **同一份坐标映射服务于绘制与交互。** [BoundaryHandler](Runtime/Core/LineChart/Vector2Data/ChartRender/BoundaryHandler.cs) 负责数据范围、归一化坐标和局部坐标转换。绘制模块沿曲线生成网格，悬停模块用指针事件定位并在已绘制的点之间插值。
- **数据处理和网格提交有各自的时序。** 数据写入、排序及范围计算在调用时完成。运行时 [Vector2LineChart](Runtime/Core/LineChart/Vector2Data/ChartData/Vector2LineChart.cs) 通过 UniTask 在 `PreLateUpdate` 合并待处理的渲染请求，再由 uGUI 构建并提交网格。若在同一轮更新连续调用 `Clear()` 和 `AddPoints()`，提交的画面使用最终数据。
- **组件生命周期参与刷新。** 图表禁用时会取消待处理刷新，重新启用后按当前数据更新。要连同曲线、轴和悬停一起隐藏，可以停用图表根 GameObject。

### 扩展悬停显示

实现 [IMouseHoverSample](Runtime/Core/LineChart/Vector2Data/MouseHover/IMouseHoverSample.cs)，将组件挂在图表子层级并绑定自己的文本节点。内置图表会发现该组件。回调收到的是**实际绘制曲线**的采样结果，开启降采样时按显示线段插值。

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

## 性能与验证

- 写入一批数据时优先使用 `AddPoints`。连续调用 `AddPoint` 会逐次处理数据，即使这些请求最终只提交了一轮网格。
- 原始缓存容量和绘制点数是两个设置。通过 `maxSize` 控制持有的数据量，通过 `targetVertexCount` 控制降采样。LTTB 只影响用于画线的点，`Data` 仍保留窗口内的原始采样。
- 示例是单序列曲线，使用固定时间间隔生成数据。运行时刷新频率随数据调用和 Unity PlayerLoop 调度变化。

独立 Unity `6000.4.5f1` 工程通过 Package Manager 导入示例并构建 Windows Player。两种测试分辨率均覆盖了以下行为。

- 首屏显示完整窗口，连续追加时保持 241 个点并滚动。
- 曲线获得指针事件，悬停交点和指针沿显示曲线对齐，移出后隐藏读数。
- `Clear` 清除线条与渐变区域网格，重新加入数据后恢复绘制。
- 自动轴范围下，值恒定的数据可画出居中的水平线。
- 禁用、重新启用或销毁图表时，待处理的刷新按组件状态处理。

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

```text
Runtime/
  Core/Basic/                      图表接口、容量容器、数据处理器与渲染基类
  Core/LineChart/                  折线图、坐标轴、悬停、材质、着色器和预制体
  com.jh.chart.runtime.asmdef      运行时程序集定义
Samples~/
  LineChartSample/                 示例场景与信号生成脚本
Documentation~/
  Images/                          README 中的实跑截图
package.json                      Unity Package Manager 包清单
```

## 许可证

本项目采用 [MIT 许可证](LICENSE)。

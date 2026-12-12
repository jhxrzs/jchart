# JChart

JChart 用 Unity uGUI 绘制实时图表。数据可以持续写入，每张图按自己的刷新频率更新。

**Unity 2019.4+** · **UPM 包** · **MIT 许可**

[安装](#安装) · [运行示例](#运行示例) · [快速上手](#快速上手) · [文档](#文档)

![JChart 示例动图。上排为滚动更新的实时曲线和进度环，下排为带成交量的 K 线、桑基图和 3D 柱图](Documentation~/Images/chart-gallery.gif)

实时曲线来自 `LineChartSample`，其余四张图选自 `ChartGallerySample` 的 34 个示例。

## 功能

JChart 使用 C# 编写。可以把折线或柱状图预制体直接放进 Canvas，也可以通过 `PlotChart` 将不同数据系列组合在同一个绘图区。

- **实时数据**。支持单点和批量写入，按 X 更新点或移除数据。固定容量折线会按插入顺序淘汰最早的数据点，清空后可继续绘制。
- **数据写入与绘制分离**。绘制频率默认 30 Hz，每张图可单独设置。折线支持 LTTB 降采样，组合图会复用未变化的图层，并错开多图的网格提交时机。[实测工况与结果](Documentation~/Verification.md)
- **组合与交互**。在同一个绘图区混合折线、柱形等系列，可为不同系列指定轴，并通过图例显隐、悬停查看原始记录。
- **34 个画廊页面**。覆盖折线、柱图、饼图、散点、雷达、热力图、K 线、象形柱、桑基图和 3D 投影等。[图表覆盖清单](Documentation~/ChartCoverage.md)

## 安装

需要 Unity **2019.4 或更新版本**和 Git，确保从 Unity 启动的进程可以找到 `git`。UPM 包名是 `com.jh.jchart`，在 Package Manager 中显示为 **JH_Chart**。

将下面两个条目合并到 Unity 项目 `Packages/manifest.json` 的 `dependencies` 中。保留项目已有的其他依赖。

```json
{
  "dependencies": {
    "com.jh.jchart": "https://github.com/jhxrzs/jchart.git#master",
    "com.cysharp.unitask": "https://github.com/Cysharp/UniTask.git?path=src/UniTask/Assets/Plugins/UniTask#2.5.10"
  }
}
```

需要固定 JChart 的安装版本时，可以将 `#master` 换成完整的提交 SHA。使用本地检出时，将 JChart 的 URL 换成指向包含 `package.json` 的目录，例如 `file:C:/Unity/Packages/jchart`。UniTask 仍由项目清单提供，其余依赖由 [JChart 包清单](package.json) 声明。[Unity Git 依赖说明](https://docs.unity3d.com/2019.4/Documentation/Manual/upm-git.html)

运行示例前，在 **Project Settings → Player → Other Settings** 将 **Active Input Handling** 设为 **Input System Package (New)** 或 **Both**。按 Unity 提示重启后，通过 **Window → TextMeshPro → Import TMP Essential Resources** 导入 TMP 基础资源。Unity 2019.4 使用独立 TMP 包，Unity 6 的新版 uGUI 已包含 TMP。[TextMesh Pro 安装说明](https://docs.unity3d.com/Packages/com.unity.ugui@2.0/manual/TextMeshPro/index.html)

## 运行示例

打开 **Window → Package Manager**，在 **In Project** 中选择 **JH_Chart**。在 **Samples** 导入所需示例，打开 `Assets/Samples/JH_Chart/<包版本>/<示例名>/<示例名>.unity` 并进入 Play Mode。

| 示例 | 可以体验的内容 |
| --- | --- |
| [LineChartSample](Samples~/LineChartSample) | 12 秒滚动窗口、持续写点、渐变区域和悬停读数 |
| [BarChartSample](Samples~/BarChartSample) | 正负数据的并列、堆叠、百分比和横向柱图，可暂停更新 |
| [CompositeChartSample](Samples~/CompositeChartSample) | 折线与柱形共用绘图区，双纵轴、图例显隐、缺测断点和记录拾取 |
| [ChartGallerySample](Samples~/ChartGallerySample) | 从左侧切换 34 个页面，悬停查看记录。空间图支持左键拖动旋转和右键切换投影 |

![JChart 折线图示例，显示滚动曲线、渐变区域和悬停读数](Documentation~/Images/line-chart-sample.png)

上图来自随包提供的 `LineChartSample`。它持续追加采样点，显示最近 12 秒的滚动曲线，鼠标悬停时显示交点和读数。

## 快速上手

1. 将 [折线图预制体](Runtime/Core/Cartesian/LineChart/Prefabs/折线图.prefab) 拖到 Canvas 下，调整根节点的 `RectTransform`。
2. 将下面的组件保存为 `ChartFeed.cs` 并挂到场景对象上，把折线图根节点的 `Vector2LineChart` 拖到 `chart` 字段。
3. 进入 Play Mode。场景需要 Canvas 上的 `GraphicRaycaster` 和带 `InputSystemUIInputModule` 的 `EventSystem` 才能接收悬停事件。

```csharp
using JChart;
using UnityEngine;

/// <summary>在场景启动时写入一组折线采样。</summary>
public sealed class ChartFeed : MonoBehaviour
{
    /// <summary>接收采样的折线图。</summary>
    [SerializeField] private Vector2LineChart chart;

    /// <summary>批量写入首屏采样。</summary>
    private void Start()
    {
        // 用 X 表示相对时间，用 Y 表示采样值。
        chart.AddPoints(new[]
        {
            new Vector2(0f, 0.1f),
            new Vector2(1f, 0.8f),
            new Vector2(2f, -0.2f)
        });
    }
}
```

持续采样时调用 `chart.AddPoint(new Vector2(time, value))`。写入相同的 X 会更新对应点，`chart.Clear()` 可清空数据。图表 API 在 Unity 主线程调用。柱图预制体沿用同一套写入入口，组合图使用 `PlotChart` 添加类型化系列。[数据 API 与柱图代码](Documentation~/Usage.md)

## 文档

- [使用指南](Documentation~/Usage.md) · 数据 API、预制体配置、抗锯齿、悬停扩展、常见问题与源码目录。
- [组合图表](Documentation~/ComposableCharts.md) · 系列、坐标轴、布局、绘制、拾取和扩展入口。
- [自定义折线数据](Documentation~/LineDataArchitecture.md) · 如何将自己的 C# 结构体接入折线图。
- [性能与验证](Documentation~/Verification.md) · 基准工况、测量结果、兼容性和复现脚本。Windows x64 D3D11 Player 已在 Unity `2019.4.23f1c1` 和 `6000.4.5f1` 上验证 Mono 与 IL2CPP。

## 反馈与许可证

遇到问题时，欢迎附上 Unity 版本、目标平台、脚本后端和最小复现步骤。[GitHub Issues](https://github.com/jhxrzs/jchart/issues)

JChart 采用 [MIT 许可证](LICENSE)。

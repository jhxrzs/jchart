# JChart 性能与验证

[返回项目首页](../README.md)

下面的基准比较 JChart 的不同提交。主线程基准报告每轮工作负载的 CPU 用时，20 图压力对照记录应用帧率和帧时间。P95 是第 95 百分位，表示约 95% 的帧耗时不高于该值。查找当前支持的图种与示例请见[图表覆盖清单](ChartCoverage.md)。

## 绘制开销

- 已经形成一批的数据可直接交给 `AddPoints`，把处理器通知合并为一次。高频单点写入也会复用内置排序缓存，并合并绘制。
- 原始缓存容量和绘制点数是两个设置。通过 `maxSize` 控制持有的数据量，通过 `targetVertexCount` 控制降采样。LTTB 只影响用于画线的点，`Data` 仍保留窗口内的原始采样。
- 高密度全量绘制会增加每次刷新提交到 uGUI 的顶点数。下表同时列出全量与降采样工况。
- 内置动态网格使用 16 位索引，每个普通截面使用两个边缘顶点，尖角可在预算内增加顶点。直接提交路径最多处理 32,767 个点。使用 `VertexHelper` 的兼容路径时，uGUI 要求单个网格少于 65,000 个顶点，阴影和描边也会占用顶点。搭配大容量历史窗口时，可开启降采样来控制实际绘制点数。

## 主线程基准

Windows Development Player，Unity `6000.4.5f1`，D3D11，`1280×720`，Intel Core i9-14900KF。每轮向相同的滚动窗口调用 30 次 `AddPoint`，预热 3 轮并采集 17 轮。CPU 时间包含写入、准备图表和让 Canvas 接收网格。

| 工作负载 | 基线 `f61ed37` CPU 中位数 | 优化后 CPU 中位数 | 加速倍数 |
| --- | ---: | ---: | ---: |
| 241 点，默认设置 | 2.515 ms | 0.369 ms | 6.8× |
| 10,000 点，默认降采样 | 237.573 ms | 1.094 ms | 217× |
| 10,000 点，绘制全量 | 265.141 ms | 6.439 ms | 41× |

默认降采样的万点窗口，第 95 百分位由 240.979 ms 降至 1.230 ms。

样例刷新使用实时钟。在应用约 120 FPS 的测试中，将目标从 30 调到 15，图表实测约为 30.2 和 15.4 次每秒。

## 20 图混合压力对照

Unity `6000.4.5f1` Windows D3D11 Player，1920×1080，应用目标 120 FPS。每个绘图区含一条保留 10,000 个原始点、采样为最多约 500 个显示点的折线，以及一个持续运动的水位图。前后版本各交错运行三轮，每个工况测量四秒。

| 工况 | 调整前 `8f3a246` | 错峰提交 `f320283` |
| --- | --- | --- |
| 只有水位动画，静态系列提交次数 | 2,401–2,405 | 0 |
| 只有水位动画，应用帧率 | 约 120 FPS | 约 120 FPS |
| 20 条折线同时写入，帧率中位数 | 114.03 FPS | 119.79 FPS |
| 20 条折线同时写入，各次帧时间 P95 的中位数 | 11.02 ms | 8.43 ms |

持续输入工况每图每秒 30 批、每批 30 点，三轮均验证了 20 份非空曲线和水位网格。120 FPS 是该次测试的应用上限，图表仍以各自的目标刷新率提交。从仓库根目录运行以下命令前，先按[性能回归准备步骤](#性能与完整回归)导入示例，并将示例中的工程及编辑器路径改为实际路径。

```powershell
pwsh -File './Tests~/Performance/Invoke-JChartValidation.ps1' `
  -ProjectPath '<验证工程路径>' `
  -UnityExe 'C:/Program Files/Unity/Hub/Editor/6000.4.5f1/Editor/Unity.exe' `
  -Revision f320283 -Baseline 8f3a246 -AnimationBenchmark
```

## 跨版本复现

[兼容性验证脚本](../Tests~/Compatibility/Invoke-JChartCompatibility.ps1) 在同一个独立工程中安装包和 TMP 资源，导入四个场景，分别构建并运行 Mono 和 IL2CPP 的 Windows x64 D3D11 Player。两种后端都检查首屏、折线清空重画和悬停、柱图布局切换、复合图网格以及画廊的全部图种。

```powershell
pwsh -File './Tests~/Compatibility/Invoke-JChartCompatibility.ps1' `
  -UnityExe 'C:/Program Files/Unity/Hub/Editor/6000.4.5f1/Editor/Unity.exe' `
  -UnityVersion '6000.4.5f1' `
  -ProjectPath '<兼容性验证工程路径>'
```

已通过 Mono 和 IL2CPP 双后端实测的版本为 `2019.4.23f1c1` 和 `6000.4.5f1`。此前在 `2019.4.41f2`、`2020.3.49f1`、`2021.3.15f1c1`、`2022.3.17f1c1` 和 `2022.3.62f3` 上也运行过 Mono 验证。

请在仓库根目录执行示例命令，并按本机情况修改工程及编辑器路径。兼容性脚本使用独立验证工程并更新其包清单。验证脚本使用 Windows 上的 PowerShell 7、Git 和 `tar`。测试 IL2CPP 需要为当前编辑器安装 Windows Build Support (IL2CPP)，并准备 Visual Studio C++ 工具和 Windows SDK。[Unity Windows 构建要求](https://docs.unity3d.com/6000.4/Documentation/Manual/windows-requirements-and-compatibility.html)

可以用 `-ScriptingBackend Mono2x` 或 `-ScriptingBackend IL2CPP` 单独验证一个后端。构建和运行日志按后端保存在独立工程的 `JChartCompatibility` 目录。

## 性能与完整回归

性能工具使用 Unity 6。按安装步骤在独立 Unity 工程导入 `LineChartSample` 和 TMP 资源，关闭该工程的 Unity Editor。在 Windows PowerShell 7 中用以下命令构建当前提交和基线。

```powershell
pwsh -File './Tests~/Performance/Invoke-JChartValidation.ps1' `
  -ProjectPath '<验证工程路径>' `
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

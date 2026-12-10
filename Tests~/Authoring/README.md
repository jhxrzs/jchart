# 编辑搭图回归

在独立工程中安装 JChart，导入四套样例和 TMP Essential Resources。使用包内的 [兼容性脚本](../Compatibility/Invoke-JChartCompatibility.ps1) 可以从指定 Unity 版本创建该工程并跑 Windows Player。

## 编辑、保存和动态加载

将 `JChartAuthoringPlayerProbe.cs` 放到 `Assets/JChartAuthoringVerification`，将 `JChartAuthoringRoundTrip.cs` 放到其 `Editor` 子目录。设置环境变量 `JCHART_AUTHORING_PLAYER` 为独立 Windows 构建输出路径，再以 `-executeMethod JChartAuthoringRoundTrip.Build` 启动 Unity。

- 使用 `-jchart-verify-incremental` 在同一个位置再构建一次。正常日志包含 `JCHART AUTHORING EDITOR PASS`。
- 用 `-jchart-authoring` 启动产出的 Player。日志包含实际图表数、已提交的覆盖材质批次数和编辑对象数。
- 首次正向验证成功后，可以用 `-executeMethod JChartAuthoringRoundTrip.RejectInvalidBuildInputs` 验证构建错误。请使用另一个构建输出路径，日志应定位到误用的设计预制体和过期的场景产物。

## Play Mode

使用兼容性脚本导入样例后，将 `Tests~/Compatibility/JChartCompatibilityPlayMode.cs` 复制到验证工程的 `Assets/JChartCompatibility/Editor`。打开工程时传入 `-executeMethod JChartCompatibilityPlayMode.Run -jchart-compatibility-playmode -jchart-compatibility`，并让 Unity 自行退出。日志会报告 Editor Play Mode 的测试结果。

## CPU、GPU 和分配

将 `Performance` 的 C# 测试脚本放入独立工程的 `Assets/JChartAuthoringBenchmark`，构建脚本 `JChartAuthoringBenchmarkBuild.cs` 放到其 `Editor` 子目录。对照未提供 `ChartDefinition` 的旧版本时省略 `JChartAuthoringBenchmarkStyles.cs`。设置 `JCHART_BENCH_PLAYER` 为 Windows Player 输出路径，再执行 `JChartAuthoringBenchmarkBuild.Build`。

需要采集实际 GPU 区间时，使用 Windows x64 开发者构建环境和 Unity 安装目录中的 `Editor/Data/PluginAPI` 头文件，将 `JChartGpuTiming.cpp` 构建为 `JChartGpuTiming.dll`。把 DLL 放到独立工程的 `Assets/JChartAuthoringBenchmark/Plugins/x86_64` 后构建测试 Player。这个插件只属于压力工程。

依次用 `-force-d3d11 -jchart-authoring-bench default` 或 `compiled`、`shared`、`unique` 运行对应模式。每种模式绘制 20 张象形柱图，按每秒 30 次发送数据。日志分别报告前两秒和随后十秒的帧时间、整帧 GPU 时间、托管分配及绘图区网格批次。材质模式下各图的几何、相机和输入相同。

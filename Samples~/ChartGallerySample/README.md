# ChartGallerySample

在 Unity 6 的 Package Manager 中找到 **JH_Chart**，导入 **ChartGallerySample**，打开 `ChartGallerySample.unity` 后进入 Play Mode。首次运行的 Unity 工程需要启用 Input System，并导入 **TMP Essential Resources**。

- 左侧列表选择图种，鼠标悬停可以读取业务记录、实际数值和稳定记录 ID。
- 在 3D 图中按下左键拖动以旋转画面，使用右键在透视和正交之间切换。
- `Treemap detail` 聚焦一棵子树。`Network map` 和 `Force graph` 使用同一组关系数据，分别展示固定站点位置与自动布局。
- 组合数据、双轴和图例单独见 [CompositeChartSample](../CompositeChartSample)。[图种覆盖清单](../../Documentation~/ChartCoverage.md)

## 示例代码

| 文件 | 主要内容 |
| --- | --- |
| `ChartGallerySample.Basic.cs` | 基础折线、阶梯、平滑面积、正负并列柱 |
| `ChartGallerySample.RadialScatter.cs` | 饼、空心饼、玫瑰图、圆环、散点与气泡 |
| `ChartGallerySample.CartesianDetails.cs` | K 线、成交量叠加、热力图 |
| `ChartGallerySample.Dimensions.cs` | 雷达、平行坐标 |
| `ChartGallerySample.Coordinates.cs` | 极坐标、单轴、日历热力 |
| `ChartGallerySample.Indicators.cs` | 漏斗、仪表盘、水位、象形柱、甘特 |
| `ChartGallerySample.Topology.cs` | 树形矩、关系图、桑基图 |
| `ChartGallerySample.Spatial.cs` | 3D 柱、3D 轨迹、3D 饼与棱锥 |

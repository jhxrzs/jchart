# JChart 图表覆盖清单

对照 XCharts 3.16.0 的公开图种和公开扩展说明。JChart 使用自己的数据模型、布局、渲染与样例。覆盖记录强调可验收行为，方便逐个实现、回归和扩展。

| 图种 | 对照的核心行为 | 可运行示例 | 源码目录 |
| --- | --- | --- | --- |
| 折线 | 时间或数值、断点、独立轴、峰谷抽样、直线、阶梯、单调平滑与基线面积 | 图表画廊、组合与旧样例 | [LineChart](../Runtime/Core/Cartesian/LineChart) |
| 柱图 | 并列、正负堆叠、归一化、横向、类目标识 | 图表画廊、组合与独立柱图样例 | [BarChart](../Runtime/Core/Cartesian/BarChart) |
| 饼图和环图 | 扇区比例、空心与玫瑰布局、多个独立进度、原始记录拾取 | 图表画廊 | [PieChart](../Runtime/Core/Radial/PieChart)、[RingChart](../Runtime/Core/Radial/RingChart) |
| 散点 | 独立轴、标记大小、气泡、光环和实际图形拾取 | 图表画廊 | [ScatterChart](../Runtime/Core/Cartesian/ScatterChart) |
| 雷达 | 多记录轮廓和填充、各轴独立值域、指标文字、按维度值拾取 | 图表画廊 | [RadarChart](../Runtime/Core/Multivariate/RadarChart) |
| 热力图 | 类目网格与数值格、可调色阶、缺测和单元拾取 | 图表画廊 | [HeatmapChart](../Runtime/Core/Matrix/HeatmapChart) |
| 蜡烛图 | 开高低收、涨跌和持平、影线、成交量叠加及周期拾取 | 图表画廊 | [CandlestickChart](../Runtime/Core/Cartesian/CandlestickChart) |
| 平行坐标 | 独立指标范围、反向轴、实线轨迹和维度原值拾取 | 图表画廊 | [ParallelCoordinatesChart](../Runtime/Core/Multivariate/ParallelCoordinatesChart) |
| 极坐标 | 方向与半径、连线或独立标记、固定上限 | 图表画廊 | [PolarChart](../Runtime/Core/Radial/PolarChart) |
| 单轴 | 单数值事件、横向或纵向、逆向范围 | 图表画廊 | [SingleAxisChart](../Runtime/Core/Cartesian/SingleAxisChart) |
| 日历 | 以周排布自然日、同日覆盖、内置色阶和空单元 | 图表画廊 | [CalendarHeatmapChart](../Runtime/Core/Matrix/CalendarHeatmapChart) |
| 象形柱 | 共享横纵或堆叠柱槽、重复矢量符号、尾部按真实范围裁切 | 图表画廊 | [PictorialBarChart](../Runtime/Core/Cartesian/PictorialBarChart) |
| 漏斗 | 保留原阶段顺序、按数值插值宽度、间隔和梯形拾取 | 图表画廊 | [FunnelChart](../Runtime/Core/Indicators/FunnelChart) |
| 3D 金字塔 | 方形截面、按高度或体积划分阶段、可旋转与拾取 | 图表画廊 | [Pyramid3DChart](../Runtime/Core/Spatial/Pyramid3DChart) |
| 树形矩图 | 按叶值汇总内部节点、近方矩形、聚焦子树、断链和环隔离 | 图表画廊 | [TreemapChart](../Runtime/Core/Topology/TreemapChart) |
| 桑基图 | 无环有向列布局、统一带宽尺度、返回真实流量和关系来源 | 图表画廊 | [SankeyChart](../Runtime/Core/Topology/SankeyChart) |
| 3D 柱图 | XZ 柱槽、正负高度、实体表面、三轴原始值拾取 | 图表画廊 | [Bar3DChart](../Runtime/Core/Spatial/Bar3DChart) |
| 3D 饼图 | 比例扇区、厚度、内外壁和真实孔洞 | 图表画廊 | [Pie3DChart](../Runtime/Core/Spatial/Pie3DChart) |
| 3D 折线 | 三向轴、轨迹断点、空间裁剪、旋转和原始 Z 值 | 图表画廊 | [Line3DChart](../Runtime/Core/Spatial/Line3DChart) |
| 甘特图 | 自动或固定日期窗口、显式任务泳道、区间裁剪、零时长里程碑 | 图表画廊 | [GanttChart](../Runtime/Core/Cartesian/GanttChart) |
| 仪表盘 | 独立范围、阶梯色带、主次刻度、当前序列读数及指针拾取 | 图表画廊 | [GaugeChart](../Runtime/Core/Indicators/GaugeChart) |
| 水位图 | 圆形容器、按高度映射数值、波形和液面实际拾取 | 图表画廊 | [LiquidChart](../Runtime/Core/Indicators/LiquidChart) |
| 关系图 | 固定位置、圆形或受限力导、平行与有向关系、节点和边独立拾取 | 图表画廊 | [GraphChart](../Runtime/Core/Topology/GraphChart) |

## 覆盖范围

样例包括 34 个页面和单独的组合、滚动折线、柱图场景。表内是 JChart 已具备的可验收行为。XCharts 的组件配置、主题、序列化格式和扩展 API 有各自的接口与选项。

- 象形柱自带方块、菱形或六边形，复用共用柱槽。超过每个柱段的图符预算时，系列增大 `EffectiveUnit`，空间与数据边界仍参与实际裁切。
- 关系图在 192 个有效节点以内可以采用有界力导求解，更多节点沿圆周放置，仍可为节点指定固定坐标。
- 桑基图通过同一个尺度换算流量高度，并记录布局中排除的成环边数 `SkippedCycleLinkCount`。
- 3D 图使用 Canvas 面片投影与深度排序。透明或互相穿插的表面遵循该系列的绘制顺序。

[公开图种](https://github.com/XCharts-Team/XCharts/blob/master/README-en.md) · [公开扩展说明](https://xcharts-team.github.io/docs/support/)

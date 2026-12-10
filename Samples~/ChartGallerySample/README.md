# 图表画廊

在 Unity Package Manager 中找到 **JH_Chart**，导入 **ChartGallerySample** 后打开 `ChartGallerySample.unity`。首次运行的工程需启用 Input System 并导入 **TMP Essential Resources**。

编辑态选中 **画廊编辑预览**，在 Inspector 的 **预览图种** 中选择一页。展开该页的 **图表编辑** 可以选择独立的实际绘制对象。打开 **象形柱状图 → 图表编辑 → 交付箱数**，选中任意图符，用 **Chart Element Graphic** 修改它自己的材质和颜色，用 **Chart Element Authoring** 改轮廓。饼图、热力格、网络节点和连线同样可以独立选择。保存后，Play 导航会加载这一页的配置。

- 进入 Play 后，从左侧列表选择图种。鼠标悬停可以读取业务记录、实际数值和稳定记录 ID。
- 在 3D 图中按下左键拖动以旋转画面，使用右键在透视和正交之间切换。
- 矩形树图详情聚焦一棵子树。关系图和力导向关系图使用同一组关系数据，分别展示固定站点位置与自动布局。
- 组合数据、双轴和图例单独见 [CompositeChartSample](../CompositeChartSample)。[图种覆盖清单](../../Documentation~/ChartCoverage.md)

如果工程里已经有采用分部脚本的画廊示例，先将之前导入的 `ChartGallerySample` 目录移出 `Assets`，再从 Package Manager 导入当前样例，以免同一组示例方法被加载两次。

## 示例代码

[ChartGallerySample.cs](ChartGallerySample.cs) 按代码区域组织各类示例的页面注册、数据和绘制方式。

| 代码区域 | 主要内容 |
| --- | --- |
| 基础折线和柱图 | 基础折线、阶梯、平滑面积、正负并列柱 |
| 饼图、圆环和散点图 | 饼、空心饼、玫瑰图、圆环、散点与气泡 |
| K 线、成交量和热力图 | K 线、成交量叠加、热力图 |
| 雷达图和平行坐标图 | 雷达、平行坐标 |
| 极坐标、单轴和日历热力图 | 极坐标、单轴、日历热力 |
| 漏斗、仪表盘、水位、象形柱和甘特图 | 漏斗、仪表盘、水位、象形柱、甘特 |
| 矩形树图、关系图和桑基图 | 矩形树图、关系图、桑基图 |
| 三维图表 | 3D 柱、3D 轨迹、3D 饼与棱锥 |

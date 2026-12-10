# 在 Unity 编辑器中搭建 JChart 图表

通过 **GameObject → JH Chart → 可编辑图表** 创建绘图区。Unity 会在它下面放置 **图表编辑** 子对象。选中编辑树即可新增坐标轴、系列和业务数据。

## 坐标轴与数据

- 轴的标识用于系列绑定，类目行中的标识用于选择柱槽。标签可以按业务需要重命名。固定范围的端点次序决定正向或反向显示，刻度数可以设置为零。
- 新建系列时选择图种，再设置相应的轴、颜色和数据。柱形读取类目和值，K 线读取开高低收，网络图分别读取节点和关系。折线的缺测开关可以在保留数据记录身份的情况下断开曲线。
- 点击 **重新同步图元** 可按当前投影补齐 Hierarchy 中的图元。每个对象绑定的是业务记录。以象形柱为例，每根柱中的符号按沿数值方向的次序编号。

## 图元外观

在 Hierarchy 展开 **图表编辑 → 系列**，选中一枚图符、一个扇区或一根柱。Scene 视图中的选中框来自真正绘制它的 `RectTransform`。

- **矩形柱与热力格**使用 Unity 自带的 `Image`。在该组件上改材质、颜色、源精灵、填充方式或启用状态。
- **图符、扇区、折线段和立体投影面**使用各自的 `ChartElementGraphic`。它保留 Unity UI 的材质、颜色和遮罩入口。象形柱和散点的轮廓由同一对象的 **Chart Element Authoring** 配置。
- **坐标轴**下的轴线、刻度和网格线各有自己的绘制组件。坐标轴刻度与系列标签位于各自的 **文字** 下。选择单个 `TextMeshProUGUI` 可以设置字体、字号、颜色、对齐或材质。排版位置与文本内容随数据和坐标轴变化。

要让相邻两根柱使用不同的效果，展开同一系列，分别给两个 `Image` 的 Material 字段拖入不同材质。需要沿柱身流动的效果时，直接使用对应的 uGUI Shader。原生 `Image` 提供 Unity 自己的精灵纹理坐标。编辑共用材质资产会同时影响引用它的全部图元。

布局控制图元在画面上的位置与长度。移动业务位置时修改系列数据或坐标轴。带记录 ID 的数据图元按该身份保留材质和显隐设置。

随包的折线、柱状预制体也能直接展开并编辑。打开预制体或场景实例，在相应的绘制组件下展开 **图元**。选择线段、面积或矩形柱，操作它自身的 Graphic 或 Image。预览数据决定场景里有哪些图元。运行中出现的新区间或类目会创建各自的原生对象。

## 保存、发布与动态加载

保存场景或设计预制体后，JChart 会更新旁边 `Compiled` 目录里的配置。已编译的资源持有轴、起始数据、外观和来源摘要，可随场景一起提交版本管理。移动、删除或复制图表后，按 Unity 的普通方式保存。

设计预制体包含编辑组件和实际绘制对象。动态实例化使用 `Compiled` 中以 `-Player.prefab` 结尾的运行版。图表在显示数据时为各图元创建独立的 uGUI 对象，并从配置恢复材质、颜色、精灵等绘制设置。标准 Player 构建会核对所选场景与资产引用，错误会指出需要重新保存的场景或设计预制体。

## 运行时调用

- `PlotChart.Definition` 是 Inspector 持有的运行时配置。`ApplyDefinition(ChartDefinition)` 适合画廊切页或切换图表配置。它管理自己创建的轴和系列。
- 通过 `GetSeries(id)` 取得现有系列，继续使用 `AddPoint`、`AddPoints`、`SetPoints` 和 `Clear`。业务结构体仍可通过原泛型系列和映射器接入。
- 用 `PlotChart.TryGetElementGraphic(key, out var graphic)` 找到当前实际绘制的组件。例如 `new ChartElementKey("capacity", 303, ChartElementRole.Column)` 对应组合图的一根运力柱。可以按普通 Unity API 写入 `graphic.material`、`graphic.color` 或 `graphic.enabled`。文字材质通过 `TextMeshProUGUI.fontSharedMaterial` 设置。
- 随包折线和柱状预制体上的渲染组件提供 `FindElementGraphic`。使用 `ChartCartesianElementKeys.Segment`、`Area` 或 `Column` 从原始轴值构造对应身份。

## 示例入口

| 示例 | 编辑态入口 | Play 时可验证的行为 |
| --- | --- | --- |
| LineChartSample | **滚动折线图 → 图表编辑** | 采样滚动、当前数值和悬停读数 |
| BarChartSample | **实时柱状图 → 图表编辑** | 分组、堆叠、百分比、横向和暂停 |
| CompositeChartSample | **组合图编辑预览 → 双轴组合图 → 图表编辑** | 左右轴、多系列和图例开关 |
| ChartGallerySample | 选中 **画廊编辑预览**，从 Inspector 的 **预览图种** 中选页 | 34 页导航、业务记录拾取和三维视图转动 |

四个样例均可从 Package Manager 单独导入。运行图表层的标签字体可以在 `PlotChart.LabelFont` 设置，示例中文字体随各自示例提供。

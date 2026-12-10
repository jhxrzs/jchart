using System;
using System.Collections;
using System.Linq;
using JH;
using TMPro;
using UnityEngine;

/// <summary>在 Unity Player 验证系列、轴、图形与交互的组合边界。</summary>
public sealed class JChartCompositionValidation : MonoBehaviour
{
    /// <summary>当前回归中是否有失败项。</summary>
    private bool _failed;

    /// <summary>在专用参数下创建复合图表回归。</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Launch()
    {
        // 默认保留原有滚动折线样例的行为。
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-verify-jchart-composition") < 0) return;
        Application.runInBackground = true;
        new GameObject("Composition validation").AddComponent<JChartCompositionValidation>();
    }

    /// <summary>验证多种原始数据跨系列与坐标轴组合后的真实画面。</summary>
    /// <returns>等待 uGUI 提交和布局完成的协程。</returns>
    private IEnumerator Start()
    {
        // 复用已导入样例的 Canvas 和 TMP 资源，对复合图表留出独立空间。
        yield return null;
        var sample = FindAnyObjectByType<TestChart>();
        sample.enabled = false;
        var canvas = FindAnyObjectByType<Vector2LineChart>().GetComponentInParent<Canvas>();
        foreach (Transform child in canvas.transform) child.gameObject.SetActive(false);
        var chart = CreateChart(canvas.transform);

        // 用同一根类目横轴配合两根互相独立的单位轴。
        var axisX = new ChartAxis("day", ChartAxisSide.Bottom);
        axisX.SetCategories(new[]
        {
            new ChartCategory("mon", "Mon"), new ChartCategory("tue", "Tue"),
            new ChartCategory("wed", "Wed"), new ChartCategory("thu", "Thu"), new ChartCategory("fri", "Fri")
        });
        var axisY = new ChartAxis("air", ChartAxisSide.Left);
        var axisR = new ChartAxis("traffic", ChartAxisSide.Right) { Formatter = value => $"{value:0} pkt" };
        chart.AddAxis(axisX);
        chart.AddAxis(axisY);
        chart.AddAxis(axisR);

        // 第一条线保留自己的业务标识，第二条线直接保存 Vector2。
        var left = chart.AddSeries(new LineSeries<Reading>("air", "Air", new("day", "air"),
            new ReadingMapper(), Color.cyan, identify: reading => reading.Id));
        var right = chart.AddSeries(new LineSeries<Vector2>("traffic", "Traffic", new("day", "traffic"),
            new VectorMapper(), Color.yellow));
        left.AddPoints(new[]
        {
            new Reading(11, 0, 0), new Reading(12, 1, 2), new Reading(13, 2, float.NaN),
            new Reading(14, 3, 6), new Reading(15, 4, 8)
        });
        right.AddPoints(new[] { new Vector2(0, 700), new Vector2(2, 800), new Vector2(4, 200) });
        yield return new WaitForSecondsRealtime(0.2f);

        // 两根纵轴显示各自的数据单位，缺测两侧没有额外的可见线段。
        Check(axisX.Range == new Vector2(-0.5f, 4.5f) && axisY.Range == new Vector2(0, 8) &&
            axisR.Range == new Vector2(200, 800), "两种原始记录共用横轴并各自计算纵轴范围");
        Check(Vertices(chart, "Air") == 8 && Vertices(chart, "Traffic") == 8,
            "双轴折线提交实际 Canvas 网格，缺测被绘制成断点");
        Check(Array.Exists(chart.GetComponentsInChildren<TextMeshProUGUI>(), label => label.text == "800 pkt"),
            "右轴使用不同于左轴的标签格式");

        // 检测断点周围的命中和经原始身份标记的可见线段。
        var plot = chart.PlotRect;
        Check(!chart.TryHit(Point(plot, 0.45f, 0.375f), 3f, out _),
            "缺测区间没有可见线段可供拾取");
        Check(chart.TryHit(Point(plot, 0.24f, 0.175f), 4f, out var hit) && hit.SeriesId == "air" && hit.RecordId == 12,
            "折线拾取保留稳定记录身份");

        // 右轴系列隐藏后，左轴和它的数据范围保持独立。
        right.Visible = false;
        yield return new WaitForSecondsRealtime(0.14f);
        Check(axisY.Range == new Vector2(0, 8) && axisR.Range == new Vector2(0, 1) &&
            !chart.transform.Find("Traffic").gameObject.activeSelf, "独立显隐同时更新图形与所属轴");
        right.Visible = true;

        // 折线和来自第三种原始记录的柱图共享类目轴与左侧数值轴。
        var group = new BarSeriesGroup(new ChartAxisBinding("day", "air"), BarChartLayout.Stacked);
        var bars = chart.AddSeries(new BarSeries<Column>("bars", "Bars", group, new ColumnMapper(),
            Color.magenta, point => point.Id));
        var extra = chart.AddSeries(new BarSeries<Column>("secondary", "More bars", group, new ColumnMapper(),
            Color.green, point => point.Id));
        bars.AddPoints(new[] { new Column(20, "wed", -2), new Column(21, "fri", 3) });
        extra.AddPoint(new Column(22, "fri", 8));
        yield return new WaitForSecondsRealtime(0.18f);
        Check(axisY.Range == new Vector2(-2, 11) && axisR.Range == new Vector2(200, 800) &&
            Vertices(chart, "Bars") == 8 && Vertices(chart, "More bars") == 4,
            "同图混合折线和柱形，堆叠端点参与左轴范围");
        Check(chart.TryHit(Point(chart.PlotRect, 0.5f, 1f / 13f), 2f, out hit) &&
            hit.SeriesId == "bars" && hit.RecordId == 20, "负柱段命中回到稳定类目和原始记录");

        // 移除系列会更新剩余图形的范围和归属。
        bool removed = chart.RemoveSeries("secondary");
        yield return new WaitForSecondsRealtime(0.14f);
        Check(removed && chart.GetSeries("secondary") == null && axisY.Range == new Vector2(-2f, 8f),
            "运行时移除堆叠系列后回收图层并重新合并范围");

        // 持续更新右轴数据时，左轴折线保留已提交的网格与命中数据。
        var leftGraphics = JChartElementMeshProbe.Graphics(chart.transform.Find("Air"));
        int leftChanges = 0;
        foreach (var leftGraphic in leftGraphics) leftGraphic.RegisterDirtyVerticesCallback(() => leftChanges++);
        right.SetPoints(new[] { Vector2.zero, new Vector2(4, 1600) });
        yield return new WaitForSecondsRealtime(0.14f);
        Check(leftChanges == 0 && axisR.Range == new Vector2(0, 1600) && Vertices(chart, "Air") == 8,
            "独立纵轴的数据变化不重建静态折线网格");

        // 共用横轴范围、系列样式和公开的显式刷新都需要重绘对应画面。
        axisX.FixedRange = new Vector2(0, 4);
        yield return new WaitForSecondsRealtime(0.14f);
        Check(leftChanges > 0, "共用轴变化重新投影静态折线");
        leftChanges = 0;
        chart.Refresh();
        yield return new WaitForSecondsRealtime(0.14f);
        Check(leftChanges > 0, "显式刷新重新绘制可复用折线");

        // 在独立数值图中强制超过一块 uGUI 网格的顶点数量。
        Destroy(chart.gameObject);
        var largeChart = CreateChart(canvas.transform);
        largeChart.AddAxis(new ChartAxis("x", ChartAxisSide.Bottom));
        largeChart.AddAxis(new ChartAxis("y", ChartAxisSide.Left));
        var large = largeChart.AddSeries(new LineSeries<Vector2>("dense", "Dense", new("x", "y"),
            new VectorMapper(), Color.white));
        large.MaxDisplayPoints = 0;

        // 点间上下交替，形成足够长且不会被跳过的线段。
        var data = new Vector2[15003];
        for (int index = 0; index < data.Length; index++)
        {
            // 使用确定性数据重现单 Graphic 顶点限制。
            data[index] = new Vector2(index, index % 2);
        }
        large.AddPoints(data);
        yield return new WaitForSecondsRealtime(0.26f);
        var layer = largeChart.transform.Find("Dense");
        var elements = JChartElementMeshProbe.Graphics(layer);

        // 每段线身四个顶点，每个内部急转的补面归属于相邻线段。
        int lineSegments = data.Length - 1;
        int bevels = lineSegments - 1;
        int expectedVertices = lineSegments * 4 + bevels * 3;
        int expectedIndices = lineSegments * 6 + bevels * 3;
        Check(elements.Length == lineSegments && elements.All(element => JChartElementMeshProbe.VertexCount(element) is >= 4 and <= 7) &&
            elements.Sum(JChartElementMeshProbe.VertexCount) == expectedVertices &&
            elements.Sum(JChartElementMeshProbe.IndexCount) == expectedIndices,
            "密集折线由每段自身的 CanvasRenderer 保留全部线身与补面");

        // 密集路径在两种横轴方向上都能查回同一条原始记录。
        float hitX = 5000.25f / (data.Length - 1);
        Check(largeChart.TryHit(Point(largeChart.PlotRect, hitX, 0.25f), 1f, out var denseHit) &&
            denseHit.DataIndex == 5000, "有序密集折线拾取保留源记录");
        largeChart.GetAxis("x").FixedRange = new Vector2(data.Length - 1, 0);
        yield return new WaitForSecondsRealtime(0.14f);
        Check(largeChart.TryHit(Point(largeChart.PlotRect, 1f - hitX, 0.25f), 1f, out denseHit) &&
            denseHit.DataIndex == 5000, "反向密集折线拾取保留源记录");
        largeChart.GetAxis("x").FixedRange = null;

        // 缩减显示点只改变图形预算，保留完整原始数据和范围。
        large.MaxDisplayPoints = 500;
        yield return new WaitForSecondsRealtime(0.14f);

        // 线身的顶点和索引相差两个，补面各用三个，据此还原真实线段数。
        var budget = JChartElementMeshProbe.Graphics(layer);
        int budgetVertices = budget.Sum(JChartElementMeshProbe.VertexCount);
        int budgetIndices = budget.Sum(JChartElementMeshProbe.IndexCount);
        int budgetSegments = (budgetIndices - budgetVertices) / 2;
        int bevelVertices = budgetVertices - budgetSegments * 4;
        Check(large.Data.Count == 15003 && budgetSegments is > 0 and <= 499 &&
            budgetIndices - budgetVertices == budgetSegments * 2 && bevelVertices > 0 &&
            bevelVertices % 3 == 0 && bevelVertices / 3 < budgetSegments &&
            largeChart.GetAxis("y").Range == new Vector2(0f, 1f) && budget.Length == budgetSegments,
            "密集折线按真实线段数遵守显示预算，同时保留补面与完整数据范围");

        // 恢复完整绘制后核对图层整体显隐与独立组件的关系。
        large.MaxDisplayPoints = 0;
        yield return new WaitForSecondsRealtime(0.14f);
        large.Visible = false;
        yield return new WaitForSecondsRealtime(0.14f);
        Check(JChartElementMeshProbe.Graphics(layer).Length == 0, "隐藏密集系列会暂停每段独立绘制");
        large.Visible = true;
        large.SetPoints(new[] { Vector2.zero, Vector2.one });
        yield return new WaitForSecondsRealtime(0.14f);
        Check(JChartElementMeshProbe.VertexCount(layer) == 4 && JChartElementMeshProbe.Graphics(layer).Length == 1,
            "缩小数据只留下一个完整可见的线段");

        // 网格特效添加到所选真实图元上，旁边的对象继续使用自己的组件。
        large.SetPoints(new[] { Vector2.zero, Vector2.one, new Vector2(2f, 2f) });
        yield return new WaitForSecondsRealtime(0.14f);
        var fragments = JChartElementMeshProbe.Graphics(layer);
        var shadow = fragments[0].gameObject.AddComponent<UnityEngine.UI.Shadow>();
        yield return new WaitForSecondsRealtime(0.14f);
        Check(JChartElementMeshProbe.IndexCount(fragments[0]) == 12 &&
            JChartElementMeshProbe.IndexCount(fragments[1]) == 6, "Shadow 只扩张所选真实线段");

        // Outline 可直接叠加到这一个图元真实使用的网格中。
        var outline = fragments[0].gameObject.AddComponent<UnityEngine.UI.Outline>();
        yield return new WaitForSecondsRealtime(0.14f);
        Check(JChartElementMeshProbe.IndexCount(fragments[0]) == 60 &&
            JChartElementMeshProbe.IndexCount(fragments[1]) == 6, "Outline 和 Shadow 仅作用于同一个真实线段");

        // 移除两个效果后应恢复该对象独立的原始网格。
        Destroy(outline);
        Destroy(shadow);
        yield return new WaitForSecondsRealtime(0.14f);
        Check(JChartElementMeshProbe.VertexCount(fragments[0]) == 4, "移除特效后该图元重新绘制原始轮廓");

        // 验证图形可以独立使用绘图区尺寸，绕过笛卡尔轴绑定。
        Destroy(largeChart.gameObject);
        var independent = CreateChart(canvas.transform);
        independent.AddSeries(new PlotFill());
        yield return new WaitForSecondsRealtime(0.14f);
        Check(independent.GetAxis("x") == null && Vertices(independent, "Plot fill") == 4,
            "非笛卡尔图层无需注册坐标轴便能提交实际网格");

        // 直接在绘制这个矩形的组件上应用现有 uGUI 网格效果。
        var fillLayer = independent.transform.Find("Plot fill");
        var fill = JChartElementMeshProbe.Graphics(fillLayer).Single();
        var submitted = fill.canvasRenderer.GetMesh();
        var positions = submitted ? submitted.vertices : Array.Empty<Vector3>();
        var effect = fill.gameObject.AddComponent<UnityEngine.UI.Shadow>();
        yield return new WaitForSecondsRealtime(0.14f);
        Check(JChartElementMeshProbe.VertexCount(fill) == 12, "真实图元接受 uGUI Shadow");

        // 移除效果后沿用同一绘制对象并恢复其原来的轮廓。
        Destroy(effect);
        yield return null;
        fill.SetVerticesDirty();
        yield return new WaitForSecondsRealtime(0.14f);
        var restored = fill.canvasRenderer.GetMesh();
        Check(restored && JChartElementMeshProbe.Graphics(fillLayer).Single() == fill &&
            positions.Length == 4 && restored.vertices.SequenceEqual(positions),
            "恢复当前图元原始轮廓并保留可操作的 UI 对象");

        // 原生网格效果改变深度时，这一个真实对象的包围盒要覆盖其全部顶点。
        fill.gameObject.AddComponent<JChartDepthEffect>();
        yield return new WaitForSecondsRealtime(0.14f);
        var depthMesh = fill.canvasRenderer.GetMesh();
        // 原生 Image 的四个共享顶点仍形成两个三角形，效果只修改局部深度。
        Check(depthMesh && depthMesh.vertexCount == positions.Length && depthMesh.GetIndexCount(0) == 6 &&
            depthMesh.bounds.min.z == 2f && depthMesh.bounds.max.z == 4f &&
            Array.Exists(depthMesh.vertices, vertex => vertex.z == 4f),
            $"图元上应用的自定义网格效果保留实际深度和包围盒，顶点 {depthMesh?.vertexCount}，范围 {depthMesh?.bounds}");

        // 将断言状态作为播放器的退出状态。
        Destroy(independent.gameObject);
        Debug.Log($"JCHART COMPOSITION DONE failed={_failed}");
        Application.Quit(_failed ? 1 : 0);
    }

    /// <summary>在实际 Canvas 下创建填满空间的复合图表。</summary>
    /// <param name="parent">实际游戏画面的 Canvas 节点。</param>
    /// <returns>可独立运行的组合图表。</returns>
    private static PlotChart CreateChart(Transform parent)
    {
        // 在创建组件前完成图表矩形，以免第一帧没有有效画布。
        var host = new GameObject("Composite regression", typeof(RectTransform));
        var rect = (RectTransform)host.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(30, 30);
        rect.offsetMax = new Vector2(-30, -30);
        return host.AddComponent<PlotChart>();
    }

    /// <summary>将绘图区相对坐标转换为图层局部位置。</summary>
    /// <param name="plot">图层的实际绘图区。</param>
    /// <param name="x">相对横向位置。</param>
    /// <param name="y">相对纵向位置。</param>
    /// <returns>可传给图表拾取接口的点。</returns>
    private static Vector2 Point(Rect plot, float x, float y)
    {
        // 测试位置随播放器分辨率变化。
        return new Vector2(plot.xMin + plot.width * x, plot.yMin + plot.height * y);
    }

    /// <summary>读取系列实际提交给 Canvas 的首批顶点。</summary>
    /// <param name="chart">拥有该系列的当前图表。</param>
    /// <param name="layer">创建图层时采用的系列名称。</param>
    /// <returns>首个批次中可见的顶点数量。</returns>
    private static int Vertices(PlotChart chart, string layer)
    {
        // 根据公开的组件类型读取运行时渲染结果。
        return JChartElementMeshProbe.VertexCount(chart.transform.Find(layer));
    }

    /// <summary>记录一条组合架构断言。</summary>
    /// <param name="condition">实际检查结果。</param>
    /// <param name="description">本项检查的行为。</param>
    private void Check(bool condition, string description)
    {
        // 保存前面失败项，同时输出这次检查。
        _failed |= !condition;
        if (condition) Debug.Log("JCHART COMPOSITION PASS " + description);
        else Debug.LogError("JCHART COMPOSITION FAIL " + description);
    }

    /// <summary>仅依赖绘图区矩形的独立图形探针。</summary>
    private sealed class PlotFill : ChartSeries
    {
        /// <summary>创建不绑定坐标轴的图层。</summary>
        internal PlotFill() : base("probe", "Plot fill")
        {
        }

        /// <summary>创建当前图层的 Canvas 图形组件。</summary>
        /// <param name="layer">当前绘图区提供的图层。</param>
        /// <returns>可提交真实网格的图形。</returns>
        protected override UnityEngine.UI.MaskableGraphic CreateGraphic(GameObject layer)
        {
            // 非笛卡尔图种也可以使用同一网格实现。
            return layer.AddComponent<ChartGeometryGraphic>();
        }

        /// <summary>此探针仅在绘制阶段使用布局尺寸。</summary>
        protected override void PrepareData()
        {
        }

        /// <summary>绘制与当前绘图区角点对齐的矩形。</summary>
        /// <param name="frame">当前显示布局。</param>
        protected override void Present(ChartFrame frame)
        {
            // 从绘图区直接构建几何，无需任何数值轴。
            var graphic = (ChartGeometryGraphic)Graphic;
            var geometry = graphic.BeginFrame();
            geometry.AddRect(frame.PlotRect, Color.red);
            graphic.CommitFrame();
        }
    }

    /// <summary>带有业务身份的折线数据。</summary>
    private readonly struct Reading
    {
        /// <summary>源记录身份。</summary>
        internal readonly long Id;

        /// <summary>对应的轴值位置。</summary>
        internal readonly float X;

        /// <summary>原始传感器读数。</summary>
        internal readonly float Y;

        /// <summary>建立业务采样记录。</summary>
        /// <param name="id">源记录身份。</param>
        /// <param name="x">类目位置。</param>
        /// <param name="y">实际读数。</param>
        internal Reading(long id, float x, float y)
        {
            // 业务数据完整保留原始字段。
            Id = id;
            X = x;
            Y = y;
        }
    }

    /// <summary>柱形来源保存类目身份和原始读数。</summary>
    private readonly struct Column
    {
        /// <summary>源记录身份。</summary>
        internal readonly long Id;

        /// <summary>原始类别标识。</summary>
        internal readonly string Category;

        /// <summary>未经堆叠处理的数值。</summary>
        internal readonly float Value;

        /// <summary>建立带类目身份的业务记录。</summary>
        /// <param name="id">源记录身份。</param>
        /// <param name="category">类目身份。</param>
        /// <param name="value">原始数值。</param>
        internal Column(long id, string category, float value)
        {
            // 维持类目身份与轴位置的独立。
            Id = id;
            Category = category;
            Value = value;
        }
    }

    /// <summary>把传感器数据取成业务数值轴坐标。</summary>
    private sealed class ReadingMapper : ILinePointMapper<Reading>
    {
        /// <summary>映射传感器记录。</summary>
        /// <param name="point">原始传感器点。</param>
        /// <param name="axisPoint">得到的轴值。</param>
        /// <returns>读数有效时返回 true。</returns>
        public bool TryMap(in Reading point, out Vector2 axisPoint)
        {
            // 非有限读数按业务缺测处理。
            axisPoint = new Vector2(point.X, point.Y);
            return float.IsFinite(point.Y);
        }
    }

    /// <summary>默认的 Vector2 直接解释为轴值。</summary>
    private sealed class VectorMapper : ILinePointMapper<Vector2>
    {
        /// <summary>读取原有的两个轴值。</summary>
        /// <param name="point">原始位置。</param>
        /// <param name="axisPoint">相同的数值坐标。</param>
        /// <returns>输入记录具有轴值时返回 true。</returns>
        public bool TryMap(in Vector2 point, out Vector2 axisPoint)
        {
            // 有限性由折线准备阶段统一检查。
            axisPoint = point;
            return true;
        }
    }

    /// <summary>从柱形业务记录中读取类目和值。</summary>
    private sealed class ColumnMapper : IBarPointMapper<Column>
    {
        /// <summary>映射一条柱形记录。</summary>
        /// <param name="point">原始记录。</param>
        /// <param name="category">稳定的类别名称。</param>
        /// <param name="value">原始读数。</param>
        /// <returns>类目存在时返回 true。</returns>
        public bool TryMap(in Column point, out string category, out float value)
        {
            // 只输出当前图种所需的原始类别和数值。
            category = point.Category;
            value = point.Value;
            return category != null;
        }
    }
}

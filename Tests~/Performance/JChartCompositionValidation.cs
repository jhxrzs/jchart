using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using JChart;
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
        var leftGraphic = chart.transform.Find("Air").GetComponent<ChartGeometryGraphic>();
        int leftChanges = 0;
        leftGraphic.RegisterDirtyVerticesCallback(() => leftChanges++);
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
        var batches = layer.GetComponentsInChildren<ChartGeometryGraphic>();

        // 每段线身四个顶点，每个内部急转补三个顶点，批次不能拆开当前图元。
        int lineSegments = data.Length - 1;
        int bevels = lineSegments - 1;
        int expectedVertices = lineSegments * 4 + bevels * 3;
        int expectedIndices = lineSegments * 6 + bevels * 3;
        Check(batches.Length == 2 && batches.All(batch => MeshVertices(batch) is > 0 and <= 60000) &&
            batches.Sum(MeshVertices) == expectedVertices && batches.Sum(MeshIndices) == expectedIndices,
            "超过单块限制的折线保留全部线段和补面，并由两个 Canvas 网格提交");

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
        int budgetVertices = MeshVertices(batches[0]);
        int budgetIndices = MeshIndices(batches[0]);
        int budgetSegments = (budgetIndices - budgetVertices) / 2;
        int bevelVertices = budgetVertices - budgetSegments * 4;
        Check(large.Data.Count == 15003 && budgetSegments is > 0 and <= 499 &&
            budgetIndices - budgetVertices == budgetSegments * 2 && bevelVertices > 0 &&
            bevelVertices % 3 == 0 && bevelVertices / 3 < budgetSegments &&
            largeChart.GetAxis("y").Range == new Vector2(0f, 1f) && !batches[1].isActiveAndEnabled,
            "密集折线按真实线段数遵守显示预算，同时保留补面与完整数据范围");

        // 恢复完整绘制，验证整系列隐藏时的批次状态。
        large.MaxDisplayPoints = 0;
        yield return new WaitForSecondsRealtime(0.14f);
        large.Visible = false;
        yield return new WaitForSecondsRealtime(0.14f);
        Check(!batches[0].isActiveAndEnabled && !batches[1].isActiveAndEnabled, "隐藏密集系列会隐藏全部批次");
        large.Visible = true;
        large.SetPoints(new[] { Vector2.zero, Vector2.one });
        yield return new WaitForSecondsRealtime(0.14f);
        Check(MeshVertices(batches[0]) == 4 && !batches[1].isActiveAndEnabled, "缩小数据会回收多余批次");

        // uGUI 特效会展开线身和补面索引，使用已知三角形总量计算期望。
        const int effectSegments = 6000;
        const int effectBevels = effectSegments - 1;
        const int effectStreamVertices = effectSegments * 6 + effectBevels * 3;
        large.SetPoints(data.Take(effectSegments + 1));
        yield return new WaitForSecondsRealtime(0.14f);
        var shadow = layer.gameObject.AddComponent<UnityEngine.UI.Shadow>();
        yield return new WaitForSecondsRealtime(0.14f);
        VerifyBatches(layer, effectStreamVertices * 2, "大批次 Shadow 保留线身、补面与对应的阴影三角形");

        // Outline 在 Shadow 输出后继续扩张，所有批次仍可提交给 Canvas。
        var outline = layer.gameObject.AddComponent<UnityEngine.UI.Outline>();
        yield return new WaitForSecondsRealtime(0.14f);
        VerifyBatches(layer, effectStreamVertices * 2 * 5, "叠加 Outline 后按真实三角形数量分批");

        // 移除特效恢复紧凑网格，额外的子批次退出当前画面。
        Destroy(outline);
        Destroy(shadow);
        yield return new WaitForSecondsRealtime(0.14f);
        VerifyBatches(layer, effectSegments * 4 + effectBevels * 3, "移除大批次特效后恢复线身和补面的紧凑网格");

        // 验证图形可以独立使用绘图区尺寸，绕过笛卡尔轴绑定。
        Destroy(largeChart.gameObject);
        var independent = CreateChart(canvas.transform);
        independent.AddSeries(new PlotFill());
        yield return new WaitForSecondsRealtime(0.14f);
        Check(independent.GetAxis("x") == null && Vertices(independent, "Plot fill") == 4,
            "非笛卡尔图层无需注册坐标轴便能提交实际网格");

        // 同一几何可以由动态网格提交，也可以经过标准 uGUI 网格效果。
        var fill = independent.transform.Find("Plot fill").GetComponent<ChartGeometryGraphic>();
        var direct = OwnedMesh(fill);
        var submitted = fill.canvasRenderer.GetMesh();
        var positions = submitted ? submitted.vertices : Array.Empty<Vector3>();
        var effect = fill.gameObject.AddComponent<UnityEngine.UI.Shadow>();
        yield return new WaitForSecondsRealtime(0.14f);
        Check(MeshVertices(fill) == 12, "组合图层仍由 uGUI 处理 Shadow 扩展");

        // 移除效果后验证相同的直接几何和动态资源释放。
        Destroy(effect);
        yield return null;
        fill.SetVerticesDirty();
        yield return new WaitForSecondsRealtime(0.14f);
        var restored = fill.canvasRenderer.GetMesh();
        Check(direct && direct.name == "JChart geometry" && OwnedMesh(fill) == direct && restored &&
            positions.Length == 4 && restored.vertices.SequenceEqual(positions),
            "恢复直接提交时复用网格和顶点值");

        // 自定义特效可改动局部深度，Mesh 的包围盒也必须覆盖新顶点。
        fill.gameObject.AddComponent<JChartDepthEffect>();
        yield return new WaitForSecondsRealtime(0.14f);
        var depthMesh = fill.canvasRenderer.GetMesh();
        Check(depthMesh && depthMesh.vertexCount == 6 && depthMesh.bounds.min.z == 2f &&
            depthMesh.bounds.max.z == 4f && Array.Exists(depthMesh.vertices, vertex => vertex.z == 4f),
            "自定义 uGUI 特效的局部深度和网格包围盒保持一致");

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
        return MeshVertices(chart.transform.Find(layer).GetComponent<ChartGeometryGraphic>());
    }

    /// <summary>核对同一图层所有活动批次已经提交的真实网格。</summary>
    /// <param name="layer">拥有实际 Canvas 批次的图层。</param>
    /// <param name="expected">全部活动批次应当提交的顶点总数。</param>
    /// <param name="message">该项回归的具体行为。</param>
    private void VerifyBatches(Transform layer, int expected, string message)
    {
        // 每个实际网格都应在 uGUI 限制内，总量也不能丢失。
        var counts = layer.GetComponentsInChildren<ChartGeometryGraphic>().Select(MeshVertices).ToArray();
        Check(counts.Sum() == expected && counts.All(count => count > 0 && count <= 60000), message);
    }

    /// <summary>获取此图层实际提交的顶点数量。</summary>
    /// <param name="graphic">画布中的系列图形。</param>
    /// <returns>当前实际提交的顶点数量。</returns>
    private static int MeshVertices(ChartGeometryGraphic graphic)
    {
        // 未创建网格时让断言报告零，而非中断整个验证协程。
        var mesh = graphic.canvasRenderer.GetMesh();
        return mesh ? mesh.vertexCount : 0;
    }

    /// <summary>读取此 Canvas 批次实际提交的三角形索引数。</summary>
    /// <param name="graphic">画布中的系列图形。</param>
    /// <returns>当前网格中的有效索引数。</returns>
    private static int MeshIndices(ChartGeometryGraphic graphic)
    {
        // 未提交网格时返回零，由调用方断言预期的数量。
        var mesh = graphic.canvasRenderer.GetMesh();
        return mesh ? (int)mesh.GetIndexCount(0) : 0;
    }

    /// <summary>读取当前图形组件实际拥有的动态网格。</summary>
    /// <param name="graphic">画布中的系列图形。</param>
    /// <returns>图形实际拥有的网格 Unity 对象。</returns>
    private static Mesh OwnedMesh(ChartGeometryGraphic graphic)
    {
        // CanvasRenderer 可给出本次提交内容，复用关系从持有者直接核对。
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var upload = typeof(ChartGeometryGraphic).GetField("_upload", flags).GetValue(graphic);
        return (Mesh)upload.GetType().GetField("_mesh", flags).GetValue(upload);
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

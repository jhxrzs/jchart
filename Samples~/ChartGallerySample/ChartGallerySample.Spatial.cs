using JH;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>展示立体图的真实数据、可旋转视图与投影选择。</summary>
public sealed partial class ChartGallerySample
{
    /// <summary>当前页可能具有的空间观察接口。</summary>
    private IChartSpatialView _spatial;

    /// <summary>当前左键动作是否从可旋转的绘图区开始。</summary>
    private bool _orbiting;

    /// <summary>登记空间柱、饼、轨迹及分层棱锥。</summary>
    private void RegisterSpatialPages()
    {
        // 每页用不同业务方向，鼠标拖动可核对真实深度。
        Register("bar3d", "3D columns", "Output by shift and route · drag to rotate · right click changes projection", BuildBar3D);
        Register("line3d", "3D trajectory", "Survey path with a missing leg · drag to rotate · right click changes projection", BuildLine3D);
        Register("pie3d", "3D ring", "Shipment shares and real sidewalls · drag to rotate · right click changes projection", BuildPie3D);
        Register("pyramid", "3D pyramid", "Capacity tiers by volume · drag to rotate · right click changes projection", BuildPyramid);
    }

    /// <summary>将当前页和空间交互关联。</summary>
    private void BindSpatialPage()
    {
        // 旧视图随页面关闭，继续访问当前绘图区的实际系列。
        _spatial = null;
        _orbiting = false;
        foreach (var series in _plot.Series)
        {
            // 每个空间页独立演示一套可编辑的观察配置。
            if (series is not IChartSpatialView view) continue;
            _spatial = view;
            break;
        }
    }

    /// <summary>以普通鼠标拖动操作在同一三维数据之间切换观察方向。</summary>
    /// <param name="mouse">当前样例输入的鼠标设备。</param>
    /// <returns>正在操作空间画面时返回 true。</returns>
    private bool HandleSpatialInput(Mouse mouse)
    {
        // 二维页面只使用普通鼠标拾取。
        if (_spatial == null) return false;
        bool inside = RectTransformUtility.RectangleContainsScreenPoint(_plotHost, mouse.position.ReadValue());
        var view = _spatial.View;
        if (inside && mouse.rightButton.wasPressedThisFrame)
        {
            // 换投影方式时角度和源数据保持一致。
            _spatial.View = new ChartView3D(view.Yaw, view.Pitch, !view.Perspective);
            ResetDetails();
            return true;
        }

        // 从绘图区开始的拖动可延续到边缘，松手后恢复正常悬停。
        if (!mouse.leftButton.isPressed) _orbiting = false;
        if (mouse.leftButton.wasPressedThisFrame) _orbiting = inside;
        if (!_orbiting) return false;
        var delta = mouse.delta.ReadValue();
        if (!mouse.leftButton.wasPressedThisFrame && delta.sqrMagnitude > 0.001f)
        {
            // 观察旋转只重新提交已有图种的数据几何。
            _spatial.View = new ChartView3D(view.Yaw - delta.x * 0.31f,
                Mathf.Clamp(view.Pitch + delta.y * 0.25f, -85f, 85f), view.Perspective);
        }
        if (_lastSeries != null) ResetDetails();
        return true;
    }

    /// <summary>显示多路线在不同班次中的正负空间柱。</summary>
    /// <param name="chart">画廊当前绘图区。</param>
    private static void BuildBar3D(PlotChart chart)
    {
        // 水平两个方向独立确定柱槽，垂直方向保留正负业务幅值。
        var series = chart.AddSeries(new Bar3DSeries<ChartPoint3D>("shift", "Route output", new SpatialAdapter(),
            new Color32(101, 212, 201, 255)));
        series.SetAxisLabels("Shift", "Output", "Route");
        series.FixedRange = new ChartRange3D(new Vector3(-0.5f, -15, -0.5f), new Vector3(3.5f, 60, 2.5f));
        series.SetFootprint(new Vector2(0.18f, 0.21f));
        var colors = new[] { new Color32(87, 195, 217, 255), new Color32(126, 210, 175, 255), new Color32(243, 177, 113, 255) };

        // 每条路线使用不同颜色，原始记录仍携带实际三维读数。
        for (int route = 0; route < 3; route++)
        {
            // 各班次生成可辨认的高低变化和一个负向测量。
            for (int shift = 0; shift < 4; shift++)
            {
                // 色值着色与业务深度位置保持独立。
                float value = 27f + 19f * Mathf.Sin(1.3f * shift + route) + 5f * route;
                if (shift == 3 && route == 0) value = -8f;
                series.AddPoint(new ChartPoint3D(new Vector3(shift, value, route),
                    $"Route {route + 1}, shift {shift + 1}", 2500 + route * 4 + shift, colors[route]));
            }
        }
    }

    /// <summary>用三维坐标解释一条空间测量路径。</summary>
    /// <param name="chart">画廊当前绘图区。</param>
    private static void BuildLine3D(PlotChart chart)
    {
        // 坐标由路径记录提供，缺测点保留轨迹断裂。
        var series = chart.AddSeries(new Line3DSeries<ChartPoint3D>("survey", "Survey path", new SpatialAdapter(),
            new Color32(96, 225, 203, 255)));
        series.SetAxisLabels("East", "Altitude", "North");
        series.SetStyle(new Color32(96, 225, 203, 255), 3.4f, true);
        series.FixedRange = new ChartRange3D(new Vector3(-3, 0, -3), new Vector3(3, 4.8f, 3));
        for (int index = 0; index <= 28; index++)
        {
            // 两条缺测记录中间不会建立任意空间连接。
            float angle = index * 0.42f;
            var point = index == 13 ? new Vector3(float.NaN, 0, 0) :
                new Vector3(Mathf.Cos(angle) * 2.3f, 0.45f + index * 0.141f, Mathf.Sin(angle) * 2.15f);
            series.AddPoint(new ChartPoint3D(point, $"Survey {index + 1:00}", 2600 + index));
        }
    }

    /// <summary>展示空心份额的顶面、侧面与间隔。</summary>
    /// <param name="chart">画廊当前绘图区。</param>
    private static void BuildPie3D(PlotChart chart)
    {
        // 饼面的实体厚度和内孔会随观察角改变可见轮廓。
        var series = chart.AddSeries(new Pie3DSeries<ChartValue>("tonnage", "Route tonnage", new ChartValueAdapter()));
        series.View = new ChartView3D(15f, -48f, true);
        series.SetShape(0.27f, 0.44f, 3.5f);
        series.AddPoints(new[]
        {
            new ChartValue("Rail", 38, 2701), new ChartValue("Road", 31, 2702),
            new ChartValue("Port", 19, 2703), new ChartValue("Local", 12, 2704)
        });
    }

    /// <summary>按业务量分配四层棱锥的理论体积。</summary>
    /// <param name="chart">画廊当前绘图区。</param>
    private static void BuildPyramid(PlotChart chart)
    {
        // 每个阶段真实占据不同大小的方形截面。
        var series = chart.AddSeries(new Pyramid3DSeries<ChartValue>("capacity", "Depot capacity", new ChartValueAdapter()));
        series.View = new ChartView3D(-32f, -18f, true);
        series.SetStages(PyramidStageMeasure.Volume, 0.024f);
        series.AddPoints(new[]
        {
            new ChartValue("Express", 9, 2801), new ChartValue("Priority", 18, 2802),
            new ChartValue("Regional", 29, 2803), new ChartValue("Bulk", 44, 2804)
        });
    }

    /// <summary>为各三维轴提供直接来自业务样例的位置。</summary>
    private sealed class SpatialAdapter : IChartPoint3DMapper<ChartPoint3D>
    {
        /// <summary>读取带原始身份的三维记录。</summary>
        /// <param name="point">业务记录源。</param>
        /// <param name="value">准备进行独立三维映射的记录。</param>
        /// <returns>原始记录可由三维图形检查时返回 true。</returns>
        public bool TryMap(in ChartPoint3D point, out ChartPoint3D value)
        {
            // 保留具体三维方向与原始颜色给空间图解释。
            value = point;
            return true;
        }
    }
}

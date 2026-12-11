namespace JChart
{
    /// <summary>由观察交互设置不同空间系列的视角。</summary>
    public interface IChartSpatialView
    {
        /// <summary>定义下次空间场景提交使用的观察配置。</summary>
        ChartView3D View { get; set; }
    }
}

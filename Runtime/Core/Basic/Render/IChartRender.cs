namespace JH
{
    /// <summary>
    /// 图表的渲染接口
    /// </summary>
    public interface IChartRender : IChartBase
    {
        /// <summary>
        ///  渲染优先级，数值越小，渲染越靠前
        /// </summary>
        public int Priority { get;  }
        
        /// <summary>
        ///  渲染
        /// </summary>
        public void Render();
    }
}
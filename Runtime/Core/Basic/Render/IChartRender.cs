namespace JH
{
    /// <summary>
    /// 绘制图表局部内容的子组件。
    /// </summary>
    public interface IChartRender : IChartChildComponent
    {
        /// <summary>
        ///  绘制顺序，数值越小越先收到绘制请求。
        /// </summary>
        int Priority { get;  }
        
        /// <summary>
        ///  更新此组件负责的画面。
        /// </summary>
        void Render();
    }
}

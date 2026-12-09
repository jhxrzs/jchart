namespace JH
{
    /// <summary>
    ///  接收折线悬停取样结果的子组件。
    /// </summary>
    public interface IMouseHoverSample : IChartChildComponent
    {
        /// <summary>
        ///  通知组件是否应显示悬停内容。
        /// </summary>
        /// <param name="newHoverState">当前绘图区是否有可显示的悬停采样。</param>
        void OnHoverStateChanged(bool newHoverState);

        /// <summary>
        ///  处理本轮的折线取样结果。
        /// </summary>
        /// <param name="sample">本轮与已显示折线对齐的采样结果。</param>
        void OnSample(LineVertexInfo sample);
    }
}

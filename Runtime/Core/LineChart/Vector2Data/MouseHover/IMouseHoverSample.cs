using System;

namespace JH
{
    /// <summary>
    ///  鼠标悬浮在折线图上时，当前帧的采样数据接口。
    /// </summary>
    public interface IMouseHoverSample:IChartBase
    {
        /// <summary>
        ///  当鼠标悬浮状态改变时调用
        /// </summary>
        /// <param name="newHoverState">当前绘图区是否有可显示的悬停采样。</param>
        void OnHoverStateChanged(bool newHoverState);

        /// <summary>
        ///  当采样时调用
        /// </summary>
        /// <param name="sample">本轮与已显示折线对齐的采样结果。</param>
        void OnSample(LineVertexInfo sample);
    }
}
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
        public void OnHoverStateChanged(bool newHoverState);

        /// <summary>
        ///  当采样时调用
        /// </summary>
        public void OnSample(LineVertexInfo sample);
    }
}
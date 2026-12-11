namespace JChart
{
    /// <summary>
    ///  垂直分割线渲染器
    /// </summary>
    public class VerticalDividingLineRender : BasicDividingLineRender
    {
        /// <summary>此组件绘制纵向分割线。</summary>
        protected override bool IsHorizontal => false;
    }
}
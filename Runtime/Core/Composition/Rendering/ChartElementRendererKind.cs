namespace JH
{
    /// <summary>图元用于直接绘制的 Unity UI 组件种类。</summary>
    public enum ChartElementRendererKind
    {
        /// <summary>由图种提供可编辑的曲线、扇区或多边形轮廓。</summary>
        Shape,

        /// <summary>由 Unity Image 绘制规则矩形、精灵和填充。</summary>
        Image,

        /// <summary>由 TextMeshProUGUI 显示业务标签或刻度文字。</summary>
        Text
    }
}

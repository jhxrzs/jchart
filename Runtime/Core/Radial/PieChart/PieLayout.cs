namespace JChart
{
    /// <summary>饼图对数值与扇区面积的映射方式。</summary>
    public enum PieLayout
    {
        /// <summary>使用相同半径和不同角度表达各项占比。</summary>
        Proportional,

        /// <summary>角度表达占比，半径随数值大小改变。</summary>
        RoseRadius,

        /// <summary>角度均分，扇区面积随数值大小改变。</summary>
        RoseArea
    }
}

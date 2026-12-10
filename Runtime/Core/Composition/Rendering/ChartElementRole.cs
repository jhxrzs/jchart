namespace JH
{
    /// <summary>记录在图表中绘制的一种可独立设置外观的图形。</summary>
    public enum ChartElementRole
    {
        /// <summary>表示类目的一根柱形。</summary>
        Column,

        /// <summary>柱形内按数值重复的符号。</summary>
        Symbol,

        /// <summary>两个数据点之间的线段。</summary>
        Segment,

        /// <summary>一段数据曲线与基线之间的填充。</summary>
        Area,

        /// <summary>表示一条数据记录的标记。</summary>
        Point,

        /// <summary>按角度和半径绘制的扇区或环段。</summary>
        Sector,

        /// <summary>矩阵中代表一条记录的格子。</summary>
        Cell,

        /// <summary>网络图中的节点。</summary>
        Node,

        /// <summary>连接两个网络节点的边。</summary>
        Link,

        /// <summary>表示时间起点和终点的区段。</summary>
        Interval,

        /// <summary>由位置及深度共同确定的物体。</summary>
        SpatialItem,

        /// <summary>表示当前读数的指针或前景。</summary>
        Indicator,

        /// <summary>当前数值所依附的轨道或底板。</summary>
        Track,

        /// <summary>图层中独立显示的参考轮廓、底板或装饰。</summary>
        Decoration,

        /// <summary>坐标轴主体。</summary>
        Axis,

        /// <summary>从刻度延伸到绘图区的参考线。</summary>
        Grid,

        /// <summary>表示一个轴刻度位置的短线。</summary>
        Tick,

        /// <summary>显示数据记录的原生文字图元。</summary>
        Label,

        /// <summary>显示坐标轴刻度的原生文字图元。</summary>
        AxisLabel
    }
}

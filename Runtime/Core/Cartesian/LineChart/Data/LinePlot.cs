using System.Collections.Generic;
using UnityEngine;

namespace JChart
{
    /// <summary>
    ///  供渲染和坐标轴同步读取的折线绘制数据。
    /// </summary>
    internal readonly struct LinePlot
    {
        /// <summary>
        ///  沿折线顺序排列的轴坐标，在下一次准备前保持有效。
        /// </summary>
        internal IReadOnlyList<Vector2> Points { get; }

        /// <summary>
        ///  降采样前的 X 轴最小值与最大值。
        /// </summary>
        internal Vector2 XRange { get; }

        /// <summary>
        ///  降采样前的 Y 轴最小值与最大值。
        /// </summary>
        internal Vector2 YRange { get; }

        /// <summary>
        ///  记录一轮刷新使用的轴数据和范围。
        /// </summary>
        /// <param name="points">准备层持有的有序轴坐标缓冲。</param>
        /// <param name="minimum">本轮双轴范围的下界。</param>
        /// <param name="maximum">本轮双轴范围的上界。</param>
        internal LinePlot(IReadOnlyList<Vector2> points, Vector2 minimum, Vector2 maximum)
        {
            // 坐标轴和折线共享同一轮准备的结果。
            Points = points;
            XRange = new Vector2(minimum.x, maximum.x);
            YRange = new Vector2(minimum.y, maximum.y);
        }
    }
}

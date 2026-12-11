using UnityEngine;

namespace JChart
{
    /// <summary>
    ///  将业务数据转换为折线图坐标轴上的值。
    /// </summary>
    /// <typeparam name="TPoint">保留在图表存储中的业务数据类型。</typeparam>
    public interface ILinePointMapper<TPoint> where TPoint : struct
    {
        /// <summary>
        ///  尝试取得业务记录在数值轴上的两个坐标。
        /// </summary>
        /// <param name="point">要映射的原始数据点。</param>
        /// <param name="axisPoint">映射得到的轴坐标。</param>
        /// <returns>记录可以参与绘制和范围计算时返回 true。</returns>
        /// <remarks>按系列的排序规则读取数据时，生成的 X 值应为非递减顺序。</remarks>
        bool TryMap(in TPoint point, out Vector2 axisPoint);
    }
}

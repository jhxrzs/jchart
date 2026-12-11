using UnityEngine;

namespace JChart
{
    /// <summary>供圆弧、径向布局和命中查询共用的二维数学方法。</summary>
    internal static class RadialMath
    {
        /// <summary>取得下一个角度方向上的单位向量。</summary>
        /// <param name="angle">从局部向右方向逆时针测量的角度。</param>
        /// <returns>对应角度的单位向量。</returns>
        internal static Vector2 Direction(float angle)
        {
            // 统一使用度数配置，各图种共享三角函数换算。
            float radians = angle * Mathf.Deg2Rad;
            return new Vector2(Mathf.Cos(radians), Mathf.Sin(radians));
        }

        /// <summary>在可见的圆环或实心扇区中查找一个位置。</summary>
        /// <param name="point">相对于扇区中心的局部点。</param>
        /// <param name="inner">扇区的内半径。</param>
        /// <param name="outer">扇区的外半径。</param>
        /// <param name="start">扇区的开始角度。</param>
        /// <param name="sweep">带方向的可见角度跨度。</param>
        /// <returns>位置位于扇区几何内部时返回 true。</returns>
        internal static bool Contains(Vector2 point, float inner, float outer, float start, float sweep)
        {
            // 先以半径排除孔洞和图形之外的点。
            float distance = point.sqrMagnitude;
            if (distance < inner * inner || distance > outer * outer || sweep == 0f) return false;
            if (Mathf.Abs(sweep) >= 360f) return true;

            // 与绘制使用同一角度方向，允许区间跨越零度。
            float angle = Mathf.Atan2(point.y, point.x) * Mathf.Rad2Deg;
            float fromStart = sweep < 0f ? Mathf.Repeat(start - angle, 360f) : Mathf.Repeat(angle - start, 360f);
            return fromStart <= Mathf.Abs(sweep);
        }
    }
}

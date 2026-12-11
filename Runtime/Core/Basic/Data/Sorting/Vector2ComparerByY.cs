using System.Collections.Generic;
using UnityEngine;

namespace JChart
{
    /// <summary>
    ///  按 Y 坐标比较二维点。
    /// </summary>
    public class Vector2ComparerByY : IComparer<Vector2>, IEqualityComparer<Vector2>
    {
        /// <summary>
        ///  可重复使用的 Y 坐标比较器。
        /// </summary>
        public static readonly Vector2ComparerByY Comparer = new Vector2ComparerByY();

        /// <summary>
        ///  比较两个点的 Y 坐标。
        /// </summary>
        /// <param name="a">第一个点。</param>
        /// <param name="b">第二个点。</param>
        /// <returns>第一个 Y 坐标较小时为负，相等时为零，较大时为正。</returns>
        public int Compare(Vector2 a, Vector2 b)
        {
            // 按Y值进行比较
            return a.y.CompareTo(b.y);
        }

        /// <summary>判断两个点的 Y 坐标是否相等。</summary>
        /// <param name="a">第一个点。</param>
        /// <param name="b">第二个点。</param>
        /// <returns>Y 坐标相等时返回 true。</returns>
        public bool Equals(Vector2 a, Vector2 b)
        {
            // 只比较Y值是否相等
            return a.y.Equals(b.y);
        }

        /// <summary>计算点的哈希码。</summary>
        /// <param name="obj">要计算哈希码的点。</param>
        /// <returns>该点 Y 坐标的哈希码。</returns>
        public int GetHashCode(Vector2 obj)
        {
            // 使用Y值的哈希码作为对象的哈希码
            return obj.y.GetHashCode();
        }
    }
}
using System.Collections.Generic;
using UnityEngine;

namespace JChart
{
    /// <summary>
    ///  按 X 坐标比较二维点。
    /// </summary>
    public class Vector2ComparerByX: IComparer<Vector2>,IEqualityComparer<Vector2>
    {
        /// <summary>
        ///  可重复使用的 X 坐标比较器。
        /// </summary>
        public static readonly Vector2ComparerByX Comparer = new Vector2ComparerByX();
        
        /// <summary>
        ///  比较两个点的 X 坐标。
        /// </summary>
        /// <param name="a">第一个点。</param>
        /// <param name="b">第二个点。</param>
        /// <returns>第一个 X 坐标较小时为负，相等时为零，较大时为正。</returns>
        public int Compare(Vector2 a, Vector2 b)
        {
            // 按X值进行比较
            return a.x.CompareTo(b.x);
        }

        /// <summary>判断两个点的 X 坐标是否相等。</summary>
        /// <param name="a">第一个点。</param>
        /// <param name="b">第二个点。</param>
        /// <returns>X 坐标相等时返回 true。</returns>
        public bool Equals(Vector2 a, Vector2 b)
        {
            // 只比较X值是否相等
            return a.x.Equals(b.x);
        }

        /// <summary>计算点的哈希码。</summary>
        /// <param name="obj">要计算哈希码的点。</param>
        /// <returns>该点 X 坐标的哈希码。</returns>
        public int GetHashCode(Vector2 obj)
        {
            // 使用X值的哈希码作为对象的哈希码
            return obj.x.GetHashCode();
        }
    }
}
using UnityEngine;

namespace JChart
{
    /// <summary>共用柱形布局输出的数值矩形。</summary>
    internal readonly struct BarColumn
    {
        /// <summary>类目槽的实际轴值。</summary>
        internal readonly float Category;

        /// <summary>该柱形对应的业务记录。</summary>
        internal readonly BarValue Origin;

        /// <summary>数值矩形的一角。</summary>
        internal readonly Vector2 Start;

        /// <summary>数值矩形的对角。</summary>
        internal readonly Vector2 End;

        /// <summary>建立一个按类目排列的数值柱段。</summary>
        /// <param name="category">类目位置。</param>
        /// <param name="origin">源记录。</param>
        /// <param name="start">数值矩形第一角。</param>
        /// <param name="end">数值矩形对角。</param>
        internal BarColumn(float category, BarValue origin, Vector2 start, Vector2 end)
        {
            // 将绘制数值与原始记录一起保存到本轮柱槽。
            Category = category;
            Origin = origin;
            Start = start;
            End = end;
        }
    }
}

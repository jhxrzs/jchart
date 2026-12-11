using System;
using System.Collections.Generic;
using UnityEngine;

namespace JChart
{
    /// <summary>
    ///  按 Y 坐标排序的二维数据处理器。
    /// </summary>
    [Serializable]
    public class SortByY : BasicSort<Vector2>, ISort<Vector2>
    {
        /// <summary>按 Y 坐标比较二维点。</summary>
        public override IComparer<Vector2> Comparer => Vector2ComparerByY.Comparer;
    }
}
using System;
using System.Collections.Generic;
using UnityEngine;

namespace JH
{
    /// <summary>
    ///  折线图数据处理器，按X值排序
    /// </summary>
    [Serializable]
    public class SortByX : BasicSort<Vector2>, ISort<Vector2>
    {
        public override IComparer<Vector2> Comparer => Vector2ComparerByX.Comparer;
    }
}
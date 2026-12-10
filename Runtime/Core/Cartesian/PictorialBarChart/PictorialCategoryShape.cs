using System;
using UnityEngine;

namespace JH
{
    /// <summary>在象形柱中为一个类目的柱形指定重复符号。</summary>
    [Serializable]
    public struct PictorialCategoryShape
    {
        /// <summary>需要使用独立符号轮廓的类目。</summary>
        [SerializeField] private string category;

        /// <summary>这个类目采用的轮廓。</summary>
        [SerializeField] private PictorialSymbol symbol;

        /// <summary>需要使用独立符号轮廓的类目。</summary>
        public string Category => category;

        /// <summary>这个类目采用的轮廓。</summary>
        public PictorialSymbol Symbol => symbol;

        /// <summary>指定一个类目使用的符号形状。</summary>
        /// <param name="category">柱形使用的稳定类目标识。</param>
        /// <param name="symbol">该类目下的默认符号轮廓。</param>
        public PictorialCategoryShape(string category, PictorialSymbol symbol)
        {
            // 将轮廓绑定到类目标识，允许类目改变显示次序。
            this.category = category;
            this.symbol = symbol;
        }
    }
}

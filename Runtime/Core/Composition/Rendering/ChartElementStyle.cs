using System;
using UnityEngine;

namespace JH
{
    /// <summary>保存某个具体图元所使用的外观设置。</summary>
    [Serializable]
    public struct ChartElementStyle
    {
        /// <summary>这个设置所对应的记录和绘图用途。</summary>
        [SerializeField] private ChartElementKey key;

        /// <summary>该图元对系列默认外观的覆盖。</summary>
        [SerializeField] private ChartElementAppearance appearance;

        /// <summary>这个设置所对应的记录和绘图用途。</summary>
        public ChartElementKey Key => key;

        /// <summary>该图元对系列默认外观的覆盖。</summary>
        public ChartElementAppearance Appearance => appearance;

        /// <summary>为一个图元保存自己的外观。</summary>
        /// <param name="key">当前图表内的图元身份。</param>
        /// <param name="appearance">该图元的可选颜色、材质和形状。</param>
        public ChartElementStyle(ChartElementKey key, ChartElementAppearance appearance)
        {
            // 配置与业务标识一起保存，供运行时直接查找。
            this.key = key;
            this.appearance = appearance;
        }
    }
}

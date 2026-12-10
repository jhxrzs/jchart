using System;
using UnityEngine;

namespace JH
{
    /// <summary>在 Inspector 中输入的类目身份和显示名称。</summary>
    [Serializable]
    public struct ChartCategoryDefinition
    {
        /// <summary>系列记录引用的类目标识。</summary>
        [SerializeField] private string id;

        /// <summary>坐标轴上显示的名称。</summary>
        [SerializeField] private string label;

        /// <summary>为坐标轴指定一个可显示的类目。</summary>
        /// <param name="id">系列记录引用的类目标识。</param>
        /// <param name="label">坐标轴上显示的名称。</param>
        public ChartCategoryDefinition(string id, string label)
        {
            // 显示名称与业务标识可以独立修改。
            this.id = id;
            this.label = label;
        }

        /// <summary>生成供图表布局使用的类目。</summary>
        /// <returns>使用原有类目身份规则的记录。</returns>
        internal ChartCategory CreateCategory()
        {
            // 使用坐标轴现有的身份校验。
            return new ChartCategory(id, label);
        }
    }
}

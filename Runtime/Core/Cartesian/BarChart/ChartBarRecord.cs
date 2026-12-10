using System;
using UnityEngine;

namespace JH
{
    /// <summary>Inspector 中的一条类目和数值记录。</summary>
    [Serializable]
    public struct ChartBarRecord
    {
        /// <summary>重排或刷新后仍指向这条记录的身份。</summary>
        [SerializeField] private long id;

        /// <summary>柱槽所在的稳定类目标识。</summary>
        [SerializeField] private string category;

        /// <summary>需要沿数值轴显示的柱值。</summary>
        [SerializeField] private float value;

        /// <summary>重排或刷新后仍指向这条记录的身份。</summary>
        public long Id => id;

        /// <summary>柱槽所在的稳定类目标识。</summary>
        public string Category => category;

        /// <summary>需要沿数值轴显示的柱值。</summary>
        public float Value => value;

        /// <summary>创建类目轴上的一个数值输入。</summary>
        /// <param name="id">此系列中的稳定记录标识。</param>
        /// <param name="category">当前柱槽关联的类目标识。</param>
        /// <param name="value">当前柱形的数值。</param>
        public ChartBarRecord(long id, string category, float value)
        {
            // 每条记录同时保留位置和业务身份。
            this.id = id;
            this.category = category;
            this.value = value;
        }
    }
}

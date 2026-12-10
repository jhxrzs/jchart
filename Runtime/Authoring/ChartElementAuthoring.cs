#if UNITY_EDITOR
using UnityEngine;

namespace JH
{
    /// <summary>保存一个可在 Hierarchy 中选中的数据图元及其外观。</summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("JH Chart/Authoring/Chart Element Authoring")]
    public sealed class ChartElementAuthoring : MonoBehaviour
    {
        /// <summary>图元绑定的记录、用途和重复序号。</summary>
        [SerializeField] private ChartElementKey key;

        /// <summary>图元使用的独立颜色、材质或图种形状。</summary>
        [SerializeField] private ChartElementAppearance appearance;

        /// <summary>图元绑定的记录、用途和重复序号。</summary>
        public ChartElementKey Key => key;

        /// <summary>图元使用的独立颜色、材质或图种形状。</summary>
        public ChartElementAppearance Appearance => appearance;

        /// <summary>为一个编辑对象指派具体的图元和可选外观。</summary>
        /// <param name="key">使用业务记录标识定位的图元。</param>
        /// <param name="appearance">覆盖这个图元默认样式的设置。</param>
        public void Configure(ChartElementKey key, ChartElementAppearance appearance = default)
        {
            // 一起保存图元身份和外观，独立于它的显示名称。
            this.key = key;
            this.appearance = appearance;
        }
    }
}
#endif

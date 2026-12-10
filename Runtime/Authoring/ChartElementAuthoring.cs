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

        /// <summary>是否为 Image 记录过图种自动分配的颜色。</summary>
        [SerializeField, HideInInspector] private bool hasDefaultImageColor;

        /// <summary>图种上一次交给真正绘制组件的默认颜色。</summary>
        [SerializeField, HideInInspector] private Color32 defaultImageColor;

        /// <summary>图元绑定的记录、用途和重复序号。</summary>
        public ChartElementKey Key => key;

        /// <summary>图元使用的独立颜色、材质或图种形状。</summary>
        public ChartElementAppearance Appearance => appearance;

        /// <summary>检查原生图像是否仍然使用系列提供的默认颜色。</summary>
        /// <param name="color">当前 Image 组件的真实颜色。</param>
        /// <returns>图像尚未由用户单独着色时返回 true。</returns>
        public bool UsesDefaultImageColor(Color32 color) => hasDefaultImageColor && color.Equals(defaultImageColor);

        /// <summary>保存图种本轮为 Image 提供的默认颜色。</summary>
        /// <param name="color">实际写到原生图像上的默认颜色。</param>
        public void SetDefaultImageColor(Color32 color)
        {
            // 下次预览比较作者看到的颜色，区分手动修改和数据着色。
            hasDefaultImageColor = true;
            defaultImageColor = color;
        }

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

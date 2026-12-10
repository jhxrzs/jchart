#if UNITY_EDITOR
using TMPro;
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

        /// <summary>是否为原生图像或文字记录过图表自动分配的颜色。</summary>
        [SerializeField, HideInInspector] private bool hasDefaultImageColor;

        /// <summary>图种上一次交给真正绘制组件的默认颜色。</summary>
        [SerializeField, HideInInspector] private Color32 defaultImageColor;

        /// <summary>文字组件是否已经收到一次默认排版。</summary>
        [SerializeField, HideInInspector] private bool labelLaidOut;

        /// <summary>图表上一次为该文本选择的字体。</summary>
        [SerializeField, HideInInspector] private TMP_FontAsset defaultLabelFont;

        /// <summary>图表上一次为该文本选择的字号。</summary>
        [SerializeField, HideInInspector] private float defaultLabelSize;

        /// <summary>图表上一次为该文本选择的对齐方式。</summary>
        [SerializeField, HideInInspector] private TextAlignmentOptions defaultLabelAlignment;

        /// <summary>图元绑定的记录、用途和重复序号。</summary>
        public ChartElementKey Key => key;

        /// <summary>图元使用的独立颜色、材质或图种形状。</summary>
        public ChartElementAppearance Appearance => appearance;

        /// <summary>检查实际图像或文字是否仍然使用图表的默认颜色。</summary>
        /// <param name="color">该原生组件上当前设置的真实颜色。</param>
        /// <returns>尚未单独着色时返回 true。</returns>
        public bool UsesDefaultColor(Color32 color) => hasDefaultImageColor && color.Equals(defaultImageColor);

        /// <summary>保存图表本轮为实际绘制组件提供的默认颜色。</summary>
        /// <param name="color">写到原生组件上的默认颜色。</param>
        public void SetDefaultColor(Color32 color)
        {
            // 下次预览比较作者看到的颜色，区分手动修改和数据着色。
            hasDefaultImageColor = true;
            defaultImageColor = color;
        }

        /// <summary>将排版默认值提供给尚未被单独编辑的真实文本组件。</summary>
        /// <param name="label">由此图元实际显示文字的组件。</param>
        /// <param name="font">图表本轮为该标签提供的默认字体。</param>
        /// <param name="size">图表本轮为该标签提供的默认字号。</param>
        /// <param name="alignment">当前投影使用的默认对齐。</param>
        /// <param name="color">图表本轮提供的默认颜色。</param>
        public void ApplyLabelDefaults(TextMeshProUGUI label, TMP_FontAsset font, float size,
            TextAlignmentOptions alignment, Color32 color)
        {
            // 字体被作者换过或与独立材质绑定时保持组件上的真实设置。
            if (!labelLaidOut || (label.font == defaultLabelFont && label.font &&
                label.fontSharedMaterial == label.font.material))
            {
                // 只给未独立编辑的文字更新图表默认字体。
                if (font && label.font != font) label.font = font;
                defaultLabelFont = label.font;
            }

            // 字号与对齐分别读取自己的实际值，作者可以只修改其中一项。
            if (!labelLaidOut || Mathf.Approximately(label.fontSize, defaultLabelSize))
            {
                // 未覆盖字号的标签继续使用当前图种给出的大小。
                label.fontSize = size;
                defaultLabelSize = size;
            }
            if (!labelLaidOut || label.alignment == defaultLabelAlignment)
            {
                // 移动刻度方向时，只有默认对齐需要跟随布局。
                label.alignment = alignment;
                defaultLabelAlignment = alignment;
            }
            if (!labelLaidOut || UsesDefaultColor(label.color))
            {
                // 数据默认色与在 TMP Inspector 选择的单独颜色分别保存。
                label.color = color;
                SetDefaultColor(color);
            }
            labelLaidOut = true;
        }

        /// <summary>读取作者在原生文本组件上设置的独立排版。</summary>
        /// <param name="label">为这一记录直接绘制文字的实际组件。</param>
        /// <returns>相对于图表默认字体、字号和对齐方式的修改。</returns>
        public ChartLabelAppearance ReadLabelAppearance(TextMeshProUGUI label)
        {
            // 文本在图表里首次出现前没有可比较的默认排版。
            return labelLaidOut ? new ChartLabelAppearance(label, defaultLabelFont, defaultLabelSize,
                defaultLabelAlignment) : default;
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

using System;
using TMPro;
using UnityEngine;

namespace JH
{
    /// <summary>保存一个原生文字图元在编辑器中选择的独立排版。</summary>
    [Serializable]
    public struct ChartLabelAppearance
    {
        /// <summary>用户指定的独立字体资产。</summary>
        [SerializeField] private TMP_FontAsset font;

        /// <summary>用户指定的字号，零表示读取图表给出的字号。</summary>
        [SerializeField] private float size;

        /// <summary>是否单独设置当前标签的对齐方式。</summary>
        [SerializeField] private bool overrideAlignment;

        /// <summary>文字在当前矩形中的对齐方式。</summary>
        [SerializeField] private TextAlignmentOptions alignment;

        /// <summary>原生文字组件使用的字形样式。</summary>
        [SerializeField] private FontStyles style;

        /// <summary>供当前文字使用的独立字体资产。</summary>
        internal TMP_FontAsset Font => font;

        /// <summary>字号是否继续跟随图表的当前布局。</summary>
        internal bool UsesDefaultSize => size <= 0f;

        /// <summary>对齐方式是否继续跟随图表的当前布局。</summary>
        internal bool UsesDefaultAlignment => !overrideAlignment;

        /// <summary>是否有实际改变文本自然样式的设定。</summary>
        internal bool HasOverride => font || size > 0f || overrideAlignment || style != FontStyles.Normal;

        /// <summary>读取实际文字对象上独立于数据布局的设置。</summary>
        /// <param name="label">提供原生样式的文本组件。</param>
        /// <param name="defaultFont">图表为此文字提供的字体。</param>
        /// <param name="defaultSize">图表为此文字提供的字号。</param>
        /// <param name="defaultAlignment">图表为此文字提供的对齐方式。</param>
        public ChartLabelAppearance(TextMeshProUGUI label, TMP_FontAsset defaultFont, float defaultSize,
            TextAlignmentOptions defaultAlignment)
        {
            // 只有作者单独改过的文字样式才进入可保存的覆盖。
            font = label.font == defaultFont ? null : label.font;
            size = Mathf.Approximately(label.fontSize, defaultSize) ? 0f : label.fontSize;
            overrideAlignment = label.alignment != defaultAlignment;
            alignment = overrideAlignment ? label.alignment : default;
            style = label.fontStyle;
        }

        /// <summary>在实际用于绘制的文字组件上还原保存过的排版。</summary>
        /// <param name="label">接收排版设置的原生文本组件。</param>
        /// <param name="defaultFont">当前图表字体。</param>
        /// <param name="defaultSize">图种给当前标签的字号。</param>
        /// <param name="defaultAlignment">当前布局使用的默认对齐方式。</param>
        internal void Apply(TextMeshProUGUI label, TMP_FontAsset defaultFont, float defaultSize,
            TextAlignmentOptions defaultAlignment)
        {
            // 独立字体先于文本材质应用，保留 TextMeshPro 的实际字体图集。
            var selectedFont = font ? font : defaultFont;
            if (selectedFont) label.font = selectedFont;
            label.fontSize = size > 0f ? size : defaultSize;
            label.alignment = overrideAlignment ? alignment : defaultAlignment;
            label.fontStyle = style;
        }

        /// <summary>将资产引用从需要直接计算摘要的排版设置中移出。</summary>
        /// <returns>保留非资产字段的副本。</returns>
        internal ChartLabelAppearance WithoutAssetReferences()
        {
            // 资产身份由定义编译器以独立的持久资源标识写入。
            var result = this;
            result.font = null;
            return result;
        }
    }
}

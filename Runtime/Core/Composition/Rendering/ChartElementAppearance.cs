using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace JH
{
    /// <summary>保存某个图元的颜色、材质、形状和可见状态。</summary>
    [Serializable]
    public struct ChartElementAppearance
    {
        /// <summary>是否使用这里设置的颜色。</summary>
        [SerializeField] private bool overrideColor;

        /// <summary>替换图种着色规则的颜色。</summary>
        [SerializeField] private Color32 color;

        /// <summary>图元直接引用的项目材质。</summary>
        [SerializeField] private Material material;

        /// <summary>是否使用这里设置的形状。</summary>
        [SerializeField] private bool overrideShape;

        /// <summary>由图种解释的形状编号。</summary>
        [SerializeField] private int shape;

        /// <summary>矩形柱绘制时使用的贴图精灵。</summary>
        [SerializeField] private Sprite columnSprite;

        /// <summary>矩形柱内的精灵是否保持源图宽高比。</summary>
        [SerializeField] private bool preserveSpriteAspect;

        /// <summary>该记录的图元是否从绘制和拾取中隐藏。</summary>
        [SerializeField] private bool hidden;


        /// <summary>是否使用单个 Graphic 设置的整体色调。</summary>
        [SerializeField] private bool overrideTint;

        /// <summary>与图种原有颜色相乘的组件色调。</summary>
        [SerializeField] private Color graphicTint;

        /// <summary>是否保存了原生 Image 的显示参数。</summary>
        [SerializeField] private bool hasImageSettings;

        /// <summary>原生 Image 的显示参数。</summary>
        [SerializeField] private ChartImageAppearance imageSettings;

        /// <summary>由原生 TextMeshProUGUI 持有的独立排版。</summary>
        [SerializeField] private ChartLabelAppearance labelSettings;

        /// <summary>是否在原生 uGUI 射线检测中纳入这个图形。</summary>
        [SerializeField] private bool raycastTarget;

        /// <summary>是否关闭了原生图形的遮罩支持。</summary>
        [SerializeField] private bool ignoreMask;

        /// <summary>图元使用的覆盖颜色，空值表示沿用图种颜色。</summary>
        public Color32? Color => overrideColor ? color : (Color32?)null;

        /// <summary>图元直接引用的项目材质。</summary>
        public Material Material => material;

        /// <summary>由图种解释的可选形状编号。</summary>
        public int? Shape => overrideShape ? shape : (int?)null;

        /// <summary>矩形柱绘制时使用的可选贴图精灵。</summary>
        public Sprite ColumnSprite => columnSprite;

        /// <summary>在矩形柱内居中显示时是否保持精灵的宽高比。</summary>
        public bool PreserveSpriteAspect => preserveSpriteAspect;

        /// <summary>该记录的图元是否从绘制和拾取中隐藏。</summary>
        public bool Hidden => hidden;

        /// <summary>此配置是否会改变默认外观或可见性。</summary>
        public bool HasOverride => overrideColor || material || overrideShape || columnSprite || hidden ||
            overrideTint || hasImageSettings || labelSettings.HasOverride || raycastTarget || ignoreMask;

        /// <summary>当前标签使用的独立排版。</summary>
        internal ChartLabelAppearance LabelSettings => labelSettings;

        /// <summary>编译定义中这个文字图元引用的项目字体。</summary>
        public TMP_FontAsset LabelFont => labelSettings.Font;

        /// <summary>原生 Graphic 与图种颜色相乘的整体色调。</summary>
        internal Color GraphicTint => overrideTint ? graphicTint : UnityEngine.Color.white;

        /// <summary>这个图元是否参加原生 uGUI 射线检测。</summary>
        internal bool RaycastTarget => raycastTarget;

        /// <summary>这个图元是否接收父对象的 Unity 遮罩。</summary>
        internal bool Maskable => !ignoreMask;

        /// <summary>设置一个图元所使用的可选外观。</summary>
        /// <param name="color">替换图种着色规则的颜色。</param>
        /// <param name="material">图元引用的 uGUI 材质。</param>
        /// <param name="shape">由图种解释的形状编号。</param>
        public ChartElementAppearance(Color32? color = null, Material material = null, int? shape = null)
        {
            // 把可选值拆成值和启用状态，供 Unity 序列化保存。
            overrideColor = color.HasValue;
            this.color = color.GetValueOrDefault();
            this.material = material;
            overrideShape = shape.HasValue;
            this.shape = shape.GetValueOrDefault();

            // 其他图种和历史配置沿用可见、无精灵的默认值。
            columnSprite = null;
            preserveSpriteAspect = false;
            hidden = false;

            // 只有实际读取过的原生组件才保存其覆盖设置。
            overrideTint = false;
            graphicTint = default;
            hasImageSettings = false;
            imageSettings = default;
            labelSettings = default;
            raycastTarget = false;
            ignoreMask = false;
        }

        /// <summary>保存普通矩形柱从实际 uGUI Image 读取的绘制状态。</summary>
        /// <param name="color">Image 写入顶点的颜色。</param>
        /// <param name="material">Image 显式引用的项目材质。</param>
        /// <param name="sprite">绘制在柱形内的可选精灵。</param>
        /// <param name="preserveAspect">是否按精灵的比例在柱形内居中。</param>
        /// <param name="hidden">当前柱形是否关闭绘制。</param>
        /// <returns>能由现有柱形系列批量绘制的外观。</returns>
        public static ChartElementAppearance FromColumnImage(Color32 color, Material material, Sprite sprite,
            bool preserveAspect, bool hidden)
        {
            // 原生图形提供全部外观，柱形仍使用业务记录计算布局。
            return new ChartElementAppearance(color, material)
            {
                columnSprite = sprite,
                preserveSpriteAspect = sprite && preserveAspect,
                hidden = hidden
            };
        }

        /// <summary>在现有数据图元样式上保存实际组件中的渲染设置。</summary>
        /// <param name="graphic">图元自己用于显示的组件。</param>
        /// <param name="material">该组件显式分配的项目材质。</param>
        /// <param name="usesAutomaticColor">是否沿用图表为原生图像或文本给出的默认颜色。</param>
        /// <returns>由 Player 安装到同类真实组件上的全部外观。</returns>
        public ChartElementAppearance WithGraphic(MaskableGraphic graphic, Material material, bool usesAutomaticColor)
        {
            // 数据决定形状，真实组件决定自己的材质和可见性。
            var result = this;
            result.material = material;
            result.hidden = !graphic.enabled || !graphic.gameObject.activeSelf;
            result.raycastTarget = graphic.raycastTarget;
            result.ignoreMask = !graphic.maskable;

            // 标准图像可以完整使用 Unity 所有原生精灵显示方式。
            if (graphic is Image image)
            {
                // 默认数据颜色仍可以随着实时热力值和系列颜色继续变化。
                result.overrideColor = !usesAutomaticColor;
                result.color = usesAutomaticColor ? default : (Color32)image.color;
                result.columnSprite = image.overrideSprite;
                result.preserveSpriteAspect = image.preserveAspect;
                var settings = new ChartImageAppearance(image);
                result.hasImageSettings = !settings.IsDefault;
                result.imageSettings = settings.IsDefault ? default : settings;
            }
            else if (graphic is TextMeshProUGUI)
            {
                // 原生文本颜色直接作用到字形顶点。
                result.overrideColor = !usesAutomaticColor;
                result.color = usesAutomaticColor ? default : (Color32)graphic.color;
            }
            else
            {
                // 多色图元上的独立颜色作为乘色，保留图种内部的色带、立体明暗和渐变。
                result.overrideTint = graphic.color != UnityEngine.Color.white;
                result.graphicTint = result.overrideTint ? graphic.color : default;
            }
            return result;
        }

        /// <summary>保存文字图元在实际文本组件上的字体、字号和其他排版设置。</summary>
        /// <param name="label">相对于图表默认排版的独立修改。</param>
        /// <returns>包含文本实际设置的图元外观。</returns>
        public ChartElementAppearance WithLabel(ChartLabelAppearance label)
        {
            // 资源外观和数据关联与图像及轮廓共用同一个定义。
            var result = this;
            result.labelSettings = label;
            return result;
        }

        /// <summary>取得可独立计算摘要的图元设置，不含 Unity 资源引用。</summary>
        /// <returns>保留外观设置的副本，材质和精灵由调用者另外计算。</returns>
        public ChartElementAppearance WithoutAssetReferences()
        {
            // 摘要不能含有跨 Unity 会话变化的对象引用编号。
            var result = this;
            result.material = null;
            result.columnSprite = null;
            result.labelSettings = result.labelSettings.WithoutAssetReferences();
            return result;
        }

        /// <summary>恢复保存时这枚图像真实使用的精灵、显示方式和填充。</summary>
        /// <param name="image">当前负责绘制这个数据图元的 Image。</param>
        internal void ApplyImage(Image image)
        {
            // 先绑定精灵，再让 Unity 根据自己的显示设置生成顶点。
            image.sprite = columnSprite;
            if (hasImageSettings) imageSettings.Apply(image);
            else image.preserveAspect = preserveSpriteAspect;
        }
    }
}

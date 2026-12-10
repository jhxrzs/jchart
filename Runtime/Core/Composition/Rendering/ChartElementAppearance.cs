using System;
using UnityEngine;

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
        public bool HasOverride => overrideColor || material || overrideShape || columnSprite || hidden;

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
    }
}

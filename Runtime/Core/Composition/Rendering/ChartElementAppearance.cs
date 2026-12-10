using System;
using UnityEngine;

namespace JH
{
    /// <summary>为一个图元指定颜色、uGUI 材质和图种定义的可选形状。</summary>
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

        /// <summary>图元使用的覆盖颜色，空值表示沿用图种颜色。</summary>
        public Color32? Color => overrideColor ? color : (Color32?)null;

        /// <summary>图元直接引用的项目材质。</summary>
        public Material Material => material;

        /// <summary>由图种解释的可选形状编号。</summary>
        public int? Shape => overrideShape ? shape : (int?)null;

        /// <summary>此配置是否会改变默认外观。</summary>
        public bool HasOverride => overrideColor || material || overrideShape;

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
        }
    }
}

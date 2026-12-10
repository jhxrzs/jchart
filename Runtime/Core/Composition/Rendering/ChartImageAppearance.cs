using System;
using UnityEngine;
using UnityEngine.UI;

namespace JH
{
    /// <summary>从真实 Image 保存的精灵、贴图方式和填充状态。</summary>
    [Serializable]
    public struct ChartImageAppearance
    {
        /// <summary>Image 按简单、九宫格、平铺或填充方式显示精灵。</summary>
        [SerializeField] private Image.Type type;

        /// <summary>Image 是否保留精灵宽高比。</summary>
        [SerializeField] private bool preserveAspect;

        /// <summary>九宫格和平铺是否绘制中间区域。</summary>
        [SerializeField] private bool fillCenter;

        /// <summary>填充按水平、垂直或径向计算。</summary>
        [SerializeField] private Image.FillMethod fillMethod;

        /// <summary>填充从所选方向的哪一端起步。</summary>
        [SerializeField] private int fillOrigin;

        /// <summary>填充部分占完整图形的比例。</summary>
        [SerializeField] private float fillAmount;

        /// <summary>径向填充是否按顺时针增加。</summary>
        [SerializeField] private bool fillClockwise;

        /// <summary>简单图像是否使用精灵自己的网格。</summary>
        [SerializeField] private bool useSpriteMesh;

        /// <summary>九宫格和平铺纹理的像素比例。</summary>
        [SerializeField] private float pixelsPerUnitMultiplier;

        /// <summary>当前设置是否等于 Unity Image 刚创建时的标准参数。</summary>
        internal bool IsDefault => type == Image.Type.Simple && !preserveAspect && fillCenter &&
            fillMethod == Image.FillMethod.Radial360 && fillOrigin == 0 && fillAmount == 1f &&
            fillClockwise && !useSpriteMesh && pixelsPerUnitMultiplier == 1f;

        /// <summary>读取 Image 当前独立使用的显示参数。</summary>
        /// <param name="image">负责绘制该图元的标准 Image。</param>
        public ChartImageAppearance(Image image)
        {
            // 读取 Unity 的原生设置，保留图元脚本和用户通过 Inspector 设置的值。
            type = image.type;
            preserveAspect = image.preserveAspect;
            fillCenter = image.fillCenter;
            fillMethod = image.fillMethod;
            fillOrigin = image.fillOrigin;
            fillAmount = image.fillAmount;
            fillClockwise = image.fillClockwise;
            useSpriteMesh = image.useSpriteMesh;
            pixelsPerUnitMultiplier = image.pixelsPerUnitMultiplier;
        }

        /// <summary>把已保存的显示参数应用到运行中真正绘制图元的 Image。</summary>
        /// <param name="image">与源图元对应的运行时图像。</param>
        internal void Apply(Image image)
        {
            // 先设置类型和模式，因为 Unity 在切换填充模式时会更新起点。
            image.type = type;
            image.fillMethod = fillMethod;
            image.fillOrigin = fillOrigin;
            image.fillAmount = fillAmount;
            image.fillClockwise = fillClockwise;

            // 其余属性直接使用同一套 Unity 绘制实现。
            image.preserveAspect = preserveAspect;
            image.fillCenter = fillCenter;
            image.useSpriteMesh = useSpriteMesh;
            image.pixelsPerUnitMultiplier = pixelsPerUnitMultiplier;
        }
    }
}

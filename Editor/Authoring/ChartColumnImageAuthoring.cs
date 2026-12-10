using System;
using UnityEditor;
using UnityEngine.UI;

namespace JH
{
    /// <summary>从实际绘制普通柱形的 uGUI Image 读取运行时可用的样式。</summary>
    internal static class ChartColumnImageAuthoring
    {
        /// <summary>查找普通柱形编辑对象自己持有的图像组件。</summary>
        /// <param name="element">需要读取绘制方式的图元。</param>
        /// <returns>柱形自己的原生图像，未配置时返回空值。</returns>
        internal static Image Find(ChartElementAuthoring element)
        {
            // 其他图种保留各自的几何和外观入口。
            return element.Key.Role == ChartElementRole.Column ? element.GetComponent<Image>() : null;
        }

        /// <summary>将一个真实图像组件的颜色、纹理和显隐转换为普通柱形外观。</summary>
        /// <param name="image">所属柱形在 Scene 视图中实际绘制的组件。</param>
        /// <returns>能够由批量柱形网格重现的绘制状态。</returns>
        internal static ChartElementAppearance Read(Image image)
        {
            // 读取真实采样的精灵，并校验本批量矩形路径可以重现的绘制模式。
            var sprite = image.overrideSprite;
            if (sprite && (image.type != Image.Type.Simple || image.useSpriteMesh || sprite.associatedAlphaSplitTexture))
                throw new InvalidOperationException($"{image.name} 的柱形图像需要使用 Simple 模式的单纹理矩形精灵。");
            if (sprite && !EditorUtility.IsPersistent(sprite))
                throw new InvalidOperationException($"{image.name} 请使用已保存到项目中的精灵。");

            // Image 未配置自定义材质时返回 Unity 的默认材质，运行时继续采用图层的默认设置。
            var material = image.material;
            if (material == image.defaultMaterial) material = null;

            // 使用组件自身和柱形对象的开关，不把整张预览图表的停用状态编入定义。
            bool hidden = !image.enabled || !image.gameObject.activeSelf;
            return ChartElementAppearance.FromColumnImage(image.color, material, sprite, image.preserveAspect, hidden);
        }
    }
}

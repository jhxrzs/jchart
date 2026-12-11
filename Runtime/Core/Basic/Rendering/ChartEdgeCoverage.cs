using UnityEngine;

namespace JChart
{
    /// <summary>JChart 内置材质的边缘抗锯齿设置。</summary>
    public static class ChartEdgeCoverage
    {
        /// <summary>同时用于运行时全局设置和材质检查器的关闭关键字。</summary>
        private const string DisableKeyword = "JCHART_EDGE_COVERAGE_OFF";

        /// <summary>单侧允许的最大局部外扩距离，与 ChartEdgeCoverage.cginc 中的上限一致。</summary>
        internal const float MaximumLocalExpansion = 8f;

        /// <summary>全局是否允许 JChart 内置材质使用抗锯齿。材质可以单独关闭。</summary>
        public static bool Enabled
        {
            // 全局关闭关键字直接控制同一着色器的普通渲染变体。
            get => !Shader.IsKeywordEnabled(DisableKeyword);
            set
            {
                // 切换关键字时保留材质实例及遮罩材质已经保存的属性。
                if (value) Shader.DisableKeyword(DisableKeyword);
                else Shader.EnableKeyword(DisableKeyword);
            }
        }

        /// <summary>为 CanvasRenderer 选择图表材质要使用的纹理。</summary>
        /// <param name="material">图表当前使用的材质。</param>
        /// <param name="fallback">材质没有纹理时使用的 Graphic 默认纹理。</param>
        /// <returns>Canvas 最终用于普通 UI 采样的纹理。</returns>
        internal static Texture GetMainTexture(Material material, Texture fallback)
        {
            // 与原生 Image 使用材质纹理时的行为一致。
            var texture = material ? material.mainTexture : null;
            return texture ? texture : fallback;
        }
    }
}

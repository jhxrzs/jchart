using UnityEngine;
using UnityEngine.UI;

namespace JH
{
    /// <summary>把一个实际绘制的 Unity 对象与图元身份关联。</summary>
    [DisallowMultipleComponent]
    public sealed class ChartElementView : MonoBehaviour
    {
        /// <summary>该绘制对象对应的业务图元。</summary>
        [SerializeField] private ChartElementKey key;

        /// <summary>实际提交图形的原生绘制组件。</summary>
        [SerializeField] private Graphic graphic;

        /// <summary>尚未与图层的默认材质分离的对象。</summary>
        [SerializeField, HideInInspector] private bool followsMaterial;

        /// <summary>上次由图层赋给该对象的材质。</summary>
        [SerializeField, HideInInspector] private Material defaultMaterial;

        /// <summary>尚未选择单独颜色的原生图像。</summary>
        [SerializeField, HideInInspector] private bool followsColor;

        /// <summary>上一次由图种赋给图像或 Graphic 的颜色。</summary>
        [SerializeField, HideInInspector] private Color32 defaultColor;

        /// <summary>最初生成该对象时采用的可见性。</summary>
        [SerializeField, HideInInspector] private bool initiallyEnabled;

        /// <summary>最初生成图像时分配的精灵。</summary>
        [SerializeField, HideInInspector] private Sprite initialSprite;

        /// <summary>该对象在其图表中的业务身份。</summary>
        public ChartElementKey Key => key;

        /// <summary>可以直接控制材质、色调或可见性的原生绘制组件。</summary>
        public Graphic Graphic => graphic;

        /// <summary>图元是否已持有独立设置，需要在离开视口后保留对象。</summary>
        internal bool WasEdited => graphic && (!UsesDefaultMaterial() ||
            graphic.enabled != initiallyEnabled || !graphic.gameObject.activeSelf ||
            !((Color32)graphic.color).Equals(defaultColor) ||
            graphic.rectTransform.localScale != Vector3.one || graphic.rectTransform.localRotation != Quaternion.identity ||
            graphic is Image image && image.overrideSprite != initialSprite);

        /// <summary>把真正绘制的 UI 组件与其业务图元绑定。</summary>
        /// <param name="identity">图元的稳定业务身份。</param>
        /// <param name="renderer">负责绘制它的 Image 或 Graphic。</param>
        /// <param name="inheritMaterial">是否接受所属图层提供的默认材质。</param>
        /// <param name="layerMaterial">图层给该对象分配的材质。</param>
        /// <param name="inheritColor">是否根据各帧投影更新 Image 的默认颜色。</param>
        internal void Bind(ChartElementKey identity, Graphic renderer, bool inheritMaterial, Material layerMaterial,
            bool inheritColor)
        {
            // 保存当前组件和它初次显示时的绘制参数。
            key = identity;
            graphic = renderer;
            followsMaterial = inheritMaterial;
            defaultMaterial = inheritMaterial ? layerMaterial : graphic.material;
            followsColor = inheritColor;
            defaultColor = graphic.color;
            initiallyEnabled = renderer.enabled;
            initialSprite = (renderer as Image)?.overrideSprite;
        }

        /// <summary>设置图元尚未由用户单独修改时使用的数据默认颜色。</summary>
        /// <param name="color">图种为当前画面计算的默认颜色。</param>
        internal void UseDefaultColor(Color32 color)
        {
            // 组件实际颜色已经修改时，由用户继续控制它。
            if (!followsColor || !graphic) return;
            followsColor = ((Color32)graphic.color).Equals(defaultColor);
            if (!followsColor || defaultColor.Equals(color)) return;

            // 记录最近一次由图种提供的颜色，重开也能分辨手动修改。
            defaultColor = color;
            graphic.color = color;
        }

        /// <summary>应用该对象仍然继承的图层材质。</summary>
        /// <param name="material">父层当前提供的默认材质。</param>
        internal void UseDefaultMaterial(Material material)
        {
            // 单独分配过材质的对象继续使用它持有的材质。
            if (!followsMaterial || !graphic) return;
            followsMaterial = UsesDefaultMaterial();
            if (!followsMaterial || defaultMaterial == material) return;

            // 普通 UI 和边缘材质都从真实 Graphic 提交。
            defaultMaterial = material;
            graphic.material = material;
        }

        /// <summary>判断真实组件是否还使用上一次记录的材质。</summary>
        /// <returns>当前材质沿用上次自动分配的材质时返回 true。</returns>
        private bool UsesDefaultMaterial()
        {
            // 原生组件会为未分配材质的图元自动取默认材质。
            return graphic.material == (defaultMaterial ? defaultMaterial : graphic.defaultMaterial);
        }
    }
}

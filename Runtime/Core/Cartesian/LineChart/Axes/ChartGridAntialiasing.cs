using UnityEngine;
using UnityEngine.UI;

namespace JChart
{
    /// <summary>让串接原生 Image 的旧网格线跟随 Canvas 的抗锯齿来源。</summary>
    [DisallowMultipleComponent]
    internal sealed class ChartGridAntialiasing : MonoBehaviour, IMaterialModifier
    {
        /// <summary>包内网格线共享的边缘覆盖开关。</summary>
        private const string DisableKeyword = "JCHART_EDGE_COVERAGE_OFF";

        /// <summary>保留原有序列化引用的网格线 Image。</summary>
        private Image _image;

        /// <summary>当前 Image 使用的直绘材质副本。</summary>
        private Material _direct;

        /// <summary>已织入遮罩状态的原材质。</summary>
        private Material _source;

        /// <summary>直绘变体是否取代网格线的解析覆盖。</summary>
        private bool _directRendering;

        /// <summary>Image 的局部线条厚度。</summary>
        private float _width;

        /// <summary>为原 Image 安装包内网格材质的路径选择。</summary>
        /// <param name="image">旧图表预制体使用的分割线或悬停竖线。</param>
        internal static void Attach(Image image)
        {
            // 只接管 JChart 自己的网格材质，保留其他 Image。
            if (!Application.isPlaying || !image || !Supports(image.material) ||
                image.GetComponent<ChartGridAntialiasing>()) return;
            image.gameObject.AddComponent<ChartGridAntialiasing>();
        }

        /// <summary>更新与原 Image 一起使用的材质。</summary>
        /// <param name="baseMaterial">Image 已生成的材质及模板遮罩。</param>
        /// <returns>相机旁路材质或原始网格材质。</returns>
        public Material GetModifiedMaterial(Material baseMaterial)
        {
            // 复制原遮罩和颜色，仅关闭图表产生的透明过渡。
            if (!_directRendering || !Supports(baseMaterial)) return baseMaterial;
            if (!_direct || _source != baseMaterial)
            {
                // 原材质修改后保留新副本，不改动预制体或其他 Canvas。
                ReleaseMaterial();
                _source = baseMaterial;
                _direct = new Material(baseMaterial) { hideFlags = HideFlags.HideAndDontSave };
            }

            // 最小厚度继续以实际几何扩张，虚线采用原有相位。
            _direct.CopyPropertiesFromMaterial(baseMaterial);
            _direct.EnableKeyword(DisableKeyword);
            _direct.SetFloat("_GridLocalWidth", _width);
            return _direct;
        }

        /// <summary>在网格线启用后检查目标 Canvas。</summary>
        private void OnEnable()
        {
            // 挂载在与目标 Image 相同的 GameObject。
            _image = GetComponent<Image>();
            Canvas.preWillRenderCanvases += CheckCanvas;
            CheckCanvas();
        }

        /// <summary>解除更新监听并恢复 Image 的原材质。</summary>
        private void OnDisable()
        {
            // 预制体回收到对象池时也释放该网格线的材质副本。
            Canvas.preWillRenderCanvases -= CheckCanvas;
            _directRendering = false;
            if (_image) _image.SetMaterialDirty();
            ReleaseMaterial();
        }

        /// <summary>检查 Canvas 的外部抗锯齿，以及实际可绘制厚度。</summary>
        private void CheckCanvas()
        {
            // 停用的 Image 不进入 Canvas 队列。
            if (!_image || !_image.isActiveAndEnabled || !Supports(_image.material)) return;
            bool direct = !ChartEdgeCoverage.Enabled ||
                ChartCanvasAntialiasing.UsesCameraAntialiasing(_image.canvas ? _image.canvas.rootCanvas : null);

            // 从 Image 的实际尺寸还原其原始线宽，保留最小屏幕像素宽度。
            var rect = _image.GetPixelAdjustedRect();
            float width = _image.material.IsKeywordEnabled("_VERTICAL_ON") ? rect.width : rect.height;
            bool changed = direct != _directRendering || (direct && width != _width);
            _directRendering = direct;
            _width = width;

            // 无变化时沿用现有 Canvas 批次和材质。
            if (changed) _image.SetMaterialDirty();
            if (!direct) ReleaseMaterial();
        }

        /// <summary>检查材质是否属于包内网格描边。</summary>
        /// <param name="material">Image 正在使用的材质。</param>
        /// <returns>材质声明了网格宽度通道时返回 true。</returns>
        private static bool Supports(Material material)
        {
            // 专用属性限定本组件可以接管的 Shader。
            return material && material.HasProperty("_GridLocalWidth");
        }

        /// <summary>释放托管的网格材质副本。</summary>
        private void ReleaseMaterial()
        {
            // 原 Image 和其材质引用均由现有预制体管理。
            if (_direct) Destroy(_direct);
            _direct = null;
            _source = null;
        }
    }
}

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace JH
{
    /// <summary>可在原 Canvas 位置直接绘制或合成多采样网格的图表组件。</summary>
    public abstract class ChartCanvasGraphic : MaskableGraphic
    {
        /// <summary>内置边缘材质的关闭关键字。</summary>
        private const string DisableEdgeCoverage = "JCHART_EDGE_COVERAGE_OFF";

        /// <summary>保存同 GameObject 上参与原生材质调整的组件。</summary>
        private readonly List<Component> _materialModifiers = new List<Component>();

        /// <summary>维护当前图层的透明解析目标和合成网格。</summary>
        private ChartMultisampleTarget _target;

        /// <summary>相机已提供抗锯齿时的材质副本。</summary>
        private Material _cameraMaterial;

        /// <summary>用作相机材质副本来源的原版材质。</summary>
        private Material _cameraMaterialSource;

        /// <summary>当前根 Canvas 是否由相机提供抗锯齿。</summary>
        private bool _cameraAntialiasing;

        /// <summary>当前图层是否有资格申请本地多采样。</summary>
        private bool _requestMultisampling;

        /// <summary>上一次检查时图层到屏幕的每轴倍率。</summary>
        private Vector2 _screenScale;

        /// <summary>解析纹理相对于屏幕像素网格的小数偏移。</summary>
        private Vector2 _pixelOffset;

        /// <summary>上一次绘制时使用的显示进度。</summary>
        private float _effectAmount;

        /// <summary>上一次读取的图层原材质。</summary>
        private Material _sourceMaterial;

        /// <summary>上一次读取的图层原纹理。</summary>
        private Texture _sourceTexture;

        /// <summary>上一次读取的原材质颜色。</summary>
        private Color _sourceColor;

        /// <summary>上一次读取的纹理缩放和偏移。</summary>
        private Vector4 _sourceTextureTransform;

        /// <summary>这个真实图元是否正在使用自己的多采样解析纹理。</summary>
        private bool IsUsingResolvedTexture => _target != null && _target.Texture;

        /// <summary>开始跟踪当前 Graphic 的相机和抗锯齿路径。</summary>
        protected override void OnEnable()
        {
            // 先恢复原生 Graphic 生命周期，再在重建前检查外部设置。
            base.OnEnable();
            Canvas.preWillRenderCanvases += CheckCanvas;
        }

        /// <summary>移除重建监听并释放当前图层资源。</summary>
        protected override void OnDisable()
        {
            // 先撤销监听，避免 Canvas 清理时重新申请图形资源。
            Canvas.preWillRenderCanvases -= CheckCanvas;
            base.OnDisable();
            ReleaseTarget();
            ReleaseCameraMaterial();
        }

        /// <summary>按照 mask 和当前抗锯齿路径选择最终材质。</summary>
        /// <param name="baseMaterial">组件或预制体配置的原始材质。</param>
        /// <returns>由 uGUI 派生出遮罩状态的材质。</returns>
        public override Material GetModifiedMaterial(Material baseMaterial)
        {
            // 合成使用新的采样材质，保留原 Graphic 生成的模板遮罩。
            if (IsUsingResolvedTexture) return base.GetModifiedMaterial(ChartMultisampleTarget.CompositeMaterial);
            if (!_cameraAntialiasing || !CanDisableMaterialCoverage(baseMaterial))
                return base.GetModifiedMaterial(baseMaterial);

            // 相机只替代该 Graphic 的抗锯齿，其他 Canvas 和原材质资产继续独立使用。
            if (_cameraMaterialSource != baseMaterial || !_cameraMaterial)
            {
                // 原材质更换时建立新的来源，保留所有原生 Shader 属性。
                ReleaseCameraMaterial();
                _cameraMaterialSource = baseMaterial;
                _cameraMaterial = new Material(baseMaterial) { hideFlags = HideFlags.HideAndDontSave };
            }

            // 复制运行时属性，再为这个图层单独关闭边缘变体。
            _cameraMaterial.CopyPropertiesFromMaterial(baseMaterial);
            _cameraMaterial.EnableKeyword(DisableEdgeCoverage);
            return base.GetModifiedMaterial(_cameraMaterial);
        }

        /// <summary>通过 uGUI 收集原有网格和效果，再选择直接或多采样提交。</summary>
        protected override void UpdateGeometry()
        {
            // uGUI 的瞬时工作网格在本次更新返回前仍可用于离屏绘制。
            base.UpdateGeometry();
            PresentElementMesh(workerMesh);
        }

        /// <summary>更新原 Graphic 的材质和对应纹理。</summary>
        protected override void UpdateMaterial()
        {
            // 覆盖纹理只在当前图层的离屏绘制已成功时可见。
            base.UpdateMaterial();
            if (IsUsingResolvedTexture && isActiveAndEnabled) canvasRenderer.SetTexture(_target.Texture);
        }

        /// <summary>选择这个 UI 对象自身的多采样或原生提交。</summary>
        /// <param name="source">Unity 已经为此图元生成的单个网格。</param>
        private void PresentElementMesh(Mesh source)
        {
            // 真正绘制此图元的组件继续拥有自己的材质和遮罩。
            bool wasResolved = IsUsingResolvedTexture;
            var original = material;
            bool eligible = _requestMultisampling && source && source.vertexCount > 0 &&
                ChartMultisampleTarget.Supports(original);
            if (eligible)
            {
                // 存在独立材质特效时由原生 Canvas 完整处理这个图元。
                GetComponents(typeof(IMaterialModifier), _materialModifiers);
                if (_materialModifiers.Count == 1)
                {
                    // 解析纹理只来自该对象的局部网格。
                    if (_target == null) _target = new ChartMultisampleTarget();
                    if (_target.Render(source, original, mainTexture, _screenScale, _pixelOffset))
                    {
                        // 保留这个 CanvasRenderer 自己的深度和裁剪状态。
                        canvasRenderer.SetMesh(_target.CompositeMesh);
                        UpdateMaterial();
                        return;
                    }
                }
            }

            // Canvas 已经接收此图元自己的直接网格，旧纹理及时归还。
            ReleaseTarget();
            if (wasResolved) UpdateMaterial();
        }

        /// <summary>检查本帧相机、抗锯齿开关和图层屏幕比例。</summary>
        private void CheckCanvas()
        {
            // 编辑态直接预览图元，运行时从实际 Canvas 选择抗锯齿策略。
            if (!Application.isPlaying || !isActiveAndEnabled) return;
            var root = canvas ? canvas.rootCanvas : null;
            var source = material;

            // 相机和 JChart 只选择一个抗锯齿来源。
            bool cameraAntialiasing = ChartCanvasAntialiasing.UsesCameraAntialiasing(root);
            bool request = ChartCanvasAntialiasing.OffscreenMultisamplingEnabled &&
                root && root.renderMode != RenderMode.WorldSpace && !cameraAntialiasing &&
                ChartEdgeCoverage.Enabled && ChartMultisampleTarget.Supports(source) &&
                !source.IsKeywordEnabled(DisableEdgeCoverage);
            bool cameraChanged = cameraAntialiasing != _cameraAntialiasing;
            bool renderChanged = request != _requestMultisampling;
            _cameraAntialiasing = cameraAntialiasing;
            _requestMultisampling = request;

            // 比例和屏幕网格位置变化时重采样，整像素移动可复用解析结果。
            if (request)
            {
                // 以同一根 Canvas 的实际变换求得每轴屏幕像素数。
                var view = root.renderMode == RenderMode.ScreenSpaceOverlay ? null : root.worldCamera;
                var origin = RectTransformUtility.WorldToScreenPoint(view, rectTransform.position);
                float width = Mathf.Max(1f, rectTransform.rect.width);
                float height = Mathf.Max(1f, rectTransform.rect.height);
                var right = (RectTransformUtility.WorldToScreenPoint(view,
                    rectTransform.TransformPoint(Vector3.right * width)) - origin) / width;
                var up = (RectTransformUtility.WorldToScreenPoint(view,
                    rectTransform.TransformPoint(Vector3.up * height)) - origin) / height;
                var scale = new Vector2(right.magnitude, up.magnitude);

                // 轴对齐的图表直接与屏幕像素对齐，旋转图表使用局部像素网格。
                Vector2 offset = Mathf.Abs(right.y) < 0.0001f && Mathf.Abs(up.x) < 0.0001f &&
                    right.x > 0f && up.y > 0f
                    ? new Vector2(Mathf.Repeat(origin.x, 1f), Mathf.Repeat(origin.y, 1f)) : Vector2.zero;
                renderChanged |= (_screenScale - scale).sqrMagnitude > 0.0001f ||
                    (_pixelOffset - offset).sqrMagnitude > 0.0001f ||
                    (_target != null && (!_target.Texture || !_target.Texture.IsCreated()));
                _screenScale = scale;
                _pixelOffset = offset;
            }

            // 材质的运行时变化也能触发离屏重绘或更新相机旁路材质。
            bool materialChanged = (request || (cameraAntialiasing && CanDisableMaterialCoverage(source))) &&
                TrackSourceMaterial(source);

            // 在 uGUI 的重建队列处理之前请求更新。
            if (renderChanged || (request && materialChanged)) SetVerticesDirty();
            if (cameraChanged || (cameraAntialiasing && materialChanged))
            {
                // 即使几何未变也要切换当前 Canvas 的材质关键字。
                SetMaterialDirty();
                if (!cameraAntialiasing) ReleaseCameraMaterial();
            }
        }

        /// <summary>记录可能由调用方直接修改的材质属性。</summary>
        /// <param name="source">当前图层正在使用的原始材质。</param>
        /// <returns>颜色、纹理或显示进度发生变化时返回 true。</returns>
        private bool TrackSourceMaterial(Material source)
        {
            // 不依赖用户调用 SetMaterialDirty 即可跟随共用材质的变化。
            var tint = source.HasProperty("_Color") ? source.color : Color.white;
            var texture = mainTexture;
            var scale = source.mainTextureScale;
            var offset = source.mainTextureOffset;
            var textureTransform = new Vector4(scale.x, scale.y, offset.x, offset.y);
            float progress = source.HasProperty("_ChartEffectAmount") ? source.GetFloat("_ChartEffectAmount") : 0f;
            bool changed = _sourceMaterial != source || _sourceTexture != texture || _sourceColor != tint ||
                _sourceTextureTransform != textureTransform || _effectAmount != progress;

            // 保存当前值，静态图层不需要再次提交。
            _sourceMaterial = source;
            _sourceTexture = texture;
            _sourceColor = tint;
            _sourceTextureTransform = textureTransform;
            _effectAmount = progress;
            return changed;
        }

        /// <summary>判断材质是否支持独立关闭 JChart 边缘计算。</summary>
        /// <param name="source">当前图层的原材质。</param>
        /// <returns>材质支持关闭关键字时返回 true。</returns>
        private static bool CanDisableMaterialCoverage(Material source)
        {
            // 该属性只由包内带覆盖计算的两个材质声明。
            return source && source.HasProperty("_DisableEdgeCoverage");
        }

        /// <summary>释放图层的离屏资源。</summary>
        private void ReleaseTarget()
        {
            // 空图层、禁用和回退路径立即归还解析纹理的预算。
            _target?.Dispose();
            _target = null;
        }

        /// <summary>释放当前 Canvas 使用的相机直绘材质副本。</summary>
        private void ReleaseCameraMaterial()
        {
            // 原版材质由用户和预制体继续持有。
            if (_cameraMaterial) Destroy(_cameraMaterial);
            _cameraMaterial = null;
            _cameraMaterialSource = null;
        }
    }
}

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

        /// <summary>按需复用单网格图层的绘制列表。</summary>
        private readonly List<Mesh> _singleMesh = new List<Mesh>(1);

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

        /// <summary>当前 Canvas 是否显示已经解析的图层。</summary>
        protected bool IsCompositingChartMesh => _target != null && _target.Texture;

        /// <summary>当前图层能否主动尝试多采样。</summary>
        protected bool WantsChartMultisampling => _requestMultisampling;

        /// <summary>确定本组件是否独立呈现绘制结果。</summary>
        protected virtual bool OwnsChartPresentation => true;

        /// <summary>当前图层直接使用相机抗锯齿的状态。</summary>
        protected virtual bool CameraProvidesChartAntialiasing => _cameraAntialiasing;

        /// <summary>开始跟踪当前 Graphic 的相机和抗锯齿路径。</summary>
        protected override void OnEnable()
        {
            // 先恢复原生 Graphic 生命周期，再在重建前检查外部设置。
            base.OnEnable();
            if (OwnsChartPresentation) Canvas.preWillRenderCanvases += CheckCanvas;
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
            if (IsCompositingChartMesh) return base.GetModifiedMaterial(ChartMultisampleTarget.CompositeMaterial);
            if (!CameraProvidesChartAntialiasing || !CanDisableMaterialCoverage(baseMaterial))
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
            if (OwnsChartPresentation) PresentChartMesh(workerMesh);
        }

        /// <summary>更新原 Graphic 的材质和对应纹理。</summary>
        protected override void UpdateMaterial()
        {
            // 覆盖纹理只在当前图层的离屏绘制已成功时可见。
            base.UpdateMaterial();
            if (IsCompositingChartMesh && isActiveAndEnabled) canvasRenderer.SetTexture(_target.Texture);
        }

        /// <summary>用同一 Graphic 提交一份独立原始网格。</summary>
        /// <param name="source">原 renderer 刚生成的网格，空值表示清空图层。</param>
        protected void PresentChartMesh(Mesh source)
        {
            // 单网格路径与组合图的批次路径共用同一资源管理规则。
            _singleMesh.Clear();
            if (source && source.vertexCount > 0) _singleMesh.Add(source);
            TryPresentChartMeshes(_singleMesh);
            _singleMesh.Clear();
        }

        /// <summary>按材料采样合成同一绘制层的全部网格。</summary>
        /// <param name="sources">已生成的本地网格，按原绘制顺序排列。</param>
        /// <param name="materials">为各批次指定的材质，空值表示使用同一张材质。</param>
        /// <returns>已经以解析纹理替换当前绘制时返回 true。</returns>
        protected bool TryPresentChartMeshes(IReadOnlyList<Mesh> sources, IReadOnlyList<Material> materials = null)
        {
            // 未显式提供纹理的图层一律沿用材质本身的采样方式。
            return TryPresentChartMeshes(sources, materials, null);
        }

        /// <summary>用原 Graphic 合成同一绘制层的所有网格。</summary>
        /// <param name="sources">已生成的本地网格，按原绘制顺序排列。</param>
        /// <param name="materials">为各批次指定的材质，空值表示使用同一张材质。</param>
        /// <param name="textures">为各批次指定的实际采样纹理，空值由原材质决定。</param>
        /// <returns>已经以解析纹理替换当前绘制时返回 true。</returns>
        protected bool TryPresentChartMeshes(IReadOnlyList<Mesh> sources, IReadOnlyList<Material> materials,
            IReadOnlyList<Texture> textures)
        {
            // 直接绘制已经由调用方准备，设备或材质不适用时保留原网格。
            bool wasCompositing = IsCompositingChartMesh;
            var original = material;
            bool eligible = _requestMultisampling && sources.Count != 0 && ChartMultisampleTarget.Supports(original);
            if (eligible)
            {
                // 原生遮罩材质在合成阶段推导，有自定义修改器时留给原渲染路径。
                GetComponents(typeof(IMaterialModifier), _materialModifiers);
                eligible = _materialModifiers.Count == 1;
            }

            // 保留标准流作为实时回退，只有离屏目标成功绘制才替换提交。
            if (eligible)
            {
                // 限制资源在确实使用本地多采样的活动图层内。
                if (_target == null) _target = new ChartMultisampleTarget();
                if (_target.Render(sources, original, mainTexture, _screenScale, _pixelOffset, materials, textures))
                {
                    // 通过原 CanvasRenderer 提交，沿用深度、遮罩和射线检测。
                    canvasRenderer.SetMesh(_target.CompositeMesh);
                    UpdateMaterial();
                    return true;
                }
            }

            // 回到直接绘制时取消已解析材质和纹理。
            ReleaseTarget();
            if (wasCompositing) UpdateMaterial();
            return false;
        }

        /// <summary>检查本帧相机、抗锯齿开关和图层屏幕比例。</summary>
        private void CheckCanvas()
        {
            // 编辑态沿用原预览，子批次由根图层统一管理。
            if (!Application.isPlaying || !isActiveAndEnabled || !OwnsChartPresentation) return;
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

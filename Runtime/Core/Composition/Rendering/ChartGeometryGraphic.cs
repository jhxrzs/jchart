using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace JH
{
    /// <summary>
    ///  将图种提供的二维几何分批提交给 Unity Canvas。
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class ChartGeometryGraphic : ChartCanvasGraphic
    {
        /// <summary>声明组合图边缘顶点格式的着色器属性。</summary>
        private static readonly int EdgeCoverageProperty = Shader.PropertyToID("_JChartGeometryEdgeCoverage");

        /// <summary>组合图使用的共享边缘抗锯齿材质。</summary>
        private static Material _edgeCoverageMaterial;

        /// <summary>当前根图层能否由默认材质绘制抗锯齿边缘。</summary>
        private bool _drawEdgeCoverage;

        /// <summary>运行时用于重复提交当前批次的网格。</summary>
        private readonly ChartGeometryUpload _upload = new ChartGeometryUpload();

        /// <summary>已经提交的几何内容。</summary>
        private ChartGeometry _displayed = new ChartGeometry();

        /// <summary>准备中的几何内容。</summary>
        private ChartGeometry _working = new ChartGeometry();

        /// <summary>按原图层上的组件顺序保存 uGUI 网格特效。</summary>
        private readonly List<Component> _modifiers = new List<Component>();

        /// <summary>应用特效后才能确定大小的批次几何。</summary>
        private ChartGeometry _modified;

        /// <summary>传递一个原始批次经过所有网格特效后的三角形流。</summary>
        private List<UIVertex> _effectStream;

        /// <summary>当前视图实际读取的网格批次。</summary>
        private ChartGeometry _presentation;

        /// <summary>阻止创建子批次时重入当前特效处理。</summary>
        private bool _preparing;

        /// <summary>额外批次共用的子 Graphic。</summary>
        private readonly List<ChartGeometryGraphic> _overflow = new List<ChartGeometryGraphic>();

        /// <summary>子 Graphic 的所属图形。</summary>
        private ChartGeometryGraphic _source;

        /// <summary>此 Graphic 对应的批次位置。</summary>
        private int _batch;

        /// <summary>在同一个多采样目标中绘制的原始网格批次。</summary>
        private readonly List<Mesh> _multisampleSources = new List<Mesh>();

        /// <summary>附带材质覆盖时，按提交顺序复用各批使用的材质列表。</summary>
        private List<Material> _multisampleMaterials;

        /// <summary>图元使用精灵纹理时按批次保留的实际采样纹理。</summary>
        private List<Texture> _multisampleTextures;

        /// <summary>前一次提交是否需要同步各批次的 Canvas 材质或纹理。</summary>
        private bool _hadBatchAppearance;

        /// <summary>配置为逐图元绘制时管理各组件和投影的呈现器。</summary>
        private ChartElementPresenter _elementPresenter;

        /// <summary>所属系列通过自身图层给新图元提供的默认材质。</summary>
        internal Material ElementDefaultMaterial => LayerMaterial == defaultMaterial ? null : LayerMaterial;

        /// <summary>根图层设置的默认材质。</summary>
        private Material LayerMaterial => base.material;

        /// <summary>是否由此组件负责根图层的抗锯齿和合成。</summary>
        protected override bool OwnsChartPresentation => !_source && _elementPresenter == null;

        /// <summary>额外批次沿用根图层选择的相机抗锯齿路径。</summary>
        protected override bool CameraProvidesChartAntialiasing =>
            _source ? _source.CameraProvidesChartAntialiasing : base.CameraProvidesChartAntialiasing;

        /// <summary>根据图层的几何内容选择组合图的默认材质。</summary>
        public override Material defaultMaterial
        {
            get
            {
                // 子批次读取根图层决定的材质，普通图层共享包内资产。
                var source = _source ? _source : this;
                if (!source._drawEdgeCoverage || SystemInfo.graphicsShaderLevel < 30) return base.defaultMaterial;

                // 首次绘制需要柔化的边缘时加载共享材质，并检查当前平台能否使用。
                if (!_edgeCoverageMaterial)
                    _edgeCoverageMaterial = Resources.Load<Material>("JChart/ChartGeometryEdgeCoverage");
                return _edgeCoverageMaterial && _edgeCoverageMaterial.shader.isSupported
                    ? _edgeCoverageMaterial : base.defaultMaterial;
            }
        }

        /// <summary>当前材质能否读取组合图的边缘顶点格式。</summary>
        private bool UsesEdgeCoverage
        {
            get
            {
                // 复制的内置材质也可读取边缘参数，普通 UI 材质读取原始通道。
                var activeMaterial = material;
                return activeMaterial && activeMaterial.HasProperty(EdgeCoverageProperty) &&
                    SystemInfo.graphicsShaderLevel >= 30 && activeMaterial.shader.isSupported;
            }
        }

        /// <summary>读取该批图元的材质，未覆盖时沿用根图层材质。</summary>
        public override Material material
        {
            get
            {
                // 每个批次仍独立应用自己在 Canvas 中所需的遮罩。
                var source = _source ? _source : this;
                var batchMaterial = (source._presentation ?? source._displayed).GetBatchMaterial(_batch);
                return batchMaterial ? batchMaterial : source.LayerMaterial;
            }

            // 从脚本设置的材质是整个根图层的默认值。
            set => base.material = value;
        }

        /// <summary>CanvasRenderer 采样的批次纹理，由精灵或材质提供。</summary>
        public override Texture mainTexture
        {
            get
            {
                // uGUI 的普通 Image 优先采样其精灵纹理，普通几何继续由材质决定。
                var source = _source ? _source : this;
                var texture = (source._presentation ?? source._displayed).GetBatchTexture(_batch);
                return texture ? texture : ChartEdgeCoverage.GetMainTexture(material, base.mainTexture);
            }
        }

        /// <summary>令此图层把投影交给真正绘制各个数据的 UI 组件。</summary>
        /// <param name="chart">所属的绘图区。</param>
        /// <param name="series">投影所属的系列，绘制轴线时为空。</param>
        internal void EnableElementViews(PlotChart chart, ChartSeries series = null)
        {
            // 系列、坐标轴和字形始终使用同一个绘图区。
            _elementPresenter = new ChartElementPresenter(chart, this, series);
        }

        /// <summary>按图元身份查找自己绘制该图元的原生组件。</summary>
        /// <param name="key">当前图表中的图元身份。</param>
        /// <returns>实际绘制组件，找不到时为空。</returns>
        internal Graphic FindElementGraphic(ChartElementKey key) => _elementPresenter?.Find(key);

        /// <summary>核对一个图元当前是否允许绘制或拾取。</summary>
        /// <param name="key">图元对应的业务记录。</param>
        /// <returns>当前图元启用或系列没有独立图形覆盖时返回 true。</returns>
        internal bool IsElementEnabled(ChartElementKey key)
        {
            // 保留没有覆盖实际图元入口的自定义图层。
            var graphic = FindElementGraphic(key);
            return !graphic || graphic.isActiveAndEnabled;
        }

        /// <summary>核对当前拾取结果是否对应实际启用的图形。</summary>
        /// <param name="hit">原系列对指针位置给出的结果。</param>
        /// <param name="point">指针在图层内的位置。</param>
        /// <param name="radius">实际命中的允许距离。</param>
        /// <returns>图形可见或无需独立判断时返回 true。</returns>
        internal bool IsHitVisible(ChartHit hit, Vector2 point, float radius)
        {
            // 独立图形的 enabled 和激活状态可以在两个数据帧之间变化。
            return _elementPresenter == null || _elementPresenter.IsHitVisible(hit, point, radius);
        }

        /// <summary>开始一次图层几何写入。</summary>
        /// <returns>由图层复用的写入缓冲。</returns>
        public ChartGeometry BeginFrame()
        {
            // 等本轮图元完整写入后才替换已有画面。
            _working.Clear();
            _working.SeparateElements = _elementPresenter != null;
            return _working;
        }

        /// <summary>发布完整的图层几何。</summary>
        public void CommitFrame()
        {
            // 优先发布新几何，然后用同一套刷新路径同步特效批次。
            (_displayed, _working) = (_working, _displayed);
            if (_elementPresenter == null) SetVerticesDirty();
            else _elementPresenter.Present(_displayed);
        }

        /// <summary>同步数据和 uGUI 网格效果产生的顶点刷新请求。</summary>
        public override void SetVerticesDirty()
        {
            // uGUI 添加、移除或修改特效时也走此入口，静态图层无需再写数据。
            if (_elementPresenter != null) return;
            if (!_source && !_preparing && isActiveAndEnabled)
            {
                // 在 Canvas 处理队列开始前创建必要的批次图形。
                _preparing = true;
                try
                {
                    // 使用整个特效输出的实际三角形数确定安全批次。
                    PreparePresentation();
                    SyncOverflow();

                    // 绘制资源变化或恢复默认批次时同步原生 Canvas 材质和纹理。
                    bool hasBatchAppearance = _presentation.HasBatchMaterials || _presentation.HasBatchTextures;
                    if (hasBatchAppearance || _hadBatchAppearance) SetMaterialDirty();
                    _hadBatchAppearance = hasBatchAppearance;
                }
                finally
                {
                    // 释放保护后才让 uGUI 提交这一版图形。
                    _preparing = false;
                }
            }

            // 由标准 Graphic 流程将图层登记到 Canvas。
            base.SetVerticesDirty();
        }

        /// <summary>更新整个图层使用的基础材质。</summary>
        public override void SetMaterialDirty()
        {
            // 材质更换时同时更新遮罩和顶点格式，整个图层使用同一规则。
            base.SetMaterialDirty();
            base.SetVerticesDirty();
            foreach (var graphic in _overflow) graphic.SetMaterialDirty();
        }

        /// <summary>在 uGUI 重建阶段提交当前图形批次。</summary>
        protected override void UpdateGeometry()
        {
            // 独立图元直接使用自己的 CanvasRenderer 提交，此处只保留系列容器。
            if (_elementPresenter != null)
            {
                // 清掉初次增加组件时可能排队的空绘制。
                canvasRenderer.Clear();
                return;
            }

            // 未添加特效的编辑器预览使用 uGUI 默认路径。
            var source = _source ? _source : this;
            if (!Application.isPlaying && source._presentation != source._modified)
            {
                // 兼容普通编辑器图形的重建过程。
                base.UpdateGeometry();
                return;
            }

            // 提交已有批次，按当前材质决定是否传入边缘参数。
            var geometry = source._presentation ?? source._displayed;
            if (_source && source.IsCompositingChartMesh) return;
            geometry.SubmitBatch(_batch, _upload, canvasRenderer, UsesEdgeCoverage);
            if (_source) return;

            // 根图形将分批网格合并到同一个多采样目标，保持跨批次边界与顺序。
            _multisampleSources.Clear();
            int count = geometry.BatchCount;
            List<Material> batchMaterials = null;
            List<Texture> batchTextures = null;
            if (WantsChartMultisampling && count > 0)
            {
                // 首批已提交，其余批次沿用对应子 Graphic 的可复用网格。
                _multisampleSources.Add(_upload.UploadedMesh);
                if (geometry.HasBatchMaterials || geometry.HasBatchTextures)
                {
                    // 存在独立绘制资源时按网格次序保存实际材质。
                    if (_multisampleMaterials == null) _multisampleMaterials = new List<Material>();
                    batchMaterials = _multisampleMaterials;
                    batchMaterials.Add(material);
                }
                if (geometry.HasBatchTextures)
                {
                    // 精灵纹理可能与其材质自带纹理不同，使用 Canvas 同一套取纹理方式。
                    if (_multisampleTextures == null) _multisampleTextures = new List<Texture>();
                    batchTextures = _multisampleTextures;
                    batchTextures.Add(mainTexture);
                }

                // 每个子批次提交自身材质支持的顶点格式。
                for (int i = 1; i < count; i++)
                {
                    // 根与子批次使用完全相同的局部坐标。
                    var child = _overflow[i - 1];
                    geometry.SubmitBatch(i, child._upload, child.canvasRenderer, child.UsesEdgeCoverage);
                    _multisampleSources.Add(child._upload.UploadedMesh);
                    batchMaterials?.Add(child.material);
                    batchTextures?.Add(child.mainTexture);
                }
            }
            else if (IsCompositingChartMesh)
            {
                // 从合成切回直绘时，重新显示之前由根图层托管的子网格。
                for (int i = 1; i < count; i++)
                {
                    // 根与子批次可能在同一重建队列的不同位置。
                    var child = _overflow[i - 1];
                    geometry.SubmitBatch(i, child._upload, child.canvasRenderer, child.UsesEdgeCoverage);
                }
            }

            // 使用原根组件显示解析结果，子批次保留自身控制对象。
            if (TryPresentChartMeshes(_multisampleSources, batchMaterials, batchTextures))
            {
                // 已在同一目标绘制过子批次，避免原 Canvas 重复叠加。
                for (int i = 1; i < count; i++) _overflow[i - 1].canvasRenderer.SetMesh(null);
            }
            _multisampleSources.Clear();
            batchMaterials?.Clear();
            batchTextures?.Clear();
        }

        /// <summary>按 uGUI 组件顺序生成 Mesh 特效，再分配 Canvas 批次。</summary>
        private void PreparePresentation()
        {
            // 先收集活动的标准特效，以及实现自定义网格接口的组件。
            _presentation = _displayed;
            GetComponents(typeof(IMeshModifier), _modifiers);
            _modifiers.RemoveAll(component => component is BaseMeshEffect effect && !effect.IsActive());

            // 只有绘制线段或弧线的图层才需要边缘材质，网格特效使用原始几何。
            bool hasMeshModifiers = _modifiers.Count != 0;
            bool drawEdgeCoverage = _displayed.HasEdgeCoverage && !hasMeshModifiers;
            if (_drawEdgeCoverage != drawEdgeCoverage)
            {
                // 下一次 Canvas 重建让根图层及子批次都使用对应材质。
                _drawEdgeCoverage = drawEdgeCoverage;
                SetMaterialDirty();
            }

            // 没有待处理的顶点或网格特效时可以直接使用原批次。
            if (_displayed.BatchCount == 0 || !hasMeshModifiers) return;

            // 每个原始批次先执行完整的 uGUI 特效链，再将实际输出切成安全批次。
            if (_modified is null) _modified = new ChartGeometry();
            if (_effectStream is null) _effectStream = new List<UIVertex>();
            _modified.Clear();
            using (var helper = new VertexHelper())
            {
                // 每个原始批次共用同一个顶点缓冲。
                for (int index = 0; index < _displayed.BatchCount; index++)
                {
                    // uGUI 的标准特效和自定义实现都读到完整的原始批次。
                    _displayed.CopyBatch(index, helper);
                    foreach (var component in _modifiers) ((IMeshModifier)component).ModifyMesh(helper);

                    // 顶点流保留原始效果绘制顺序，并以实际顶点数约束提交。
                    _effectStream.Clear();
                    helper.GetUIVertexStream(_effectStream);
                    _modified.SetEffectAppearance(_displayed.GetBatchMaterial(index), _displayed.GetBatchTexture(index));
                    _modified.AppendTriangleStream(_effectStream);
                }
            }

            // 整个图层在完整处理完成后切换到新结果。
            _presentation = _modified;
        }

        /// <summary>根据当前批次数复用或创建 Canvas 子图层。</summary>
        private void SyncOverflow()
        {
            // 只在超过单一批次的预算时创建额外绘制组件。
            int required = Mathf.Max(0, _presentation.BatchCount - 1);
            while (_overflow.Count < required) _overflow.Add(CreateOverflow(_overflow.Count + 1));

            // 数据或效果收缩后回收多余批次。
            for (int index = 0; index < _overflow.Count; index++)
            {
                // 可用的 Graphic 按相同提交时序更新。
                var graphic = _overflow[index];
                graphic.gameObject.SetActive(index < required);
                if (index < required) graphic.SetVerticesDirty();
            }
        }

        /// <summary>释放不再使用的图层图元。</summary>
        internal void ReleaseElementViews()
        {
            // 编辑源可能位于图层之外，系列停用时主动清空之前绑定的网格。
            _elementPresenter?.Release();
        }

        /// <summary>释放图层持有的运行时网格。</summary>
        protected override void OnDestroy()
        {
            // 先解除 Canvas 注册，再释放图形资源。
            _elementPresenter?.Release();
            base.OnDestroy();
            _upload.Release();
        }

        /// <summary>将当前批次交给 uGUI 生成网格。</summary>
        /// <param name="vertices">由 uGUI 提供的顶点缓冲。</param>
        protected override void OnPopulateMesh(VertexHelper vertices)
        {
            // 独立图元提交过几何时，整个系列的容器保持空网格。
            if (_elementPresenter != null)
            {
                // 只使用各图元 CanvasRenderer 中已经存在的图形。
                vertices.Clear();
                return;
            }

            // 追加 Graphic 和主 Graphic 读取同一份已经提交的缓冲。
            var source = _source ? _source : this;
            (source._presentation ?? source._displayed).CopyBatch(_batch, vertices, UsesEdgeCoverage);
        }

        /// <summary>创建能重用相同坐标原点的额外绘制组件。</summary>
        /// <param name="batch">要提交的批次序号。</param>
        /// <returns>对应此批次的子 Graphic。</returns>
        private ChartGeometryGraphic CreateOverflow(int batch)
        {
            // 所有批次使用完全相同的图层尺寸与原点。
            var child = new GameObject("Geometry batch", typeof(RectTransform));
            child.hideFlags = gameObject.hideFlags;
            child.SetActive(false);

            // 保持各批次在同一绘图区内使用同一投影。
            var rect = (RectTransform)child.transform;
            rect.SetParent(transform, false);
            rect.SetSiblingIndex(batch - 1);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = Vector2.zero;
            rect.offsetMin = rect.offsetMax = Vector2.zero;

            // 子批次共用当前几何来源，并交由图表管理拾取。
            var graphic = child.AddComponent<ChartGeometryGraphic>();
            graphic._source = this;
            graphic._batch = batch;
            graphic.raycastTarget = false;
            return graphic;
        }
    }
}

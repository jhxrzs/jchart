using UnityEngine;
using UnityEngine.UI;

namespace JH
{
    /// <summary>独立绘制一个曲线片段、扇区、图符或其他自定义 uGUI 图元。</summary>
    [AddComponentMenu("JH Chart/Chart Element Graphic")]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class ChartElementGraphic : ChartCanvasGraphic
    {
        /// <summary>本次实际绘制的系列投影。</summary>
        private ChartGeometry _geometry;

        /// <summary>该图元在本次系列投影中的区域序号。</summary>
        private int _index = -1;

        /// <summary>该图元在系列坐标中的中心位置。</summary>
        private Vector2 _origin;

        /// <summary>当前区域是否携带着色器需要的边缘顶点属性。</summary>
        private bool _edgeCoverage;

        /// <summary>当前轮廓是否采用整张绘图区取样的描边边缘格式。</summary>
        private bool _plotStroke;

        /// <summary>构造扇区和折线轮廓时使用的默认边缘材质。</summary>
        private static Material _coverageMaterial;

        /// <summary>边缘材质用于判断顶点附加通道的属性。</summary>
        private static readonly int CoverageProperty = Shader.PropertyToID("_JChartGeometryEdgeCoverage");

        /// <summary>整图描边材质支持的边缘参数属性。</summary>
        private static readonly int StrokeCoverageProperty = Shader.PropertyToID("_JChartStrokeEdgeCoverage");

        /// <summary>在没有自定义材质时按实际轮廓类型取得绘制材质。</summary>
        public override Material defaultMaterial
        {
            get
            {
                // 只有真正包含边缘参数的图元才使用图表材质。
                if (!_edgeCoverage || _plotStroke || SystemInfo.graphicsShaderLevel < 30) return base.defaultMaterial;
                if (!_coverageMaterial) _coverageMaterial = Resources.Load<Material>("JChart/ChartGeometryEdgeCoverage");
                return _coverageMaterial && _coverageMaterial.shader.isSupported ? _coverageMaterial : base.defaultMaterial;
            }
        }

        /// <summary>Canvas 实际用于绘制该图元的采样纹理。</summary>
        public override Texture mainTexture => ChartEdgeCoverage.GetMainTexture(material, base.mainTexture);

        /// <summary>使直接切换材质时立即更新该图元自身的顶点通道。</summary>
        public override void SetMaterialDirty()
        {
            // 材质可能切换到需要另一种纹理坐标的着色器。
            base.SetMaterialDirty();
            SetVerticesDirty();
        }

        /// <summary>从新一帧图表投影取得这个组件需要绘制的几何。</summary>
        /// <param name="geometry">包含真实计算结果的系列几何。</param>
        /// <param name="index">当前图元对应的区域序号。</param>
        /// <param name="origin">该区域在系列图层上的中心。</param>
        internal void Show(ChartGeometry geometry, int index, Vector2 origin)
        {
            // 读取当前数据的纹理和边缘属性，脚本或 Inspector 设置的材质与颜色由组件持有。
            _geometry = geometry;
            _index = index;
            _origin = origin;
            geometry.GetEdgeFormat(index, out bool coverage, out bool plotStroke);

            // 轮廓格式改变时同步真正绘制它的 CanvasRenderer。
            if (coverage != _edgeCoverage || _plotStroke != plotStroke)
            {
                // 每个图元独立选择材质，其他图元的设置不参与。
                _edgeCoverage = coverage;
                _plotStroke = plotStroke;
                EnableEdgeCoordinates();
                SetMaterialDirty();
            }
            else SetVerticesDirty();
        }

        /// <summary>在移入其他 Canvas 后声明此图元使用的轮廓通道。</summary>
        protected override void OnCanvasHierarchyChanged()
        {
            // 实际绘制对象在哪张 Canvas 上，边缘坐标就由哪张 Canvas 传给材质。
            base.OnCanvasHierarchyChanged();
            EnableEdgeCoordinates();
        }

        /// <summary>让当前 Canvas 将独立轮廓坐标传入材质。</summary>
        private void EnableEdgeCoordinates()
        {
            // 坐标由原生 uGUI 顶点通道携带，不依赖额外网格上传。
            if (!_edgeCoverage || !canvas) return;
            var channels = canvas.additionalShaderChannels;
            if ((channels & AdditionalCanvasShaderChannels.TexCoord1) == 0)
                canvas.additionalShaderChannels = channels | AdditionalCanvasShaderChannels.TexCoord1;
        }

        /// <summary>清除退出当前可见范围的图元网格。</summary>
        internal void Clear()
        {
            // 释放当前帧引用并清空 Canvas 的可见内容。
            if (_geometry == null) return;
            _geometry = null;
            _index = -1;
            SetVerticesDirty();
        }

        /// <summary>由 Unity 为这个真实的 Graphic 填充所在位置的网格。</summary>
        /// <param name="helper">当前 Canvas 正在收集的顶点缓冲。</param>
        protected override void OnPopulateMesh(VertexHelper helper)
        {
            // 当前视口不可见的对象立即提交空网格。
            if (_geometry == null)
            {
                // 保持组件的 Material、Color 和启用状态随对象保存。
                helper.Clear();
                return;
            }

            // 自定义材质获得原始纹理通道，支持的材质额外读取边缘参数。
            var selected = material;
            int property = _plotStroke ? StrokeCoverageProperty : CoverageProperty;
            bool coverage = _edgeCoverage && selected && selected.HasProperty(property) &&
                selected.shader.isSupported && SystemInfo.graphicsShaderLevel >= 30;
            _geometry.CopyView(_index, helper, _origin, color, coverage);
        }
    }
}

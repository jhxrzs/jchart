using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace JH
{
    /// <summary>把一个保持 Canvas 顺序的图层绘制到透明多采样目标。</summary>
    internal sealed class ChartMultisampleTarget : IDisposable
    {
        /// <summary>单边允许申请的最大纹理长度。</summary>
        private const int MaximumSide = 2048;

        /// <summary>离屏范围按此像素步长扩展，以复用尺寸接近的渲染目标。</summary>
        private const int SizeStep = 8;

        /// <summary>当前所有图层可持有的解析像素数。</summary>
        private const int PixelBudget = 8 * 1024 * 1024;

        /// <summary>已经分配的解析纹理总像素数。</summary>
        private static int _allocatedPixels;

        /// <summary>各图层共用的离屏采样材质。</summary>
        private static Material _capture;

        /// <summary>各 Canvas 共用的合成材质，由 MaskableGraphic 派生模板状态。</summary>
        private static Material _composite;

        /// <summary>缓存每种 Shader 的原始绘制方式。</summary>
        private static readonly Dictionary<Shader, int> SourceStyles = new Dictionary<Shader, int>();

        /// <summary>负责绘制和解析本图层的命令缓冲。</summary>
        private readonly CommandBuffer _commands = new CommandBuffer { name = "JChart multisample plot" };

        /// <summary>交给离屏材质的源属性。</summary>
        private readonly MaterialPropertyBlock _properties = new MaterialPropertyBlock();

        /// <summary>合成四边形的四个顶点。</summary>
        private readonly Vector3[] _corners = new Vector3[4];

        /// <summary>四边形的纹理坐标，按照图层左下至左上的绕序保存。</summary>
        private static readonly Vector2[] QuadUv = { Vector2.zero, Vector2.right, Vector2.one, Vector2.up };

        /// <summary>原 Graphic 显示的解析纹理。</summary>
        internal RenderTexture Texture { get; private set; }

        /// <summary>原 Graphic 显示的四边形。</summary>
        internal Mesh CompositeMesh { get; private set; }

        /// <summary>原 Graphic 使用的合成材质。</summary>
        internal static Material CompositeMaterial => GetMaterial(ref _composite, "JChart/PlotMultisampleDisplay");

        /// <summary>判断材质是否符合 JChart 支持的离屏绘制约定。</summary>
        /// <param name="source">原 Graphic 使用的材质。</param>
        /// <returns>材质可以保留原外观和纹理采样时返回 true。</returns>
        internal static bool Supports(Material source)
        {
            // 自定义 Shader 继续使用原生 Canvas，保留项目自定义的混合、通道与效果。
            if (!source || !source.shader || SystemInfo.supportsMultisampledTextures == 0) return false;
            return GetStyle(source.shader) >= 0;
        }

        /// <summary>检查材质是否可以作为一批图元在离屏目标内绘制。</summary>
        /// <param name="material">该批 Canvas 图形的原材质。</param>
        /// <returns>离屏目标可以保留此材质的行为时返回 true。</returns>
        private static bool CanCapture(Material material)
        {
            // 特殊混合、模板写入和显式禁用抗锯齿交给原 Canvas。
            return Supports(material) && !material.IsKeywordEnabled("JCHART_EDGE_COVERAGE_OFF") &&
                (!material.HasProperty("_ColorMask") || material.GetFloat("_ColorMask") == 15f) &&
                (!material.HasProperty("_StencilOp") || material.GetFloat("_StencilOp") == (float)StencilOp.Keep) &&
                (!material.HasProperty("_StencilComp") || material.GetFloat("_StencilComp") == (float)CompareFunction.Always);
        }

        /// <summary>读取源 Shader 的采样方式，避免每帧反复读取原生字符串。</summary>
        /// <param name="shader">待绘制的 Shader。</param>
        /// <returns>普通 UI、折线、面积的样式编号，不支持时返回负值。</returns>
        private static int GetStyle(Shader shader)
        {
            // 同一个 Shader 的样式只需判断一次。
            if (SourceStyles.TryGetValue(shader, out int style)) return style;
            switch (shader.name)
            {
                case "UI/Default":
                case "JChart/Geometry Edge Coverage": style = 0; break;
                case "JChart/Line Edge Coverage":
                case "Line": style = 1; break;
                case "GradientArea": style = 2; break;
                default: style = -1; break;
            }
            SourceStyles.Add(shader, style);
            return style;
        }

        /// <summary>绘制同一图层的全部原始网格并解析。</summary>
        /// <param name="meshes">按原始 Canvas 顺序排列的本地网格。</param>
        /// <param name="source">图层用于绘制的材质。</param>
        /// <param name="texture">原 Canvas 指定的纹理。</param>
        /// <param name="screenScale">图层局部坐标到屏幕的每轴像素倍率。</param>
        /// <param name="pixelOffset">图层原点相对于屏幕像素网格的小数偏移。</param>
        /// <param name="materials">与网格依次对应的独立材质，空值表示使用图层材质。</param>
        /// <param name="textures">与各批次对应的实际采样纹理。</param>
        /// <returns>合成资源已成功绘制时返回 true。</returns>
        internal bool Render(IReadOnlyList<Mesh> meshes, Material source, Texture texture, Vector2 screenScale,
            Vector2 pixelOffset, IReadOnlyList<Material> materials = null, IReadOnlyList<Texture> textures = null)
        {
            // 首次使用时加载打进 Player 的 Shader。
            if (meshes.Count == 0 || !CompositeMaterial) return false;
            var capture = GetMaterial(ref _capture, "JChart/PlotMultisampleCapture");
            if (!capture) return false;

            // 含自定义材质的混合图层整体交给 Canvas，避免改变透明覆盖顺序。
            if (!CanCapture(source)) return false;
            if (textures != null && (materials == null || textures.Count != meshes.Count)) return false;
            if (materials != null)
            {
                // 申请离屏目标之前确认每个连续批次都能共享这个目标。
                if (materials.Count != meshes.Count) return false;
                for (int index = 0; index < materials.Count; index++)
                    if (!CanCapture(materials[index])) return false;
            }

            // 合并相同图层的分批几何，让透明形状和相邻色块共享同一次解析。
            var bounds = meshes[0].bounds;
            for (int i = 1; i < meshes.Count; i++) bounds.Encapsulate(meshes[i].bounds);
            if (!(screenScale.x > 0f && screenScale.y > 0f) || bounds.min.z != 0f || bounds.max.z != 0f)
                return false;

            // 与屏幕像素对齐并预留过滤空间，避免合成时再次在边缘上插值。
            var lower = Vector2.Scale(bounds.min, screenScale) + pixelOffset - Vector2.one;
            var upper = Vector2.Scale(bounds.max, screenScale) + pixelOffset + Vector2.one;
            var first = new Vector2(Mathf.Floor(lower.x / SizeStep), Mathf.Floor(lower.y / SizeStep)) * SizeStep;
            var last = new Vector2(Mathf.Ceil(upper.x / SizeStep), Mathf.Ceil(upper.y / SizeStep)) * SizeStep;
            var min = new Vector2((first.x - pixelOffset.x) / screenScale.x, (first.y - pixelOffset.y) / screenScale.y);
            var max = new Vector2((last.x - pixelOffset.x) / screenScale.x, (last.y - pixelOffset.y) / screenScale.y);
            float widthPixels = last.x - first.x;
            float heightPixels = last.y - first.y;
            int maximum = Mathf.Min(MaximumSide, SystemInfo.maxTextureSize);
            if (!(widthPixels <= maximum && heightPixels <= maximum && widthPixels > 0f && heightPixels > 0f))
                return false;

            // 此处使用四采样，设备只支持两采样时按实际能力降级。
            var descriptor = new RenderTextureDescriptor(Mathf.CeilToInt(widthPixels), Mathf.CeilToInt(heightPixels),
                RenderTextureFormat.ARGB32, 0) { msaaSamples = 4, bindMS = true };
            descriptor.msaaSamples = SystemInfo.GetRenderTextureSupportedMSAASampleCount(descriptor);
            if (descriptor.msaaSamples <= 1 || !EnsureOutput(descriptor)) return false;

            // 逐图层借用多采样目标，持久资源仅保留解析后的单采样纹理。
            var surface = RenderTexture.GetTemporary(descriptor);
            if (!surface || surface.antiAliasing <= 1)
            {
                // 临时目标绘制时才实际创建，先核查其申请到的采样级别。
                if (surface) RenderTexture.ReleaseTemporary(surface);
                return false;
            }
            var previousTarget = RenderTexture.active;
            try
            {
                // 以局部网格的包围盒为正交投影，裁切和排序仍由原 Canvas 完成。
                float sx = 2f / (max.x - min.x);
                float sy = 2f / (max.y - min.y);
                var projection = new Vector4(sx, sy, -1f - min.x * sx, -1f - min.y * sy);
                if (materials == null)
                {
                    // 同材质图层只需提交一次采样参数。
                    PrepareProperties(source, texture);
                    _properties.SetVector("_PlotProjection", projection);
                }

                // 完整图层绘制到同一个多采样目标。
                _commands.SetRenderTarget(surface);
                _commands.SetViewport(new Rect(0, 0, descriptor.width, descriptor.height));
                _commands.ClearRenderTarget(false, true, Color.clear);
                for (int i = 0; i < meshes.Count; i++)
                {
                    // 混合材质的各批次独立设置纹理和颜色，保留原绘制顺序。
                    if (materials != null)
                    {
                        // 与 Canvas 直绘保持相同的材质纹理。
                        var batchMaterial = materials[i];
                        var batchTexture = textures == null ? ChartEdgeCoverage.GetMainTexture(batchMaterial, null) : textures[i];
                        PrepareProperties(batchMaterial, batchTexture);
                        _properties.SetVector("_PlotProjection", projection);
                    }

                    // 复用已经交给 Canvas 的源网格。
                    _commands.DrawMesh(meshes[i], Matrix4x4.identity, capture, 0, 0, _properties);
                }

                // 同一命令流内解析后再交给 Canvas，避免取到上一次内容。
                _commands.ResolveAntiAliasedSurface(surface, Texture);
                Graphics.ExecuteCommandBuffer(_commands);
            }
            finally
            {
                // 命令缓冲不能保留该临时目标的引用。
                _commands.Clear();
                RenderTexture.active = previousTarget;
                RenderTexture.ReleaseTemporary(surface);
            }

            // 解析纹理只占据图层原有绘制范围及采样留白。
            UpdateQuad(min, max);
            return true;
        }

        /// <summary>释放当前图层的图形资源。</summary>
        public void Dispose()
        {
            // 透明纹理和网格都由当前图层统一释放。
            ReleaseTexture();
            if (CompositeMesh) UnityEngine.Object.Destroy(CompositeMesh);
            _commands.Release();
        }

        /// <summary>获取用于离屏绘制或合成的共享材质。</summary>
        /// <param name="material">用来保存共享材质的字段。</param>
        /// <param name="resourcePath">Resources 中的 Shader 路径。</param>
        /// <returns>设备支持时返回材质，否则返回 null。</returns>
        private static Material GetMaterial(ref Material material, string resourcePath)
        {
            // 材质在所有图层间共享，单图属性覆盖通过命令属性块传递。
            if (material) return material;
            var shader = Resources.Load<Shader>(resourcePath);
            if (shader && shader.isSupported)
                material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            return material;
        }

        /// <summary>为当前图层保留或重新申请解析目标。</summary>
        /// <param name="multisampled">多采样目标的尺寸和颜色规格。</param>
        /// <returns>能使用解析目标时返回 true。</returns>
        private bool EnsureOutput(RenderTextureDescriptor multisampled)
        {
            // 改变大小时先释放旧资源，像素预算满时沿用直接绘制。
            if (Texture && Texture.IsCreated() && Texture.width == multisampled.width &&
                Texture.height == multisampled.height) return true;
            ReleaseTexture();
            int pixels = multisampled.width * multisampled.height;
            if (_allocatedPixels + pixels > PixelBudget) return false;

            // 仅绘制阶段需要多采样，保留的目标只储存最终像素。
            multisampled.msaaSamples = 1;
            multisampled.bindMS = false;
            var output = new RenderTexture(multisampled)
            {
                name = "JChart resolved plot",
                hideFlags = HideFlags.HideAndDontSave,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            if (!output.Create())
            {
                // 失败时不消耗预算，并让 Canvas 使用现有网格。
                UnityEngine.Object.Destroy(output);
                return false;
            }

            // 登记当前纹理占用，重复绘制沿用同一个对象。
            Texture = output;
            _allocatedPixels += pixels;
            return true;
        }

        /// <summary>释放当前解析目标并退回其像素预算。</summary>
        private void ReleaseTexture()
        {
            // 可重入的清理也覆盖目标设备重建等情况。
            if (!Texture) return;
            _allocatedPixels -= Texture.width * Texture.height;
            Texture.Release();
            UnityEngine.Object.Destroy(Texture);
            Texture = null;
        }

        /// <summary>保留原材质中参与颜色和图案绘制的属性。</summary>
        /// <param name="source">图层的原材质。</param>
        /// <param name="texture">Canvas 分配给原材质的纹理。</param>
        private void PrepareProperties(Material source, Texture texture)
        {
            // 保留通用 uGUI 颜色与纹理，同时让原遮罩仍在 Canvas 处理。
            _properties.Clear();
            _properties.SetTexture("_MainTex", texture ? texture : UnityEngine.Texture2D.whiteTexture);
            var scale = source.mainTextureScale;
            var offset = source.mainTextureOffset;
            _properties.SetVector("_MainTex_ST", new Vector4(scale.x, scale.y, offset.x, offset.y));
            _properties.SetColor("_Color", source.HasProperty("_Color") ? source.color : Color.white);
            _properties.SetInt("_UIVertexColorAlwaysGammaSpace", QualitySettings.activeColorSpace == ColorSpace.Linear ? 1 : 0);
            _properties.SetFloat("_PlotAlphaClip", source.IsKeywordEnabled("UNITY_UI_ALPHACLIP") ? 1f : 0f);

            // 折线和面积的动画参数继续来自原材质。
            int style = GetStyle(source.shader);
            _properties.SetInt("_PlotSource", style);
            if (style != 0) _properties.SetFloat("_ChartEffectAmount", source.GetFloat("_ChartEffectAmount"));
            if (style == 2)
            {
                // 面积图顶部和基线继续使用用户的渐变色。
                _properties.SetColor("_BottomColor", source.GetColor("_BottomColor"));
                _properties.SetColor("_TopColor", source.GetColor("_TopColor"));
            }
        }

        /// <summary>将解析纹理映射回图层原有的坐标。</summary>
        /// <param name="min">记录离屏投影的左下范围。</param>
        /// <param name="max">记录离屏投影的右上范围。</param>
        private void UpdateQuad(Vector3 min, Vector3 max)
        {
            // 初始化后的顶点与索引缓冲只更新位置。
            _corners[0] = new Vector3(min.x, min.y, 0f);
            _corners[1] = new Vector3(max.x, min.y, 0f);
            _corners[2] = new Vector3(max.x, max.y, 0f);
            _corners[3] = new Vector3(min.x, max.y, 0f);
            if (!CompositeMesh)
            {
                // 新四边形沿用 Canvas 图层的材质、进深与排序。
                CompositeMesh = new Mesh { name = "JChart resolved quad", hideFlags = HideFlags.HideAndDontSave };
                CompositeMesh.MarkDynamic();
                using (var vertices = new VertexHelper())
                {
                    // 使用原生 UI 顶点布局，确保 Canvas 读取解析纹理的四分量 UV。
                    for (int i = 0; i < _corners.Length; i++)
                    {
                        // 原材质的颜色已经记录在纹理，合成顶点使用白色。
                        vertices.AddVert(_corners[i], Color.white, QuadUv[i]);
                    }
                    vertices.AddTriangle(0, 1, 2);
                    vertices.AddTriangle(0, 2, 3);
                    vertices.FillMesh(CompositeMesh);
                }
                return;
            }

            // 更新绘制区域，继续复用其余顶点通道。
            CompositeMesh.SetVertices(_corners);
        }
    }
}

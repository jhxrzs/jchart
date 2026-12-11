using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace JChart
{
    /// <summary>决定 JChart 图层使用的抗锯齿来源。</summary>
    public static class ChartCanvasAntialiasing
    {
        /// <summary>最近一次检查的相机目标规格，同一 Canvas 的图层复用查询。</summary>
        private static RenderTextureDescriptor _checkedTarget;

        /// <summary>最近一次检查的相机目标是否可以启用多采样。</summary>
        private static bool _targetSupportsMultisampling;

        /// <summary>是否允许 JChart 申请本地多采样目标。</summary>
        /// <remarks>关闭时，未由相机接管的图层继续使用已有材质的边缘覆盖。</remarks>
        public static bool OffscreenMultisamplingEnabled { get; set; } = true;

        /// <summary>由项目确认相机的自定义抗锯齿已包含指定 Canvas。</summary>
        /// <remarks>适用于项目能确认绘制顺序的渲染管线、相机堆叠和后处理。</remarks>
        public static Func<Canvas, Camera, bool> CameraAntialiasingOverride { get; set; }

        /// <summary>判断相机是否已负责整个根 Canvas 的抗锯齿。</summary>
        /// <param name="rootCanvas">当前图层所属的根 Canvas。</param>
        /// <returns>该 Canvas 可直绘到已抗锯齿的相机目标时返回 true。</returns>
        internal static bool UsesCameraAntialiasing(Canvas rootCanvas)
        {
            // 屏幕覆盖 Canvas 在相机绘制之后才合成。
            if (!rootCanvas || rootCanvas.renderMode != RenderMode.ScreenSpaceCamera) return false;
            var camera = rootCanvas.worldCamera;
            if (!camera || !camera.gameObject.activeInHierarchy) return false;

            // 由项目显式确认的 SRP 或后处理设置优先处理。
            if (CameraAntialiasingOverride?.Invoke(rootCanvas, camera) == true) return true;
            if (!camera.allowMSAA || GraphicsSettings.currentRenderPipeline || camera.actualRenderingPath != RenderingPath.Forward)
                return false;

            // 内置前向管线以相机的实际目标优先，屏幕目标再读取质量设置。
            var target = camera.targetTexture;
            if (target) return target.antiAliasing > 1 && SupportsMultisampling(target.descriptor);
            int samples = QualitySettings.antiAliasing;
            if (samples <= 1 || camera.stereoEnabled || camera.allowDynamicResolution) return false;

            // 检查屏幕所用格式和深度，排除硬件将当前级别降为单采样的情况。
            var descriptor = new RenderTextureDescriptor(Mathf.Max(1, camera.pixelWidth),
                Mathf.Max(1, camera.pixelHeight), camera.allowHDR ? RenderTextureFormat.DefaultHDR :
                    RenderTextureFormat.Default, 24) { msaaSamples = samples };
            return SupportsMultisampling(descriptor);
        }

        /// <summary>复用相同相机目标的硬件查询。</summary>
        /// <param name="descriptor">准备由相机绘制的目标。</param>
        /// <returns>该目标可以获得两个或更多采样时返回 true。</returns>
        private static bool SupportsMultisampling(RenderTextureDescriptor descriptor)
        {
            // 同屏的多个图层通常共享完全相同的相机目标。
            if (_checkedTarget.width == descriptor.width && _checkedTarget.height == descriptor.height &&
                _checkedTarget.graphicsFormat == descriptor.graphicsFormat &&
                _checkedTarget.depthBufferBits == descriptor.depthBufferBits &&
                _checkedTarget.msaaSamples == descriptor.msaaSamples && _checkedTarget.dimension == descriptor.dimension &&
                _checkedTarget.bindMS == descriptor.bindMS && _checkedTarget.memoryless == descriptor.memoryless)
                return _targetSupportsMultisampling;

            // 目标纹理或质量设置变化时重新核对硬件支持。
            _checkedTarget = descriptor;
            _targetSupportsMultisampling = ChartRuntimeCompatibility.GetSupportedMultisampleCount(descriptor) > 1;
            return _targetSupportsMultisampling;
        }
    }
}

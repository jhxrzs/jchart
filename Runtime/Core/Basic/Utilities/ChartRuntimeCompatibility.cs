using System.Runtime.InteropServices;
using UnityEngine;
#if !UNITY_2020_2_OR_NEWER
using UnityEngine.Experimental.Rendering;
#endif

namespace JChart
{
    /// <summary>集中处理图表运行时使用的 Unity 与 .NET 版本差异。</summary>
    internal static class ChartRuntimeCompatibility
    {
        /// <summary>获取不受时间缩放影响的应用运行时间。</summary>
        internal static double Realtime
        {
            get
            {
                // 旧版 Unity 只提供单精度实时钟，保持相同的时间来源。
#if UNITY_2020_2_OR_NEWER
                return Time.realtimeSinceStartupAsDouble;
#else
                return Time.realtimeSinceStartup;
#endif
            }
        }

        /// <summary>获取不受时间缩放影响且在本帧内一致的时刻。</summary>
        internal static double UnscaledFrameTime
        {
            get
            {
                // 两个版本均在同一帧内读到相同的时间，以便均摊图表刷新。
#if UNITY_2020_2_OR_NEWER
                return Time.unscaledTimeAsDouble;
#else
                return Time.unscaledTime;
#endif
            }
        }

        /// <summary>查询颜色目标可以申请的多重采样数。</summary>
        /// <param name="descriptor">包含颜色格式与期望采样数的渲染目标规格。</param>
        /// <returns>可用的采样数。只能单采样时返回 1。</returns>
        internal static int GetSupportedMultisampleCount(RenderTextureDescriptor descriptor)
        {
#if UNITY_2020_2_OR_NEWER
            // 新版 Unity 能按完整的纹理描述符查询硬件能力。
            return SystemInfo.GetRenderTextureSupportedMSAASampleCount(descriptor);
#else
            // 部分 Unity 2019.4 补丁没有描述符查询，从各档颜色格式能力判断。
            if (descriptor.msaaSamples <= 1 || SystemInfo.supportsMultisampledTextures == 0) return 1;
            var format = descriptor.graphicsFormat;
            if (format == GraphicsFormat.None) return 1;

            // 按不高于请求值的档位逐级检查，让设备使用它支持的最大采样数。
            if (descriptor.msaaSamples >= 8 && SystemInfo.IsFormatSupported(format, FormatUsage.MSAA8x)) return 8;
            if (descriptor.msaaSamples >= 4 && SystemInfo.IsFormatSupported(format, FormatUsage.MSAA4x)) return 4;
            if (descriptor.msaaSamples >= 2 && SystemInfo.IsFormatSupported(format, FormatUsage.MSAA2x)) return 2;
            return 1;
#endif
        }

        /// <summary>判断单精度数值能否参与坐标运算。</summary>
        /// <param name="value">待检查的轴值或几何参数。</param>
        /// <returns>既不是无穷也不是 NaN 时返回 true。</returns>
        internal static bool IsFinite(float value)
        {
            // 有限区间的比较同时排除无穷和 NaN。
            return value >= -float.MaxValue && value <= float.MaxValue;
        }

        /// <summary>判断双精度数值能否用于图表中间运算。</summary>
        /// <param name="value">待检查的数值。</param>
        /// <returns>有限时返回 true。</returns>
        internal static bool IsFinite(double value)
        {
            // 和单精度检查采用同一规则。
            return value >= -double.MaxValue && value <= double.MaxValue;
        }

        /// <summary>按已经确定的合法边界限制双精度数值。</summary>
        /// <param name="value">待限制的值。</param>
        /// <param name="minimum">有效区间的下界。</param>
        /// <param name="maximum">有效区间的上界。</param>
        /// <returns>落在有效区间内的值，NaN 保留原值。</returns>
        internal static double Clamp(double value, double minimum, double maximum)
        {
            // 用双精度完成比较，避免过早舍入到浮点端点。
            if (value < minimum) return minimum;
            return value > maximum ? maximum : value;
        }

        /// <summary>获取相邻可表示的单精度数与当前值的间距。</summary>
        /// <param name="magnitude">有限且非负的单精度数。</param>
        /// <returns>与最近的较大可表示数的距离，最大值处使用较小的邻居。</returns>
        internal static double AdjacentFloatSpacing(float magnitude)
        {
            // 共用相同的四字节表示，在旧 .NET 版本上也无需临时数组。
            var bits = new FloatBits { Value = magnitude };
            bits.Bits += bits.Bits == 0x7f7fffff ? -1 : 1;
            return System.Math.Abs((double)bits.Value - magnitude);
        }

        /// <summary>同一个单精度数的浮点和整数位表示。</summary>
        [StructLayout(LayoutKind.Explicit)]
        private struct FloatBits
        {
            /// <summary>用于计算间距的浮点表示。</summary>
            [FieldOffset(0)] internal float Value;

            /// <summary>用于递增或递减的原始二进制位。</summary>
            [FieldOffset(0)] internal int Bits;
        }
    }
}

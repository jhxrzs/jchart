using System.Runtime.InteropServices;
using UnityEngine;

namespace JH
{
    /// <summary>集中提供图表在不同 Unity 与 .NET 版本上共用的数值和时钟。</summary>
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

        /// <summary>为一个原始数值坐标提供不受图表排序和投影影响的身份。</summary>
        /// <param name="value">在轴上使用的原始数值。</param>
        /// <returns>按单精度数据的实际位表示生成的图元编号。</returns>
        internal static long CoordinateId(float value)
        {
            // 正负零属于同一个图表坐标，所有编号为非零正整数。
            var bits = new FloatBits { Value = value == 0f ? 0f : value };
            return (long)(uint)bits.Bits + 1L;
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

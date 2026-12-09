#if UNITY_2021_2_OR_NEWER
using System.Buffers;
#else
using System;
#endif

namespace JH
{
    /// <summary>复用图表短时计算使用的值类型数组。</summary>
    /// <typeparam name="T">采样点或批量筛选标记的类型。</typeparam>
    internal static class ChartArrayPool<T> where T : struct
    {
#if !UNITY_2021_2_OR_NEWER
        /// <summary>旧版 .NET 每个线程保留最近使用的最大缓冲。</summary>
        [ThreadStatic] private static T[] _available;
#endif

        /// <summary>取得至少能容纳指定元素数量的缓冲。</summary>
        /// <param name="count">此次计算使用的元素数量。</param>
        /// <returns>归还前由调用者独占的工作缓冲。</returns>
        internal static T[] Rent(int count)
        {
#if UNITY_2021_2_OR_NEWER
            // 新版 .NET 使用内置的共享数组池。
            return ArrayPool<T>.Shared.Rent(count);
#else
            // 取出合适的缓冲，重入调用会得到独立的存储。
            if (_available == null || _available.Length < count) return new T[count];
            var buffer = _available;
            _available = null;
            return buffer;
#endif
        }

        /// <summary>将不再使用的缓冲归还给当前版本的存储池。</summary>
        /// <param name="buffer">本轮已使用完毕的数组。</param>
        internal static void Return(T[] buffer)
        {
#if UNITY_2021_2_OR_NEWER
            // 内置池决定该尺寸的缓冲是否继续保留。
            ArrayPool<T>.Shared.Return(buffer);
#else
            // 只保留常用尺寸，避免偶尔处理的超大输入长期占用内存。
            const int maxCachedElements = 65536;
            if (buffer.Length <= maxCachedElements && (_available == null || _available.Length < buffer.Length))
                _available = buffer;
#endif
        }
    }
}

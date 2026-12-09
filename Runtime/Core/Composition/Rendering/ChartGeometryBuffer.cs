using System.Collections.Generic;
#if UNITY_2020_1_OR_NEWER
using Unity.Collections;
#endif

namespace JH
{
    /// <summary>用于构造和复用单个几何批次的顶点或索引缓冲。</summary>
    /// <typeparam name="T">几何元素的值类型。</typeparam>
    internal sealed class ChartGeometryBuffer<T> where T : struct
    {
        /// <summary>使用直接上传路径时持有的托管缓冲。</summary>
        internal List<T> Managed { get; }

#if UNITY_2020_1_OR_NEWER
        /// <summary>使用 MeshData 路径时跨帧复用的原生容量。</summary>
        private NativeArray<T> _native;

        /// <summary>已写入原生缓冲的有效元素数。</summary>
        private int _nativeCount;

        /// <summary>由当前缓冲拥有的原生数据视图。</summary>
        internal NativeArray<T> Native => _native;
#endif

        /// <summary>选择此缓冲生命周期内使用的存储。</summary>
        /// <param name="useNative">是否为当前批次使用原生内存。</param>
        internal ChartGeometryBuffer(bool useNative)
        {
#if UNITY_2020_1_OR_NEWER
            // 原生路径的容量延迟到写入时申请。
            if (useNative) return;
#endif
            // 托管路径沿用原有列表的容量增长行为。
            Managed = new List<T>();
        }

        /// <summary>当前已写入且可用的元素数量。</summary>
        internal int Count =>
#if UNITY_2020_1_OR_NEWER
            Managed != null ? Managed.Count : _nativeCount;
#else
            Managed.Count;
#endif

        /// <summary>读取一个有效的顶点或索引。</summary>
        /// <param name="index">有效范围内的元素下标。</param>
        internal T this[int index] =>
#if UNITY_2020_1_OR_NEWER
            Managed != null ? Managed[index] : _native[index];
#else
            Managed[index];
#endif

        /// <summary>从缓冲末尾写入一个元素。</summary>
        /// <param name="value">当前图元的顶点或索引。</param>
        internal void Add(T value)
        {
#if UNITY_2020_1_OR_NEWER
            // 原生缓冲只在容量不足时扩容，已有数据保留在原有位置。
            if (Managed == null)
            {
                // 默认视图没有存储，首次写入走同一个扩容入口。
                if (!_native.IsCreated || _nativeCount == _native.Length) Grow();
                _native[_nativeCount++] = value;
                return;
            }
#endif
            // 直接上传路径保持原有列表表示。
            Managed.Add(value);
        }

        /// <summary>清除本批数据并保留已经申请的容量。</summary>
        internal void Clear()
        {
#if UNITY_2020_1_OR_NEWER
            // 原生元素只按有效数量读取，无需清空底层内存。
            if (Managed == null)
            {
                _nativeCount = 0;
                return;
            }
#endif
            // 保留托管列表容量供下一帧复用。
            Managed.Clear();
        }

#if UNITY_2020_1_OR_NEWER
        /// <summary>释放由当前缓冲拥有的原生容量。</summary>
        internal void Release()
        {
            // 清除所有权记录，允许组件在多次销毁路径中安全调用。
            if (_native.IsCreated) _native.Dispose();
            _native = default;
            _nativeCount = 0;
        }

        /// <summary>增长原生容量并保留本轮已写入的元素。</summary>
        private void Grow()
        {
            // 按倍数申请长期缓冲，稳定帧不进入这条路径。
            int capacity = _nativeCount == 0 ? 4 : _nativeCount * 2;
            var resized = new NativeArray<T>(capacity, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
            if (_native.IsCreated)
            {
                // 把有效范围转移到新缓冲，再释放原有内存。
                NativeArray<T>.Copy(_native, resized, _nativeCount);
                _native.Dispose();
            }

            // 下一次追加开始使用新容量。
            _native = resized;
        }
#endif
    }
}

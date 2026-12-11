using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

#if ODIN_INSPECTOR
using Sirenix.OdinInspector;
#endif

namespace JChart
{
    /// <summary>
    ///  缓存排序后的数据点及其最小值和最大值。
    /// </summary>
    /// <typeparam name="TPoint">参与排序的原始数据点类型。</typeparam>
    [Serializable]
    public abstract class BasicSort<TPoint> : EachProcessor<TPoint>, ISort<TPoint>
        where TPoint : struct
    {
        /// <summary>
        ///  最近一次计算得到的最小值。
        /// </summary>
        [SerializeField] [FormerlySerializedAs("<Min>k__BackingField")]
#if ODIN_INSPECTOR
        [ReadOnly]
        [LabelText("最小值")]
#endif
        private TPoint min;

        /// <summary>
        ///  最近一次计算得到的最大值。
        /// </summary>
        [SerializeField] [FormerlySerializedAs("<Max>k__BackingField")]
#if ODIN_INSPECTOR
        [ReadOnly]
        [LabelText("最大值")]
#endif
        private TPoint max;

        /// <summary>
        ///  原始点排序后的缓存。
        /// </summary>
        [SerializeField]
#if ODIN_INSPECTOR
        [ReadOnly]
        [LabelText("排序后的数据列表")]
#endif
        private List<TPoint> sortedData = new List<TPoint>();

        /// <summary>
        ///  缓存的排序列表需要重新计算。
        /// </summary>
        private bool _orderDirty = true;

        /// <summary>
        ///  缓存的数据边界需要重新计算。
        /// </summary>
        private bool _rangeDirty = true;

        /// <summary>
        ///  对外暴露的实时只读列表。
        /// </summary>
        private SortedView _view;

        /// <summary>
        ///  读取当前数据中的最小值。
        /// </summary>
        public TPoint Min
        {
            get
            {
                // 读取轴范围时只更新边界。
                EnsureRange();
                return min;
            }
        }

        /// <summary>
        ///  读取当前数据中的最大值。
        /// </summary>
        public TPoint Max
        {
            get
            {
                // 与最小值共用同一次范围扫描。
                EnsureRange();
                return max;
            }
        }

        /// <summary>
        ///  排序时使用的比较器。
        /// </summary>
        public abstract IComparer<TPoint> Comparer { get; }

        /// <summary>
        ///  读取实时排序列表，已保存的视图也能读到最新数据。
        /// </summary>
        public IReadOnlyList<TPoint> SortedData => _view ?? (_view = new SortedView(this));

        /// <summary>
        ///  读取当前绘制使用的排序缓存。
        /// </summary>
        internal IReadOnlyList<TPoint> OrderedData
        {
            get
            {
                // 绘制周期内复用已经排序的数据。
                EnsureOrder();
                return sortedData;
            }
        }

        /// <summary>
        ///  立即计算排序结果，供显式调用和其他图表使用。
        /// </summary>
        public override void Process()
        {
            // 显式计算始终以当前数据为准。
            Invalidate();
            EnsureOrder();
        }

        /// <summary>
        ///  数据写入后，等待下一次访问时更新缓存。
        /// </summary>
        internal void Invalidate()
        {
            // 一批连续写入可以共用后续的一次计算。
            _orderDirty = true;
            _rangeDirty = true;
        }

        /// <summary>
        ///  在需要完整序列时重建排序列表。
        /// </summary>
        private void EnsureOrder()
        {
            // 已经计算的序列可以由多个读取者共享。
            if (!_orderDirty) return;

            // 复用列表容量并缓存这次读取的数据和比较器。
            var data = Data.Data;
            var comparer = Comparer;
            sortedData.Clear();
            bool ordered = true;
            int maxIndex = 0;

            // 复制数据时检测是否已经有序，避免对时序数据再次排序。
            for (int index = 0; index < data.Count; index++)
            {
                var point = data[index];
                if (ordered && index > 0)
                {
                    // 保存第一次到达最大值的位置，使同值边界与范围扫描一致。
                    int order = comparer.Compare(sortedData[index - 1], point);
                    ordered = order <= 0;
                    if (order < 0) maxIndex = index;
                }

                // 以当前插入顺序先填充连续缓冲。
                sortedData.Add(point);
            }

            // 乱序输入仍能得到完整的已排序序列。
            if (!ordered)
            {
                // 从插入顺序提取边界，保持同值情况下访问顺序无关。
                EnsureRange();
                sortedData.Sort(comparer);
            }
            else if (_rangeDirty)
            {
                // 有序输入的边界已经在复制过程中得到。
                min = sortedData.Count == 0 ? default : sortedData[0];
                max = sortedData.Count == 0 ? default : sortedData[maxIndex];
                _rangeDirty = false;
            }

            // 后续消费者可以读取同一份排序结果。
            _orderDirty = false;
        }

        /// <summary>
        ///  只求最小值和最大值，供无需读取完整序列的坐标轴使用。
        /// </summary>
        private void EnsureRange()
        {
            // 先返回本批数据已经准备好的边界。
            if (!_rangeDirty) return;

            // 无数据时将范围复位为默认值。
            var data = Data.Data;
            min = data.Count == 0 ? default : data[0];
            max = min;
            var comparer = Comparer;

            // 一次遍历同时更新最小值和最大值。
            for (int index = 1; index < data.Count; index++)
            {
                var point = data[index];
                if (comparer.Compare(point, min) < 0) min = point;
                if (comparer.Compare(point, max) > 0) max = point;
            }

            // 后续的范围读取共享同一个结果。
            _rangeDirty = false;
        }

        /// <summary>
        ///  将只读列表的访问转交给最新的排序缓存。
        /// </summary>
        private sealed class SortedView : IReadOnlyList<TPoint>
        {
            /// <summary>
            ///  提供排序缓存的处理器。
            /// </summary>
            private readonly BasicSort<TPoint> _owner;

            /// <summary>
            ///  创建可跨刷新保留的只读视图。
            /// </summary>
            /// <param name="owner">提供排序缓存的处理器。</param>
            public SortedView(BasicSort<TPoint> owner)
            {
                // 在每次读取时由处理器判断是否需要重算。
                _owner = owner;
            }

            /// <summary>
            ///  当前排序序列中的元素数量。
            /// </summary>
            public int Count => _owner.OrderedData.Count;

            /// <summary>
            ///  获取当前排序序列的指定元素。
            /// </summary>
            /// <param name="index">排序序列中的索引。</param>
            public TPoint this[int index] => _owner.OrderedData[index];

            /// <summary>
            ///  枚举当前的排序序列。
            /// </summary>
            /// <returns>当前排序序列的枚举器。</returns>
            public IEnumerator<TPoint> GetEnumerator()
            {
                // 开始枚举时准备最新的数据。
                return _owner.OrderedData.GetEnumerator();
            }

            /// <summary>
            ///  提供非泛型枚举入口。
            /// </summary>
            /// <returns>当前排序序列的枚举器。</returns>
            IEnumerator IEnumerable.GetEnumerator()
            {
                // 共用泛型枚举逻辑。
                return GetEnumerator();
            }
        }
    }
}

using System;
using System.Buffers;
using System.Collections;
using System.Collections.Generic;

namespace JH
{
    /// <summary>
    ///  固定容量的环形列表。新项超过容量时丢弃最早的项，重复项在原位置更新。
    /// </summary>
    /// <typeparam name="T">列表保存的元素类型。</typeparam>
    public class FixedUniqueArray<T> : IList<T>, IReadOnlyList<T>
    {
        /// <summary>
        ///  按实际环形位置保存的元素。
        /// </summary>
        private readonly T[] _array;

        /// <summary>
        ///  根据元素直接查到它的环形位置。
        /// </summary>
        private Dictionary<Key, int> _positions;

        /// <summary>
        ///  第一个逻辑元素的环形位置。
        /// </summary>
        private int _head;

        /// <summary>当前是否正在确认条件删除及其新索引。</summary>
        private bool _compacting;

        /// <summary>
        ///  列表最多可以保存的唯一元素数量。
        /// </summary>
        public int MaxSize { get; }

        /// <summary>
        ///  当前元素数量。
        /// </summary>
        public int Count { get; private set; }

        /// <summary>
        ///  该列表支持修改。
        /// </summary>
        public bool IsReadOnly => false;

#if UNITY_EDITOR
        /// <summary>
        ///  供 Inspector 预览识别数据是否已更新的版本号。
        /// </summary>
        internal int Version { get; private set; }
#endif

        /// <summary>
        ///  创建具有指定容量和去重比较器的环形列表。
        /// </summary>
        /// <param name="maxSize">必须大于零的容量。</param>
        /// <param name="comparer">用于判定元素是否重复的比较器。</param>
        public FixedUniqueArray(int maxSize, IEqualityComparer<T> comparer = null)
        {
            // 容量必须能容纳至少一个元素。
            if (maxSize <= 0)
                throw new ArgumentException("maxSize 必须为正数", nameof(maxSize));

            // 预留固定容量，避免滚动写入中扩容。
            MaxSize = maxSize;
            _array = new T[maxSize];
            _positions = new Dictionary<Key, int>(maxSize, new KeyComparer(comparer ?? EqualityComparer<T>.Default));
        }

        /// <summary>
        ///  追加新元素，或在原位置更新已有元素。
        /// </summary>
        /// <param name="item">需要保存的元素。</param>
        public void Add(T item)
        {
            // 条件删除确认过程中保留原数据和槽位。
            EnsureWritable();

            // 命中去重索引时直接更新，保留原有逻辑顺序。
            if (TryReplace(item)) return;

            // 满容量时仅移除首项，不搬动任何其他元素。
            if (Count == MaxSize) RemoveAt(0);

            // 在当前逻辑末尾写入新项并登记它的位置。
            int slot = Slot(Count);
            _array[slot] = item;
            _positions.Add(new Key(item), slot);
            Count++;
#if UNITY_EDITOR
            Version++;
#endif
        }

        /// <summary>
        ///  移除指定元素。
        /// </summary>
        /// <param name="item">需要移除的元素。</param>
        /// <returns>列表包含并移除了该元素时返回 true。</returns>
        public bool Remove(T item)
        {
            // 条件删除确认过程中保留原数据和槽位。
            EnsureWritable();

            // 通过元素索引定位，不扫描整个列表。
            int index = IndexOf(item);
            if (index < 0) return false;

            // 统一维护数组、元素位置和数量。
            RemoveAt(index);
            return true;
        }

        /// <summary>
        ///  获取指定元素的逻辑索引。
        /// </summary>
        /// <param name="item">需要查找的元素。</param>
        /// <returns>元素索引，未找到时返回 -1。</returns>
        public int IndexOf(T item)
        {
            // 从物理槽位反推相对头部的逻辑位置。
            if (!_positions.TryGetValue(new Key(item), out int slot)) return -1;
            return slot < _head ? MaxSize - _head + slot : slot - _head;
        }

        /// <summary>
        ///  在指定位置插入元素，重复项在已有位置更新。
        /// </summary>
        /// <param name="index">插入前的逻辑索引，允许使用 Count 追加。</param>
        /// <param name="item">需要插入的元素。</param>
        public void Insert(int index, T item)
        {
            // 条件删除确认过程中保留原数据和槽位。
            EnsureWritable();

            // 插入可以使用当前末端的下一个位置。
            if ((uint)index > (uint)Count)
                throw new ArgumentOutOfRangeException(nameof(index));

            // 重复元素仍遵循固定容量列表的原位更新语义。
            if (TryReplace(item)) return;

            // 满容量时腾出一个槽位，并修正待插入位置。
            if (Count == MaxSize)
            {
                RemoveAt(0);
                if (index > 0) index--;
            }

            // 调整首部或后续元素，为新元素留下空槽。
            if (index == 0)
            {
                // 在首部插入时只需前移起点。
                _head = _head == 0 ? MaxSize - 1 : _head - 1;
            }
            else
            {
                // 将插入点后方的元素逐个向右移一格。
                for (int i = Count; i > index; i--)
                    Move(Slot(i - 1), Slot(i));
            }

            // 最后登记新元素，维持实际槽位和逻辑顺序一致。
            int slot = Slot(index);
            _array[slot] = item;
            _positions.Add(new Key(item), slot);
            Count++;
#if UNITY_EDITOR
            Version++;
#endif
        }

        /// <summary>
        ///  删除指定位置的元素。
        /// </summary>
        /// <param name="index">待删除元素的逻辑索引。</param>
        public void RemoveAt(int index)
        {
            // 条件删除确认过程中保留原数据和槽位。
            EnsureWritable();

            // 删除前从查找表中移除当前元素。
            int slot = CheckedSlot(index);
            _positions.Remove(new Key(_array[slot]));

            // 搬移距离待删除位置较近的一端，减少需要更新索引的元素数量。
            if (index < Count / 2)
            {
                // 优先移动靠近首端的一侧，并释放原首槽。
                for (int i = index; i > 0; i--)
                    Move(Slot(i - 1), Slot(i));

                // 将下一槽设为首部，允许回绕到数组起点。
                _array[_head] = default;
                _head = Slot(1);
            }
            else
            {
                // 元素接近末端时，只需移动它右侧的元素。
                for (int i = index; i + 1 < Count; i++)
                    Move(Slot(i + 1), Slot(i));

                // 清理不再属于列表的最后一个槽位。
                _array[Slot(Count - 1)] = default;
            }

            // 数据和查找表更新完成后再发布数量。
            Count--;
#if UNITY_EDITOR
            Version++;
#endif
        }

        /// <summary>一次遍历确认匹配项并按原顺序压缩剩余元素。</summary>
        /// <param name="predicate">判断元素是否需要删除的函数。</param>
        /// <returns>删除的元素数量。</returns>
        internal int RemoveWhere(Predicate<T> predicate)
        {
            // 即使条件再次调用当前列表，也只允许读取这一轮数据。
            EnsureWritable();
            int count = Count;
            if (count == 0) return 0;
            var remove = ArrayPool<bool>.Shared.Rent(count);
            _compacting = true;
            try
            {
                // 先完整求值，避免条件异常时留下部分删除结果。
                int removed = 0;
                for (int read = 0; read < count; read++)
                {
                    // 每项只调用一次条件，保持原始访问顺序。
                    remove[read] = predicate(_array[Slot(read)]);
                    if (remove[read]) removed++;
                }

                // 没有匹配项时保留原有索引和预览状态。
                if (removed == 0) return 0;

                // 先建立目标位置索引，比较器失败时原数据与索引均保持完整。
                var positions = new Dictionary<Key, int>(count - removed, _positions.Comparer);
                int write = 0;
                for (int read = 0; read < count; read++)
                {
                    // 目标位置沿现有环形表头连续排列。
                    if (remove[read]) continue;
                    positions.Add(new Key(_array[Slot(read)]), Slot(write++));
                }

                // 写入只会向已读取的位置移动，回绕时也不会覆盖待复制元素。
                write = 0;
                for (int read = 0; read < count; read++)
                {
                    // 前缀已经位于目标槽时直接保留。
                    if (remove[read]) continue;
                    if (write != read) _array[Slot(write)] = _array[Slot(read)];
                    write++;
                }

                // 释放不再使用的元素，最后发布索引与数量。
                for (int index = write; index < count; index++) _array[Slot(index)] = default;
                _positions = positions;
                Count = write;
                if (write == 0) _head = 0;
#if UNITY_EDITOR
                Version++;
#endif
                return removed;
            }
            finally
            {
                // 无论确认是否成功，下次都能继续修改并复用缓冲区。
                _compacting = false;
                ArrayPool<bool>.Shared.Return(remove);
            }
        }

        /// <summary>拒绝条件及比较回调在删除确认期间重入修改。</summary>
        private void EnsureWritable()
        {
            // 允许读取当前快照，写入必须在整批操作结束后进行。
            if (_compacting) throw new InvalidOperationException("不能在批量删除条件中修改同一个列表。");
        }

        /// <summary>
        ///  判断列表是否包含指定元素。
        /// </summary>
        /// <param name="item">用于查找的元素。</param>
        /// <returns>该元素已存在时返回 true。</returns>
        public bool Contains(T item)
        {
            // 与添加操作共享同一去重比较器。
            return _positions.ContainsKey(new Key(item));
        }

        /// <summary>
        ///  清空列表并释放对当前元素的引用。
        /// </summary>
        public void Clear()
        {
            // 条件删除确认过程中保留原数据和槽位。
            EnsureWritable();

            // 只清理环形列表中尚在使用的两段。
            if (Count == 0) return;
            int firstLength = Math.Min(Count, MaxSize - _head);
            Array.Clear(_array, _head, firstLength);
            Array.Clear(_array, 0, Count - firstLength);

            // 清除索引，回到空数组状态。
            _positions.Clear();
            _head = 0;
            Count = 0;
#if UNITY_EDITOR
            Version++;
#endif
        }

        /// <summary>
        ///  按列表顺序复制到现有数组。
        /// </summary>
        /// <param name="target">存放复制结果的目标数组。</param>
        /// <param name="index">目标数组中开始写入的位置。</param>
        public void CopyTo(T[] target, int index)
        {
            // 保留 IList 对目标数组和可写范围的校验。
            if (target == null) throw new ArgumentNullException(nameof(target));
            if (index < 0) throw new ArgumentOutOfRangeException(nameof(index));
            if (target.Length - index < Count) throw new ArgumentException("目标数组空间不足", nameof(target));

            // 物理上折返的列表最多使用两次连续复制。
            int firstLength = Math.Min(Count, MaxSize - _head);
            Array.Copy(_array, _head, target, index, firstLength);
            Array.Copy(_array, 0, target, index + firstLength, Count - firstLength);
        }

        /// <summary>
        ///  枚举当前列表中的所有元素。
        /// </summary>
        /// <returns>按逻辑位置从首至尾的枚举器。</returns>
        public IEnumerator<T> GetEnumerator()
        {
            // 逻辑索引对外保持连续。
            for (int index = 0; index < Count; index++)
                yield return _array[Slot(index)];
        }

        /// <summary>
        ///  为非泛型调用方提供相同顺序的枚举器。
        /// </summary>
        /// <returns>列表的非泛型枚举器。</returns>
        IEnumerator IEnumerable.GetEnumerator()
        {
            // 复用泛型枚举实现。
            return GetEnumerator();
        }

        /// <summary>
        ///  读取或替换列表中指定位置的元素。
        /// </summary>
        /// <param name="index">元素的逻辑索引。</param>
        public T this[int index]
        {
            // 先进行列表索引校验，再访问物理数组。
            get => _array[CheckedSlot(index)];
            set
            {
                // 条件删除确认过程中保留原数据和槽位。
                EnsureWritable();

                // 保留重复值更新已有位置的语义。
                int slot = CheckedSlot(index);
                if (TryReplace(value)) return;

                // 用新值取代旧值，同时更新查找表中的键。
                _positions.Remove(new Key(_array[slot]));
                _array[slot] = value;
                _positions.Add(new Key(value), slot);
#if UNITY_EDITOR
                Version++;
#endif
            }
        }

        /// <summary>
        ///  更新已存在的相等元素。
        /// </summary>
        /// <param name="item">用于替换当前元素的值。</param>
        /// <returns>找到并更新元素时返回 true。</returns>
        private bool TryReplace(T item)
        {
            // 判断重复值的过程与滚动窗口大小无关。
            var key = new Key(item);
            if (!_positions.TryGetValue(key, out int slot)) return false;

            // 让查找表和数据槽同时指向最新对象，释放旧对象的引用。
            _positions.Remove(key);
            _positions.Add(key, slot);
            _array[slot] = item;
#if UNITY_EDITOR
            Version++;
#endif
            return true;
        }

        /// <summary>
        ///  在两个物理槽位之间搬移元素。
        /// </summary>
        /// <param name="source">元素的原槽位。</param>
        /// <param name="destination">元素的新槽位。</param>
        private void Move(int source, int destination)
        {
            // 搬移数据时同步更新查找表。
            var item = _array[source];
            _array[destination] = item;
            _positions[new Key(item)] = destination;
        }

        /// <summary>
        ///  将已验证的逻辑索引转换到环形数组。
        /// </summary>
        /// <param name="index">相对于表头的元素索引。</param>
        /// <returns>元素所使用的物理槽位。</returns>
        private int Slot(int index)
        {
            // 达到数组末尾时从位置零回绕。
            int tailLength = MaxSize - _head;
            return index >= tailLength ? index - tailLength : index + _head;
        }

        /// <summary>
        ///  验证索引并取得相应的环形位置。
        /// </summary>
        /// <param name="index">相对于表头的元素索引。</param>
        /// <returns>元素所使用的物理槽位。</returns>
        private int CheckedSlot(int index)
        {
            // 负值和超出列表末端的值都无效。
            if ((uint)index >= (uint)Count)
                throw new ArgumentOutOfRangeException(nameof(index));
            return Slot(index);
        }

        /// <summary>
        ///  包装字典的键，使引用类型仍可存储 null。
        /// </summary>
        private readonly struct Key
        {
            /// <summary>元素本身。</summary>
            public readonly T Value;

            /// <summary>将元素保存在字典键中。</summary>
            /// <param name="value">包括 null 在内的任意合法元素。</param>
            public Key(T value)
            {
                // 字典保存结构体键，值仍可为 null。
                Value = value;
            }
        }

        /// <summary>
        ///  使用调用方指定的元素比较器对字典键去重。
        /// </summary>
        private sealed class KeyComparer : IEqualityComparer<Key>
        {
            /// <summary>原始元素的比较器。</summary>
            private readonly IEqualityComparer<T> _comparer;

            /// <summary>保存列表使用的去重策略。</summary>
            /// <param name="comparer">原始元素的比较器。</param>
            public KeyComparer(IEqualityComparer<T> comparer)
            {
                // 等值判断以调用方的比较器为准。
                _comparer = comparer;
            }

            /// <summary>判断两个元素键是否相同。</summary>
            /// <param name="x">参与比较的第一个元素键。</param>
            /// <param name="y">参与比较的第二个元素键。</param>
            /// <returns>两个键的元素按列表的比较器相等时返回 true。</returns>
            public bool Equals(Key x, Key y)
            {
                // 包括空值在内的相等判断与原有列表一致。
                return _comparer.Equals(x.Value, y.Value);
            }

            /// <summary>计算元素键的哈希值。</summary>
            /// <param name="obj">需要计算哈希值的元素键。</param>
            /// <returns>用于在位置索引中查找该元素的哈希值。</returns>
            public int GetHashCode(Key obj)
            {
                // 与 HashSet 的空值规则保持一致。
                return obj.Value is null ? 0 : _comparer.GetHashCode(obj.Value);
            }
        }
    }
}

using System;
using System.Buffers;
using UnityEngine;
using System.Collections.Generic;

namespace JH
{
    /// <summary>
    /// LTTB（Largest Triangle Three Buckets）降采样算法
    /// </summary>
    public static class LttbUtility
    {
        /// <summary>
        /// LTTB（Largest Triangle Three Buckets）降采样
        /// </summary>
        /// <param name="origin">原始数据点集（必须有序，通常按X递增）</param>
        /// <param name="threshold">目标采样点数（>=3 且 小于 origin.Count，否则直接返回原始）</param>
        /// <param name="result">采样结果将写入此集合（会先Clear）</param>
        public static void LttbDownSample(
            IReadOnlyList<Vector2> origin, int threshold, List<Vector2> result)
        {
            // 无须降采样时保留输入输出为同一个集合的行为。
            int count = origin.Count;
            if (threshold >= count || threshold < 3)
            {
                // 输入和输出相同，原集合已经包含全部数据。
                if (ReferenceEquals(origin, result)) return;

                // 复制其余有效的输入集合。
                result.Clear();
                result.AddRange(origin);
                return;
            }

            // 数组已有连续内存，可以直接按索引读取采样点。
            if (origin is Vector2[] array)
            {
                Sample(array.AsSpan(), threshold, result);
                return;
            }

            // 从池中租用连续缓冲，去掉采样内层循环的接口索引调用。
            var buffer = ArrayPool<Vector2>.Shared.Rent(count);
            try
            {
                // 内置排序结果是 List，可一次性复制；自定义输入按索引读取。
                if (origin is List<Vector2> list)
                    list.CopyTo(buffer);
                else
                    for (int index = 0; index < count; index++)
                        buffer[index] = origin[index];

                // 完成快照后才写输出，也支持以同一个列表进行原地采样。
                Sample(buffer.AsSpan(0, count), threshold, result);
            }
            finally
            {
                // 每次刷新归还缓冲，多个图表可以轮流使用同一块内存。
                ArrayPool<Vector2>.Shared.Return(buffer);
            }
        }

        /// <summary>
        ///  在连续数据上按原有的桶边界和面积比较规则选取采样点。
        /// </summary>
        /// <param name="origin">按 X 排序的连续采样输入。</param>
        /// <param name="threshold">输出点数。</param>
        /// <param name="result">复用的输出列表。</param>
        private static void Sample(ReadOnlySpan<Vector2> origin, int threshold, List<Vector2> result)
        {
            // 清空输出并以输入长度确定桶的分布。
            result.Clear();
            int n = origin.Length;

            // 去除首尾后按整数边界分桶，避免点数大时舍入到相邻桶。
            int innerCount = n - 2;
            int bucketCount = threshold - 2;

            // 3. 保留第一个点
            result.Add(origin[0]);
            int a = 0; // 上一个被选中点的下标

            // 4. 逐个bucket处理
            for (int i = 0; i < bucketCount; i++)
            {
                // 4.1 计算下一个bucket的平均点（用于三角面积计算）
                int rangeStart = (int)((long)(i + 1) * innerCount / bucketCount) + 1;
                int rangeEnd = (int)Math.Min(n, (long)(i + 2) * innerCount / bucketCount + 1);

                // 用双精度累加，避免有限数据在取平均前溢出。
                double avgX = 0d, avgY = 0d;
                int avgRange = rangeEnd - rangeStart;
                for (int j = rangeStart; j < rangeEnd; j++)
                {
                    // 每个点通过接口只读取一次。
                    var point = origin[j];
                    avgX += point.x;
                    avgY += point.y;
                }

                if (avgRange > 0)
                {
                    avgX /= avgRange;
                    avgY /= avgRange;
                }
                else if (rangeStart - 1 < n)
                {
                    // 如果没有可用的平均点，则用前一个
                    var point = origin[rangeStart - 1];
                    avgX = point.x;
                    avgY = point.y;
                }

                // 4.2 在当前bucket内，寻找与a点、avg点组成三角形面积最大的那个点
                int bucketStart = (int)((long)i * innerCount / bucketCount) + 1;
                int bucketEnd = rangeStart;
                double maxArea = -1d;
                int maxAreaIndex = bucketStart;

                // 三角形的两个公共顶点在桶内保持固定。
                var previous = origin[a];
                double anchorToAverageX = previous.x - avgX;
                double averageToAnchorY = avgY - previous.y;

                for (int j = bucketStart; j < bucketEnd; j++)
                {
                    // 读取一次候选点，保持原有三角形运算次序。
                    var candidate = origin[j];

                    // 差值和叉积均使用双精度，以保留尺度变化后的三角形比较结果。
                    double area = Math.Abs(
                        anchorToAverageX * ((double)candidate.y - previous.y) -
                        ((double)previous.x - candidate.x) * averageToAnchorY
                    );
                    if (area > maxArea)
                    {
                        maxArea = area;
                        maxAreaIndex = j;
                    }
                }

                // 4.3 选中的点加入结果
                result.Add(origin[maxAreaIndex]);

                // 4.4 更新a为刚选中的点
                a = maxAreaIndex;
            }

            // 5. 保留最后一个点
            result.Add(origin[n - 1]);
        }
    }
}

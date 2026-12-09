using System;
using UnityEngine;

namespace JH
{
    /// <summary>按轴上一条可见边界裁切凸多边形。</summary>
    internal static class ChartPolygonClip
    {
        /// <summary>从一个封闭轮廓中保留某根轴边界内的部分。</summary>
        /// <param name="input">提供有效顶点的上轮缓冲。</param>
        /// <param name="count">输入的有效顶点数。</param>
        /// <param name="output">接收裁切后的轮廓缓冲。</param>
        /// <param name="axis">需要比较的横向或纵向分量。</param>
        /// <param name="limit">位于同一坐标系的边界。</param>
        /// <param name="greater">选择保留大于边界的一侧。</param>
        /// <returns>新凸轮廓的有效顶点数。</returns>
#if UNITY_2021_2_OR_NEWER
        internal static int Clip(ReadOnlySpan<Vector2> input, int count, Span<Vector2> output, int axis, float limit, bool greater)
#else
        internal static int Clip(Vector2[] input, int count, Vector2[] output, int axis, float limit, bool greater)
#endif
        {
            // 已经没有面积的轮廓不必继续查找交点。
            if (count < 3) return 0;
            int written = 0;
            var previous = input[count - 1];
            bool previousInside = greater ? previous[axis] >= limit : previous[axis] <= limit;
            for (int index = 0; index < count; index++)
            {
                // 只有实际穿越边界时插入新的交点，边界原顶点只写一次。
                var current = input[index];
                bool inside = greater ? current[axis] >= limit : current[axis] <= limit;
                if (inside != previousInside && previous[axis] != limit && current[axis] != limit)
                {
                    // 用双精度处理极端数值端点，裁剪轴分量精确取边界值。
                    double t = ((double)limit - previous[axis]) / ((double)current[axis] - previous[axis]);
                    int other = 1 - axis;
                    var intersection = Vector2.zero;
                    intersection[axis] = limit;
                    intersection[other] = (float)(previous[other] + ((double)current[other] - previous[other]) * t);
                    output[written++] = intersection;
                }

                // 保留内部顶点和原先的凸轮廓顺序。
                if (inside) output[written++] = current;
                previous = current;
                previousInside = inside;
            }
            return written;
        }
    }
}

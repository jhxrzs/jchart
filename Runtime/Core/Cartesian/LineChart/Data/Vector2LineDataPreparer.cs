using System.Collections.Generic;
using UnityEngine;

namespace JChart
{
    /// <summary>
    ///  为已使用数值轴坐标的内置折线一次准备有序点和自动范围。
    /// </summary>
    internal sealed class Vector2LineDataPreparer
    {
        /// <summary>
        ///  各次刷新复用的有效轴坐标缓冲。
        /// </summary>
        private readonly List<Vector2> _points = new List<Vector2>();

        /// <summary>
        ///  验证已有轴值，收集范围，并在发现逆序时排序。
        /// </summary>
        /// <param name="data">按存储顺序或扩展排序器顺序提供的轴坐标。</param>
        /// <param name="keepOrder">保留自定义排序器给出的次序。</param>
        /// <returns>与泛型准备器相同的折线绘制数据。</returns>
        internal LinePlot Prepare(IReadOnlyList<Vector2> data, bool keepOrder = false)
        {
            // 内置点已经是轴值，一次读入有效点并计算范围。
            _points.Clear();
            Vector2 minimum = default;
            Vector2 maximum = default;
            float previousX = 0f;
            bool ordered = true;

            // 缓存窗口长度，依次检查坐标和前后次序。
            int count = data.Count;
            for (int index = 0; index < count; index++)
            {
                // 和泛型准备层一样排除不可绘制的坐标。
                var point = data[index];
                if (!ChartRuntimeCompatibility.IsFinite(point.x) || !ChartRuntimeCompatibility.IsFinite(point.y)) continue;

                // 首个有效点同时确定两条轴的初始范围。
                if (_points.Count == 0)
                    minimum = maximum = point;
                else
                {
                    // 更新双轴范围，记录是否需要对有效绘图点排序。
                    if (point.x < minimum.x) minimum.x = point.x;
                    if (point.x > maximum.x) maximum.x = point.x;
                    if (point.y < minimum.y) minimum.y = point.y;
                    if (point.y > maximum.y) maximum.y = point.y;
                    if (point.x < previousX) ordered = false;
                }

                // 以连续缓冲交给降采样和绘制入口。
                _points.Add(point);
                previousX = point.x;
            }

            // 默认为沿 X 递增，已排序的时间序列可以直接绘制。
            if (!keepOrder && !ordered) _points.Sort(Vector2ComparerByX.Comparer);

            // 复用统一的绘制输出，坐标轴和折线共享本轮结果。
            return new LinePlot(_points, minimum, maximum);
        }
    }
}

using System;
using UnityEngine;

namespace JH
{
    /// <summary>为三个原始数据维度提供独立数值范围。</summary>
    public readonly struct ChartRange3D
    {
        /// <summary>三个维度各自的最小数据值。</summary>
        public Vector3 Minimum { get; }

        /// <summary>三个维度各自的最大数据值。</summary>
        public Vector3 Maximum { get; }

        /// <summary>创建每个方向都能进行独立投影的数据范围。</summary>
        /// <param name="minimum">三个维度的最小端点。</param>
        /// <param name="maximum">三个维度的最大端点。</param>
        public ChartRange3D(Vector3 minimum, Vector3 maximum)
        {
            // 每轴需要两个有限且可区分的端点。
            if (!Finite(minimum) || !Finite(maximum) || minimum.x >= maximum.x || minimum.y >= maximum.y ||
                minimum.z >= maximum.z)
                throw new ArgumentOutOfRangeException(nameof(maximum), "空间图要求三轴都有有限且递增的有效范围。");
            Minimum = minimum;
            Maximum = maximum;
        }

        /// <summary>验证整个业务坐标都能进入范围运算。</summary>
        /// <param name="point">业务三元组或配置端点。</param>
        /// <returns>所有轴值均有限时为 true。</returns>
        internal static bool Finite(Vector3 point)
        {
            // 任何一个无效分量都会使三维位置缺失。
            return ChartRuntimeCompatibility.IsFinite(point.x) && ChartRuntimeCompatibility.IsFinite(point.y) && ChartRuntimeCompatibility.IsFinite(point.z);
        }

        /// <summary>检查源记录是否处在当前的实际空间中。</summary>
        /// <param name="point">未规范化的业务位置。</param>
        /// <returns>实际位置在三根轴内时为 true。</returns>
        internal bool Contains(Vector3 point)
        {
            // 范围边界上的记录也具有可见位置。
            return point.x >= Minimum.x && point.x <= Maximum.x && point.y >= Minimum.y && point.y <= Maximum.y &&
                point.z >= Minimum.z && point.z <= Maximum.z;
        }

        /// <summary>将轴值换算到单位立方体的中心坐标。</summary>
        /// <param name="point">已经在实际范围内的业务值。</param>
        /// <returns>每个轴的值均处于负半到正半之间的坐标。</returns>
        internal Vector3 Normalize(Vector3 point)
        {
            // 双精度差值允许分别处理相差很大的有限端点。
            return new Vector3(Unit(point.x, Minimum.x, Maximum.x), Unit(point.y, Minimum.y, Maximum.y),
                Unit(point.z, Minimum.z, Maximum.z));
        }

        /// <summary>把穿过当前范围的线段裁切在允许的空间内。</summary>
        /// <param name="first">原始轨迹的第一个位置。</param>
        /// <param name="last">原始轨迹的第二个位置。</param>
        /// <param name="entry">已裁切并规范化的起点。</param>
        /// <param name="exit">已裁切并规范化的终点。</param>
        /// <returns>线段仍拥有可见长度时返回 true。</returns>
        internal bool ClipSegment(Vector3 first, Vector3 last, out Vector3 entry, out Vector3 exit)
        {
            // 根据每一轴得到全线段参数的共同有效区间。
            entry = exit = default;
            double begin = 0d;
            double end = 1d;
            for (int axis = 0; axis < 3; axis++)
            {
                // 与轴平行的线段要么全部在该轴范围内，要么完全在外。
                double difference = (double)last[axis] - first[axis];
                if (difference == 0d)
                {
                    // 三轴共同决定保留的路径区间。
                    if (first[axis] < Minimum[axis] || first[axis] > Maximum[axis]) return false;
                    continue;
                }

                // 在正负两个运动方向都使用较早进入和较晚退出的参数。
                double a = ((double)Minimum[axis] - first[axis]) / difference;
                double b = ((double)Maximum[axis] - first[axis]) / difference;
                begin = Math.Max(begin, Math.Min(a, b));
                end = Math.Min(end, Math.Max(a, b));
                if (begin >= end) return false;
            }

            // 端点在原始范围中按双精度插值，减少靠边时的误差。
            entry = ProjectSegmentPoint(first, last, begin);
            exit = ProjectSegmentPoint(first, last, end);
            return !entry.Equals(exit);
        }

        /// <summary>计算一个参数位置经过归一化后的三个坐标。</summary>
        /// <param name="first">未裁切的起点。</param>
        /// <param name="last">未裁切的终点。</param>
        /// <param name="ratio">沿线段的有效位置。</param>
        /// <returns>位于单位坐标空间的点。</returns>
        private Vector3 ProjectSegmentPoint(Vector3 first, Vector3 last, double ratio)
        {
            // 在原始值域插值之后再约束到可观察立方体。
            return new Vector3(Unit(first.x + ((double)last.x - first.x) * ratio, Minimum.x, Maximum.x),
                Unit(first.y + ((double)last.y - first.y) * ratio, Minimum.y, Maximum.y),
                Unit(first.z + ((double)last.z - first.z) * ratio, Minimum.z, Maximum.z));
        }

        /// <summary>转换一轴的值并避免显示超出观察边界。</summary>
        /// <param name="value">已验证的数据轴值。</param>
        /// <param name="min">轴的较小端点。</param>
        /// <param name="max">轴的较大端点。</param>
        /// <returns>规范化后的有符号位置。</returns>
        private static float Unit(double value, float min, float max)
        {
            // 观察空间采用围绕原点的单位长度。
            return (float)ChartRuntimeCompatibility.Clamp((value - min) / ((double)max - min) - 0.5d, -0.5d, 0.5d);
        }
    }

    /// <summary>可同时保存有深度的原始数值与业务标识。</summary>
    public readonly struct ChartPoint3D
    {
        /// <summary>业务端提供的原始三维值。</summary>
        public Vector3 Position { get; }

        /// <summary>可用于显示的记录名称。</summary>
        public string Label { get; }

        /// <summary>可选的原始记录身份。</summary>
        public long? RecordId { get; }

        /// <summary>该记录可选的局部着色。</summary>
        public Color32? Color { get; }

        /// <summary>为三维位置保存一条完整的显示记录。</summary>
        /// <param name="position">三个独立数值方向的值。</param>
        /// <param name="label">可选可读名称。</param>
        /// <param name="recordId">业务提供方的稳定记录身份。</param>
        /// <param name="color">覆盖系列颜色的可选样式。</param>
        public ChartPoint3D(Vector3 position, string label = null, long? recordId = null, Color32? color = null)
        {
            // 原始坐标完整进入准备和交互过程。
            Position = position;
            Label = label;
            RecordId = recordId;
            Color = color;
        }
    }

    /// <summary>从源业务结构提取三维数值、可读名称和身份。</summary>
    /// <typeparam name="TPoint">原始业务记录类型。</typeparam>
    public interface IChartPoint3DMapper<TPoint> where TPoint : struct
    {
        /// <summary>读取该条记录的业务三维位置。</summary>
        /// <param name="point">原始业务结构。</param>
        /// <param name="value">可用的数值与元数据。</param>
        /// <returns>存在业务记录值时返回 true。</returns>
        bool TryMap(in TPoint point, out ChartPoint3D value);
    }
}

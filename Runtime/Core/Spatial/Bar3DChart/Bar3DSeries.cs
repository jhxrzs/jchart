using System;
using System.Collections.Generic;
using UnityEngine;

namespace JChart
{
    /// <summary>按两个水平轴定位独立三维柱体，支持正负高度和轴裁切。</summary>
    /// <typeparam name="TPoint">业务测量值的原始结构。</typeparam>
    public sealed class Bar3DSeries<TPoint> : CartesianSeries3D<TPoint> where TPoint : struct
    {
        /// <summary>同一空间柱槽中最后一个有效值的位置。</summary>
        private readonly Dictionary<(float X, float Z), int> _last = new Dictionary<(float X, float Z), int>();

        /// <summary>用于求横向有效柱槽最短间距的排序缓冲。</summary>
        private readonly List<float> _coordinates = new List<float>();

        /// <summary>X 轴上最小的正类目间距。</summary>
        private double _stepX;

        /// <summary>Z 轴上最小的正类目间距。</summary>
        private double _stepZ;

        /// <summary>柱底长宽各自采用的最大规范化尺寸。</summary>
        private Vector2 _size = new Vector2(0.18f, 0.18f);

        /// <summary>未被源记录覆盖时使用的柱体颜色。</summary>
        private readonly Color32 _color;

        /// <summary>自动高度范围包含正负柱体共用的零基线。</summary>
        protected override bool IncludeZero => true;

        /// <summary>创建使用两个水平方向和独立高轴的柱图。</summary>
        /// <param name="id">稳定系列标识。</param>
        /// <param name="name">用于可见界面的名称。</param>
        /// <param name="mapper">将原始值映射到三个空间业务方向。</param>
        /// <param name="color">系列的默认柱体样式。</param>
        /// <param name="storage">可选原始数据存储。</param>
        public Bar3DSeries(string id, string name, IChartPoint3DMapper<TPoint> mapper, Color32 color,
            IList<TPoint> storage = null) : base(id, name, mapper, storage)
        {
            // 业务记录仍可以独立覆盖柱子的颜色。
            _color = color;
        }

        /// <summary>设置柱体在两个水平归一化轴的最大占用。</summary>
        /// <param name="size">横向与深度方向各自的尺寸上限。</param>
        public void SetFootprint(Vector2 size)
        {
            // 最终宽度还由可用柱槽间距和实际裁剪窗口决定。
            if (!ChartRuntimeCompatibility.IsFinite(size.x) || !ChartRuntimeCompatibility.IsFinite(size.y) || size.x <= 0f || size.y <= 0f ||
                size.x > 1f || size.y > 1f) throw new ArgumentOutOfRangeException(nameof(size));
            _size = size;
            RequestRefresh();
        }

        /// <summary>按水平业务位置选择有效柱体，并确定相邻柱的可用空间。</summary>
        /// <returns>用于自动范围的水平轴边距比例。</returns>
        protected override Vector2 PrepareLayout()
        {
            // 同一份柱图中一个柱槽对应最后一条有效业务记录。
            _last.Clear();
            for (int index = 0; index < MappedPoints.Count; index++)
            {
                // 位置使用两个原始业务轴的精确值决定。
                var point = MappedPoints[index].Value.Position;
                _last[(point.x, point.z)] = index;
            }

            // 稳定压缩数据以让有效范围也只使用当前柱子。
            int size = 0;
            for (int index = 0; index < MappedPoints.Count; index++)
            {
                // 保留最终显示记录的原始数据索引。
                var record = MappedPoints[index];
                var point = record.Value.Position;
                if (_last[(point.x, point.z)] == index) MappedPoints[size++] = record;
            }
            MappedPoints.RemoveRange(size, MappedPoints.Count - size);

            // 分别限制两个方向的柱体占用，确保不同柱槽不相互穿插。
            _stepX = GetStep(0);
            _stepZ = GetStep(2);
            return new Vector2(0.14f, 0.14f);
        }

        /// <summary>从已准备位置中计算一轴的最短正类目间距。</summary>
        /// <param name="axis">需要查看的水平坐标方向。</param>
        /// <returns>最小正间距，只有一个类目时返回正无穷。</returns>
        private double GetStep(int axis)
        {
            // 重用排序用缓冲，跳过单个类目中的其他记录。
            _coordinates.Clear();
            foreach (var record in MappedPoints) _coordinates.Add(record.Value.Position[axis]);
            _coordinates.Sort();

            // 双精度差值防止极端有限坐标产生无穷。
            double step = double.PositiveInfinity;
            for (int index = 1; index < _coordinates.Count; index++)
            {
                // 相同位置在不同 Z 或 X 轴列依然属于同一个类目。
                double gap = (double)_coordinates[index] - _coordinates[index - 1];
                if (gap > 0d) step = Math.Min(step, gap);
            }
            return step;
        }

        /// <summary>按固定或自动范围提交实际柱面和参考轴。</summary>
        /// <param name="world">当前空间图形构造器。</param>
        protected override void DrawWorld(ChartSpatialGeometry world)
        {
            // 底面轴与柱子共享空间投影和方向。
            DrawAxes(world);
            var range = Range;
            var min = range.Minimum;
            var max = range.Maximum;
            float width = (float)Math.Min(_size.x * 0.5d, _stepX * 0.4d / ((double)max.x - min.x));
            float depth = (float)Math.Min(_size.y * 0.5d, _stepZ * 0.4d / ((double)max.z - min.z));
            float zero = range.Normalize(Vector3.zero).y;
            foreach (var record in MappedPoints)
            {
                // 横向位置由 X 与 Z 两个真实业务值区分。
                var raw = record.Value.Position;
                if (raw.x < min.x || raw.x > max.x || raw.z < min.z || raw.z > max.z) continue;
                var point = range.Normalize(raw);
                if (point.y == zero) continue;

                // 位于裁剪边缘的柱体按可见截面保留正负值的原始语义。
                var low = new Vector2(Mathf.Max(-0.5f, point.x - width), Mathf.Max(-0.5f, point.z - depth));
                var high = new Vector2(Mathf.Min(0.5f, point.x + width), Mathf.Min(0.5f, point.z + depth));
                var half = (high - low) * 0.5f;
                if (half.x <= 0f || half.y <= 0f) continue;
                var center = (low + high) * 0.5f;
                world.AddFrustum(center, Mathf.Min(zero, point.y), half, Mathf.Max(zero, point.y), half,
                    record.Value.Color ?? _color, Hit(record));
            }
        }
    }
}

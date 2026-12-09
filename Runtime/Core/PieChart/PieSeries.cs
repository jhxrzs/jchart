using System;
using System.Collections.Generic;
using UnityEngine;

namespace JH
{
    /// <summary>饼图对数值与扇区面积的映射方式。</summary>
    public enum PieLayout
    {
        /// <summary>使用相同半径和不同角度表达各项占比。</summary>
        Proportional,

        /// <summary>角度表达占比，半径随数值大小改变。</summary>
        RoseRadius,

        /// <summary>角度均分，扇区面积随数值大小改变。</summary>
        RoseArea
    }

    /// <summary>用比例扇区显示业务数据，支持空心和玫瑰布局。</summary>
    /// <typeparam name="TPoint">系列保存的业务结构。</typeparam>
    public sealed class PieSeries<TPoint> : RadialValueSeries<TPoint> where TPoint : struct
    {
        /// <summary>扇区角度与半径的计算方式。</summary>
        private PieLayout _mode;

        /// <summary>内孔相对于共同外半径的比例。</summary>
        private float _innerRatio;

        /// <summary>在相邻扇区间预留的角度。</summary>
        private float _gapAngle = 2f;

        /// <summary>当前的数据布局模式。</summary>
        public PieLayout Mode
        {
            // 调用方可在同一数据集上切换布局。
            get => _mode;
            set
            {
                // 样式切换可以继续使用原来的数值和标签。
                _mode = value;
                RequestRefresh();
            }
        }

        /// <summary>指定圆环样式的孔洞占比，零表示实心饼图。</summary>
        public float InnerRadiusRatio
        {
            // 返回经过校验的比例配置。
            get => _innerRatio;
            set
            {
                // 始终保留可见的扇区厚度。
                if (!ChartRuntimeCompatibility.IsFinite(value)) throw new ArgumentOutOfRangeException(nameof(value));
                _innerRatio = Mathf.Clamp(value, 0f, 0.96f);
                RequestRefresh();
            }
        }

        /// <summary>相邻扇区之间的角度间距。</summary>
        public float GapAngle
        {
            // 使用当前配置的角度。
            get => _gapAngle;
            set
            {
                // 绘制时会为较小扇区进一步减小间距。
                if (!ChartRuntimeCompatibility.IsFinite(value)) throw new ArgumentOutOfRangeException(nameof(value));
                _gapAngle = Mathf.Clamp(value, 0f, 20f);
                RequestRefresh();
            }
        }

        /// <summary>创建可以接收自定义业务数据的饼图。</summary>
        /// <param name="id">稳定的系列标识。</param>
        /// <param name="name">图例显示名称。</param>
        /// <param name="mapper">输出数值、名称和可选记录身份的映射。</param>
        /// <param name="storage">由饼图系列管理的可写数据来源。</param>
        public PieSeries(string id, string name, IValuePointMapper<TPoint> mapper, IList<TPoint> storage = null)
            : base(id, name, mapper, storage)
        {
        }

        /// <summary>根据正数占比绘制饼图的扇区。</summary>
        /// <param name="geometry">图层网格构造器。</param>
        /// <param name="center">图形中心。</param>
        /// <param name="radius">当前图形可用的外半径。</param>
        protected override void DrawRadial(ChartGeometry geometry, Vector2 center, float radius)
        {
            // 饼图只使用正数，双精度求和避免极大值溢出。
            double total = 0d;
            float largest = 0f;
            int slices = 0;
            foreach (var point in Values)
            {
                // 忽略不具备面积的记录。
                float value = point.Data.Value;
                if (value <= 0f) continue;
                total += value;
                largest = Mathf.Max(largest, value);
                slices++;
            }

            // 没有有效正数时发布空画面。
            if (slices == 0) return;
            float inner = radius * _innerRatio;
            double consumed = 0d;
            foreach (var point in Values)
            {
                // 圆周角按数值归一化或在玫瑰面积模式下均分。
                float value = point.Data.Value;
                if (value <= 0f) continue;
                float share = (float)(value / total);
                double angle = _mode == PieLayout.RoseArea ? 360d / slices : 360d * value / total;
                float relative = value / largest;
                float radiusOfSlice = GetSliceRadius(inner, radius, relative);
                float gap = slices == 1 ? 0f : Mathf.Min(_gapAngle, (float)(angle * 0.45d));

                // 间隔在扇区两侧各留一半，保持所有项的中心对称。
                float start = StartAngle + Direction * ((float)consumed + gap * 0.5f);
                float sweep = Direction * ((float)angle - gap);
                DrawValueSector(geometry, center, point, inner, radiusOfSlice, start, sweep, share);
                consumed += angle;
            }
        }

        /// <summary>按布局算出某个扇区的有效外半径。</summary>
        /// <param name="inner">所有项的共同内半径。</param>
        /// <param name="outer">画面允许的最大半径。</param>
        /// <param name="relative">相对于最大数据项的数值比例。</param>
        /// <returns>此扇区的外半径。</returns>
        private float GetSliceRadius(float inner, float outer, float relative)
        {
            // 面积模式按平方半径计算，圆环面积仍和实际数据成比例。
            switch (_mode)
            {
                // 半径模式沿实际幅值增加外径。
                case PieLayout.RoseRadius:
                    return Mathf.Lerp(inner, outer, relative);
                // 面积模式对平方半径插值。
                case PieLayout.RoseArea:
                    return Mathf.Sqrt(Mathf.Lerp(inner * inner, outer * outer, relative));
                // 普通饼图使用统一的外径。
                default:
                    return outer;
            }
        }
    }
}

using System;
using System.Collections.Generic;
using UnityEngine;

namespace JH
{
    /// <summary>比例棱锥各阶段如何占用空间。</summary>
    public enum PyramidStageMeasure
    {
        /// <summary>使阶段高度与业务值成比。</summary>
        Height,

        /// <summary>使金字塔未留间隔前的各阶段体积与业务值成比。</summary>
        Volume
    }

    /// <summary>将连续阶段绘制为具有真实体积的方形棱锥层。</summary>
    /// <typeparam name="TPoint">业务阶段记录的类型。</typeparam>
    public sealed class Pyramid3DSeries<TPoint> : SpatialValueSeries<TPoint> where TPoint : struct
    {
        /// <summary>业务量决定分层高度或体积。</summary>
        private PyramidStageMeasure _measure = PyramidStageMeasure.Height;

        /// <summary>根据相邻高度还需限制的三维层间距。</summary>
        private float _gap = 0.018f;

        /// <summary>创建使用阶段值构建棱锥层的图种。</summary>
        /// <param name="id">图表的稳定系列标识。</param>
        /// <param name="name">图例使用的名称。</param>
        /// <param name="mapper">从源记录提取阶段值。</param>
        /// <param name="storage">可选的原始阶段存储。</param>
        public Pyramid3DSeries(string id, string name, IValuePointMapper<TPoint> mapper, IList<TPoint> storage = null)
            : base(id, name, mapper, storage)
        {
        }

        /// <summary>设置分层度量与两个实体层之间的视觉间距。</summary>
        /// <param name="measure">阶段值决定高度或理论体积。</param>
        /// <param name="gap">实际场景单位表示的层间距。</param>
        public void SetStages(PyramidStageMeasure measure, float gap)
        {
            // 极细阶段仍至少保留理论高度的大部分。
            if (measure < PyramidStageMeasure.Height || measure > PyramidStageMeasure.Volume)
                throw new ArgumentOutOfRangeException(nameof(measure));
            if (!ChartRuntimeCompatibility.IsFinite(gap) || gap < 0f || gap > 0.15f) throw new ArgumentOutOfRangeException(nameof(gap));
            _measure = measure;
            _gap = gap;
            RequestRefresh();
        }

        /// <summary>沿截面生成独立的棱锥阶段和可拾取面。</summary>
        /// <param name="world">用于本次观察角度的几何构造器。</param>
        protected override void DrawWorld(ChartSpatialGeometry world)
        {
            // 有效阶段按业务顺序从尖端延伸到底座。
            if (Total <= 0d) return;
            double amount = 0d;
            for (int index = 0; index < Values.Count; index++)
            {
                // 具体分层方式只解释当前已准备的正值总量。
                var point = Values[index];
                float start = Fraction(amount / Total);
                amount += point.Data.Value;
                float end = Fraction(amount / Total);
                float slice = Mathf.Min(_gap * 0.5f, (end - start) * 0.21f);
                if (index > 0) start += slice;
                if (index + 1 < Values.Count) end -= slice;
                if (end - start <= 0.00001f) continue;

                // 真实边界沿整个正方棱锥的四条边延展。
                float top = 0.49f - start * 0.97f;
                float bottom = 0.49f - end * 0.97f;
                var color = GetColor(point);
                world.AddFrustum(Vector2.zero, bottom, Vector2.one * (0.44f * end),
                    top, Vector2.one * (0.44f * start), color, Hit(point));
                if (Values.Count <= 9 && end - start > 0.06f)
                {
                    // 名称锚在截面外层，拾取区域仍由真实表面决定。
                    float center = (start + end) * 0.5f;
                    world.AddLabel(point.Data.Label, new Vector3(0.44f * center + 0.04f,
                        (bottom + top) * 0.5f, -0.30f * center), 12f, new Color32(234, 245, 252, 255));
                }
            }
        }

        /// <summary>将累计业务比例转成距顶部的高度份额。</summary>
        /// <param name="ratio">业务值累计到该截面的比例。</param>
        /// <returns>根据当前量纲确定的相对高度。</returns>
        private float Fraction(double ratio)
        {
            // 相似棱锥体积与高度的立方成正比。
            double unit = ChartRuntimeCompatibility.Clamp(ratio, 0d, 1d);
            return (float)(_measure == PyramidStageMeasure.Volume ? Math.Pow(unit, 1d / 3d) : unit);
        }
    }
}

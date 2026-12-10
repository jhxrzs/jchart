using System;
using System.Collections.Generic;
using UnityEngine;

namespace JH
{
    /// <summary>用相互独立的同心圆环展示多个指标的完成比例。</summary>
    /// <typeparam name="TPoint">业务指标的原始数据类型。</typeparam>
    public sealed class RingSeries<TPoint> : RadialValueSeries<TPoint> where TPoint : struct
    {
        /// <summary>各个指标达到满圆的目标值。</summary>
        private float _maximum = 100f;

        /// <summary>用作环形背景的轨道颜色。</summary>
        private Color _trackColor = new Color32(61, 82, 109, 140);

        /// <summary>保留中心可用空间的比例。</summary>
        private float _holeRatio = 0.32f;

        /// <summary>一个指标填满圆环时对应的数值。</summary>
        public float Maximum
        {
            // 每条圆环使用当前统一参考值。
            get => _maximum;
            set
            {
                // 只有正数目标能表达可解释的进度比例。
                if (!ChartRuntimeCompatibility.IsFinite(value) || value <= 0f) throw new ArgumentOutOfRangeException(nameof(value));
                _maximum = value;
                RequestRefresh();
            }
        }

        /// <summary>圆环的中心留空比例。</summary>
        public float HoleRatio
        {
            // 中心留空可以承载调用方自己的摘要。
            get => _holeRatio;
            set
            {
                // 保留可绘制的圆环厚度。
                if (!ChartRuntimeCompatibility.IsFinite(value)) throw new ArgumentOutOfRangeException(nameof(value));
                _holeRatio = Mathf.Clamp(value, 0f, 0.9f);
                RequestRefresh();
            }
        }

        /// <summary>绘制未达到部分的轨道颜色。</summary>
        public Color TrackColor
        {
            // 配置可以匹配图表的页面背景。
            get => _trackColor;
            set
            {
                // 仅更改实际提交的颜色。
                _trackColor = value;
                RequestRefresh();
            }
        }

        /// <summary>创建能展示多条独立参考比例的圆环图。</summary>
        /// <param name="id">图表里的唯一系列身份。</param>
        /// <param name="name">图例名称。</param>
        /// <param name="mapper">从业务值提取指标名称和数值。</param>
        /// <param name="storage">可选原始记录存储。</param>
        public RingSeries(string id, string name, IValuePointMapper<TPoint> mapper, IList<TPoint> storage = null)
            : base(id, name, mapper, storage)
        {
        }

        /// <summary>从外到内画出各指标的轨道和完成部分。</summary>
        /// <param name="geometry">图层的网格构造器。</param>
        /// <param name="center">各个圆环共享的中心。</param>
        /// <param name="radius">最大的有效圆环半径。</param>
        protected override void DrawRadial(ChartGeometry geometry, Vector2 center, float radius)
        {
            // 根据信息数量均分径向宽度，间距随整体画面比例变化。
            if (Values.Count == 0) return;
            float step = radius * (1f - _holeRatio) / Values.Count;
            float thickness = step * 0.72f;
            for (int index = 0; index < Values.Count; index++)
            {
                // 每个数据项拥有独立圆环，不与其他数据的值累加。
                var point = Values[index];
                float outside = radius - index * step;
                float inside = Mathf.Max(0f, outside - thickness);
                float progress = Mathf.Clamp01(point.Data.Value / _maximum);

                // 背景轨道留在同一条圆环内，只有实际进度进入业务命中。
                // 以独立的轨道图元保存默认外观。
                using (geometry.BeginElement(this, point.Data.RecordId, ChartElementRole.Track))
                    geometry.AddSector(center, inside, outside, StartAngle, 360f, _trackColor);
                DrawValueSector(geometry, center, point, inside, outside, StartAngle, Direction * 360f * progress, progress);
            }
        }
    }
}

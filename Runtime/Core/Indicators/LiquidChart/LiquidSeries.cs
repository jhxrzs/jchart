using System;
using System.Collections.Generic;
using UnityEngine;

namespace JH
{
    /// <summary>在封闭圆形中以固定或流动的液面显示读数。</summary>
    /// <typeparam name="TPoint">业务液位记录的原始类型。</typeparam>
    public sealed class LiquidSeries<TPoint> : IndicatorSeries<TPoint> where TPoint : struct
    {
        /// <summary>容器边框和背景的低对比色。</summary>
        private static readonly Color32 Vessel = new Color32(76, 131, 172, 150);

        /// <summary>实际读数使用的高对比文字颜色。</summary>
        private static readonly Color32 TextColor = new Color32(234, 249, 255, 255);

        /// <summary>液面相对于有效半径的最大波高。</summary>
        private float _amplitude = 0.065f;

        /// <summary>液面重复一次所需的秒数。</summary>
        private float _period = 2.8f;

        /// <summary>仅在有效液位处于两边界之间时请求动画刷新。</summary>
        protected override bool IsAnimating
        {
            get
            {
                // 空容器和满容器保持静止，停止时可复用最后网格。
                if (_period <= 0f || _amplitude <= 0f || !Current.HasValue) return false;
                float ratio = GetRatio(Current.Value.Data.Value);
                return ratio > 0f && ratio < 1f;
            }
        }

        /// <summary>创建由当前读数推动的圆形液位视图。</summary>
        /// <param name="id">稳定系列标识。</param>
        /// <param name="name">供图例读取的名称。</param>
        /// <param name="mapper">提供真实液位和身份的规则。</param>
        /// <param name="storage">可选原始记录存储。</param>
        public LiquidSeries(string id, string name, IValuePointMapper<TPoint> mapper, IList<TPoint> storage = null)
            : base(id, name, mapper, storage)
        {
        }

        /// <summary>更改液面波高和运动速度。</summary>
        /// <param name="amplitude">相对于圆半径的波高，零为平面。</param>
        /// <param name="period">完整周期的秒数，零为停止运动。</param>
        public void SetWave(float amplitude, float period)
        {
            // 限制波形幅度，同时允许禁用动画保留静态波形。
            if (!ChartRuntimeCompatibility.IsFinite(amplitude) || amplitude < 0f || amplitude > 0.25f)
                throw new ArgumentOutOfRangeException(nameof(amplitude));
            if (!ChartRuntimeCompatibility.IsFinite(period) || period < 0f) throw new ArgumentOutOfRangeException(nameof(period));
            _amplitude = amplitude;
            _period = period;
            RequestRefresh();
        }

        /// <summary>将液体限制在容器内，并给当前范围读数提供可读文本。</summary>
        /// <param name="frame">实际绘图区和统一动画时钟。</param>
        /// <param name="geometry">当前画面正在使用的几何。</param>
        /// <param name="labels">液位标签的显示层。</param>
        /// <param name="valueText">当前实际液位数值。</param>
        protected override void DrawIndicator(ChartFrame frame, ChartGeometry geometry, ChartLabels labels, string valueText)
        {
            // 圆形容器独立于绘图区的长宽比例。
            var center = frame.PlotRect.center;
            float radius = Mathf.Min(frame.PlotRect.width, frame.PlotRect.height) * 0.398f;
            if (radius < 1f) return;
            float rim = Mathf.Min(5f, radius * 0.035f);
            float inner = radius - rim;
            // 以独立的轨道图元保存默认外观。
            using (geometry.BeginElement(this, 0, ChartElementRole.Track))
                geometry.AddSector(center, 0f, radius, 0, 360, new Color32(41, 73, 107, 110));

            // 液面由值范围、振幅和时钟决定，边框始终绘制在流体上层。
            // 按当前读数绑定此指示图元。
            using (geometry.BeginElement(this, Current?.Data.RecordId, ChartElementRole.Indicator))
                if (Current.HasValue) DrawLiquid(geometry, center, inner, frame.TimeSeconds, Current.Value);
            // 以独立的轨道图元保存默认外观。
            using (geometry.BeginElement(this, 0, ChartElementRole.Track, 1))
                geometry.AddSector(center, inner, radius, 0, 360, Vessel);
            if (radius < 38f) return;

            // 文本显示原值，颜色与背景和高液位均有区分。
            labels.Add(valueText, center + Vector2.up * (radius * 0.05f), Mathf.Min(39f, radius * 0.24f),
                TextColor, radius * 1.5f);
            labels.Add(Current?.Data.Label, center - Vector2.up * (radius * 0.21f), 14f, TextColor, radius * 1.5f);
        }

        /// <summary>以与圆相交的竖切片绘制实际液体。</summary>
        /// <param name="geometry">当前液位图形。</param>
        /// <param name="center">容器中心。</param>
        /// <param name="radius">圆形容器的内部有效半径。</param>
        /// <param name="time">已提交画面对应的秒数。</param>
        /// <param name="point">对应当前画面的原始记录。</param>
        private void DrawLiquid(ChartGeometry geometry, Vector2 center, float radius, double time, ChartValuePoint point)
        {
            // 空水位没有可见填充，趋近满或空时逐渐衰减波幅。
            float ratio = GetRatio(point.Data.Value);
            if (ratio <= 0f) return;
            float level = 2f * ratio - 1f;
            float amplitude = _amplitude * (1f - Mathf.Abs(level));
            float phase = _period > 0f ? (float)(time % _period / _period * (2d * Math.PI)) : 0f;
            int segments = Mathf.Clamp(Mathf.CeilToInt(radius * 0.7f), 48, 148);
            var color = GetColor(point);
            var hit = GetHit(point, ratio);

            // 相邻竖切片延用公共端点，不在真实边界之外画填充。
            var previous = GetSlice(-1f, radius, level, amplitude, phase);
            for (int step = 1; step <= segments; step++)
            {
                // 每个端点都是圆与液面裁切的结果。
                var next = GetSlice(2f * step / segments - 1f, radius, level, amplitude, phase);
                if (previous.z > previous.y || next.z > next.y)
                {
                    // 几何和拾取面片使用同一组实际可见边界。
                    var a = center + new Vector2(previous.x, previous.y);
                    var b = center + new Vector2(previous.x, previous.z);
                    var c = center + new Vector2(next.x, next.z);
                    var d = center + new Vector2(next.x, next.y);
                    geometry.AddQuad(a, b, c, d, color);
                    Areas.AddQuad(a, b, c, d, hit);
                }

                // 下一段从当前裁切边界开始。
                previous = next;
            }
        }

        /// <summary>计算容器内部一条竖线的横坐标与液体边界。</summary>
        /// <param name="x">从左到右的归一化横坐标。</param>
        /// <param name="radius">用于最终位置换算的容器半径。</param>
        /// <param name="level">归一化的平均液面高度。</param>
        /// <param name="amplitude">最大归一化波幅。</param>
        /// <param name="phase">当前波形相位。</param>
        /// <returns>依次保存局部横坐标、底部和液面高度。</returns>
        private static Vector3 GetSlice(float x, float radius, float level, float amplitude, float phase)
        {
            // 在同一圆形轮廓计算顶底端点，干侧会自然退化为零高度。
            float bound = Mathf.Sqrt(Mathf.Max(0f, 1f - x * x));
            float height = Mathf.Clamp(level + Mathf.Sin(x * 5.4f + phase) * amplitude, -bound, bound);
            return new Vector3(x * radius, -bound * radius, height * radius);
        }
    }
}

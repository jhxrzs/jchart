using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace JH
{
    /// <summary>仪表色带在固定范围内的一段相邻区间。</summary>
    public readonly struct GaugeBand
    {
        /// <summary>这一段色带的累计结束比例。</summary>
        public float EndRatio { get; }

        /// <summary>这个区间对应的色带颜色。</summary>
        public Color32 Color { get; }

        /// <summary>指定色带结束位置和颜色。</summary>
        /// <param name="endRatio">相对于整个仪表范围的累计结束比例。</param>
        /// <param name="color">该区间的填充颜色。</param>
        public GaugeBand(float endRatio, Color32 color)
        {
            // 顺序和有效性在安装整条色带时统一检查。
            EndRatio = endRatio;
            Color = color;
        }
    }

    /// <summary>将当前值显示为带有刻度、色带与指针的仪表。</summary>
    /// <typeparam name="TPoint">原始监测数据类型。</typeparam>
    public sealed class GaugeSeries<TPoint> : IndicatorSeries<TPoint> where TPoint : struct
    {
        /// <summary>仪表从画面左下开始。</summary>
        private const float StartAngle = 225f;

        /// <summary>沿顺时针方向跨过上方到右下。</summary>
        private const float Sweep = -270f;

        /// <summary>没有指定色带时使用的轨道颜色。</summary>
        private static readonly Color32 Track = new Color32(76, 101, 133, 170);

        /// <summary>参考刻度和文字使用的对比色。</summary>
        private static readonly Color32 Tick = new Color32(174, 196, 222, 245);

        /// <summary>已复制的分区着色。</summary>
        private GaugeBand[] _bands = Array.Empty<GaugeBand>();

        /// <summary>固定数量的已格式化主刻度。</summary>
        private readonly string[] _ticks = new string[6];

        /// <summary>当前已格式化刻度对应的范围。</summary>
        private Vector2 _tickRange = new Vector2(float.NaN, float.NaN);

        /// <summary>创建一个由最新有效记录推动的仪表。</summary>
        /// <param name="id">稳定系列标识。</param>
        /// <param name="name">用于图例的标题。</param>
        /// <param name="mapper">业务记录的映射规则。</param>
        /// <param name="storage">可选原始记录存储。</param>
        public GaugeSeries(string id, string name, IValuePointMapper<TPoint> mapper, IList<TPoint> storage = null)
            : base(id, name, mapper, storage)
        {
        }

        /// <summary>按累计比例设置可连续着色的值区间。</summary>
        /// <param name="bands">按结束比例严格递增排列的可选区间。</param>
        public void SetBands(params GaugeBand[] bands)
        {
            // 调用方可以继续复用自己的数组，系列保存独立快照。
            var copy = bands is null ? Array.Empty<GaugeBand>() : (GaugeBand[])bands.Clone();
            float previous = 0f;
            foreach (var band in copy)
            {
                // 检查所有输入后再替换旧的可用配置。
                if (!ChartRuntimeCompatibility.IsFinite(band.EndRatio) || band.EndRatio <= previous || band.EndRatio > 1f)
                    throw new ArgumentOutOfRangeException(nameof(bands));
                previous = band.EndRatio;
            }

            // 缺少的尾部区间保留默认轨道。
            _bands = copy;
            RequestRefresh();
        }

        /// <summary>绘制半圆以上的指示盘和可以读数的主次刻度。</summary>
        /// <param name="frame">当前绘图区。</param>
        /// <param name="geometry">用于图层提交的几何。</param>
        /// <param name="labels">用于本系列的可重用文本。</param>
        /// <param name="valueText">当前原始读数。</param>
        protected override void DrawIndicator(ChartFrame frame, ChartGeometry geometry, ChartLabels labels, string valueText)
        {
            // 即使当前记录被清空，也保留量程与参考刻度。
            var plot = frame.PlotRect;
            float radius = Mathf.Min(plot.width, plot.height) * 0.405f;
            if (radius >= 1f)
            {
                // 依次叠加范围色带、刻度和实际指针。
                var center = plot.center;
                geometry.AddSector(center, radius * 0.88f, radius, StartAngle, Sweep, Track);
                float previous = 0f;
                foreach (var band in _bands)
                {
                    // 区间之间共用端点，尾部仍能显示基础轨道。
                    geometry.AddSector(center, radius * 0.88f, radius, StartAngle + Sweep * previous,
                        Sweep * (band.EndRatio - previous), band.Color);
                    previous = band.EndRatio;
                }

                // 轨道刻度和中心读数在换算范围内共用相同角度尺度。
                DrawTicks(geometry, labels, center, radius);
                if (Current.HasValue) DrawPointer(geometry, center, radius, Current.Value);
                if (radius >= 50f)
                {
                    // 中心区域可以同时显示实际读数和业务名称。
                    labels.Add(valueText, center - Vector2.up * (radius * 0.34f), Mathf.Min(31, radius * 0.19f), Tick, radius);
                    labels.Add(Current?.Data.Label, center - Vector2.up * (radius * 0.57f), 13, Tick, radius * 1.1f);
                }
            }
        }

        /// <summary>绘制仪表轴的主次刻度与实际范围值。</summary>
        /// <param name="geometry">当前仪表几何。</param>
        /// <param name="labels">主刻度的文字池。</param>
        /// <param name="center">仪表局部中心。</param>
        /// <param name="radius">最大仪表半径。</param>
        private void DrawTicks(ChartGeometry geometry, ChartLabels labels, Vector2 center, float radius)
        {
            // 刻度文字仅在业务范围变化时转换。
            if (!_tickRange.Equals(Range))
            {
                // 双精度插值避免较大的正负范围相减时溢出。
                _tickRange = Range;
                for (int index = 0; index < _ticks.Length; index++)
                    _ticks[index] = (Range.x + ((double)Range.y - Range.x) * index / (_ticks.Length - 1))
                        .ToString("G4", CultureInfo.InvariantCulture);
            }

            // 每两个小刻度对应一个具名主刻度。
            for (int index = 0; index <= 10; index++)
            {
                // 内外半径只随刻度种类切换，不改变对应角度。
                bool major = (index & 1) == 0;
                var direction = RadialMath.Direction(StartAngle + Sweep * index / 10f);
                geometry.AddLine(center + direction * (radius * (major ? 0.76f : 0.81f)),
                    center + direction * (radius * 0.86f), major ? 2.2f : 1.5f, Tick);
                if (major && radius >= 50f)
                    labels.Add(_ticks[index / 2], center + direction * (radius * 0.67f), 12f, Tick, radius * 0.28f);
            }
        }

        /// <summary>将当前有效值绘成具有清晰轮廓的指针。</summary>
        /// <param name="geometry">当前仪表几何。</param>
        /// <param name="center">指针的旋转中心。</param>
        /// <param name="radius">盘面半径。</param>
        /// <param name="point">当前可交互的业务记录。</param>
        private void DrawPointer(ChartGeometry geometry, Vector2 center, float radius, ChartValuePoint point)
        {
            // 使用同一个三角形同时定义可见指向和实际拾取。
            float ratio = GetRatio(point.Data.Value);
            var direction = RadialMath.Direction(StartAngle + Sweep * ratio);
            var normal = new Vector2(-direction.y, direction.x);
            var root = center - direction * (radius * 0.09f);
            var a = root - normal * (radius * 0.042f);
            var b = root + normal * (radius * 0.042f);
            var c = center + direction * (radius * 0.63f);
            var color = GetColor(point);
            geometry.AddTriangle(a, b, c, color);
            geometry.AddSector(center, 0, radius * 0.068f, 0, 360, color);
            var hit = GetHit(point, ratio);
            Areas.AddTriangle(a, b, c, hit);
            float hub = radius * 0.068f;
            for (int side = 0; side < 16; side++)
            {
                // 用近似圆的三角形让指针转轴也响应拾取。
                var first = center + RadialMath.Direction(22.5f * side) * hub;
                var second = center + RadialMath.Direction(22.5f * (side + 1)) * hub;
                Areas.AddTriangle(center, first, second, hit);
            }
        }
    }
}

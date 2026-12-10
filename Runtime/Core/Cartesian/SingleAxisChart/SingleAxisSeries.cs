using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace JH
{
    /// <summary>在水平或垂直的一根数值轴上展示分布或事件。</summary>
    /// <typeparam name="TPoint">单值事件的业务来源。</typeparam>
    public sealed class SingleAxisSeries<TPoint> : ValueSeries<TPoint> where TPoint : struct
    {
        /// <summary>轴线和小刻度使用的颜色。</summary>
        private static readonly Color32 AxisColor = new Color32(113, 149, 180, 240);

        /// <summary>具名数据上方的标签颜色。</summary>
        private static readonly Color32 TextColor = new Color32(168, 194, 216, 255);

        /// <summary>系列使用的方向。</summary>
        private readonly bool _horizontal;

        /// <summary>可选的固定数值范围。</summary>
        private Vector2? _fixedRange;

        /// <summary>实际显示的事件位置及来源。</summary>
        private List<Marker> _visible = new List<Marker>();

        /// <summary>下一帧的绘制点和来源。</summary>
        private List<Marker> _pending = new List<Marker>();

        /// <summary>本轮画面的固定范围，可空表示从数据计算。</summary>
        public Vector2? FixedRange
        {
            // 自动与固定范围可在播放中切换。
            get => _fixedRange;
            set
            {
                // 显式值域需要两个可投影的有限值。
                if (value.HasValue && (!ChartRuntimeCompatibility.IsFinite(value.Value.x) || !ChartRuntimeCompatibility.IsFinite(value.Value.y)))
                    throw new ArgumentOutOfRangeException(nameof(value));
                _fixedRange = value;
                RequestRefresh();
            }
        }

        /// <summary>创建一根坐标轴及其真实事件标记。</summary>
        /// <param name="id">系列身份。</param>
        /// <param name="name">显示名称。</param>
        /// <param name="mapper">从原始事件取出数值和标签。</param>
        /// <param name="horizontal">横向或纵向放置轴。</param>
        /// <param name="storage">可选的原始记录存储。</param>
        public SingleAxisSeries(string id, string name, IValuePointMapper<TPoint> mapper, bool horizontal = true,
            IList<TPoint> storage = null) : base(id, name, mapper, storage)
        {
            // 方向与原始数值类型无关。
            _horizontal = horizontal;
        }

        /// <summary>绘制只有一维坐标的数据分布。</summary>
        /// <param name="frame">当前实际绘图区。</param>
        protected override void Present(ChartFrame frame)
        {
            // 轴线、数值刻度和事件来源使用同一个布局快照。
            var graphic = (ChartGeometryGraphic)Graphic;
            var geometry = graphic.BeginFrame();
            LayerLabels.Begin();
            _pending.Clear();
            var plot = frame.PlotRect;
            if (plot.width > 0f && plot.height > 0f)
            {
                // 保留足够的图层内空间显示端点标签。
                var start = _horizontal ? new Vector2(plot.xMin + plot.width * 0.06f, plot.center.y)
                    : new Vector2(plot.center.x, plot.yMin + plot.height * 0.06f);
                var span = _horizontal ? new Vector2(plot.width * 0.88f, 0) : new Vector2(0, plot.height * 0.88f);
                var outward = _horizontal ? Vector2.down : Vector2.left;
                DrawScale(geometry, start, span, outward, _fixedRange ?? GetRange());
            }

            // 更新所有可见标签和实际事件位置。
            LayerLabels.Commit();
            graphic.CommitFrame();
            (_visible, _pending) = (_pending, _visible);
        }

        /// <summary>绘制同一轴上的参考线、刻度与事件。</summary>
        /// <param name="geometry">图层几何缓冲。</param>
        /// <param name="start">坐标轴起点。</param>
        /// <param name="span">轴跨度和方向。</param>
        /// <param name="outward">刻度向外的方向。</param>
        /// <param name="range">当前数值域。</param>
        private void DrawScale(ChartGeometry geometry, Vector2 start, Vector2 span, Vector2 outward, Vector2 range)
        {
            // 固定范围和自动范围共用相同的投影规则。
            geometry.AddLine(start, start + span, 1.6f, AxisColor);
            int ticks = range.x == range.y ? 1 : 7;
            for (int index = 0; index < ticks; index++)
            {
                // 端点和中间刻度根据实际轴值直接显示。
                float step = ticks == 1 ? 0.5f : (float)index / (ticks - 1);
                var position = start + span * step;
                geometry.AddLine(position, position + outward * 6f, 1f, AxisColor);
                double tick = range.x + ((double)range.y - range.x) * step;
                LayerLabels.Add(tick.ToString("0.##", CultureInfo.InvariantCulture), position + outward * 22f, 13f, TextColor, 64f);
            }

            // 每个事件根据原始值定位并保有自己的源记录身份。
            foreach (var point in Values)
            {
                // 超出手动轴范围的事件不挤到绘图区边缘。
                float value = point.Data.Value;
                if (value < Mathf.Min(range.x, range.y) || value > Mathf.Max(range.x, range.y)) continue;
                float step = range.x == range.y ? 0.5f : (float)(((double)value - range.x) / ((double)range.y - range.x));
                var position = start + span * step;
                var color = GetColor(point);
                // 使用原记录身份取得图元的独立外观。
                using (geometry.BeginElement(this, point.Data.RecordId, ChartElementRole.Point))
                    geometry.AddSector(position, 0f, 7f, 0f, 360f, color);
                _pending.Add(new Marker(point, position));

                // 仅在没有竞争过多标签时显示业务名称。
                if (Values.Count <= 8)
                    LayerLabels.Add(point.Data.Label, position - outward * 22f, 12f, TextColor, 84f,
                        recordId: point.Data.RecordId);
            }
        }

        /// <summary>收集实际事件使用的数值范围。</summary>
        /// <returns>自动或默认值域。</returns>
        private Vector2 GetRange()
        {
            // 空事件列表仍显示默认的可读轴线。
            if (Values.Count == 0) return new Vector2(0, 1);
            float minimum = Values[0].Data.Value;
            float maximum = minimum;
            foreach (var point in Values)
            {
                // 使用所有有效事件计算真实范围。
                minimum = Mathf.Min(minimum, point.Data.Value);
                maximum = Mathf.Max(maximum, point.Data.Value);
            }

            // 恒定值由布局放到轴中央。
            return new Vector2(minimum, maximum);
        }

        /// <summary>按事件标记查询实际显示的原始信息。</summary>
        /// <param name="localPoint">图层上的指针。</param>
        /// <param name="radius">允许的标记外部容差。</param>
        /// <param name="hit">实际命中事件。</param>
        /// <returns>当前指针能查询一个事件时返回 true。</returns>
        protected override bool TryHit(Vector2 localPoint, float radius, out ChartHit hit)
        {
            // 按上层到下层的画面顺序查找最接近的事件。
            hit = default;
            bool found = false;
            for (int index = _visible.Count - 1; index >= 0; index--)
            {
                // 以实际标记边缘作为命中区域。
                var marker = _visible[index];
                float distance = Mathf.Max(0f, (marker.Position - localPoint).magnitude - 7f);
                if (distance > radius || found && distance >= hit.Distance) continue;
                var value = marker.Point.Data;
                var number = _horizontal ? new Vector2(value.Value, 0f) : new Vector2(0f, value.Value);
                hit = new ChartHit(Id, marker.Point.Index, number, distance, value.RecordId, value.Label);
                found = true;
            }

            // 返回当前可见的一维事件信息。
            return found;
        }

        /// <summary>一个已经提交的事件位置。</summary>
        private readonly struct Marker
        {
            /// <summary>用于交互的业务记录。</summary>
            internal readonly ChartValuePoint Point;

            /// <summary>当前画面上的标记中心。</summary>
            internal readonly Vector2 Position;

            /// <summary>保存显示与实际源数据。</summary>
            /// <param name="point">对应事件。</param>
            /// <param name="position">当前标记位置。</param>
            internal Marker(ChartValuePoint point, Vector2 position)
            {
                // 拾取需要使用实际已显示的点。
                Point = point;
                Position = position;
            }
        }
    }
}

using System;
using System.Collections.Generic;
using UnityEngine;

namespace JH
{
    /// <summary>支持缺测断点的三维折线系列。</summary>
    /// <typeparam name="TPoint">业务轨迹的原始记录类型。</typeparam>
    public sealed class Line3DSeries<TPoint> : CartesianSeries3D<TPoint> where TPoint : struct
    {
        /// <summary>没有覆盖样式的路径所使用的基础色。</summary>
        private Color32 _color;

        /// <summary>轨迹在 Canvas 中的实际局部单位宽度。</summary>
        private float _width = 2.8f;

        /// <summary>是否为实际源记录绘制可以拾取的小标记。</summary>
        private bool _markers = true;

        /// <summary>创建在三根独立数值轴中保持书写顺序的折线路径。</summary>
        /// <param name="id">绘图区的系列标识。</param>
        /// <param name="name">可用于图例的名称。</param>
        /// <param name="mapper">从原始记录读出三维轴值。</param>
        /// <param name="color">无明确颜色时使用的基础样式。</param>
        /// <param name="storage">可选业务数据存储。</param>
        public Line3DSeries(string id, string name, IChartPoint3DMapper<TPoint> mapper, Color32 color,
            IList<TPoint> storage = null) : base(id, name, mapper, storage)
        {
            // 明确控制基础线色，业务点可以另外设定覆盖。
            _color = color;
        }

        /// <summary>同时更新路径颜色、宽度和来源标记。</summary>
        /// <param name="color">线条默认颜色。</param>
        /// <param name="width">Canvas 局部空间中的实际线宽。</param>
        /// <param name="showMarkers">是否画出实际输入位置。</param>
        public void SetStyle(Color32 color, float width, bool showMarkers)
        {
            // 有效的宽度独立于当前业务轴跨度和观察角度。
            if (!ChartRuntimeCompatibility.IsFinite(width) || width < 1f || width > 32f) throw new ArgumentOutOfRangeException(nameof(width));
            _color = color;
            _width = width;
            _markers = showMarkers;
            RequestRefresh();
        }

        /// <summary>生成有缺测断点并按固定范围裁切的空间轨迹。</summary>
        /// <param name="world">当前画面的空间几何构造器。</param>
        protected override void DrawWorld(ChartSpatialGeometry world)
        {
            // 一条业务轨迹沿接收顺序连接，便于表达往复移动。
            DrawAxes(world);
            var range = Range;
            Vector3 previous = default;
            long previousId = 0;
            foreach (var record in MappedPoints)
            {
                // 跨越边界的真实线段在三根轴上共同裁切。
                var raw = record.Value.Position;
                var color = record.Value.Color ?? _color;
                var hit = Hit(record);
                if (!record.StartsRun && range.ClipSegment(previous, raw, out var first, out var last))
                    world.AddLine(first, last, _width, color, hit, previousId);
                if (_markers && range.Contains(raw))
                {
                    // 只为真实观察点绘制标记，裁切交点本身不制造原始记录。
                    var point = range.Normalize(raw);
                    var half = new Vector2(0.009f, 0.009f);
                    world.AddFrustum(new Vector2(point.x, point.z), point.y - 0.009f, half, point.y + 0.009f,
                        half, ChartSpatialGeometry.Tint(color, 1.13f), hit);
                }

                // 下一段仍按原始值裁切，缺测记录保留段间空白。
                previous = raw;
                previousId = hit.RecordId.GetValueOrDefault();
            }
        }
    }
}

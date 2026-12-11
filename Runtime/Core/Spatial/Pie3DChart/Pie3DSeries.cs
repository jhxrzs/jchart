using System;
using System.Collections.Generic;
using UnityEngine;

namespace JChart
{
    /// <summary>用真实厚度、内外壁与封口展示比例扇区。</summary>
    /// <typeparam name="TPoint">业务份额的原始记录类型。</typeparam>
    public sealed class Pie3DSeries<TPoint> : SpatialValueSeries<TPoint> where TPoint : struct
    {
        /// <summary>扇区外轮廓的单位半径。</summary>
        private const float Outer = 0.47f;

        /// <summary>各份额实体的空间厚度。</summary>
        private float _thickness = 0.20f;

        /// <summary>内孔相对于外圆半径的比例。</summary>
        private float _hole = 0.36f;

        /// <summary>相邻份额在圆周上愿意留出的角度。</summary>
        private float _gap = 2.3f;

        /// <summary>绘制样式中是否显示份额标签。</summary>
        private bool _showLabels = true;

        /// <summary>创建有实体厚度的饼图或空心环图。</summary>
        /// <param name="id">稳定系列身份。</param>
        /// <param name="name">图例名称。</param>
        /// <param name="mapper">获得原始份额和元数据的规则。</param>
        /// <param name="storage">可选业务数据存储。</param>
        public Pie3DSeries(string id, string name, IValuePointMapper<TPoint> mapper, IList<TPoint> storage = null)
            : base(id, name, mapper, storage)
        {
        }

        /// <summary>配置实体厚度、内孔比例、角度间隔与名称。</summary>
        /// <param name="thickness">相对于规范化场景的正数厚度。</param>
        /// <param name="hole">内孔与外半径的比例，可设为零画实心扇区。</param>
        /// <param name="gapDegrees">相邻份额之间的角度间隔。</param>
        /// <param name="showLabels">是否标注实际可读的份额名称。</param>
        public void SetShape(float thickness, float hole, float gapDegrees = 2.3f, bool showLabels = true)
        {
            // 实际角距不能吞完小份额，绘制时还会限制到该份额角宽的一部分。
            if (!ChartRuntimeCompatibility.IsFinite(thickness) || thickness <= 0f || thickness > 0.75f)
                throw new ArgumentOutOfRangeException(nameof(thickness));
            if (!ChartRuntimeCompatibility.IsFinite(hole) || hole < 0f || hole >= 0.91f) throw new ArgumentOutOfRangeException(nameof(hole));
            if (!ChartRuntimeCompatibility.IsFinite(gapDegrees) || gapDegrees < 0f || gapDegrees > 30f)
                throw new ArgumentOutOfRangeException(nameof(gapDegrees));
            _thickness = thickness;
            _hole = hole;
            _gap = gapDegrees;
            _showLabels = showLabels;
            RequestRefresh();
        }

        /// <summary>将每个有效业务份额输出为空间扇区。</summary>
        /// <param name="world">当前的空间图形准备器。</param>
        protected override void DrawWorld(ChartSpatialGeometry world)
        {
            // 使用双精度累计位置保留有大量记录时的份额边界。
            if (Total <= 0d) return;
            double measure = 0d;
            float inner = Outer * _hole;
            float elevation = _thickness * 0.5f;
            foreach (var point in Values)
            {
                // 单个完整圆使用连续墙体，无需额外生成拼接封口。
                float angle = 12f + (float)(measure / Total * 360d);
                measure += point.Data.Value;
                float next = 12f + (float)(measure / Total * 360d);
                float sweep = next - angle;
                float gap = Values.Count > 1 ? Mathf.Min(_gap, sweep * 0.31f) : 0f;
                if (sweep <= 0.0001f) continue;
                var color = GetColor(point);
                DrawSector(world, angle + gap * 0.5f, sweep - gap, inner, elevation, color, Hit(point), gap > 0f);
                if (_showLabels && Values.Count <= 12 && sweep >= 24f)
                {
                    // 标签锚在实际扇区的中径位置并稍高于顶面。
                    var direction = RadialMath.Direction(angle + sweep * 0.5f);
                    float radius = Mathf.Lerp(inner, Outer, 0.60f);
                    world.AddLabel(point.Data.Label, new Vector3(direction.x * radius, elevation + 0.065f,
                        direction.y * radius), 13f, new Color32(239, 249, 255, 255), 96f);
                }
            }
        }

        /// <summary>逐段形成扇区的顶、底、内、外与边界封口。</summary>
        /// <param name="world">当前空间面输出器。</param>
        /// <param name="start">扇区实际起始角。</param>
        /// <param name="sweep">去除间隔后的有效角宽。</param>
        /// <param name="inner">扇区内孔半径。</param>
        /// <param name="elevation">上下表面距世界中心的高度。</param>
        /// <param name="color">业务份额使用的基础色。</param>
        /// <param name="hit">来自当前份额的原始记录。</param>
        /// <param name="caps">该扇区是否与相邻份额存在实际间隔。</param>
        private static void DrawSector(ChartSpatialGeometry world, float start, float sweep, float inner, float elevation,
            Color32 color, ChartHit hit, bool caps)
        {
            // 以较小角度的平面片近似圆弧，各表面共用实际前后顶点。
            int segments = Mathf.Clamp(Mathf.CeilToInt(sweep / 3.4f), 2, 112);
            var first = new Section(start, inner, elevation);
            var old = first;
            var dark = ChartSpatialGeometry.Tint(color, 0.66f);
            var near = ChartSpatialGeometry.Tint(color, 0.81f);
            for (int index = 1; index <= segments; index++)
            {
                // 统一设置外法线，背面剔除由同一投影层执行。
                var current = new Section(start + sweep * index / segments, inner, elevation);
                world.AddQuad(old.InnerTop, current.InnerTop, current.OuterTop, old.OuterTop, color, hit);
                world.AddQuad(old.InnerLow, old.OuterLow, current.OuterLow, current.InnerLow, dark, hit);
                world.AddQuad(old.OuterLow, old.OuterTop, current.OuterTop, current.OuterLow, near, hit);
                if (inner > 0f) world.AddQuad(old.InnerLow, current.InnerLow, current.InnerTop, old.InnerTop, dark, hit);
                old = current;
            }

            // 只有真正露出两端侧壁的扇区才需要封口。
            if (!caps) return;
            world.AddQuad(first.InnerLow, first.InnerTop, first.OuterTop, first.OuterLow, near, hit);
            world.AddQuad(old.InnerLow, old.OuterLow, old.OuterTop, old.InnerTop, near, hit);
        }

        /// <summary>圆弧一个端点处的内外上下四个顶点。</summary>
        private readonly struct Section
        {
            /// <summary>扇区内侧的上方角点。</summary>
            internal readonly Vector3 InnerTop;

            /// <summary>扇区内侧的下方角点。</summary>
            internal readonly Vector3 InnerLow;

            /// <summary>扇区外侧的上方角点。</summary>
            internal readonly Vector3 OuterTop;

            /// <summary>扇区外侧的下方角点。</summary>
            internal readonly Vector3 OuterLow;

            /// <summary>同一角度取出不同高度和半径的实际坐标。</summary>
            /// <param name="angle">端点在水平面上的角度。</param>
            /// <param name="inner">实际内半径。</param>
            /// <param name="elevation">上下表面相对中心的偏移。</param>
            internal Section(float angle, float inner, float elevation)
            {
                // 在同一方向上伸缩来形成内外侧轮廓。
                var unit = RadialMath.Direction(angle);
                InnerTop = new Vector3(unit.x * inner, elevation, unit.y * inner);
                InnerLow = new Vector3(InnerTop.x, -elevation, InnerTop.z);
                OuterTop = new Vector3(unit.x * Outer, elevation, unit.y * Outer);
                OuterLow = new Vector3(OuterTop.x, -elevation, OuterTop.z);
            }
        }
    }
}

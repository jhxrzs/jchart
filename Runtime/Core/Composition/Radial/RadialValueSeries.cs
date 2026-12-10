using System;
using System.Collections.Generic;
using UnityEngine;

namespace JH
{
    /// <summary>共享径向绘图区计算、角度规则和数据拾取的系列基类。</summary>
    /// <typeparam name="TPoint">原始业务结构。</typeparam>
    public abstract class RadialValueSeries<TPoint> : ValueSeries<TPoint> where TPoint : struct
    {
        /// <summary>已经显示并能够命中的扇区。</summary>
        private List<SectorHit> _displayed = new List<SectorHit>();

        /// <summary>正在准备的新命中区域。</summary>
        private List<SectorHit> _pending = new List<SectorHit>();

        /// <summary>已提交画面的共同中心。</summary>
        private Vector2 _center;

        /// <summary>外轮廓占绘图区最小边的一半的比例。</summary>
        private float _outerRatio = 0.86f;

        /// <summary>默认从画面正上方开始绘图。</summary>
        private float _start = 90f;

        /// <summary>当前各角度区间是否顺时针延展。</summary>
        private bool _clockwise = true;

        /// <summary>图形占用可用半径的比例。</summary>
        public float OuterRadiusRatio
        {
            // 定义相对于当前绘图区的有效半径。
            get => _outerRatio;
            set
            {
                // 调整半径仅需要更新图层几何。
                if (!ChartRuntimeCompatibility.IsFinite(value)) throw new ArgumentOutOfRangeException(nameof(value));
                _outerRatio = Mathf.Clamp01(value);
                RequestRefresh();
            }
        }

        /// <summary>从右方向逆时针测量的起始角度。</summary>
        public float StartAngle
        {
            // 返回已经规范化的角度。
            get => _start;
            set
            {
                // 归一化可避免连续旋转时向三角函数传入无界值。
                if (!ChartRuntimeCompatibility.IsFinite(value)) throw new ArgumentOutOfRangeException(nameof(value));
                _start = Mathf.Repeat(value, 360f);
                RequestRefresh();
            }
        }

        /// <summary>扇区是否从起点沿顺时针绘制。</summary>
        public bool Clockwise
        {
            // 使用当前系列所选的方向。
            get => _clockwise;
            set
            {
                // 数据值本身不受方向更改影响。
                if (_clockwise == value) return;
                _clockwise = value;
                RequestRefresh();
            }
        }

        /// <summary>带方向的角度单位。</summary>
        protected float Direction => Clockwise ? -1f : 1f;

        /// <summary>创建具有相同径向布局生命周期的系列。</summary>
        /// <param name="id">稳定系列身份。</param>
        /// <param name="name">供图例使用的名称。</param>
        /// <param name="mapper">提供图形数值和业务来源的规则。</param>
        /// <param name="storage">可选原始数据存储。</param>
        protected RadialValueSeries(string id, string name, IValuePointMapper<TPoint> mapper, IList<TPoint> storage = null)
            : base(id, name, mapper, storage)
        {
        }

        /// <summary>按图种布局绘制径向数据。</summary>
        /// <param name="geometry">当前图层的几何构造器。</param>
        /// <param name="center">本轮绘图区中心。</param>
        /// <param name="radius">按配置计算的最大有效半径。</param>
        protected abstract void DrawRadial(ChartGeometry geometry, Vector2 center, float radius);

        /// <summary>构建并记录一个可交互的扇区。</summary>
        /// <param name="geometry">本轮画面的几何构造器。</param>
        /// <param name="center">扇区中心。</param>
        /// <param name="point">参与布局的业务数值。</param>
        /// <param name="inner">当前扇区的内半径。</param>
        /// <param name="outer">当前扇区的外半径。</param>
        /// <param name="start">该扇区的开始角度。</param>
        /// <param name="sweep">可见角度和方向。</param>
        /// <param name="fraction">图种使用的占比或显示比例。</param>
        protected void DrawValueSector(ChartGeometry geometry, Vector2 center, ChartValuePoint point, float inner,
            float outer, float start, float sweep, float fraction)
        {
            // 普通扇区没有需要单独柔化的间隔边缘。
            DrawValueSector(geometry, center, point, inner, outer, start, sweep, fraction, 0f);
        }

        /// <summary>绘制带间隔的扇区，并记录原始命中范围。</summary>
        /// <param name="geometry">本轮画面的几何构造器。</param>
        /// <param name="center">扇区中心。</param>
        /// <param name="point">参与布局的业务数值。</param>
        /// <param name="inner">当前扇区的内半径。</param>
        /// <param name="outer">当前扇区的外半径。</param>
        /// <param name="start">该扇区的开始角度。</param>
        /// <param name="sweep">可见角度和方向。</param>
        /// <param name="fraction">图种使用的占比或显示比例。</param>
        /// <param name="gapDegrees">此扇区实际扣除的间距角度。</param>
        internal void DrawValueSector(ChartGeometry geometry, Vector2 center, ChartValuePoint point, float inner,
            float outer, float start, float sweep, float fraction, float gapDegrees)
        {
            // 空的或只有边线的扇区不作为可交互面积。
            if (outer <= inner || Mathf.Abs(sweep) <= 0.0001f) return;
            // 使用原记录身份取得图元的独立外观。
            using (geometry.BeginElement(this, point.Data.RecordId, ChartElementRole.Sector))
                geometry.AddSector(center, inner, outer, start, sweep, GetColor(point), gapDegrees);
            _pending.Add(new SectorHit(point, inner, outer, start, sweep, fraction));
        }

        /// <summary>按实际绘图区构建并提交扇区几何。</summary>
        /// <param name="frame">共享图表的当前绘图区。</param>
        protected sealed override void Present(ChartFrame frame)
        {
            // 用相同的中心和半径更新几何及其命中边界。
            var graphic = (ChartGeometryGraphic)Graphic;
            var geometry = graphic.BeginFrame();
            var center = frame.PlotRect.center;
            float radius = Mathf.Min(frame.PlotRect.width, frame.PlotRect.height) * 0.5f * _outerRatio;
            _pending.Clear();
            if (radius > 0f) DrawRadial(geometry, center, radius);

            // 发布实际形成的图层后再替换可命中数据。
            graphic.CommitFrame();
            _center = center;
            (_displayed, _pending) = (_pending, _displayed);
        }

        /// <summary>在已显示的扇区内拾取原始数据。</summary>
        /// <param name="localPoint">相对于图层左下角的指针位置。</param>
        /// <param name="radius">共用交互接口提供的命中容差。</param>
        /// <param name="hit">扇区的业务来源、原始数值和比例。</param>
        /// <returns>当前指针位于可见扇区内部时返回 true。</returns>
        protected sealed override bool TryHit(Vector2 localPoint, float radius, out ChartHit hit)
        {
            // 从最上层扇区开始查找，圆环孔洞不参与。
            var direction = localPoint - _center;
            for (int index = _displayed.Count - 1; index >= 0; index--)
            {
                // 用同一角度配置查询可见扇区。
                var sector = _displayed[index];
                if (!RadialMath.Contains(direction, sector.Inner, sector.Outer, sector.Start, sector.Sweep)) continue;
                var point = sector.Point;
                hit = new ChartHit(Id, point.Index, new Vector2(sector.Fraction, point.Data.Value), 0f,
                    point.Data.RecordId, point.Data.Label);
                return true;
            }

            // 图形间隔、背景弧与内孔保持空命中。
            hit = default;
            return false;
        }

        /// <summary>实际显示的一块扇区与业务来源。</summary>
        private readonly struct SectorHit
        {
            /// <summary>对应的原始业务数值。</summary>
            internal readonly ChartValuePoint Point;

            /// <summary>扇区内半径。</summary>
            internal readonly float Inner;

            /// <summary>扇区外半径。</summary>
            internal readonly float Outer;

            /// <summary>扇区起始角度。</summary>
            internal readonly float Start;

            /// <summary>扇区可见跨度。</summary>
            internal readonly float Sweep;

            /// <summary>占总量或配置范围的比例。</summary>
            internal readonly float Fraction;

            /// <summary>记录已绘制扇区的显示和源数据。</summary>
            /// <param name="point">扇区的数据来源。</param>
            /// <param name="inner">内半径。</param>
            /// <param name="outer">外半径。</param>
            /// <param name="start">开始角度。</param>
            /// <param name="sweep">角度跨度。</param>
            /// <param name="fraction">此扇区的数据比例。</param>
            internal SectorHit(ChartValuePoint point, float inner, float outer, float start, float sweep, float fraction)
            {
                // 在命中时直接使用与当前画面一致的几何参数。
                Point = point;
                Inner = inner;
                Outer = outer;
                Start = start;
                Sweep = sweep;
                Fraction = fraction;
            }
        }
    }
}

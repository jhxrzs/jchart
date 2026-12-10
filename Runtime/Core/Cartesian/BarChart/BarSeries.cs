using System;
using System.Collections.Generic;
using UnityEngine;

namespace JH
{
    /// <summary>一个能与其他系列共用坐标轴和柱槽布局的柱状系列。</summary>
    /// <typeparam name="TPoint">柱形源记录的值类型。</typeparam>
    public sealed class BarSeries<TPoint> : BarLayoutSeries<TPoint> where TPoint : struct
    {
        /// <summary>提交以后可用于拾取的柱形。</summary>
        private List<VisibleColumn> _visible = new List<VisibleColumn>();

        /// <summary>当前构建中的柱形拾取数据。</summary>
        private List<VisibleColumn> _pending = new List<VisibleColumn>();

        /// <summary>创建可以绑定到公共绘图区的柱形系列。</summary>
        /// <param name="id">图表内唯一的系列标识。</param>
        /// <param name="name">在图例中显示的文本。</param>
        /// <param name="group">使用的分组或堆叠布局。</param>
        /// <param name="mapper">类目标识与数值转换。</param>
        /// <param name="color">柱子的显示颜色。</param>
        /// <param name="identify">从原始数据点读取记录 ID 的可选回调。</param>
        /// <param name="storage">由系列管理的原始数据存储。</param>
        public BarSeries(string id, string name, BarSeriesGroup group, IBarPointMapper<TPoint> mapper, Color color,
            Func<TPoint, long> identify = null, IList<TPoint> storage = null) : base(id, name, group, mapper, color, identify, storage)
        {
        }

        /// <summary>将有效柱段绘制到系列自己的图层。</summary>
        /// <param name="frame">图层可使用的坐标系。</param>
        protected override void Present(ChartFrame frame)
        {
            // 使用新画面的几何缓冲，绘制完成后发布实际命中区。
            var graphic = (ChartGeometryGraphic)Graphic;
            var geometry = graphic.BeginFrame();
            _pending.Clear();
            var axes = Group.Axes;
            if (frame.TryGetProjection(axes.Horizontal, axes.Vertical, out var projection))
            {
                // 对每个柱段使用所属轴范围进行矩形剪裁。
                foreach (var column in Columns)
                {
                    // 超出视窗或无面积的柱子没有可见几何。
                    if (!projection.TryProjectRect(column.Start, column.End, out var rect)) continue;

                    // 使用原记录身份取得覆盖外观，并在编译配置中保留原有柱槽。
                    using (var element = geometry.BeginElement(this, column.Origin.Id, ChartElementRole.Column))
                    {
                        // 独立组件即使被停用仍接收新布局，重新启用时可立即绘制。
                        if (!geometry.SeparateElements && element.Hidden) continue;
                        geometry.AddColumn(rect, Color);
                    }

                    // 拾取仍以这个柱槽中经过裁剪的矩形为准。
                    _pending.Add(new VisibleColumn(rect, column));
                }
            }

            // 保持显示画面与可命中数据一致。
            graphic.CommitFrame();
            (_visible, _pending) = (_pending, _visible);
        }

        /// <summary>返回指针实际落入的可见柱形。</summary>
        /// <param name="localPoint">图层左下角坐标系中的位置。</param>
        /// <param name="radius">允许命中的局部距离。</param>
        /// <param name="hit">当前柱子关联的原始记录。</param>
        /// <returns>存在可见柱形时返回 true。</returns>
        protected override bool TryHit(Vector2 localPoint, float radius, out ChartHit hit)
        {
            // 从最前端绘制的矩形开始查询，保证重叠时命中正确。
            for (int index = _visible.Count - 1; index >= 0; index--)
            {
                // 命中矩形时用原始幅值，而非百分比换算的显示范围。
                var bar = _visible[index];
                if (!bar.Rect.Contains(localPoint)) continue;
                var origin = bar.Column.Origin;
                if (origin.Id.HasValue && Graphic is ChartGeometryGraphic renderer &&
                    !renderer.IsElementEnabled(new ChartElementKey(Id, origin.Id.Value, ChartElementRole.Column))) continue;
                hit = new ChartHit(Id, origin.Index, new Vector2(bar.Column.Category, origin.Value), 0f, origin.Id);
                return true;
            }

            // 画面中的空隙无需提供提示记录。
            hit = default;
            return false;
        }

        /// <summary>已经提交的矩形与其原始数据来源。</summary>
        private readonly struct VisibleColumn
        {
            /// <summary>当前屏幕上的实际可见柱形。</summary>
            internal readonly Rect Rect;

            /// <summary>该柱形使用的布局几何数据。</summary>
            internal readonly BarColumn Column;

            /// <summary>记录柱形的显示位置和来源。</summary>
            /// <param name="rect">裁剪后的显示矩形。</param>
            /// <param name="column">当前矩形的源数据。</param>
            internal VisibleColumn(Rect rect, BarColumn column)
            {
                // 同一画面中的数据与区域组成命中记录。
                Rect = rect;
                Column = column;
            }
        }
    }
}

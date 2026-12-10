using System;
using System.Collections.Generic;
using UnityEngine;

namespace JH
{
    /// <summary>以顺序阶段的梯形宽度展示留存和转化。</summary>
    /// <typeparam name="TPoint">业务阶段记录类型。</typeparam>
    public sealed class FunnelSeries<TPoint> : ValueSeries<TPoint> where TPoint : struct
    {
        /// <summary>呈现顺序里的正数业务阶段。</summary>
        private readonly List<ChartValuePoint> _stages = new List<ChartValuePoint>();

        /// <summary>与当前梯形画面对应的交互面片。</summary>
        private readonly ChartAreaHits _areas = new ChartAreaHits();

        /// <summary>输出当前阶段名称的文字池。</summary>
        private ChartLabels _labels;

        /// <summary>当前准备数据用于计算宽度的参考最大值。</summary>
        private float _maximum;

        /// <summary>最后一级底部最窄边相对于该阶段上边的比例。</summary>
        private float _neckRatio = 0.55f;

        /// <summary>各阶段之间的目标局部间距。</summary>
        private float _gap = 4f;

        /// <summary>创建按业务写入顺序显示的阶段漏斗。</summary>
        /// <param name="id">绘图区中的系列标识。</param>
        /// <param name="name">图例显示名称。</param>
        /// <param name="mapper">从业务数据读取阶段名称与数量。</param>
        /// <param name="storage">可选的原始阶段存储。</param>
        public FunnelSeries(string id, string name, IValuePointMapper<TPoint> mapper, IList<TPoint> storage = null)
            : base(id, name, mapper, storage)
        {
        }

        /// <summary>设置末端窄边与阶段间距。</summary>
        /// <param name="neckRatio">末端窄边占最后有效阶段宽度的比例。</param>
        /// <param name="gap">相邻阶段之间的局部单位距离。</param>
        public void SetShape(float neckRatio, float gap)
        {
            // 有效的窄边和距离在布局时还会受绘图区空间约束。
            if (!ChartRuntimeCompatibility.IsFinite(neckRatio) || neckRatio < 0f || neckRatio > 1f)
                throw new ArgumentOutOfRangeException(nameof(neckRatio));
            if (!ChartRuntimeCompatibility.IsFinite(gap) || gap < 0f) throw new ArgumentOutOfRangeException(nameof(gap));
            _neckRatio = neckRatio;
            _gap = gap;
            RequestRefresh();
        }

        /// <summary>建立图形并准备同一图层的标签。</summary>
        /// <param name="layer">绘图区创建的系列图层。</param>
        /// <returns>本系列共同使用的 Canvas 组件。</returns>
        protected override UnityEngine.UI.MaskableGraphic CreateGraphic(GameObject layer)
        {
            // 标签和形状在图层销毁时一并释放。
            _labels = new ChartLabels(layer.transform);
            return base.CreateGraphic(layer);
        }

        /// <summary>以原始顺序准备能参与漏斗计算的阶段。</summary>
        protected override void PrepareData()
        {
            // 不对业务阶段重新排序，允许观察到量增加的阶段。
            base.PrepareData();
            _stages.Clear();
            _maximum = 0f;
            foreach (var point in Values)
            {
                // 零值和负值没有可绘制的宽度。
                if (point.Data.Value <= 0f) continue;
                _stages.Add(point);
                _maximum = Mathf.Max(_maximum, point.Data.Value);
            }
        }

        /// <summary>布局逐级有宽度和间距的阶段形状。</summary>
        /// <param name="frame">当前绘图区及时间信息。</param>
        protected override void Present(ChartFrame frame)
        {
            // 图层、文字和拾取使用同一轮阶段布局。
            var graphic = (ChartGeometryGraphic)Graphic;
            var geometry = graphic.BeginFrame();
            _areas.Begin();
            _labels.Begin();

            // 随阶段数平均分配高度，并在宽方向预留外部标签区域。
            int count = _stages.Count;
            var plot = frame.PlotRect;
            float row = plot.height * 0.78f / Mathf.Max(1, count);
            float gap = Mathf.Min(_gap, row * 0.35f);
            float halfWidth = plot.width * 0.31f;
            var center = new Vector2(plot.center.x - plot.width * 0.065f, plot.center.y);
            for (int index = 0; index < count && row > 0f && halfWidth > 0f; index++)
            {
                // 每段上宽对应自己，底宽平滑过渡到下一阶段。
                var point = _stages[index];
                float ratio = point.Data.Value / _maximum;
                float top = ratio * halfWidth;
                float last = index + 1 < count ? _stages[index + 1].Data.Value / _maximum : ratio * _neckRatio;
                float bottom = last * halfWidth;
                float y = center.y + (count * 0.5f - index) * row;
                var a = new Vector2(center.x - top, y - gap * 0.5f);
                var b = new Vector2(center.x + top, a.y);
                var c = new Vector2(center.x + bottom, y - row + gap * 0.5f);
                var d = new Vector2(center.x - bottom, c.y);

                // 同一组角点用于几何和拾取，较薄阶段省略文字。
                var color = GetColor(point);
                // 使用原记录身份取得图元的独立外观。
                using (geometry.BeginElement(this, point.Data.RecordId, ChartElementRole.Area))
                    geometry.AddQuad(a, b, c, d, color);
                _areas.AddQuad(a, b, c, d, new ChartHit(Id, point.Index, new Vector2(ratio, point.Data.Value),
                    0f, point.Data.RecordId, point.Data.Label));
                if (row >= 19f)
                    _labels.Add(point.Data.Label, new Vector2(plot.xMax - plot.width * 0.13f, (a.y + d.y) * 0.5f),
                        13f, color, plot.width * 0.24f);
            }

            // 只有已提交的画面允许后续交互。
            graphic.CommitFrame();
            _areas.Commit();
            _labels.Commit();
        }

        /// <summary>在可见阶段的梯形内部拾取源值。</summary>
        /// <param name="localPoint">绘图区局部指针。</param>
        /// <param name="radius">通用命中容差，阶段采用面积。</param>
        /// <param name="hit">原始阶段身份、宽度比例和数量。</param>
        /// <returns>覆盖指针的阶段存在时返回 true。</returns>
        protected override bool TryHit(Vector2 localPoint, float radius, out ChartHit hit)
        {
            // 透明的阶段分隔和外围文字不进入阶段命中。
            return _areas.TryHit(localPoint, out hit);
        }
    }
}

using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;

namespace JChart
{
    /// <summary>共用单个当前读数、参考范围与绘图生命周期的系列基类。</summary>
    /// <typeparam name="TPoint">原始监测记录结构。</typeparam>
    public abstract class IndicatorSeries<TPoint> : ValueSeries<TPoint> where TPoint : struct
    {
        /// <summary>读数映射使用的有效范围。</summary>
        private Vector2 _range = new Vector2(0f, 100f);

        /// <summary>当前有效记录对应的可读数值。</summary>
        private string _valueText;

        /// <summary>可复用的图表内部文本图层。</summary>
        private ChartLabels _labels;

        /// <summary>与成功提交的指示图形配套的命中面片。</summary>
        private protected ChartAreaHits Areas { get; } = new ChartAreaHits();

        /// <summary>最近一条可映射的监测记录。</summary>
        protected ChartValuePoint? Current { get; private set; }

        /// <summary>用于把读数映射到指针角度或液位的参考范围。</summary>
        public Vector2 Range
        {
            // 当前范围独立于业务原始数据。
            get => _range;
            set
            {
                // 保留可解释的方向和至少两个可区分端点。
                if (!ChartRuntimeCompatibility.IsFinite(value.x) || !ChartRuntimeCompatibility.IsFinite(value.y) || value.x >= value.y)
                    throw new ArgumentOutOfRangeException(nameof(value));
                if (_range.Equals(value)) return;
                _range = value;
                RequestRefresh();
            }
        }

        /// <summary>创建以最后一条有效记录为当前读数的系列。</summary>
        /// <param name="id">绘图区中的系列标识。</param>
        /// <param name="name">图例的名称。</param>
        /// <param name="mapper">从原始记录取得当前读数。</param>
        /// <param name="storage">可选可写数据存储。</param>
        protected IndicatorSeries(string id, string name, IValuePointMapper<TPoint> mapper, IList<TPoint> storage)
            : base(id, name, mapper, storage)
        {
        }

        /// <summary>将文字池和 Canvas 图形绑定在同一个系列图层。</summary>
        /// <param name="layer">图表提供的图层根。</param>
        /// <returns>用于本系列绘制的组件。</returns>
        protected override MaskableGraphic CreateGraphic(GameObject layer)
        {
            // 标签随所在系列隐藏或销毁。
            _labels = new ChartLabels(layer.transform);
            return base.CreateGraphic(layer);
        }

        /// <summary>识别用于当前显示的最后一条有限记录。</summary>
        protected override void PrepareData()
        {
            // 保留原始索引和元数据，静态文字不在每次动画中转换。
            base.PrepareData();
            int count = Values.Count;
            Current = count > 0 ? Values[count - 1] : (ChartValuePoint?)null;
            _valueText = Current.HasValue ? Current.Value.Data.Value.ToString("0.##", CultureInfo.InvariantCulture) : "–";
        }

        /// <summary>将当前值限制到参考尺度的比例范围。</summary>
        /// <param name="value">实际业务读数。</param>
        /// <returns>用于几何绘制的零到一之间的比例。</returns>
        protected float GetRatio(float value)
        {
            // 用双精度差值防止极端的有限端点相减时溢出。
            return (float)ChartRuntimeCompatibility.Clamp(((double)value - _range.x) / ((double)_range.y - _range.x), 0d, 1d);
        }

        /// <summary>构建记录本身和归一化读数的交互结果。</summary>
        /// <param name="point">已经绘制的读数。</param>
        /// <param name="ratio">当时实际使用的显示比例。</param>
        /// <returns>可与对应几何一起提交的业务记录。</returns>
        protected ChartHit GetHit(ChartValuePoint point, float ratio)
        {
            // 显示比例和实际读数各占一个独立值。
            return new ChartHit(Id, point.Index, new Vector2(ratio, point.Data.Value),
                0f, point.Data.RecordId, point.Data.Label);
        }

        /// <summary>在各自布局中绘制当前指示、轨道和读数。</summary>
        /// <param name="frame">绘图区和统一动画时间。</param>
        /// <param name="geometry">当前正在构建的图形。</param>
        /// <param name="labels">当前帧的标签池。</param>
        /// <param name="valueText">当前原始值的文字。</param>
        protected abstract void DrawIndicator(ChartFrame frame, ChartGeometry geometry, ChartLabels labels, string valueText);

        /// <summary>按同一帧结束几何和当前读数提交。</summary>
        /// <param name="frame">当前绘图区和提交参数。</param>
        protected sealed override void Present(ChartFrame frame)
        {
            // 派生绘图始终共享图形刷新与标签回收时机。
            var graphic = (ChartGeometryGraphic)Graphic;
            _labels.Begin();
            Areas.Begin();
            DrawIndicator(frame, graphic.BeginFrame(), _labels, _valueText);
            graphic.CommitFrame();
            Areas.Commit();
            _labels.Commit();
        }

        /// <summary>从实际指示图形内读取监测记录。</summary>
        /// <param name="localPoint">绘图区的局部指针。</param>
        /// <param name="radius">共用交互接口提供的命中容差。</param>
        /// <param name="hit">可见指示图形的业务记录。</param>
        /// <returns>指针位于已提交的可绘制面积时返回 true。</returns>
        protected override bool TryHit(Vector2 localPoint, float radius, out ChartHit hit)
        {
            // 参考背景和刻度不占据指示记录的可交互面积。
            return Areas.TryHit(localPoint, out hit);
        }
    }
}

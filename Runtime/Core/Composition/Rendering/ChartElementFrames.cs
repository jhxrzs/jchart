using UnityEngine;
using UnityEngine.UI;

namespace JH
{
    /// <summary>准备一个绘制层的新几何，并将完成的布局交给各自的 Unity 图元。</summary>
    internal sealed class ChartElementFrames
    {
        /// <summary>管理此层真实绘制组件的呈现器。</summary>
        internal ChartElementPresenter Presenter { get; }

        /// <summary>各实际图元仍在读取的几何。</summary>
        internal ChartGeometry Displayed { get; private set; } = new ChartGeometry();

        /// <summary>当前写入还未交给图元的几何。</summary>
        private ChartGeometry _working = new ChartGeometry();

        /// <summary>为一层图形建立统一的投影提交路径。</summary>
        /// <param name="owner">提供原点和默认样式的所属图层。</param>
        /// <param name="chart">图元从中取得编辑源和坐标轴样式的组合图。</param>
        /// <param name="series">该绘制层对应的可选数据系列。</param>
        internal ChartElementFrames(Graphic owner, PlotChart chart = null, ChartSeries series = null)
        {
            // 普通图、组合图和坐标轴都把各自的布局交给同一个呈现器。
            Presenter = new ChartElementPresenter(owner, chart, series);
        }

        /// <summary>取得可用于写入下一次布局的几何。</summary>
        /// <returns>与当前可见几何分开的可复用写入缓冲。</returns>
        internal ChartGeometry Begin()
        {
            // 等待新布局完整写好以后再将它发布给各个组件。
            _working.Clear();
            return _working;
        }

        /// <summary>交付已完成的投影，使每一个对象更新自己的 RectTransform 和轮廓。</summary>
        internal void Commit()
        {
            // 下一次可重用旧画面，本次绘制持续读取当前发布的几何。
            (Displayed, _working) = (_working, Displayed);
            Presenter.Present(Displayed);
        }
    }
}

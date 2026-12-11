using System.Collections.Generic;
using UnityEngine;

namespace JChart
{
    /// <summary>
    ///  使用业务结构体作为输入，并复用现有折线、填充、坐标轴和悬停组件的图表基类。
    /// </summary>
    /// <typeparam name="TPoint">保留在图表存储中的业务数据类型。</typeparam>
    public abstract class LineChart<TPoint> : CartesianChart<TPoint>, ILinePlotSource, IChartRectProvider
        where TPoint : struct
    {
        /// <summary>
        ///  复用当前图表的排序和映射缓冲。
        /// </summary>
        private readonly LineDataPreparer<TPoint> _preparer = new LineDataPreparer<TPoint>();

        /// <summary>
        ///  最近一次准备完成的折线数据。
        /// </summary>
        private LinePlot _plot;

        /// <summary>
        ///  决定折线的绘制顺序，同一 X 上的点可以通过次级键排序。
        /// </summary>
        protected abstract IComparer<TPoint> PointOrder { get; }

        /// <summary>
        ///  将业务数据映射为与绘制顺序对应的轴值。
        /// </summary>
        protected abstract ILinePointMapper<TPoint> PointMapper { get; }

        /// <summary>
        ///  供折线和坐标轴读取本轮共享的数据。
        /// </summary>
        LinePlot ILinePlotSource.Plot => _plot;

        /// <summary>
        ///  在提交渲染前准备当前业务数据的轴坐标。
        /// </summary>
        protected override void PreparePlot()
        {
            // 使用定长存储中的最新记录和当前系列配置。
            _plot = _preparer.Prepare(Data, PointOrder, PointMapper);
        }

        /// <summary>
        ///  在没有显式配置绘图区时使用折线组件的矩形。
        /// </summary>
        /// <returns>折线的矩形，组件未创建时返回 null。</returns>
        RectTransform IChartRectProvider.GetDefaultChartRect()
        {
            // 图表首次启用前也可解析已有的折线组件。
            var renderer = this.FindChartComponent<Vector2LineRender>(true);
            return renderer ? renderer.rectTransform : null;
        }
    }
}

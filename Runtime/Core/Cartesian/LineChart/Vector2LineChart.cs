using UnityEngine;

namespace JChart
{
    /// <summary>
    ///  折线图数据类，数据点类型为 Vector2。
    /// </summary>
    public class Vector2LineChart : Vector2CartesianChart, IChartRectProvider, ILinePlotSource
    {
        /// <summary>
        ///  复用折线的排序和坐标缓冲。
        /// </summary>
        private readonly Vector2LineDataPreparer _preparer = new Vector2LineDataPreparer();

        /// <summary>
        ///  最近一次准备完成的折线数据。
        /// </summary>
        private LinePlot _plot;

        /// <summary>
        ///  让渲染器和坐标轴读取本轮共享的折线数据。
        /// </summary>
        LinePlot ILinePlotSource.Plot => _plot;

        /// <summary>
        ///  将已有 Vector2 数据交给通用准备层。
        /// </summary>
        protected override void PreparePlot()
        {
            // 场景中的自定义排序组件仍可以提供显式的绘制顺序。
            var sorter = GetProcessor<SortByX>();
            if (sorter && sorter.GetType() != typeof(SortByX))
            {
                // 派生排序器已经按照自己的规则准备了原始序列。
                _plot = _preparer.Prepare(sorter.OrderedData, true);
                return;
            }

            // 内置折线继续按 X 递增，原始 Vector2 已经是轴值。
            _plot = _preparer.Prepare(Data);
        }

        /// <summary>
        ///  为旧折线图保留原先由渲染器提供的坐标矩形。
        /// </summary>
        /// <returns>旧实例的折线矩形，尚未创建时返回 null。</returns>
        RectTransform IChartRectProvider.GetDefaultChartRect()
        {
            // 旧预制体可能还处于禁用状态，仍能用原有层级解析引用。
            var renderer = this.FindChartComponent<Vector2LineRender>(true);
            return renderer ? renderer.rectTransform : null;
        }
    }
}

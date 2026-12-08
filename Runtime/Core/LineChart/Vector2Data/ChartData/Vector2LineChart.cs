using UnityEngine;

namespace JH
{
    /// <summary>
    ///  折线图数据类，数据点类型为 Vector2。
    /// </summary>
    public class Vector2LineChart : Vector2CartesianChart, IChartRectProvider, ILinePlotSource
    {
        /// <summary>
        ///  复用折线的排序和坐标缓冲。
        /// </summary>
        private readonly LineDataPreparer<Vector2> _preparer = new();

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
                _plot = _preparer.PrepareOrdered(sorter.OrderedData, AxisPointMapper.Instance);
                return;
            }

            // 内置折线继续按 X 递增，原始 Vector2 已经是轴值。
            _plot = _preparer.Prepare(Data, Vector2ComparerByX.Comparer, AxisPointMapper.Instance);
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

        /// <summary>
        ///  将内置输入直接解释为两个数值轴坐标。
        /// </summary>
        private sealed class AxisPointMapper : ILinePointMapper<Vector2>
        {
            /// <summary>
            ///  跨默认折线实例共享的无状态映射。
            /// </summary>
            internal static readonly AxisPointMapper Instance = new();

            /// <summary>
            ///  使用输入的两个分量作为轴值。
            /// </summary>
            /// <param name="point">输入的二维数据点。</param>
            /// <param name="axisPoint">原样输出的轴坐标。</param>
            /// <returns>默认映射始终提供轴值，数值有效性由准备层核对。</returns>
            public bool TryMap(in Vector2 point, out Vector2 axisPoint)
            {
                // 保持默认输入的 X 和 Y 含义。
                axisPoint = point;
                return true;
            }
        }
    }
}

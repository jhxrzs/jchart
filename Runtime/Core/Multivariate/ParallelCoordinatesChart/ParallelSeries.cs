using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace JChart
{
    /// <summary>用跨越多个独立指标范围的折线展示高维业务记录。</summary>
    /// <typeparam name="TPoint">原始记录结构。</typeparam>
    public sealed class ParallelSeries<TPoint> : DimensionSeries<TPoint> where TPoint : struct
    {
        /// <summary>平行指标轴的边框颜色。</summary>
        private static readonly Color32 Grid = new Color32(113, 149, 176, 185);

        /// <summary>指标名称和原始范围端点的文字颜色。</summary>
        private static readonly Color32 LabelColor = new Color32(176, 196, 216, 255);

        /// <summary>相同指标轴边界配置使用的底部标签。</summary>
        private readonly string[] _lower;

        /// <summary>相同指标轴边界配置使用的顶部标签。</summary>
        private readonly string[] _upper;

        /// <summary>平行坐标按顺序连接相邻轴，不闭合数据轨迹。</summary>
        protected override bool Closed => false;

        /// <summary>创建至少包含两个维度的平行坐标系列。</summary>
        /// <param name="id">系列稳定标识。</param>
        /// <param name="name">图例名称。</param>
        /// <param name="dimensions">不同轴的独立单位与范围。</param>
        /// <param name="mapper">从业务记录读取按轴定义排列的值。</param>
        /// <param name="storage">可选的业务数据存储策略。</param>
        public ParallelSeries(string id, string name, IReadOnlyList<ChartDimension> dimensions,
            IDimensionMapper<TPoint> mapper, IList<TPoint> storage = null)
            : base(id, name, dimensions, mapper, 2, storage)
        {
            // 格式化不可变的轴参考标签，免去绘制时重复分配。
            _lower = new string[Dimensions.Count];
            _upper = new string[Dimensions.Count];
            for (int index = 0; index < Dimensions.Count; index++)
            {
                // 即使一个维度反向排列，标签也跟随它的实际端点。
                var range = Dimensions[index].Range;
                _lower[index] = range.x.ToString("0.##", CultureInfo.InvariantCulture);
                _upper[index] = range.y.ToString("0.##", CultureInfo.InvariantCulture);
            }
        }

        /// <summary>将指标投影到该记录经过的一根垂直轴。</summary>
        /// <param name="plot">当前有效绘图区。</param>
        /// <param name="dimension">当前垂直轴的编号。</param>
        /// <param name="ratio">轴值对应的显示比例。</param>
        /// <returns>指标的局部位置。</returns>
        protected override Vector2 Project(Rect plot, int dimension, float ratio)
        {
            // 在四边保留参考文字空间，值按各自轴的范围投影。
            float x = plot.xMin + plot.width * 0.06f + plot.width * 0.88f * dimension / (Dimensions.Count - 1);
            float y = plot.yMin + plot.height * 0.095f + plot.height * 0.81f * ratio;
            return new Vector2(x, y);
        }

        /// <summary>绘制每根垂直轴的配置名称及实际端点。</summary>
        /// <param name="geometry">用于参考线的图层几何。</param>
        /// <param name="labels">当前可复用的标签层。</param>
        /// <param name="plot">实际绘图区。</param>
        protected override void DrawAxes(ChartGeometry geometry, ChartLabels labels, Rect plot)
        {
            // 各指标参考轴共享布局，但范围和值单位各自独立。
            for (int dimension = 0; dimension < Dimensions.Count; dimension++)
            {
                // 显示每根轴的起止值，以及该轴对应的实际业务指标。
                Vector2 low = Project(plot, dimension, 0f);
                Vector2 high = Project(plot, dimension, 1f);
                geometry.AddLine(low, high, 1.5f, Grid);
                labels.Add(Dimensions[dimension].Label, high + new Vector2(0, 25), 14f, LabelColor);
                labels.Add(_upper[dimension], high + new Vector2(0, 9), 11f, LabelColor);
                labels.Add(_lower[dimension], low - new Vector2(0, 11), 11f, LabelColor);
            }
        }
    }
}

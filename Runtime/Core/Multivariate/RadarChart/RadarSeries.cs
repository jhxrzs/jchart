using System.Collections.Generic;
using UnityEngine;

namespace JChart
{
    /// <summary>在径向指标轴上绘制一条或多条闭合记录。</summary>
    /// <typeparam name="TPoint">原始多维业务记录。</typeparam>
    public sealed class RadarSeries<TPoint> : DimensionSeries<TPoint> where TPoint : struct
    {
        /// <summary>雷达参考网格的颜色。</summary>
        private static readonly Color32 Grid = new Color32(98, 128, 164, 122);

        /// <summary>雷达指标标签的颜色。</summary>
        private static readonly Color32 LabelColor = new Color32(179, 198, 220, 255);

        /// <summary>绘制的等比例轮廓数量。</summary>
        private int _levels = 5;

        /// <summary>是否显示当前系列的径向网格。</summary>
        private bool _showGrid = true;

        /// <summary>雷达记录具有闭合轮廓和可选填充。</summary>
        protected override bool Closed => true;

        /// <summary>配置参考网格的分层数量。</summary>
        public int GridLevels
        {
            // 读取当前网格配置。
            get => _levels;
            set
            {
                // 调整层级仅重新显示参考网。
                _levels = Mathf.Clamp(value, 1, 16);
                RequestRefresh();
            }
        }

        /// <summary>在多个雷达系列叠加时控制是否画参考网。</summary>
        public bool ShowGrid
        {
            // 各系列可以选择共同使用其中一个参考层。
            get => _showGrid;
            set
            {
                // 显示参考层与当前数据内容独立。
                _showGrid = value;
                RequestRefresh();
            }
        }

        /// <summary>创建至少包含三个维度的雷达系列。</summary>
        /// <param name="id">画布内该系列的标识。</param>
        /// <param name="name">供图例使用的名称。</param>
        /// <param name="dimensions">固定排序的各维度名称和可视范围。</param>
        /// <param name="mapper">提取业务指标的规则。</param>
        /// <param name="storage">可选的数据存储策略。</param>
        public RadarSeries(string id, string name, IReadOnlyList<ChartDimension> dimensions,
            IDimensionMapper<TPoint> mapper, IList<TPoint> storage = null)
            : base(id, name, dimensions, mapper, 3, storage)
        {
        }

        /// <summary>将指标比值投影到相应的径向轴。</summary>
        /// <param name="plot">当前有效绘图区。</param>
        /// <param name="dimension">一根径向指标的索引。</param>
        /// <param name="ratio">当前指标在值域内的比例。</param>
        /// <returns>局部雷达顶点位置。</returns>
        protected override Vector2 Project(Rect plot, int dimension, float ratio)
        {
            // 从顶端开始依次排布，使不同记录的同一维度角度完全一致。
            float radius = Mathf.Min(plot.width, plot.height) * 0.36f;
            float angle = 90f - 360f * dimension / Dimensions.Count;
            return plot.center + RadialMath.Direction(angle) * (radius * ratio);
        }

        /// <summary>绘制雷达参考多边形与指标名称。</summary>
        /// <param name="geometry">当前图层的几何缓冲。</param>
        /// <param name="labels">用于显示径向轴标签的文字集合。</param>
        /// <param name="plot">真实绘图区。</param>
        protected override void DrawAxes(ChartGeometry geometry, ChartLabels labels, Rect plot)
        {
            // 叠加系列可与一个启用了参考网格的系列共同绘制。
            if (!_showGrid) return;
            for (int dimension = 0; dimension < Dimensions.Count; dimension++)
            {
                // 每条指标轴从中心伸向固定的外围角度。
                var end = Project(plot, dimension, 1f);
                geometry.AddLine(plot.center, end, 1f, Grid);
                var label = Project(plot, dimension, 1.14f);
                labels.Add(Dimensions[dimension].Label, label, 13f, LabelColor);
            }

            // 每一层参考轮廓连接所有指标轴的同一比例。
            for (int level = 1; level <= _levels; level++)
            {
                // 同一层使用具有相同参考含义的半径。
                float ratio = (float)level / _levels;
                for (int dimension = 0; dimension < Dimensions.Count; dimension++)
                {
                    // 最后一根指标轴连接回起点形成闭环参考线。
                    var a = Project(plot, dimension, ratio);
                    var b = Project(plot, (dimension + 1) % Dimensions.Count, ratio);
                    geometry.AddLine(a, b, 1f, Grid);
                }
            }
        }
    }
}

using System;
using System.Collections.Generic;
using UnityEngine;

namespace JH
{
    /// <summary>
    ///  决定同一类别的多个系列如何布置。
    /// </summary>
    public enum BarChartLayout
    {
        /// <summary>为每个系列分配一个并列的子槽。</summary>
        Grouped,
        /// <summary>正值和负值分别从零累加。</summary>
        Stacked,
        /// <summary>正负数据分别按各自合计归一化为百分比。</summary>
        PercentStacked
    }

    /// <summary>
    ///  决定数值所在的轴。
    /// </summary>
    public enum BarChartOrientation
    {
        /// <summary>类别在 X 轴，数值在 Y 轴。</summary>
        Vertical,
        /// <summary>类别在 Y 轴，数值在 X 轴。</summary>
        Horizontal
    }

    /// <summary>
    ///  存储柱状图中一个附加系列的样式、数据和查询缓存。
    /// </summary>
    [Serializable]
    public sealed class BarChartSeries
    {
        /// <summary>用于图例和读数的系列名称。</summary>
        [SerializeField] private string title = "";

        /// <summary>系列的柱子填充颜色。</summary>
        [SerializeField] private Color color = Color.white;

        /// <summary>以类别位置为 X、幅值为 Y 的原始记录。</summary>
        [SerializeField] private List<Vector2> points = new List<Vector2>();

        /// <summary>当前刷新用于合并相同类别的查询缓存。</summary>
        internal readonly Dictionary<float, float> Values = new Dictionary<float, float>();

        /// <summary>获取系列名称。</summary>
        public string Title => title;

        /// <summary>获取系列颜色。</summary>
        public Color Color => color;

        /// <summary>替换系列的配置和原始记录。</summary>
        /// <param name="name">系列名称。</param>
        /// <param name="fill">系列填充颜色。</param>
        /// <param name="source">替换后的记录。</param>
        /// <param name="capacity">本系列保留的最大记录数。</param>
        internal void SetPoints(string name, Color fill, IReadOnlyList<Vector2> source, int capacity)
        {
            // 更新图例使用的名称和颜色，保留最新一段窗口。
            title = name;
            color = fill;
            points.Clear();
            for (int index = Mathf.Max(0, source.Count - capacity); index < source.Count; index++)
                points.Add(source[index]);
        }

        /// <summary>清空此系列的原始记录，保留名称和颜色。</summary>
        internal void Clear()
        {
            // 查询缓存会在下一次刷新重新填充。
            points.Clear();
        }

        /// <summary>准备当前刷新要使用的有限值，同类别的最新记录生效。</summary>
        /// <param name="capacity">最大记录数。</param>
        internal void Prepare(int capacity)
        {
            // 保持与主系列一致的有限值规则，复用查询缓存。
            Values.Clear();
            for (int index = Mathf.Max(0, points.Count - capacity); index < points.Count; index++)
            {
                // 同一类别出现多次时采用最后一条有效记录。
                var point = points[index];
                if (ChartRuntimeCompatibility.IsFinite(point.x) && ChartRuntimeCompatibility.IsFinite(point.y)) Values[point.x] = point.y;
            }
        }
    }
}

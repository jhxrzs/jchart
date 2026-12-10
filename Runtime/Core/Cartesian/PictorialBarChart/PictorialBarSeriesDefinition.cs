using System;
using UnityEngine;

namespace JH
{
    /// <summary>从坐标轴、记录和符号设置建立一组象形柱。</summary>
    [Serializable]
    public sealed class PictorialBarSeriesDefinition : BarLayoutSeriesDefinition
    {
        /// <summary>没有指定独立样式的类目共用的符号形状。</summary>
        [SerializeField] private PictorialSymbol symbol = PictorialSymbol.Hexagon;

        /// <summary>一个完整图符所代表的数值。</summary>
        [SerializeField, Min(0.000001f)] private float unit = 10f;

        /// <summary>每个单位槽留给相邻图符的间距比例。</summary>
        [SerializeField, Range(0f, 0.99f)] private float gap = 0.16f;

        /// <summary>类目单独指定的默认图符形状。</summary>
        [SerializeField] private PictorialCategoryShape[] categoryShapes = Array.Empty<PictorialCategoryShape>();

        /// <summary>为一个象形柱系列设置符号、单位和间距。</summary>
        /// <param name="symbol">普通类目默认采用的轮廓。</param>
        /// <param name="unit">一个图符表示的实际数值。</param>
        /// <param name="gap">相邻图符之间保留的距离比例。</param>
        /// <param name="categoryShapes">以类目标识覆盖默认轮廓的列表。</param>
        public void SetSymbols(PictorialSymbol symbol, float unit, float gap,
            PictorialCategoryShape[] categoryShapes = null)
        {
            // 各种形状共用同一个单位和数值方向。
            this.symbol = symbol;
            this.unit = unit;
            this.gap = gap;
            this.categoryShapes = categoryShapes ?? Array.Empty<PictorialCategoryShape>();
        }

        /// <summary>返回单枚象形图符可以替换使用的轮廓。</summary>
        /// <param name="role">当前图元在象形柱中的用途。</param>
        /// <returns>图符使用的形状枚举。</returns>
        public override Type GetElementShapeType(ChartElementRole role)
        {
            // 只有重复图符使用这个图种的轮廓参数。
            return role == ChartElementRole.Symbol ? typeof(PictorialSymbol) : null;
        }

        /// <summary>使用现有柱形布局创建一个象形柱系列。</summary>
        /// <param name="group">多个柱形共用的布局。</param>
        /// <param name="color">此系列图符的默认颜色。</param>
        /// <returns>已配置图符并可接收数据的系列。</returns>
        protected override PointSeries<ChartBarRecord> CreateBarSeries(BarSeriesGroup group, Color32 color)
        {
            // 将实际轮廓裁切、几何与命中交给象形柱系列。
            var series = new PictorialBarSeries<ChartBarRecord>(Id, Label, group, this, color, point => point.Id);
            series.SetSymbol(symbol, unit, gap);

            // 类目样式先应用，单枚符号覆盖在绘制时按业务身份读取。
            foreach (var appearance in categoryShapes)
                series.SetCategorySymbol(appearance.Category, appearance.Symbol);
            return series;
        }
    }
}

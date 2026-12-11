namespace JChart
{
    /// <summary>柱形共用布局从各系列读取数据的接口。</summary>
    internal interface IBarLayoutMember
    {
        /// <summary>系列选择的柱槽组织方式。</summary>
        BarSeriesGroup Group { get; }

        /// <summary>清除上轮的组合几何。</summary>
        void ClearLayout();

        /// <summary>读取指定类目的原始柱值。</summary>
        /// <param name="category">类目的稳定身份。</param>
        /// <param name="value">源记录和对应数值。</param>
        /// <returns>系列包含该类目时返回 true。</returns>
        bool TryGetBar(string category, out BarValue value);

        /// <summary>保存本轮计算出的柱段。</summary>
        /// <param name="column">类目槽与数值起止位置。</param>
        void AddColumn(BarColumn column);
    }
}

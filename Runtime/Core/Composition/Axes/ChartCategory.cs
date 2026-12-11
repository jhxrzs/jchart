using System;

namespace JChart
{
    /// <summary>
    ///  类目轴上稳定的数据身份与显示名称。
    /// </summary>
    public readonly struct ChartCategory
    {
        /// <summary>保持不变的类目身份。</summary>
        public string Id { get; }

        /// <summary>显示给图例和轴的名称。</summary>
        public string Label { get; }

        /// <summary>创建一个类目配置。</summary>
        /// <param name="id">业务数据使用的标识。</param>
        /// <param name="label">图表上的显示名称。</param>
        public ChartCategory(string id, string label)
        {
            // 显示名称可随业务修改，系列继续通过标识对齐。
            if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("类目需要标识。", nameof(id));
            Id = id;
            Label = label ?? id;
        }
    }
}

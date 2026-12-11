using System;

namespace JChart
{
    /// <summary>系列所使用的横轴 ID 和纵轴 ID。</summary>
    public readonly struct ChartAxisBinding
    {
        /// <summary>横轴的稳定标识。</summary>
        public string Horizontal { get; }

        /// <summary>纵轴的稳定标识。</summary>
        public string Vertical { get; }

        /// <summary>为系列指定两个轴的绑定。</summary>
        /// <param name="horizontal">横轴标识。</param>
        /// <param name="vertical">纵轴标识。</param>
        public ChartAxisBinding(string horizontal, string vertical)
        {
            // 绑定使用轴身份，轴的注册顺序可独立变化。
            if (string.IsNullOrWhiteSpace(horizontal)) throw new ArgumentException("缺少横轴标识。", nameof(horizontal));
            if (string.IsNullOrWhiteSpace(vertical)) throw new ArgumentException("缺少纵轴标识。", nameof(vertical));
            Horizontal = horizontal;
            Vertical = vertical;
        }
    }
}

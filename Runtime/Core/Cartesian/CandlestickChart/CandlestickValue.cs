namespace JChart
{
    /// <summary>在一个轴值位置上的开盘、最高、最低与收盘信息。</summary>
    public readonly struct CandlestickValue
    {
        /// <summary>横轴上对应的周期位置。</summary>
        public float X { get; }

        /// <summary>周期的开盘值。</summary>
        public float Open { get; }

        /// <summary>周期内达到的最高值。</summary>
        public float High { get; }

        /// <summary>周期内达到的最低值。</summary>
        public float Low { get; }

        /// <summary>周期结束时的收盘值。</summary>
        public float Close { get; }

        /// <summary>周期可选的业务标识。</summary>
        public long? RecordId { get; }

        /// <summary>用于交互的周期名称。</summary>
        public string Label { get; }

        /// <summary>创建一根蜡烛的业务值。</summary>
        /// <param name="x">周期横向位置。</param>
        /// <param name="open">开盘值。</param>
        /// <param name="high">最高值。</param>
        /// <param name="low">最低值。</param>
        /// <param name="close">收盘值。</param>
        /// <param name="recordId">可选的原始记录标识。</param>
        /// <param name="label">提示框中的周期名称。</param>
        public CandlestickValue(float x, float open, float high, float low, float close, long? recordId = null,
            string label = null)
        {
            // 保留四个独立字段，几何生成前验证它们的关系。
            X = x;
            Open = open;
            High = high;
            Low = low;
            Close = close;
            RecordId = recordId;
            Label = label;
        }
    }
}

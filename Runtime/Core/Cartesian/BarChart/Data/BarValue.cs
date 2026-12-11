namespace JChart
{
    /// <summary>一个柱子区间所对应的原始记录。</summary>
    internal readonly struct BarValue
    {
        /// <summary>原始未归一化数值。</summary>
        internal readonly float Value;

        /// <summary>在本次提交中的原始记录位置。</summary>
        internal readonly int Index;

        /// <summary>业务记录的可选身份。</summary>
        internal readonly long? Id;

        /// <summary>保存柱值及其原始记录来源。</summary>
        /// <param name="value">原始数值。</param>
        /// <param name="index">原位置。</param>
        /// <param name="id">可选的稳定身份。</param>
        internal BarValue(float value, int index, long? id)
        {
            // 交互阶段可以读取组合布局之前的实际数值。
            Value = value;
            Index = index;
            Id = id;
        }
    }
}

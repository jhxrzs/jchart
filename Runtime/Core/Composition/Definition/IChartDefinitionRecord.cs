namespace JH
{
    /// <summary>将图表编辑记录映射回现有系列读取的原始数据。</summary>
    /// <typeparam name="TValue">现有图种使用的业务记录类型。</typeparam>
    public interface IChartDefinitionRecord<TValue> where TValue : struct
    {
        /// <summary>用于绑定同一图元外观的原始记录标识。</summary>
        long Id { get; }

        /// <summary>取得图种用于数据准备的业务记录。</summary>
        /// <returns>包含实际图种所需输入的有类型值。</returns>
        TValue ToValue();
    }
}

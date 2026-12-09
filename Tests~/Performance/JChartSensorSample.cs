/// <summary>
///  测试使用的业务采样记录，保留精确时间及读数有效性。
/// </summary>
public readonly struct JChartSensorSample
{
    /// <summary>用于识别修正记录的唯一编号。</summary>
    public readonly int Id;

    /// <summary>原始的绝对毫秒时间戳。</summary>
    public readonly long TimestampMs;

    /// <summary>原始读数。</summary>
    public readonly float Reading;

    /// <summary>读数是否满足显示条件。</summary>
    public readonly bool IsGood;

    /// <summary>创建带有唯一编号的采样记录。</summary>
    /// <param name="id">记录编号。</param>
    /// <param name="timestampMs">绝对毫秒时间。</param>
    /// <param name="reading">本次采样的读数。</param>
    /// <param name="isGood">采样是否可用于显示。</param>
    public JChartSensorSample(int id, long timestampMs, float reading, bool isGood = true)
    {
        // 原始字段由泛型容器完整保留。
        Id = id;
        TimestampMs = timestampMs;
        Reading = reading;
        IsGood = isGood;
    }
}

using System.Collections.Generic;
using JH;
using UnityEngine;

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

/// <summary>
///  为测试记录指定去重、顺序和映射，自定义组件复用现有绘制组件。
/// </summary>
public sealed class JChartSensorLine : LineChart<JChartSensorSample>
{
    /// <summary>窗口起点按整数毫秒保存。</summary>
    public const long WindowStart = 1_800_000_000_000L;

    /// <summary>同一个无状态对象提供三条相互独立的规则。</summary>
    private static readonly SampleRules Rules = new();

    /// <summary>使用采样编号识别同一条记录。</summary>
    protected override IEqualityComparer<JChartSensorSample> Comparer => Rules;

    /// <summary>按时间、采样编号依次排序。</summary>
    protected override IComparer<JChartSensorSample> PointOrder => Rules;

    /// <summary>将相对时间和读数映射到两条坐标轴。</summary>
    protected override ILinePointMapper<JChartSensorSample> PointMapper => Rules;

    /// <summary>提供业务侧独立配置的三条处理规则。</summary>
    private sealed class SampleRules : IEqualityComparer<JChartSensorSample>, IComparer<JChartSensorSample>,
        ILinePointMapper<JChartSensorSample>
    {
        /// <summary>比较两个记录的身份。</summary>
        /// <param name="first">第一条记录。</param>
        /// <param name="second">第二条记录。</param>
        /// <returns>编号相同表示同一条记录。</returns>
        public bool Equals(JChartSensorSample first, JChartSensorSample second)
        {
            // 同一条记录可以有修正后的时间或读数。
            return first.Id == second.Id;
        }

        /// <summary>提供与身份比较相匹配的哈希。</summary>
        /// <param name="sample">要查找的采样记录。</param>
        /// <returns>采样编号的哈希值。</returns>
        public int GetHashCode(JChartSensorSample sample)
        {
            // 存储的查找键只依赖记录编号。
            return sample.Id.GetHashCode();
        }

        /// <summary>确定记录在折线里的次序。</summary>
        /// <param name="first">第一条记录。</param>
        /// <param name="second">第二条记录。</param>
        /// <returns>按时间与编号得到的比较结果。</returns>
        public int Compare(JChartSensorSample first, JChartSensorSample second)
        {
            // 同刻记录按编号稳定排列，仍各自参与绘制。
            int time = first.TimestampMs.CompareTo(second.TimestampMs);
            return time == 0 ? first.Id.CompareTo(second.Id) : time;
        }

        /// <summary>按业务规则准备数值坐标。</summary>
        /// <param name="point">原始采样记录。</param>
        /// <param name="axisPoint">输出的数值坐标。</param>
        /// <returns>读数允许显示时返回 true。</returns>
        public bool TryMap(in JChartSensorSample point, out Vector2 axisPoint)
        {
            // 先求整数时间差，再转为绘制需要的浮点数。
            axisPoint = new Vector2(point.TimestampMs - WindowStart, point.Reading);
            return point.IsGood;
        }
    }
}

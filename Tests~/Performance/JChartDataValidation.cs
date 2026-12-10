using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using JH;
using TMPro;
using UnityEngine;

/// <summary>
///  验证滚动窗口、坐标轴复用和修改容量等状态转换。
/// </summary>
public sealed class JChartDataValidation : MonoBehaviour
{
    /// <summary>当前 Player 是否出现回归。</summary>
    private bool _failed;

    /// <summary>执行独立函数测试入口。</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Launch()
    {
        // 只有独立 Player 的验证模式运行本组件。
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-verify-jchart-data") < 0) return;
        new GameObject("JChart data regression").AddComponent<JChartDataValidation>();
    }

    /// <summary>依次验证列表状态和真实图表中的表现。</summary>
    /// <returns>等待样例初始化并运行状态回归的协程。</returns>
    private IEnumerator Start()
    {
        // 验证缓存索引和数组在不同容量下始终与参考序列相同。
        foreach (int capacity in new[] { 1, 2, 7, 127 })
            Check(CheckWindow(capacity), $"容量 {capacity} 通过 20,000 次随机列表操作");

        // 验证引用类型、空值和自定义相等比较器。
        var names = new FixedUniqueArray<string>(3, StringComparer.OrdinalIgnoreCase) { null, "first", "second" };
        names.Add("FIRST");
        Check(names.SequenceEqual(new string[] { null, "FIRST", "second" }) && names.IndexOf("first") == 1
            && names.Remove(null) && !names.Contains(null), "引用类型支持 null 和自定义比较器");

        // 验证同一列表作为 LTTB 输入与输出时保留正确结果。
        var data = Enumerable.Range(0, 10001).Select(i => new Vector2(i, Mathf.Sin(i))).ToList();
        var sampled = new List<Vector2>();
        LttbUtility.LttbDownSample(data, 312, sampled);
        LttbUtility.LttbDownSample(data, 312, data);
        Check(sampled.SequenceEqual(data) && data[0].x == 0f && data[^1].x == 10000f, "LTTB 原地采样保留首尾和已有采样结果");

        // 三种连续数据入口应选择同一批点，包括桶内的尖峰和首尾。
        var signal = new[] { new Vector2(0, 0), new Vector2(1, 1), new Vector2(2, 8), new Vector2(3, 0),
            new Vector2(4, 0), new Vector2(5, -9), new Vector2(6, -1), new Vector2(7, 0) };
        var expected = new[] { signal[0], signal[2], signal[5], signal[7] };
        LttbUtility.LttbDownSample(signal, 4, sampled);
        Check(sampled.SequenceEqual(expected), "数组采样保留原算法选择的两个尖峰及首尾");
        LttbUtility.LttbDownSample(new List<Vector2>(signal), 4, sampled);
        Check(sampled.SequenceEqual(expected), "列表的连续快照与数组采样结果一致");
        LttbUtility.LttbDownSample(Array.AsReadOnly(signal), 4, sampled);
        Check(sampled.SequenceEqual(expected), "通用只读列表的采样结果一致");

        // 极大但有限的输入产生相同的峰谷索引。
        const float scale = 1e22f;
        LttbUtility.LttbDownSample(signal.Select(point => point * scale).ToArray(), 4, sampled);
        Check(sampled.SequenceEqual(expected.Select(point => point * scale)), "极大有限值维持相同的 LTTB 峰谷");

        // 停止示例写入，使用当前图表检查容量和相等边界。
        yield return null;
        FindAnyObjectByType<TestChart>().enabled = false;
        var chart = FindAnyObjectByType<Vector2LineChart>();
        chart.Clear();
        chart.AddPoints(new[] { new Vector2(2, 9), new Vector2(4, 9), new Vector2(1, 0), new Vector2(3, 0) });
        var sort = chart.GetProcessor<SortByY>();
        var min = sort.Min;
        var max = sort.Max;
        var ordered = sort.SortedData.ToArray();
        Check(min == sort.Min && max == sort.Max && ordered[0].y == 0 && ordered[^1].y == 9, "相等轴范围的点不随排序读取顺序变化");

        // 修改容量保留最近的记录，扩容后也不会删除已有点。
        SetField(typeof(FixedBasicChart<Vector2>), chart, "maxSize", 2);
        chart.Refresh();
        Check(chart.Data.Select(point => point.x).SequenceEqual(new[] { 1f, 3f }), "缩容保留最新两个记录");
        SetField(typeof(FixedBasicChart<Vector2>), chart, "maxSize", 500);
        chart.Refresh();
        Check(chart.Data.Select(point => point.x).SequenceEqual(new[] { 1f, 3f }), "扩容不删除已有记录");

        // 通过图表的公开入口验证环形窗口批量删除。
        VerifyPredicateRemoval(chart);

        // 改变网格分割数后完成 Canvas 布局，再检查实际显示的刻度。
        var axisType = typeof(BasicDividingLineRender);
        var axis = chart.GetComponentsInChildren<BasicDividingLineRender>().First(item => item.GetType() == axisType);
        SetField(axisType, axis, "hideDividingLabels", null);
        SetField(axisType, axis, "hideDividingLines", null);
        SetField(axisType, axis, "splitCount", 7);
        axis.Render();
        Canvas.ForceUpdateCanvases();
        int maxInstanceCount = axis.GetComponentsInChildren<BasicDivisionLine>(true).Length;
        var active = VisibleLines(axis);
        Check(active.Length == 7 && active.Distinct().Count() == 7, "七个坐标轴刻度独立显示");
        axis.Render();
        Canvas.ForceUpdateCanvases();
        Check(VisibleLines(axis).SequenceEqual(active), "相邻刷新保留坐标轴实例身份");
        SetField(axisType, axis, "splitCount", 1);
        axis.Render();
        Canvas.ForceUpdateCanvases();
        var single = VisibleLines(axis);
        Check(single.Length == 1 && !float.IsNaN(single[0].Value) && !float.IsInfinity(single[0].Value), "单个刻度具有有限数值");
        SetField(axisType, axis, "splitCount", 0);
        axis.Render();
        Canvas.ForceUpdateCanvases();
        Check(VisibleLines(axis).Length == 0, "零个刻度会隐藏旧刻度");
        SetField(axisType, axis, "splitCount", 7);
        axis.Render();
        Canvas.ForceUpdateCanvases();
        active = VisibleLines(axis);
        Check(active.Length == 7 && active.Distinct().Count() == 7 &&
            axis.GetComponentsInChildren<BasicDivisionLine>(true).Length == maxInstanceCount, "重新增大分割数复用池中的实例");
        if (active.Length >= 2)
        {
            // 数值相同的两条轴线可以同时使用不同的小数位。
            SetField(typeof(BasicDivisionLine), active[0], "format", 1);
            SetField(typeof(BasicDivisionLine), active[1], "format", 3);
            active[0].Value = 1.2346f;
            active[1].Value = 1.2346f;
            var firstText = active[0].GetComponentInChildren<TextMeshProUGUI>(true).text;
            var secondText = active[1].GetComponentInChildren<TextMeshProUGUI>(true).text;
            Check(firstText != secondText && firstText.EndsWith("2") && secondText.EndsWith("235"), "刻度格式随各自的预制体设置");
        }

        // 记录回归结果后退出。
        Debug.Log($"JCHART DATA DONE failed={_failed}");
        Application.Quit(_failed ? 1 : 0);
    }

    /// <summary>核对条件批删的顺序、索引和失败时的数据一致性。</summary>
    /// <param name="chart">验证工程中的折线图。</param>
    private void VerifyPredicateRemoval(Vector2LineChart chart)
    {
        // 插入超过容量的数据，使逻辑表头与物理数组起点错开。
        SetField(typeof(FixedBasicChart<Vector2>), chart, "maxSize", 7);
        chart.Clear();
        chart.AddPoints(Enumerable.Range(0, 10).Select(index => new Vector2(index, index)));
        chart.RemovePoints(point => point.x % 2 == 0);
        Check(chart.Data.Select(point => point.x).SequenceEqual(new[] { 3f, 5f, 7f, 9f }),
            "环形窗口批量删除后保留幸存项的顺序");

        // 用相同 X 写入新值并移除另一项，验证去重索引仍指向正确槽位。
        chart.AddPoint(new Vector2(7, 100));
        chart.RemovePoint(new Vector2(5, -100));
        Check(chart.Data.SequenceEqual(new[] { new Vector2(3, 3), new Vector2(7, 100), new Vector2(9, 9) }),
            "批量删除后相同 X 替换及按键删除仍使用正确槽位");

        // 条件在确认首项可删后抛出异常，图表应保留全部数据。
        bool conditionFailed = false;
        try
        {
            // 第二项才触发异常，以覆盖存在待删除项的情况。
            chart.RemovePoints(point => point.x == 3f ? true : throw new FormatException());
        }
        catch (FormatException)
        {
            // 公开入口保留调用方收到的原异常类型。
            conditionFailed = true;
        }

        // 条件尝试重入写操作时拦截，随后允许正常批量处理。
        bool writeRejected = false;
        try
        {
            // 按条件确认期间不能让回环窗口新增记录。
            chart.RemovePoints(point =>
            {
                // 当前写入将改动正在确认的位置索引。
                chart.AddPoint(new Vector2(11, 11));
                return true;
            });
        }
        catch (InvalidOperationException)
        {
            // 完成拦截后，下面继续核对窗口。
            writeRejected = true;
        }

        // 无匹配时维持原样，全部删除后可以继续正常写入。
        chart.RemovePoints(_ => false);
        Check(conditionFailed && writeRejected && chart.Data.Select(point => point.x).SequenceEqual(new[] { 3f, 7f, 9f }),
            "失败或未命中的条件批删保留原有数据");
        chart.RemovePoints(_ => true);
        chart.AddPoint(new Vector2(2, 4));
        Check(chart.Data.SequenceEqual(new[] { new Vector2(2, 4) }), "删除整个窗口后可以从空列表继续写入");

        // 恢复后续刻度回归使用的容量和数据。
        SetField(typeof(FixedBasicChart<Vector2>), chart, "maxSize", 500);
        chart.Clear();
        chart.AddPoints(new[] { new Vector2(1, 0), new Vector2(3, 0) });
    }

    /// <summary>构建简单参考列表并逐次比较随机操作的完整状态。</summary>
    /// <param name="capacity">被测滚动列表的固定容量。</param>
    /// <returns>全部随机操作都与参考列表一致时返回 true。</returns>
    private static bool CheckWindow(int capacity)
    {
        // 使用固定种子，任何失败都可以复现。
        var random = new System.Random(7777 + capacity);
        var actual = new FixedUniqueArray<int>(capacity);
        var expected = new List<int>();
        var buffer = new int[capacity + 2];

        // 将同一次随机操作应用到被测容器和参考列表。
        for (int trial = 0; trial < 20000; trial++)
        {
            // 值域同时覆盖重复和新值。
            int op = random.Next(100);
            int value = random.Next(capacity * 2 + 2);
            int index = expected.IndexOf(value);
            if (op < 51)
            {
                // 追加或重复更新，满容量时丢弃表头。
                actual.Add(value);
                if (index < 0)
                {
                    if (expected.Count == capacity) expected.RemoveAt(0);
                    expected.Add(value);
                }
            }
            else if (op < 57)
            {
                // 指定值删除应报告相同的结果。
                if (actual.Remove(value) != expected.Remove(value)) return false;
            }
            else if (op < 65)
            {
                // 检查中间和两端的指定索引删除。
                if (expected.Count > 0)
                {
                    int removeAt = random.Next(expected.Count);
                    actual.RemoveAt(removeAt);
                    expected.RemoveAt(removeAt);
                }
            }
            else if (op < 80)
            {
                // 满容量插入时，原索引应在移除表头后正确映射。
                int insertAt = random.Next(expected.Count + 1);
                actual.Insert(insertAt, value);
                if (index < 0)
                {
                    if (expected.Count == capacity)
                    {
                        expected.RemoveAt(0);
                        insertAt = Math.Max(0, insertAt - 1);
                    }
                    expected.Insert(insertAt, value);
                }
            }
            else if (op < 93)
            {
                // 仅在新键出现时替换指定索引的元素。
                if (expected.Count > 0)
                {
                    int replaceAt = random.Next(expected.Count);
                    actual[replaceAt] = value;
                    if (index < 0) expected[replaceAt] = value;
                }
            }
            else if (op == 99)
            {
                // 经常穿插清空和下一轮滚动。
                actual.Clear();
                expected.Clear();
            }

            // 每一步检查环形索引、枚举和指定偏移复制。
            actual.CopyTo(buffer, 1);
            if (actual.Count != expected.Count || actual.IndexOf(value) != expected.IndexOf(value) ||
                actual.Contains(value) != expected.Contains(value) || !actual.SequenceEqual(expected) ||
                !buffer.Skip(1).Take(expected.Count).SequenceEqual(expected))
                return false;
        }

        // 所有操作均与参考列表一致。
        return true;
    }

    /// <summary>获得实际在场景中显示的分割线实例。</summary>
    /// <param name="axis">需要检查的坐标轴组件。</param>
    /// <returns>至少显示轴线或标签其中一项的分割线。</returns>
    private static BasicDivisionLine[] VisibleLines(BasicDividingLineRender axis)
    {
        // 轴线和标签都隐藏的实例属于对象池。
        return axis.GetComponentsInChildren<BasicDivisionLine>(true).Where(line => line.ShowLabel || line.ShowLine).ToArray();
    }

    /// <summary>通过测试专用入口修改现有序列化配置。</summary>
    /// <param name="type">声明字段的组件类型。</param>
    /// <param name="target">需要修改的组件实例。</param>
    /// <param name="name">序列化字段的名称。</param>
    /// <param name="value">需要赋给字段的值。</param>
    private static void SetField(Type type, object target, string name, object value)
    {
        // 保持生产程序集的私有字段接口。
        type.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
    }

    /// <summary>记录独立回归结果。</summary>
    /// <param name="passed">本项检查是否通过。</param>
    /// <param name="description">写入 Player 日志的检查说明。</param>
    private void Check(bool passed, string description)
    {
        // 保留失败上下文并继续其他独立检查。
        _failed |= !passed;
        if (passed) Debug.Log($"JCHART DATA PASS {description}");
        else Debug.LogError($"JCHART DATA FAIL {description}");
    }
}

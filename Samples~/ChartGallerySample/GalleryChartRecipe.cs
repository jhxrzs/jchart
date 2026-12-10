using System.Collections.Generic;
using JH;
using UnityEngine;

/// <summary>保存画廊一个页面的起始轴、系列与业务记录。</summary>
public sealed class GalleryChartRecipe
{
    /// <summary>按照布局顺序保存页面的轴设置。</summary>
    private readonly List<ChartAxisDefinition> _axes = new List<ChartAxisDefinition>();

    /// <summary>按照绘制顺序保存页面的系列设置。</summary>
    private readonly List<ChartSeriesDefinition> _series = new List<ChartSeriesDefinition>();

    /// <summary>供编辑器建立这一页源对象的坐标轴。</summary>
    public IReadOnlyList<ChartAxisDefinition> Axes => _axes;

    /// <summary>供编辑器建立这一页源对象的各个系列。</summary>
    public IReadOnlyList<ChartSeriesDefinition> Series => _series;

    /// <summary>记录画廊页面使用的一根轴。</summary>
    /// <param name="axis">已经设置位置、范围和类目的轴。</param>
    /// <param name="numberFormat">标签的可选数字格式。</param>
    public void AddAxis(ChartAxis axis, string numberFormat = null)
    {
        // 将同一条业务轴的身份、方向与格式存入可序列化结构。
        var categories = new ChartCategoryDefinition[axis.Categories.Count];
        for (int index = 0; index < categories.Length; index++)
        {
            // 保留原来的显示顺序及对应的业务锚点。
            var category = axis.Categories[index];
            categories[index] = new ChartCategoryDefinition(category.Id, category.Label);
        }
        _axes.Add(new ChartAxisDefinition(axis.Id, axis.Side, axis.FixedRange, axis.TickCount, categories, numberFormat));
    }

    /// <summary>将一个具体系列加入当前页。</summary>
    /// <typeparam name="T">画廊使用的实际图种配置。</typeparam>
    /// <param name="series">即将写入数据的系列配置。</param>
    /// <param name="id">页内用于查找这个系列的标识。</param>
    /// <param name="label">系列对用户显示的名称。</param>
    /// <returns>允许继续写入初始记录的同一个配置。</returns>
    public T AddSeries<T>(T series, string id, string label) where T : ChartSeriesDefinition
    {
        // 序列化入口与创建可编辑对象共用相同的系列身份。
        series.SetIdentity(id, label);
        _series.Add(series);
        return series;
    }

    /// <summary>为通过代码创建的画廊实例生成临时定义。</summary>
    /// <returns>可以马上应用到运行时图表的配置。</returns>
    public ChartDefinition CreateDefinition()
    {
        // 与编译持久化源对象时使用相同的运行时格式。
        var definition = ScriptableObject.CreateInstance<ChartDefinition>();
        definition.SetContents(_axes.ToArray(), _series.ToArray());
        return definition;
    }
}

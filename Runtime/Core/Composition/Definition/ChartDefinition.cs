using System;
using System.Collections.Generic;
using UnityEngine;

namespace JH
{
    /// <summary>供一张图表读取的坐标轴、系列起始数据及图元外观。</summary>
    public sealed class ChartDefinition : ScriptableObject
    {
        /// <summary>按图表读入顺序排列的坐标轴设置。</summary>
        [SerializeField] private ChartAxisDefinition[] axes = Array.Empty<ChartAxisDefinition>();

        /// <summary>按图表绘制顺序排列的具体系列设置。</summary>
        [SerializeReference] private ChartSeriesDefinition[] series = Array.Empty<ChartSeriesDefinition>();

        /// <summary>各业务记录指定的图元外观。</summary>
        [SerializeField] private ChartElementStyle[] styles = Array.Empty<ChartElementStyle>();

        /// <summary>保存在源资产中且已成功编译的内容摘要。</summary>
        [SerializeField, HideInInspector] private string sourceHash;

        /// <summary>保存在源资产中且已成功编译的内容摘要。</summary>
        public string SourceHash => sourceHash;

        /// <summary>定义描述的坐标轴数量。</summary>
        public int AxisCount => axes.Length;

        /// <summary>定义描述的系列数量。</summary>
        public int SeriesCount => series.Length;

        /// <summary>写入本次生成的图表设置。</summary>
        /// <param name="axes">需要注册到图表的坐标轴。</param>
        /// <param name="series">需要安装到图表的具体系列。</param>
        /// <param name="styles">各图元使用的覆盖外观。</param>
        /// <param name="sourceHash">用于核对自动编译版本的源内容摘要。</param>
        public void SetContents(ChartAxisDefinition[] axes, ChartSeriesDefinition[] series,
            ChartElementStyle[] styles = null, string sourceHash = null)
        {
            // 输入来自同一轮编译并以整体发布。
            this.axes = axes ?? Array.Empty<ChartAxisDefinition>();
            this.series = series ?? Array.Empty<ChartSeriesDefinition>();
            this.styles = styles ?? Array.Empty<ChartElementStyle>();
            this.sourceHash = sourceHash;
        }

        /// <summary>用另一份已校验配置替换当前定义的序列化数据。</summary>
        /// <param name="source">编译器刚生成的独立配置。</param>
        public void CopyContentsFrom(ChartDefinition source)
        {
            // 使用托管字段复制配置，旧版 Unity 同样能保存具体系列的管理引用。
            SetContents(source.axes, source.series, source.styles, source.sourceHash);
        }

        /// <summary>检查定义能否生成有效的坐标轴及系列。</summary>
        public void Validate()
        {
            // 使用和实际安装完全相同的类型构建过程。
            CreateContents(new Dictionary<string, ChartAxis>(StringComparer.Ordinal), out _, out _);
        }

        /// <summary>创建一张图表可直接安装的轴及系列。</summary>
        /// <param name="availableAxes">该图表已存在且可继续绑定的轴。</param>
        /// <param name="createdAxes">本次定义创建的坐标轴。</param>
        /// <param name="createdSeries">本次定义创建的系列。</param>
        internal void CreateContents(Dictionary<string, ChartAxis> availableAxes, out List<ChartAxis> createdAxes,
            out List<ChartSeries> createdSeries)
        {
            // 先构建轴，建立每个系列都能查询的轴集合。
            createdAxes = new List<ChartAxis>(axes.Length);
            foreach (var definition in axes)
            {
                // 在任何绘图区修改前校验轴身份。
                if (definition == null) throw new InvalidOperationException("缺少坐标轴设置。");
                var axis = definition.CreateAxis();
                if (availableAxes.ContainsKey(axis.Id)) throw new InvalidOperationException($"坐标轴 {axis.Id} 重复。");
                availableAxes.Add(axis.Id, axis);
                createdAxes.Add(axis);
            }

            // 具体图种创建自己的数据存储，图表实例之间只共享配置引用。
            createdSeries = new List<ChartSeries>(series.Length);
            var context = new ChartSeriesBuildContext(availableAxes);
            var byId = new Dictionary<string, ChartSeries>(StringComparer.Ordinal);
            foreach (var definition in series)
            {
                // 校验系列标识之后可安全绑定元素外观。
                if (definition == null) throw new InvalidOperationException("缺少系列设置。");
                if (string.IsNullOrWhiteSpace(definition.Id) || byId.ContainsKey(definition.Id))
                    throw new InvalidOperationException($"系列标识 {definition.Id} 为空或重复。");
                var item = definition.Create(context);
                byId.Add(item.Id, item);
                createdSeries.Add(item);
            }

            // 将外观写入所属系列，绘制时按业务身份取得对应设置。
            foreach (var style in styles)
            {
                // 坐标轴外观跟随自己的轴，同名系列使用各自的图元空间。
                if (style.Key.IsAxisElement)
                {
                    // 只有这份定义创建的轴由它负责安装外观。
                    var axis = createdAxes.Find(candidate => candidate.Id == style.Key.SeriesId);
                    if (axis == null) throw new InvalidOperationException($"图元引用了不存在的坐标轴 {style.Key.SeriesId}。");
                    axis.AddElementAppearance(style);
                    continue;
                }

                // 发现遗留的系列引用时指出具体的身份。
                if (string.IsNullOrEmpty(style.Key.SeriesId) || !byId.TryGetValue(style.Key.SeriesId, out var owner))
                    throw new InvalidOperationException($"图元引用了不存在的系列 {style.Key.SeriesId}。");
                owner.AddElementAppearance(style);
            }
        }
    }
}

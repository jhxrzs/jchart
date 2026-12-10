using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace JH
{
    /// <summary>把场景或预制体里保存的编辑对象转换为图表可读取的定义。</summary>
    public static class ChartDefinitionCompiler
    {
        /// <summary>参与内容校验的配置格式版本。</summary>
        private const string FormatVersion = "1";

        /// <summary>读取一个编辑层级，并为预览或持久化建立经过验证的定义。</summary>
        /// <param name="source">用户保存在场景或预制体中的搭图对象。</param>
        /// <returns>供图表立即读取的内存配置，由调用方负责释放。</returns>
        public static ChartDefinition Compile(ChartAuthoring source)
        {
            // 对同一棵编辑树只读取直属这张图的轴和系列。
            if (!source || !source.Chart || source.Chart.transform.IsChildOf(source.transform))
                throw new InvalidOperationException("请将预览图表指定到编辑子树之外。");
            var axes = new List<ChartAxisDefinition>();
            foreach (var axis in source.GetComponentsInChildren<ChartAxisAuthoring>(true))
                if (BelongsTo(axis, source)) axes.Add(axis.Configuration);

            // 只保存有效的覆盖，允许未主动设置外观的图元保留在 Hierarchy 中。
            var series = new List<ChartSeriesDefinition>();
            var styles = new List<ChartElementStyle>();
            var keys = new HashSet<ChartElementKey>();
            foreach (var entry in source.GetComponentsInChildren<ChartSeriesAuthoring>(true))
            {
                // 预制体中嵌套的另一张图会由它自己的编辑树处理。
                if (!BelongsTo(entry, source)) continue;
                if (entry.Configuration == null)
                    throw new InvalidOperationException($"{entry.name} 缺少系列类型。");
                series.Add(entry.Configuration);

                // 避免把嵌套的另一条系列的外观计入当前系列。
                foreach (var element in entry.GetComponentsInChildren<ChartElementAuthoring>(true))
                {
                    // 作者对象可以重命名和移动，实际绑定仍以系列和记录身份为准。
                    if (element.GetComponentInParent<ChartSeriesAuthoring>() != entry || !BelongsTo(element, source)) continue;
                    var key = element.Key;
                    if (key.SeriesId != entry.Configuration.Id || key.Ordinal < 0 || !keys.Add(key))
                        throw new InvalidOperationException($"{element.name} 的图元身份无效或重复。");

                    // 持久化配置可以引用工程材质资产，确保 Player 能加载同一张材质。
                    var appearance = element.Appearance;
                    if (appearance.Material && !EditorUtility.IsPersistent(appearance.Material))
                        throw new InvalidOperationException($"{element.name} 请使用已保存到项目中的材质。");
                    if (appearance.Shape.HasValue)
                    {
                        // 由实际图种决定形状列表，避免把其他图种的枚举值写入图元。
                        var type = GetShapeType(entry.Configuration, key.Role);
                        if (type == null || !Enum.IsDefined(type, appearance.Shape.Value))
                            throw new InvalidOperationException($"{element.name} 的形状与该图元类型不匹配。");
                    }
                    if (appearance.HasOverride) styles.Add(new ChartElementStyle(key, appearance));
                }
            }

            // 哈希基于定义中的实际输入，名称改变但定义相同的图元无需再写资产。
            var definition = ScriptableObject.CreateInstance<ChartDefinition>();
            try
            {
                // 先校验实际运行时入口，再生成可用的版本摘要。
                definition.SetContents(axes.ToArray(), series.ToArray(), styles.ToArray());
                definition.Validate();
                string fingerprint = ComputeHash(FormatVersion + EditorJsonUtility.ToJson(definition));
                definition.SetContents(axes.ToArray(), series.ToArray(), styles.ToArray(), fingerprint);
                return definition;
            }
            catch
            {
                // 预览保留先前结果，失败的内存对象立即释放。
                UnityEngine.Object.DestroyImmediate(definition);
                throw;
            }
        }

        /// <summary>查询某类图元允许设置的形状。</summary>
        /// <param name="series">图元所属的系列配置。</param>
        /// <param name="role">此图元承担的绘制用途。</param>
        /// <returns>当前图元可以使用的形状枚举。</returns>
        internal static Type GetShapeType(ChartSeriesDefinition series, ChartElementRole role)
        {
            // 只列出确实能用新轮廓绘制并拾取的图元。
            if (role == ChartElementRole.Symbol && series is PictorialBarSeriesDefinition) return typeof(PictorialSymbol);
            if (role == ChartElementRole.Point && series is ScatterSeriesDefinition) return typeof(ScatterMarker);
            return null;
        }

        /// <summary>检查某个轴、系列或图元是否位于指定编辑树内。</summary>
        /// <param name="component">需要核对归属的搭图组件。</param>
        /// <param name="source">正在编译的编辑树。</param>
        /// <returns>最近的编辑树与本次编译对象一致时返回 true。</returns>
        private static bool BelongsTo(Component component, ChartAuthoring source)
        {
            // 通过父节点区分由其他预制体嵌套进来的图表。
            return component.GetComponentInParent<ChartAuthoring>(true) == source;
        }

        /// <summary>根据 Unity 的资产序列化内容计算编译来源摘要。</summary>
        /// <param name="content">配置格式版本和本次生成的配置。</param>
        /// <returns>可在重新打开项目后重算的摘要。</returns>
        private static string ComputeHash(string content)
        {
            // 让版本摘要独立于 .NET 每次运行分配的字符串散列。
            using (var hash = SHA256.Create())
                return Convert.ToBase64String(hash.ComputeHash(Encoding.UTF8.GetBytes(content)));
        }
    }
}

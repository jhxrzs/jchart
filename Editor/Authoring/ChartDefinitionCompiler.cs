using System;
using System.Collections.Generic;
using System.Globalization;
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
        private const string FormatVersion = "3";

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


            // 读取这棵编辑树真正拥有的系列，并为持久化覆盖准备独立集合。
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
            }

            // 源图元保存实际 Image 或自定义 Graphic 的外观，未覆盖的结果沿用图种默认值。
            foreach (var element in source.GetComponentsInChildren<ChartElementAuthoring>(true))
            {
                // 嵌套预制体的其他图表由各自的编译过程处理。
                if (!BelongsTo(element, source)) continue;
                var key = element.Key;
                var owner = ChartAuthoringHierarchy.FindAncestor<ChartSeriesAuthoring>(element)?.Configuration;
                var axis = ChartAuthoringHierarchy.FindAncestor<ChartAxisAuthoring>(element)?.Configuration;
                if (key.SeriesId != (key.IsAxisElement ? axis?.Id : owner?.Id) ||
                    string.IsNullOrEmpty(key.SeriesId) || key.Ordinal < 0 || key.Part < 0 || !keys.Add(key))
                    throw new InvalidOperationException($"{element.name} 的图元身份无效或重复。");

                // 材质来自实际绘制组件，Player 可以直接引用 Unity 工程里的原始材质。
                var appearance = ChartAuthoringGraphics.ReadAppearance(element);
                if (appearance.Material && !EditorUtility.IsPersistent(appearance.Material))
                    throw new InvalidOperationException($"{element.name} 请使用已保存到项目中的材质。");
                if (appearance.LabelFont && !EditorUtility.IsPersistent(appearance.LabelFont))
                    throw new InvalidOperationException($"{element.name} 请使用已保存到项目中的字体。");
                if (appearance.Shape.HasValue)
                {
                    // 可变形状的取值由对应图种决定。
                    var type = owner?.GetElementShapeType(key.Role);
                    if (type == null || !Enum.IsDefined(type, appearance.Shape.Value))
                        throw new InvalidOperationException($"{element.name} 的形状与该图元类型不匹配。");
                }
                if (appearance.HasOverride) styles.Add(new ChartElementStyle(key, appearance));
            }

            // 哈希基于定义中的实际输入，名称改变但定义相同的图元无需再写资产。
            var definition = ScriptableObject.CreateInstance<ChartDefinition>();
            try
            {
                // 先校验实际运行时入口，再生成可用的版本摘要。
                var savedAxes = axes.ConvertAll(axis => axis == null ? null :
                    JsonUtility.FromJson<ChartAxisDefinition>(JsonUtility.ToJson(axis))).ToArray();
                var savedSeries = series.ConvertAll(item =>
                    (ChartSeriesDefinition)JsonUtility.FromJson(JsonUtility.ToJson(item), item.GetType())).ToArray();
                // 图元仅按业务身份查找，其在 Hierarchy 中的排列不影响发布内容。
                styles.Sort(CompareStyles);
                var savedStyles = styles.ToArray();
                definition.SetContents(savedAxes, savedSeries, savedStyles);
                definition.Validate();

                // 摘要包含真实输入和资产引用，跳过 Unity 在序列化时维护的临时编号。
                string fingerprint = ComputeHash(savedAxes, savedSeries, savedStyles);
                definition.SetContents(savedAxes, savedSeries, savedStyles, fingerprint);
                return definition;
            }
            catch
            {
                // 预览保留先前结果，失败的内存对象立即释放。
                UnityEngine.Object.DestroyImmediate(definition);
                throw;
            }
        }

        /// <summary>检查某个轴、系列或图元是否位于指定编辑树内。</summary>
        /// <param name="component">需要核对归属的搭图组件。</param>
        /// <param name="source">正在编译的编辑树。</param>
        /// <returns>最近的编辑树与本次编译对象一致时返回 true。</returns>
        private static bool BelongsTo(Component component, ChartAuthoring source)
        {
            // 通过父节点区分由其他预制体嵌套进来的图表。
            return ChartAuthoringHierarchy.FindAncestor<ChartAuthoring>(component) == source;
        }

        /// <summary>按图元完整身份排列外观配置，得到可重复的序列化顺序。</summary>
        /// <param name="first">第一个图元的外观覆盖。</param>
        /// <param name="second">第二个图元的外观覆盖。</param>
        /// <returns>第一个图元相对第二个图元的顺序。</returns>
        private static int CompareStyles(ChartElementStyle first, ChartElementStyle second)
        {
            // 依次比较系列、两端记录和绘图用途，同用途最后比较重复序号。
            var left = first.Key;
            var right = second.Key;
            int order = string.CompareOrdinal(left.SeriesId, right.SeriesId);
            if (order == 0) order = left.RecordId.CompareTo(right.RecordId);
            if (order == 0) order = left.OtherRecordId.CompareTo(right.OtherRecordId);
            if (order == 0) order = ((int)left.Role).CompareTo((int)right.Role);
            if (order == 0) order = left.Ordinal.CompareTo(right.Ordinal);
            return order == 0 ? left.Part.CompareTo(right.Part) : order;
        }

        /// <summary>根据轴、类型化数据和工程内的材质身份计算来源摘要。</summary>
        /// <param name="axes">图表定义保存的坐标轴。</param>
        /// <param name="series">图表定义保存的系列类型与数据。</param>
        /// <param name="styles">具体数据图元配置的外观。</param>
        /// <returns>可在重新打开项目后重算的摘要。</returns>
        private static string ComputeHash(IEnumerable<ChartAxisDefinition> axes,
            IEnumerable<ChartSeriesDefinition> series, IEnumerable<ChartElementStyle> styles)
        {
            // 实例编号只在一个编辑器会话有效，具体配置字段和资产 GUID 才能用于持久校验。
            var text = new StringBuilder(FormatVersion);
            foreach (var axis in axes) AppendField(text, JsonUtility.ToJson(axis));
            text.Append('|');
            foreach (var definition in series)
            {
                // 根对象以其实际类型序列化，避免写入 SerializeReference 临时引用编号。
                AppendField(text, definition.GetType().FullName);
                AppendField(text, JsonUtility.ToJson(definition));
            }

            // 项目材质通过稳定资源标识写入摘要，Unity 实例 ID 不参与计算。
            text.Append('|');
            foreach (var style in styles)
            {
                // 图元身份及已启用的外观共同组成设置。
                AppendField(text, JsonUtility.ToJson(style.Key));
                AppendField(text, JsonUtility.ToJson(style.Appearance.WithoutAssetReferences()));
                AppendAsset(text, style.Appearance.Material);
                AppendAsset(text, style.Appearance.ColumnSprite);
                AppendAsset(text, style.Appearance.LabelFont);
            }

            // 让摘要独立于 .NET 每次运行分配的字符串散列。
            using (var hash = SHA256.Create())
                return Convert.ToBase64String(hash.ComputeHash(Encoding.UTF8.GetBytes(text.ToString())));
        }

        /// <summary>把 Unity 资产的持久化身份写入外观摘要。</summary>
        /// <param name="target">包含本次图表配置的摘要文本。</param>
        /// <param name="asset">实际绘制组件引用的工程资源。</param>
        private static void AppendAsset(StringBuilder target, UnityEngine.Object asset)
        {
            // 同一素材中的子资源使用自己的本地文件序号区分。
            if (asset && AssetDatabase.TryGetGUIDAndLocalFileIdentifier(asset, out string guid, out long sub))
                AppendField(target, guid + "/" + sub.ToString(CultureInfo.InvariantCulture));
            else AppendField(target, string.Empty);
        }

        /// <summary>将一个带有明确边界的字段加入待计算内容。</summary>
        /// <param name="target">累计本轮输入的摘要文本。</param>
        /// <param name="field">独立配置值或资源身份。</param>
        private static void AppendField(StringBuilder target, string field)
        {
            // 字段长度保证内容即使包含分隔符也可以区分。
            target.Append(field.Length.ToString(CultureInfo.InvariantCulture)).Append(':').Append(field);
        }
    }
}

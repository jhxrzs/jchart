using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace JH
{
    /// <summary>编辑具体系列的有类型数据及样式。</summary>
    [CustomEditor(typeof(ChartSeriesAuthoring))]
    internal sealed class ChartSeriesAuthoringInspector : Editor
    {
        /// <summary>显示当前图种的设置，并为新增的记录分配独立身份。</summary>
        public override void OnInspectorGUI()
        {
            // 保留 Unity 对预制体属性覆盖、数组编辑和撤销的原生处理。
            var sourceSeries = (ChartSeriesAuthoring)target;
            string previousId = sourceSeries.Configuration?.Id;
            serializedObject.Update();
            var configuration = serializedObject.FindProperty("configuration");
            var previousSizes = ReadRecordCounts(configuration);
            EditorGUI.BeginChangeCheck();
            EditorGUILayout.PropertyField(configuration, new GUIContent("系列与数据"), true);
            if (!EditorGUI.EndChangeCheck()) return;

            // 集合增大时 Unity 会复制末尾项，给新增数据分配不同的编号。
            var elements = sourceSeries.GetComponentsInChildren<ChartElementAuthoring>(true);
            IdentifyAddedRecords(configuration, previousSizes, elements);
            serializedObject.ApplyModifiedProperties();
            UpdateElementSeriesIds(previousId, sourceSeries, elements);
            var source = ChartAuthoringHierarchy.FindAncestor<ChartAuthoring>(sourceSeries);
            if (source) source.NotifyChanged();
        }

        /// <summary>记录编辑前各输入集合的长度，以识别新增加的数据。</summary>
        /// <param name="configuration">当前具体图种的序列化设置。</param>
        /// <returns>序列化路径对应的记录数量。</returns>
        private static Dictionary<string, int> ReadRecordCounts(SerializedProperty configuration)
        {
            // 读取包括节点和连线在内的类型专用数组。
            var counts = new Dictionary<string, int>();
            WalkArrays(configuration, array => counts.Add(array.propertyPath, array.arraySize));
            return counts;
        }

        /// <summary>给新增加的记录设置同一数组内未使用的稳定编号。</summary>
        /// <param name="configuration">本轮编辑的系列配置。</param>
        /// <param name="previousSizes">编辑前对应数组的记录数量。</param>
        /// <param name="elements">编辑树中仍保留身份的图元。</param>
        private static void IdentifyAddedRecords(SerializedProperty configuration,
            Dictionary<string, int> previousSizes, ChartElementAuthoring[] elements)
        {
            // 只修改使用数值 id 的记录，轴标签等数组保留用户填写的值。
            WalkArrays(configuration, array =>
            {
                // 缩小或重排集合时既有记录保留原身份。
                if (!previousSizes.TryGetValue(array.propertyPath, out int previous) || previous >= array.arraySize)
                    return;
                var used = new HashSet<long>();
                long next = 1;
                foreach (var element in elements)
                {
                    // 未显示或暂时移除的记录仍然可能拥有手工外观。
                    used.Add(element.Key.RecordId);
                    if (element.Key.OtherRecordId != 0) used.Add(element.Key.OtherRecordId);
                }

                // 在同一输入集合内避免重用旧记录或图元的编号。
                for (int index = 0; index < array.arraySize; index++)
                {
                    // 新数据先使用原有记录之外的编号。
                    var id = array.GetArrayElementAtIndex(index).FindPropertyRelative("id");
                    if (id == null || id.propertyType != SerializedPropertyType.Integer) return;
                    if (index < previous)
                    {
                        // 已经使用的标识不会在这次追加中重复。
                        used.Add(id.longValue);
                        continue;
                    }

                    // 第一条手工记录以及复制新增的行使用独立标识。
                    while (!used.Add(next)) next++;
                    id.longValue = next++;
                }
            });
        }

        /// <summary>系列业务 ID 改变时把已有图元绑定到同一个新 ID。</summary>
        /// <param name="previousId">系列原先使用的标识。</param>
        /// <param name="series">已经应用 Inspector 修改的系列。</param>
        /// <param name="elements">需要检查归属的既有图元。</param>
        private static void UpdateElementSeriesIds(string previousId, ChartSeriesAuthoring series,
            ChartElementAuthoring[] elements)
        {
            // 有效的新身份沿用当前系列已建立的各个图元。
            string nextId = series.Configuration?.Id;
            if (string.IsNullOrWhiteSpace(nextId) || nextId == previousId) return;
            foreach (var element in elements)
            {
                // 保留其它系列树中的对象，避免编辑嵌套图表时串改。
                var key = element.Key;
                if (key.SeriesId != previousId || ChartAuthoringHierarchy.FindAncestor<ChartSeriesAuthoring>(element) != series)
                    continue;
                Undo.RecordObject(element, "更新图元所属系列");
                element.Configure(new ChartElementKey(nextId, key.RecordId, key.Role, key.Ordinal, key.OtherRecordId),
                    element.Appearance);
                PrefabUtility.RecordPrefabInstancePropertyModifications(element);
            }
        }

        /// <summary>访问具体系列设置中的数据数组。</summary>
        /// <param name="configuration">序列化设置的根属性。</param>
        /// <param name="visit">需要执行的数组读取或新增操作。</param>
        private static void WalkArrays(SerializedProperty configuration, System.Action<SerializedProperty> visit)
        {
            // 数组之间是独立输入集合，记录内部字段交给 Unity 原生 Inspector 展开。
            var property = configuration.Copy();
            var end = property.GetEndProperty();
            bool enterChildren = true;
            while (property.Next(enterChildren) && !SerializedProperty.EqualContents(property, end))
            {
                // 跳过字符串和已经处理过的数组元素。
                bool array = property.isArray && property.propertyType != SerializedPropertyType.String;
                enterChildren = !array;
                if (array) visit(property);
            }
        }
    }
}

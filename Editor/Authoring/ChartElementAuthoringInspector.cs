using UnityEditor;
using UnityEngine;

namespace JH
{
    /// <summary>在图元自己的 Inspector 中编辑它的覆盖外观。</summary>
    [CustomEditor(typeof(ChartElementAuthoring))]
    internal sealed class ChartElementAuthoringInspector : Editor
    {
        /// <summary>显示图元身份和当前图种可以设置的外观。</summary>
        public override void OnInspectorGUI()
        {
            // 编辑时显示业务身份，用户可以直接找到它所属的数据记录。
            var element = (ChartElementAuthoring)target;
            var key = element.Key;
            EditorGUILayout.LabelField("图元记录", $"{key.SeriesId} / {key.RecordId} / {ChartAuthoringHierarchy.RoleName(key.Role)}");
            serializedObject.Update();

            // 材质使用真实项目资产，拖入时应用到选中的图元。
            var appearance = serializedObject.FindProperty("appearance");
            var color = appearance.FindPropertyRelative("overrideColor");
            EditorGUILayout.PropertyField(appearance.FindPropertyRelative("material"), new GUIContent("材质"));
            EditorGUILayout.PropertyField(color, new GUIContent("使用独立颜色"));
            if (color.boolValue)
                EditorGUILayout.PropertyField(appearance.FindPropertyRelative("color"), new GUIContent("颜色"));

            // 从实际系列读取支持的形状类型。
            var series = ChartAuthoringHierarchy.FindAncestor<ChartSeriesAuthoring>(element);
            var shapeType = ChartDefinitionCompiler.GetShapeType(series ? series.Configuration : null, key.Role);
            if (shapeType != null)
            {
                // 关闭覆盖时继续读取所属系列或类目的默认形状。
                var useShape = appearance.FindPropertyRelative("overrideShape");
                EditorGUILayout.PropertyField(useShape, new GUIContent("使用独立形状"));
                var shape = appearance.FindPropertyRelative("shape");
                if (useShape.boolValue)
                {
                    // Inspector 直接使用图种的形状名称。
                    var current = (System.Enum)System.Enum.ToObject(shapeType, shape.intValue);
                    shape.intValue = System.Convert.ToInt32(EditorGUILayout.EnumPopup("形状", current));
                }
            }

            // 保存并安排完整预览，重做同样会经过这条路径。
            if (!serializedObject.ApplyModifiedProperties()) return;
            var source = ChartAuthoringHierarchy.FindAncestor<ChartAuthoring>(element);
            if (source) source.NotifyChanged();
        }

        /// <summary>在 Scene 视图中标出选中的图元范围。</summary>
        /// <param name="element">当前选中的编辑对象。</param>
        /// <param name="gizmoType">Unity 提供的显示状态。</param>
        [DrawGizmo(GizmoType.Selected | GizmoType.Active)]
        private static void DrawSelection(ChartElementAuthoring element, GizmoType gizmoType)
        {
            // 从已经投影的几何换算矩形位置，避免在 Inspector 中重复布局。
            if (!ChartAuthoringPreview.TryGetBounds(element, out var chart, out var bounds)) return;
            var transform = (RectTransform)chart.transform;
            var offset = transform.rect.min;
            using (new Handles.DrawingScope(new Color(1f, 0.78f, 0.27f), transform.localToWorldMatrix))
            {
                // 以四个边角绘制选中轮廓。
                Handles.DrawWireCube(bounds.center + offset, bounds.size);
            }
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace JH
{
    /// <summary>在图表的编辑节点上提供无代码的搭图入口。</summary>
    [CustomEditor(typeof(ChartAuthoring))]
    internal sealed class ChartAuthoringInspector : Editor
    {
        /// <summary>保存可以在 Inspector 中创建的系列配置类型。</summary>
        private static readonly Type[] SeriesTypes = TypeCache.GetTypesDerivedFrom<ChartSeriesDefinition>()
            .Where(type => !type.IsAbstract && type.GetConstructor(Type.EmptyTypes) != null)
            .OrderBy(type => type.Name, StringComparer.Ordinal).ToArray();

        /// <summary>在现有 Canvas 下新建可编辑的图表。</summary>
        /// <param name="command">Unity 菜单收到的父对象上下文。</param>
        [MenuItem("GameObject/JH Chart/可编辑图表", false, 10)]
        private static void CreateChart(MenuCommand command)
        {
            // 选中 Canvas 内的对象时，把绘图区放入该 UI 容器。
            var parent = command.context as GameObject;
            if (!parent || !parent.GetComponentInParent<Canvas>())
            {
                // 空场景中直接提供普通的屏幕覆盖 Canvas。
                parent = new GameObject("图表 Canvas", typeof(RectTransform), typeof(Canvas));
                parent.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
                Undo.RegisterCreatedObjectUndo(parent, "创建图表 Canvas");
            }

            // 让新的绘图区占满 Unity 分配给它的 UI 空间。
            var gameObject = new GameObject("图表", typeof(RectTransform), typeof(PlotChart));
            var rectangle = (RectTransform)gameObject.transform;
            rectangle.SetParent(parent.transform, false);
            rectangle.anchorMin = Vector2.zero;
            rectangle.anchorMax = Vector2.one;
            rectangle.offsetMin = rectangle.offsetMax = Vector2.zero;
            Undo.RegisterCreatedObjectUndo(gameObject, "创建图表");

            // 先提供轴入口，具体系列和数据由 Inspector 选择。
            var editing = ChartAuthoringHierarchy.Create(gameObject.GetComponent<PlotChart>());
            ChartAuthoringHierarchy.AddAxis(editing, new ChartAxisDefinition("x", ChartAxisSide.Bottom));
            ChartAuthoringHierarchy.AddAxis(editing, new ChartAxisDefinition("y", ChartAxisSide.Left));
            Selection.activeGameObject = editing.gameObject;
            ChartAuthoringPreview.QueueAll();
        }

        /// <summary>显示图表绑定、预览状态和搭图动作。</summary>
        public override void OnInspectorGUI()
        {
            // 读取基于 Unity 自己的序列化与撤销机制保存的设置。
            var source = (ChartAuthoring)target;
            if (DrawDefaultInspector()) source.NotifyChanged();
            string error = ChartAuthoringPreview.GetError(source);
            if (!string.IsNullOrEmpty(error)) EditorGUILayout.HelpBox(error, MessageType.Error);

            // 轴与系列是独立对象，添加后可以在 Hierarchy 中分别调整。
            if (GUILayout.Button("新增坐标轴"))
            {
                // 允许用 Inspector 继续设置轴位置及实际标识。
                string id = "axis-" + Guid.NewGuid().ToString("N").Substring(0, 6);
                var axis = ChartAuthoringHierarchy.AddAxis(source, new ChartAxisDefinition(id, ChartAxisSide.Left));
                Selection.activeGameObject = axis.gameObject;
            }

            // 列出图种，由所选类型决定接下来编辑的字段。
            if (GUILayout.Button("新增系列")) ShowSeriesMenu(source);
            if (GUILayout.Button("重新同步图元") && source.Preview) ChartAuthoringPreview.Refresh(source);
        }

        /// <summary>显示项目中可被 Inspector 实例化的图种。</summary>
        /// <param name="source">即将接收系列的编辑树。</param>
        private static void ShowSeriesMenu(ChartAuthoring source)
        {
            // 用可序列化的系列类作为菜单入口，扩展类型可以直接加入。
            var menu = new GenericMenu();
            foreach (var type in SeriesTypes)
            {
                // 类型名保留在菜单里，方便在代码中查到对应实现。
                string label = ObjectNames.NicifyVariableName(type.Name.Replace("SeriesDefinition", ""));
                menu.AddItem(new GUIContent(label), false, () => AddSeries(source, type, label));
            }
            menu.ShowAsContext();
        }

        /// <summary>创建所选图种及其序列化 Inspector 对象。</summary>
        /// <param name="source">即将接收系列的编辑树。</param>
        /// <param name="type">选择的系列配置类型。</param>
        /// <param name="label">新系列上的初始显示名称。</param>
        private static void AddSeries(ChartAuthoring source, Type type, string label)
        {
            // 每个系列从自己独立的记录集合开始。
            var definition = (ChartSeriesDefinition)Activator.CreateInstance(type);
            definition.SetIdentity("series-" + Guid.NewGuid().ToString("N").Substring(0, 8), label);
            var series = ChartAuthoringHierarchy.AddSeries(source, definition);
            Selection.activeGameObject = series.gameObject;
        }
    }
}

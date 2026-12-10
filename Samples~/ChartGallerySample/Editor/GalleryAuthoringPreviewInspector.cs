using System;
using JH;
using UnityEditor;
using UnityEngine;

/// <summary>在编辑器中切换画廊的 34 个真实编辑层级。</summary>
[CustomEditor(typeof(GalleryAuthoringPreview))]
internal sealed class GalleryAuthoringPreviewInspector : Editor
{
    /// <summary>显示页面选择器以及定位图表编辑树的操作。</summary>
    public override void OnInspectorGUI()
    {
        // 标题来自场景里保存的图表对象。
        var preview = (GalleryAuthoringPreview)target;
        var pages = preview.Pages;
        if (pages == null || pages.Length == 0) return;
        string[] names = Array.ConvertAll(pages, page => page && page.Chart ? page.Chart.name : "缺少图表");
        int selected = EditorGUILayout.Popup("预览图种", preview.Selected, names);

        // 原生撤销要同时记录页面激活状态和选择位置。
        if (selected != preview.Selected)
        {
            // 将本次预览页切换视为一个独立的编辑动作。
            Undo.RegisterFullObjectHierarchyUndo(preview.gameObject, "切换图表编辑页");
            preview.Select(selected);
            ChartAuthoringPreview.QueueAll();
        }

        // 选择编辑树可继续查看对应的轴、系列和图元。
        if (GUILayout.Button("定位当前页编辑对象") && pages[selected])
            Selection.activeGameObject = pages[selected].gameObject;
    }
}

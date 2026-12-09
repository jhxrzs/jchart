using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace JH
{
    /// <summary>在 Project 面板的目录树中绘制 JChart 图种的中文名称。</summary>
    [InitializeOnLoad]
    internal static class ChartFolderLabels
    {
        /// <summary>仅处理包内 Runtime/Core 的直接子目录。</summary>
        private const string CorePath = "Packages/com.jh.jchart/Runtime/Core/";

        /// <summary>目录树中 16 点图标及其右侧 2 点间距。</summary>
        private const float FolderIconAndSpacing = 18f;

        /// <summary>原始目录名和固定的中文显示名，Basic 沿用原名。</summary>
        private static readonly Dictionary<string, string> ChineseNameByFolder = new Dictionary<string, string>
        {
            { "Bar3DChart", "3D 柱状图" },
            { "BarChart", "柱状图" },
            { "CalendarHeatmapChart", "日历热力图" },
            { "CandlestickChart", "K 线图" },
            { "Composition", "图表组合" },
            { "FunnelChart", "漏斗图" },
            { "GanttChart", "甘特图" },
            { "GaugeChart", "仪表盘" },
            { "GraphChart", "关系图" },
            { "HeatmapChart", "热力图" },
            { "Line3DChart", "3D 折线图" },
            { "LineChart", "折线图" },
            { "LiquidChart", "水位图" },
            { "ParallelCoordinatesChart", "平行坐标图" },
            { "PictorialBarChart", "象形柱图" },
            { "Pie3DChart", "3D 饼图" },
            { "PieChart", "饼图" },
            { "PolarChart", "极坐标图" },
            { "Pyramid3DChart", "3D 金字塔图" },
            { "RadarChart", "雷达图" },
            { "RingChart", "环图" },
            { "SankeyChart", "桑基图" },
            { "ScatterChart", "散点图" },
            { "SingleAxisChart", "单轴图" },
            { "TreemapChart", "矩形树图" }
        };

        /// <summary>以目录 GUID 定位已缓存的显示内容和树节点身份。</summary>
        private static Dictionary<string, FolderLabel> _folderLabelsByGuid;

        /// <summary>订阅 Unity Project 面板的项目绘制回调。</summary>
        static ChartFolderLabels()
        {
            // 在 Unity 默认绘制之后替换指定目录的文字。
            EditorApplication.projectWindowItemOnGUI += DrawFolderName;
        }

        /// <summary>在资源已导入时把固定路径解析成目录 GUID。</summary>
        /// <returns>目录 GUID 对应的中文显示内容。</returns>
        private static Dictionary<string, FolderLabel> BuildLabels()
        {
            // 只缓存实际存在的目录。
            var labels = new Dictionary<string, FolderLabel>(ChineseNameByFolder.Count, StringComparer.Ordinal);
            foreach (var folder in ChineseNameByFolder)
            {
                // 用完整包路径获取 GUID，排除其他包内的同名目录。
                string path = CorePath + folder.Key;
                string guid = AssetDatabase.AssetPathToGUID(path);
                if (string.IsNullOrEmpty(guid)) continue;

                // 缓存 Project 树查找此目录使用的编辑器对象标识。
                var asset = AssetDatabase.LoadMainAssetAtPath(path);
                if (asset) labels.Add(guid, new FolderLabel(folder.Value, ProjectFolderTree.GetItemId(asset)));
            }

            // 由后续 Project 重绘复用此索引。
            return labels;
        }

        /// <summary>在目录树的文字区域绘制中文名，保留 Unity 的图标与折叠状态。</summary>
        /// <param name="guid">当前 Project 项目的资源 GUID。</param>
        /// <param name="row">Unity 提供的项目绘制区域。</param>
        private static void DrawFolderName(string guid, Rect row)
        {
            // 仅重绘可容纳标签的单行项目，点击与拖动继续由 Unity 处理。
            if (Event.current.type != EventType.Repaint || row.height > EditorGUIUtility.singleLineHeight ||
                row.width <= FolderIconAndSpacing || string.IsNullOrEmpty(guid)) return;

            // 第一次绘制时解析路径，随后用 GUID 查找中文标签。
            if (_folderLabelsByGuid == null) _folderLabelsByGuid = BuildLabels();
            if (!_folderLabelsByGuid.TryGetValue(guid, out var label)) return;

            // 使用正在绘制的目录树状态，避免全局选中和原生高亮在切换时错开。
            if (!ProjectFolderTree.TryReadRow(row, label.ItemId, out bool selected, out bool focused)) return;

            // 图标左侧和折叠箭头由 Unity 保持原来的绘制。
            row.xMin += FolderIconAndSpacing;
            var background = EditorGUIUtility.isProSkin ? new Color32(56, 56, 56, 255) : new Color32(200, 200, 200, 255);
            EditorGUI.DrawRect(row, background);

            // 重绘原生选中状态，未聚焦时沿用 Unity 的非活动样式。
            var selectionStyle = GUI.skin.FindStyle("TV Selection");
            if (selected && selectionStyle != null) selectionStyle.Draw(row, false, false, true, focused);

            // 沿用目录树字体、对齐方式和选中时的文字颜色。
            var labelStyle = GUI.skin.FindStyle("TV Line") ?? EditorStyles.label;
            labelStyle.Draw(row, label.Content, false, false, selected, focused);
        }

        /// <summary>记录一个目录的显示内容与原生树节点标识。</summary>
        private readonly struct FolderLabel
        {
            /// <summary>用于目录树文字绘制的中文内容。</summary>
            internal readonly GUIContent Content;

            /// <summary>Unity 目录树用来查找节点的编辑器对象标识。</summary>
            internal readonly object ItemId;

            /// <summary>构造一个可定位树节点的中文标签。</summary>
            /// <param name="name">固定的中文目录名。</param>
            /// <param name="itemId">当前编辑器版本的节点标识。</param>
            internal FolderLabel(string name, object itemId)
            {
                // 保留查找节点和绘制文字使用的内容。
                Content = new GUIContent(name);
                ItemId = itemId;
            }
        }
    }
}

using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace JH
{
    /// <summary>用普通 Unity 对象组装图表的编辑层级。</summary>
    public static class ChartAuthoringHierarchy
    {
        /// <summary>为一个已有图表创建可保存的编辑树。</summary>
        /// <param name="chart">用于预览和 Player 绘制的图表。</param>
        /// <param name="id">可复用的固定源标识，留空时为新图分配标识。</param>
        /// <param name="preview">是否在 Scene 视图中显示当前图表。</param>
        /// <returns>可以添加轴和系列的编辑对象。</returns>
        public static ChartAuthoring Create(PlotChart chart, string id = null, bool preview = true)
        {
            // 编辑树与图表图层分开，Hierarchy 可以直接展开这些真实对象。
            var source = AddObject<ChartAuthoring>(chart.transform, "图表编辑");
            source.gameObject.tag = "EditorOnly";
            source.Configure(chart, id ?? Guid.NewGuid().ToString("N"), preview);
            Undo.RegisterCreatedObjectUndo(source.gameObject, "新增图表编辑树");
            return source;
        }

        /// <summary>向指定编辑树添加一根轴。</summary>
        /// <param name="parent">当前图表的编辑树。</param>
        /// <param name="axis">轴需要保存的配置。</param>
        /// <returns>新建的坐标轴编辑组件。</returns>
        public static ChartAxisAuthoring AddAxis(ChartAuthoring parent, ChartAxisDefinition axis)
        {
            // 以轴的业务身份命名，改名后仍用其配置中的 Id 绑定。
            var component = AddObject<ChartAxisAuthoring>(parent.transform, $"坐标轴 {axis.Id}");
            component.SetConfiguration(axis);
            Undo.RegisterCreatedObjectUndo(component.gameObject, "新增图表坐标轴");
            parent.NotifyChanged();
            return component;
        }

        /// <summary>向指定编辑树添加一个系列。</summary>
        /// <param name="parent">当前图表的编辑树。</param>
        /// <param name="definition">初始的数据记录和样式。</param>
        /// <returns>供 Inspector 编辑的系列组件。</returns>
        public static ChartSeriesAuthoring AddSeries(ChartAuthoring parent, ChartSeriesDefinition definition)
        {
            // 用系列标题组织它所所属的各个数据图元。
            var component = AddObject<ChartSeriesAuthoring>(parent.transform, definition.Label);
            component.SetConfiguration(definition);
            Undo.RegisterCreatedObjectUndo(component.gameObject, "新增图表系列");
            parent.NotifyChanged();
            return component;
        }

        /// <summary>为已经投影到预览中但尚未存在于层级内的图元创建编辑对象。</summary>
        /// <param name="source">要更新的图表编辑树。</param>
        /// <param name="elements">与实际可见预览关联的图元集合。</param>
        public static void AddMissingElements(ChartAuthoring source, IEnumerable<ChartElementKey> elements)
        {
            // 从现有源对象读取身份，保留作者已完成的名称、位置和外观设置。
            var existing = new HashSet<ChartElementKey>();
            foreach (var element in source.GetComponentsInChildren<ChartElementAuthoring>(true))
                if (FindAncestor<ChartAuthoring>(element) == source) existing.Add(element.Key);
            var series = new Dictionary<string, ChartSeriesAuthoring>(StringComparer.Ordinal);
            foreach (var item in source.GetComponentsInChildren<ChartSeriesAuthoring>(true))
            {
                // 保存层级中这张图实际拥有的系列。
                if (item.Configuration != null && FindAncestor<ChartAuthoring>(item) == source)
                    series[item.Configuration.Id] = item;
            }

            // 自动补齐的图元从数据派生，用户的撤销栈保留数据和外观编辑操作。
            bool created = false;
            foreach (var key in elements)
            {
                // 整条图元的多个几何片段仍然具有同一个编辑对象。
                if (existing.Add(key) && series.TryGetValue(key.SeriesId, out var owner))
                {
                    // 新对象继承默认外观，独立覆盖由 Inspector 写入。
                    var component = AddObject<ChartElementAuthoring>(owner.transform, ElementName(key));
                    component.Configure(key);
                    created = true;
                }
            }

            // 将新图元纳入本次场景或 Prefab Stage 保存。
            if (created && source.gameObject.scene.IsValid())
                EditorSceneManager.MarkSceneDirty(source.gameObject.scene);
        }

        /// <summary>在父子层级中查找最近的图表编辑组件，包括处于停用状态的父对象。</summary>
        /// <typeparam name="T">需要定位的编辑组件类型。</typeparam>
        /// <param name="child">从该组件所在的层级开始查找。</param>
        /// <returns>第一个符合类型的归属组件。</returns>
        internal static T FindAncestor<T>(Component child) where T : Component
        {
            // Unity 2019.4 通过逐级查找也能访问停用的 Canvas 和预制体层级。
            for (var current = child.transform; current; current = current.parent)
            {
                // 最近的编辑树或系列拥有当前组件。
                var match = current.GetComponent<T>();
                if (match) return match;
            }
            return null;
        }

        /// <summary>根据绘图用途和记录为图元生成可浏览的初始名称。</summary>
        /// <param name="key">图元关联的记录。</param>
        /// <returns>选中编辑对象时显示的名称。</returns>
        private static string ElementName(ChartElementKey key)
        {
            // 象形柱显示一根柱中的图符编号，线段显示两条关联记录。
            if (key.Role == ChartElementRole.Symbol)
                return $"图符 {key.RecordId} · {key.Ordinal + 1}";
            string role = RoleName(key.Role);
            if (key.OtherRecordId != 0)
                return $"{role} {key.RecordId} → {key.OtherRecordId}";
            return key.Ordinal == 0 ? $"{role} {key.RecordId}" : $"{role} {key.RecordId} · {key.Ordinal + 1}";
        }

        /// <summary>返回用来浏览图元用途的中文显示名称。</summary>
        /// <param name="role">图元所属的实际绘图用途。</param>
        /// <returns>Hierarchy 和 Inspector 共用的名称。</returns>
        internal static string RoleName(ChartElementRole role)
        {
            // 按已有图元类型说明用户可调的对象。
            switch (role)
            {
                case ChartElementRole.Column: return "柱形";
                case ChartElementRole.Symbol: return "图符";
                case ChartElementRole.Segment: return "线段";
                case ChartElementRole.Area: return "面积";
                case ChartElementRole.Point: return "标记";
                case ChartElementRole.Sector: return "扇区";
                case ChartElementRole.Cell: return "格子";
                case ChartElementRole.Node: return "节点";
                case ChartElementRole.Link: return "连线";
                case ChartElementRole.Interval: return "区段";
                case ChartElementRole.SpatialItem: return "三维图元";
                case ChartElementRole.Indicator: return "指示";
                case ChartElementRole.Track: return "轨道";
                default: return "图元";
            }
        }

        /// <summary>在指定父节点之下创建一项图表编辑对象。</summary>
        /// <typeparam name="T">保存图表设置的编辑组件类型。</typeparam>
        /// <param name="parent">此对象在 Hierarchy 的父节点。</param>
        /// <param name="name">图表编辑对象的初始名称。</param>
        /// <returns>刚添加到编辑对象上的组件。</returns>
        private static T AddObject<T>(Transform parent, string name) where T : Component
        {
            // 先建立真实父子关系，调用方初始化完毕后记录撤销。
            var gameObject = new GameObject(name, typeof(T));
            gameObject.transform.SetParent(parent, false);
            return gameObject.GetComponent<T>();
        }
    }
}

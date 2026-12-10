using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace JH
{
    /// <summary>在编辑模式中使用同一绘图管线显示源对象保存的图表配置。</summary>
    [InitializeOnLoad]
    public static class ChartAuthoringPreview
    {
        /// <summary>等待编辑器主线程处理的图表。</summary>
        private static readonly HashSet<ChartAuthoring> Pending = new HashSet<ChartAuthoring>();

        /// <summary>每个编辑对象最近成功显示的状态。</summary>
        private static readonly Dictionary<ChartAuthoring, PreviewState> States =
            new Dictionary<ChartAuthoring, PreviewState>();

        /// <summary>当前是否需要重新检查打开的场景和预制体。</summary>
        private static bool _scanHierarchy;

        /// <summary>订阅编辑对象变更、撤销及运行模式切换。</summary>
        static ChartAuthoringPreview()
        {
            // 将编辑对象的通知延迟到可以安全修改图层和 Hierarchy 时。
            ChartAuthoring.InputChanged += Queue;
            EditorApplication.update += ProcessPending;
            EditorApplication.hierarchyChanged += QueueAll;
            Undo.undoRedoPerformed += QueueAll;
            EditorSceneManager.sceneClosed += OnSceneClosed;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            AssemblyReloadEvents.beforeAssemblyReload += ClearAll;
        }

        /// <summary>在下次编辑更新时预览打开的所有图表。</summary>
        public static void QueueAll()
        {
            // 编辑菜单中的连续操作合并成一次查找。
            _scanHierarchy = true;
        }

        /// <summary>按最新源配置预览一张图，并记录实际显示的图元位置。</summary>
        /// <param name="source">需要预览的场景或预制体编辑树。</param>
        /// <param name="synchronizeElements">是否补齐已绘制图元的编辑对象。</param>
        public static void Refresh(ChartAuthoring source, bool synchronizeElements = true)
        {
            // 关闭预览的图保留完整源对象，但暂停创建临时绘制图层。
            if (!source || !source.Chart || !source.isActiveAndEnabled || !source.Preview)
            {
                // 先前可能已经存在一份可见预览。
                if (source && States.TryGetValue(source, out var prior)) Clear(source, prior);
                return;
            }

            // 复用上次已成功显示的状态，并把本轮捕获暂存到独立的字典中。
            if (!States.TryGetValue(source, out var state)) States.Add(source, state = new PreviewState());
            ChartDefinition definition = null;
            try
            {
                // 读取同一棵编辑树的运行配置和由原生组件直接绘制的柱形。
                var columnImages = new Dictionary<ChartElementKey, Image>();
                definition = ChartDefinitionCompiler.Compile(source, columnImages);
                var chartRect = (RectTransform)source.Chart.transform;
                if (state.Hash == definition.SourceHash && state.Size == chartRect.rect.size &&
                    state.Chart == source.Chart && state.Error == null && SameColumnImages(state.ColumnImages, columnImages))
                {
                    // 删除默认图元不改变绘制内容，沿用已记录的身份补齐其编辑对象。
                    if (synchronizeElements) ChartAuthoringHierarchy.AddMissingElements(source, state.Bounds.Keys);
                    return;
                }

                // 先让布局基于真实的 Canvas 尺寸完成，再记录每个图元生成的几何。
                Canvas.ForceUpdateCanvases();
                var bounds = new Dictionary<ChartElementKey, Rect>();
                Action<ChartElementKey, Rect> capture = (key, box) =>
                {
                    // 同一图元分次提交时用并集表示它占用的区域。
                    if (bounds.TryGetValue(key, out var existing))
                        box = Rect.MinMaxRect(Mathf.Min(box.xMin, existing.xMin), Mathf.Min(box.yMin, existing.yMin),
                            Mathf.Max(box.xMax, existing.xMax), Mathf.Max(box.yMax, existing.yMax));
                    bounds[key] = box;
                };

                // 从预览和 Player 共用的图表安装入口取得已经投影的图元。
                var chart = source.Chart;
                if (state.Chart && state.Chart != chart) state.Chart.ClearAuthoringPreview();
                chart.SetAuthoringColumnImages(columnImages);
                chart.ElementPresented += capture;
                try
                {
                    // 图表的编辑态提交在当前主线程同步执行。
                    chart.ApplyDefinition(definition);
                }
                finally
                {
                    // 只有预览器订阅当前绘制，普通场景刷新不记录编辑几何。
                    chart.ElementPresented -= capture;
                }

                // 先更新已显示的配置，再补齐 Hierarchy 中尚未建立的图元。
                state.Chart = chart;
                state.Hash = definition.SourceHash;
                state.Size = chartRect.rect.size;
                state.Bounds = bounds;
                state.ColumnImages = columnImages;
                state.Error = null;
                if (synchronizeElements) ChartAuthoringHierarchy.AddMissingElements(source, bounds.Keys);
                SceneView.RepaintAll();
            }
            catch (Exception exception)
            {
                // 在 Inspector 中报告错误，让用户能直接修正对应的配置。
                state.Error = exception.Message;
            }
            finally
            {
                // 此时图表已经复制出独立轴、布局和数据，不再占用临时配置。
                if (definition) UnityEngine.Object.DestroyImmediate(definition);
            }
        }

        /// <summary>判断需要接管绘制的原生组件是否仍是上次绑定的对象。</summary>
        /// <param name="previous">上次预览成功绑定的柱形组件。</param>
        /// <param name="current">从当前源层级读取的柱形组件。</param>
        /// <returns>每个图元仍引用相同组件时返回 true。</returns>
        private static bool SameColumnImages(IReadOnlyDictionary<ChartElementKey, Image> previous,
            IReadOnlyDictionary<ChartElementKey, Image> current)
        {
            // 即使外观值完全一样，添加、删除或替换 Image 时也重新分配绘制归属。
            if (previous == null || previous.Count != current.Count) return false;
            foreach (var pair in current)
                if (!previous.TryGetValue(pair.Key, out var image) || !ReferenceEquals(image, pair.Value)) return false;
            return true;
        }

        /// <summary>读取可见图元在最近一次预览中的局部边界。</summary>
        /// <param name="element">选中的场景图元编辑组件。</param>
        /// <param name="chart">用于把边界换算到场景坐标的图表。</param>
        /// <param name="bounds">该图元的可见轮廓范围。</param>
        /// <returns>此图元当前有可显示的边界时返回 true。</returns>
        public static bool TryGetBounds(ChartElementAuthoring element, out PlotChart chart, out Rect bounds)
        {
            // 图元只查找它当前所在的编辑树和自己的业务身份。
            chart = null;
            bounds = default;
            var source = ChartAuthoringHierarchy.FindAncestor<ChartAuthoring>(element);
            if (!source || !States.TryGetValue(source, out var state) || state.Bounds == null) return false;
            chart = state.Chart;
            return chart && state.Bounds.TryGetValue(element.Key, out bounds);
        }

        /// <summary>读取需要显示在 Inspector 中的预览错误。</summary>
        /// <param name="source">需要检查的图表。</param>
        /// <returns>最近一次预览错误，正常时返回空值。</returns>
        public static string GetError(ChartAuthoring source)
        {
            // 图形正常或尚未预览时不显示诊断信息。
            return source && States.TryGetValue(source, out var state) ? state.Error : null;
        }

        /// <summary>将加载线程收到的变化放入编辑更新队列。</summary>
        /// <param name="source">改变配置的编辑树。</param>
        private static void Queue(ChartAuthoring source)
        {
            // 在 OnValidate 中不对 Unity 对象进行读取或修改。
            lock (Pending) Pending.Add(source);
        }

        /// <summary>合并本次编辑器更新中收到的各类修改。</summary>
        private static void ProcessPending()
        {
            // 切换模式和批量导入期间由明确的保存或测试调用处理。
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling ||
                Application.isBatchMode) return;
            if (_scanHierarchy)
            {
                // 通过场景有效性排除 Project 窗口中的资产和加载后的模板。
                _scanHierarchy = false;
                foreach (var source in Resources.FindObjectsOfTypeAll<ChartAuthoring>())
                    if (source.gameObject.scene.IsValid() && !EditorUtility.IsPersistent(source)) Queue(source);
            }

            // 在锁外更新编辑图表，序列化通知可以继续排队。
            ChartAuthoring[] pending;
            lock (Pending)
            {
                // 常规编辑帧不创建集合。
                if (Pending.Count == 0) return;
                pending = new ChartAuthoring[Pending.Count];
                Pending.CopyTo(pending);
                Pending.Clear();
            }
            foreach (var source in pending)
                if (source && source.gameObject.scene.IsValid() && !EditorUtility.IsPersistent(source)) Refresh(source);
        }

        /// <summary>在正式运行前卸载临时预览，返回编辑器时重建。</summary>
        /// <param name="state">当前的 Unity 编辑模式变化。</param>
        private static void OnPlayModeChanged(PlayModeStateChange state)
        {
            // 关闭 Domain Reload 时同样从编译配置启动 Player 行为。
            if (state == PlayModeStateChange.ExitingEditMode) ClearAll();
            if (state == PlayModeStateChange.EnteredEditMode) QueueAll();
        }

        /// <summary>移除已经关闭的场景所拥有的预览状态。</summary>
        /// <param name="scene">刚关闭的场景。</param>
        private static void OnSceneClosed(Scene scene)
        {
            // 关闭场景时由 Unity 释放对象，预览缓存也应归还对应数据。
            var closed = new List<ChartAuthoring>();
            foreach (var source in States.Keys)
                if (!source || source.gameObject.scene == scene) closed.Add(source);
            foreach (var source in closed) States.Remove(source);
        }

        /// <summary>释放当前打开的场景所拥有的临时绘制图层。</summary>
        private static void ClearAll()
        {
            // 逐张图释放预览，不影响采集脚本注册的其他系列。
            foreach (var state in States.Values)
                if (state.Chart) state.Chart.ClearAuthoringPreview();
            States.Clear();
        }

        /// <summary>在取消预览或切换目标后释放指定图表的临时配置。</summary>
        /// <param name="source">原本拥有预览结果的编辑树。</param>
        /// <param name="state">图表正在显示的预览结果。</param>
        private static void Clear(ChartAuthoring source, PreviewState state)
        {
            // 把编辑器创建的轴和系列从图表移除。
            if (state.Chart) state.Chart.ClearAuthoringPreview();
            States.Remove(source);
        }

        /// <summary>记录一张图表在 Scene 视图中的最近一次预览。</summary>
        private sealed class PreviewState
        {
            /// <summary>显示预览结果的图表。</summary>
            internal PlotChart Chart;

            /// <summary>预览所依据的配置摘要。</summary>
            internal string Hash;

            /// <summary>预览图层实际使用的尺寸。</summary>
            internal Vector2 Size;

            /// <summary>可见图元在图表局部坐标系中的边界。</summary>
            internal Dictionary<ChartElementKey, Rect> Bounds;

            /// <summary>由原生图像组件接管对应柱形的绑定。</summary>
            internal Dictionary<ChartElementKey, Image> ColumnImages;

            /// <summary>最近一次编译或预览产生的错误。</summary>
            internal string Error;
        }
    }
}

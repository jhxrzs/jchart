using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace JH
{
    /// <summary>
    ///  由多个独立系列组成的图表。
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    [AddComponentMenu("JH Chart/Plot Chart")]
    public sealed partial class PlotChart : MonoBehaviour, IChart
    {
        /// <summary>当前绘图区的默认目标刷新频率。</summary>
        private const int DefaultFrameRate = 30;

        /// <summary>一个刷新周期分配给不同图表的绘制时段数量。</summary>
        private const int RefreshPhaseCount = 4;

        /// <summary>下一个图表在刷新周期中使用的时段编号。</summary>
        private static int _nextRefreshPhase;

        /// <summary>每秒安排的图表提交次数。</summary>
        [SerializeField, Min(1)] private int targetRenderFrameRate = DefaultFrameRate;

        /// <summary>绘图区为坐标轴和刻度标签预留的边距。</summary>
        [SerializeField] private PlotMargins plotPadding = new PlotMargins(56f, 56f, 24f, 36f);

        /// <summary>坐标轴和系列标签使用的可选字库。</summary>
        [SerializeField] private TMP_FontAsset labelFont;

        /// <summary>读取或设置图表的轴与系列标签字体。</summary>
        public TMP_FontAsset LabelFont
        {
            // 图层在下次提交时应用字体。
            get => labelFont;
            set
            {
                // 保持实际图层的文本与图表配置同步。
                if (labelFont == value) return;
                labelFont = value;
                _forceSeriesPresentation = true;
                RequestPlotRefresh();
            }
        }

        /// <summary>按绘制次序保存已经注册的系列。</summary>
        private readonly List<ChartSeries> _series = new List<ChartSeries>();

        /// <summary>图表按系列 ID 查找系列的字典。</summary>
        private readonly Dictionary<string, ChartSeries> _seriesById = new Dictionary<string, ChartSeries>(StringComparer.Ordinal);

        /// <summary>按轴标识查找绘图区中注册的坐标轴。</summary>
        private readonly Dictionary<string, ChartAxis> _axes = new Dictionary<string, ChartAxis>(StringComparer.Ordinal);

        /// <summary>本轮刷新要执行的共用布局列表。</summary>
        private readonly List<IChartSeriesLayout> _activeLayouts = new List<IChartSeriesLayout>();

        /// <summary>按绘制顺序暴露给调用方的只读系列列表。</summary>
        private IReadOnlyList<ChartSeries> _seriesView;

        /// <summary>可复用的轴和刻度图层。</summary>
        private ChartAxisLayer _axisLayer;

        /// <summary>根据 Unity 帧循环安排绘图。</summary>
        private ChartRefreshScheduler _scheduler;

        /// <summary>布局、轴或数据有更新等待完整提交。</summary>
        private bool _fullRefreshRequested = true;

        /// <summary>是否需要重绘包括可复用系列在内的全部图层。</summary>
        private bool _forceSeriesPresentation = true;

#if UNITY_EDITOR
        /// <summary>编辑器正在等待当前回调结束后再提交画面。</summary>
        private bool _editorRefreshQueued;
#endif

        /// <summary>最近一次完成整图提交时图层采用的区域大小。</summary>
        private Vector2 _submittedSize;

        /// <summary>当前是否正在为同一画面准备轴、系列和图层。</summary>
        private bool _submitting;

        /// <summary>是否正在安装或释放一个系列的图层。</summary>
        private bool _changingStructure;

        /// <summary>当前绘图区是否已进入销毁阶段。</summary>
        private bool _destroying;

        /// <summary>最近一次提交的绘图区矩形。</summary>
        public Rect PlotRect { get; private set; }

        /// <summary>读取按绘制次序排列的系列。</summary>
        public IReadOnlyList<ChartSeries> Series => _seriesView ?? (_seriesView = _series.AsReadOnly());

        /// <summary>获取当前绘图区的轴集合。</summary>
        public IEnumerable<ChartAxis> Axes => _axes.Values;

        /// <summary>获取或修改当前绘图区的目标刷新频率。</summary>
        public int TargetRenderFrameRate
        {
            // 保持旧版滚动图表使用的默认刷新频率。
            get => targetRenderFrameRate > 0 ? targetRenderFrameRate : DefaultFrameRate;
            set
            {
                // 调度器会在下一次提交使用当前设置。
                targetRenderFrameRate = Mathf.Max(1, value);
                RequestPlotRefresh();
            }
        }

        /// <summary>绑定当前绘图区的刷新回调。</summary>
        private ChartRefreshScheduler Scheduler => _scheduler ?? (_scheduler = new ChartRefreshScheduler(() => TargetRenderFrameRate, Submit, AssignRefreshPhase()));

        /// <summary>为每个新绘图区分配稳定的周期位置。</summary>
        /// <returns>当前绘图区在刷新间隔内的相对位置。</returns>
        private static double AssignRefreshPhase()
        {
            // 安装图表由 Unity 主线程按顺序进行，多图使用轮转位置避免集中重建。
            int current = _nextRefreshPhase;
            _nextRefreshPhase = (_nextRefreshPhase + 1) % RefreshPhaseCount;
            return (double)current / RefreshPhaseCount;
        }

        /// <summary>注册坐标轴，并使该轴能按标识被系列引用。</summary>
        /// <param name="axis">希望加入绘图区的坐标轴。</param>
        public void AddAxis(ChartAxis axis)
        {
            // 在修改集合前校验注册时机、参数和身份。
            EnsureStructureWritable();
            if (axis == null) throw new ArgumentNullException(nameof(axis));
            if (_axes.ContainsKey(axis.Id)) throw new ArgumentException("坐标轴标识已经存在。", nameof(axis));

            // 轴独占属于当前绘图区，更新配置时安排统一提交。
            axis.Attach(RequestPlotRefresh);
            _axes.Add(axis.Id, axis);
            RequestPlotRefresh();
        }

        /// <summary>移除一根轴，并让依赖该轴的系列更新显示。</summary>
        /// <param name="id">要移除的轴标识。</param>
        /// <returns>找到并移除坐标轴时返回 true。</returns>
        public bool RemoveAxis(string id)
        {
            // 先核对修改时机，再解除轴配置的所属关系。
            EnsureStructureWritable();
            if (id == null || !_axes.TryGetValue(id, out var axis)) return false;
            _axes.Remove(id);
            axis.Detach();
            RequestPlotRefresh();
            return true;
        }

        /// <summary>读取当前绘图区中指定的轴。</summary>
        /// <param name="id">轴标识。</param>
        /// <returns>指定的坐标轴，未注册时返回 null。</returns>
        public ChartAxis GetAxis(string id)
        {
            // 支持配置尚未完成的绘图区。
            return id != null && _axes.TryGetValue(id, out var axis) ? axis : null;
        }

        /// <summary>注册一个数据与绘制类型独立配置的系列。</summary>
        /// <typeparam name="TSeries">系列的具体类型。</typeparam>
        /// <param name="series">要注册的系列。</param>
        /// <returns>已加入当前绘图区的系列。</returns>
        public TSeries AddSeries<TSeries>(TSeries series) where TSeries : ChartSeries
        {
            // 在图层创建前拒绝无效或已经使用的身份。
            EnsureStructureWritable();
            if (series == null) throw new ArgumentNullException(nameof(series));
            if (_seriesById.ContainsKey(series.Id)) throw new ArgumentException("系列标识已经存在。", nameof(series));

            // 创建图层时隔离自定义回调，直到成员和身份一起提交。
            _changingStructure = true;
            try
            {
                // 未完成的图层不进入公开系列集合。
                series.Attach(this);
                _series.Add(series);
                _seriesById.Add(series.Id, series);
            }
            finally
            {
                // 安装失败后仍能继续配置当前图表。
                _changingStructure = false;
            }

            // 只有已安装的系列参加刷新。
            RequestPlotRefresh();
            return series;
        }

        /// <summary>移除系列并更新共享坐标轴。</summary>
        /// <param name="id">要移除的系列标识。</param>
        /// <returns>找到并移除系列时返回 true。</returns>
        public bool RemoveSeries(string id)
        {
            // 保证准备与提交期间读取的系列集合完整。
            EnsureStructureWritable();
            if (id == null || !_seriesById.TryGetValue(id, out var series)) return false;
            _seriesById.Remove(id);

            // 在释放图层之前移除公开系列中的成员。
            _series.Remove(series);
            _changingStructure = true;
            try
            {
                // 释放图层时回调只会看到已经提交的剩余成员。
                series.Detach();
            }
            finally
            {
                // 释放完成后才能开始下一次结构变化。
                _changingStructure = false;
            }

            // 重新计算其他可见系列的范围。
            RequestPlotRefresh();
            return true;
        }

        /// <summary>按稳定标识查找系列。</summary>
        /// <param name="id">系列标识。</param>
        /// <returns>当前注册的系列，未找到时返回 null。</returns>
        public ChartSeries GetSeries(string id)
        {
            // 查询可以独立于系列的显示状态。
            return id != null && _seriesById.TryGetValue(id, out var series) ? series : null;
        }

        /// <summary>刷新绘图区、系列和依赖外部数据的刻度格式。</summary>
        public void Refresh()
        {
            // 显式刷新允许调用方变更原有格式化委托读取的状态。
            foreach (var axis in _axes.Values) axis.RefreshFormatter();
            _forceSeriesPresentation = true;
            RequestPlotRefresh();
        }

        /// <summary>合并数据、轴设置或布局产生的绘制请求。</summary>
        internal void RequestPlotRefresh()
        {
            // 正在安装的图层随注册完成一起触发完整刷新。
            if (_destroying || _changingStructure) return;
            _fullRefreshRequested = true;

#if UNITY_EDITOR
            // 编辑器平常同步提交，回调期间产生的请求需要等当前提交返回。
            if (!Application.isPlaying && _submitting)
            {
                // 同一帧产生的多个变更共用一次后续提交。
                if (!_editorRefreshQueued)
                {
                    // 延后读取最终的系列数据和坐标轴状态。
                    _editorRefreshQueued = true;
                    EditorApplication.delayCall += SubmitAfterEditorCallback;
                }

                // 执行后续回调时才进入新一轮提交。
                return;
            }
#endif

            // 在正常阶段保留既有的即时预览或运行时调度。
            Scheduler.Request();
        }

#if UNITY_EDITOR
        /// <summary>处理编辑器提交回调中产生的后续刷新。</summary>
        private void SubmitAfterEditorCallback()
        {
            // 已被其他请求消费、销毁或开始运行的预览无需重复绘制。
            _editorRefreshQueued = false;
            if (this && !Application.isPlaying && _fullRefreshRequested) Submit();
        }
#endif

        /// <summary>从屏幕位置查询已经显示的系列记录。</summary>
        /// <param name="screenPoint">屏幕上的像素位置。</param>
        /// <param name="eventCamera">用于 Canvas 事件的相机，覆盖 Canvas 可传 null。</param>
        /// <param name="radius">图层局部单位下的命中距离。</param>
        /// <param name="hit">当前命中记录。</param>
        /// <returns>在实际可见图层内找到记录时返回 true。</returns>
        public bool TryHitScreen(Vector2 screenPoint, Camera eventCamera, float radius, out ChartHit hit)
        {
            // 根据当前 Canvas 的图层矩形将指针还原到左下角坐标系。
            var rect = (RectTransform)transform;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, screenPoint, eventCamera, out var local))
                return TryHit(local - rect.rect.min, radius, out hit, screenPoint, eventCamera);

            // 当前指针的射线未到达图表所在平面。
            hit = default;
            return false;
        }

        /// <summary>在已显示图形中查找离指针最近的系列记录。</summary>
        /// <param name="localPoint">相对于图层左下角的指针位置。</param>
        /// <param name="radius">允许命中的图层局部距离。</param>
        /// <param name="hit">当前找到的系列记录。</param>
        /// <returns>找到可见记录时返回 true。</returns>
        public bool TryHit(Vector2 localPoint, float radius, out ChartHit hit)
        {
            // 局部查询直接使用几何；屏幕查询还需要遵循 uGUI 遮罩。
            return TryHit(localPoint, radius, out hit, null, null);
        }

        /// <summary>查询已经提交的系列，并按需要核查屏幕遮罩。</summary>
        /// <param name="localPoint">相对于图层左下角的指针。</param>
        /// <param name="radius">允许的本地命中距离。</param>
        /// <param name="hit">找到的可见记录。</param>
        /// <param name="screenPoint">屏幕拾取位置，空值表示局部查询。</param>
        /// <param name="eventCamera">对当前 Canvas 负责的事件相机。</param>
        /// <returns>有图形满足查询时返回 true。</returns>
        private bool TryHit(Vector2 localPoint, float radius, out ChartHit hit, Vector2? screenPoint, Camera eventCamera)
        {
            // 图形能到达四条边的实际端点，右边和上边也参与命中。
            hit = default;
            if (PlotRect.width <= 0f || PlotRect.height <= 0f || radius < 0f || !ChartRuntimeCompatibility.IsFinite(radius) ||
                !ChartRuntimeCompatibility.IsFinite(localPoint.x) || !ChartRuntimeCompatibility.IsFinite(localPoint.y) ||
                localPoint.x < PlotRect.xMin || localPoint.x > PlotRect.xMax ||
                localPoint.y < PlotRect.yMin || localPoint.y > PlotRect.yMax) return false;

            // 从最前面的图层开始查找，重叠且等距时保留上层记录。
            bool found = false;
            for (int index = _series.Count - 1; index >= 0; index--)
            {
                // 半径逐步收紧，较远图形无需替换已有命中。
                float limit = found ? hit.Distance : radius;
                if (!_series[index].QueryHit(localPoint, limit, out var current)) continue;
                if (found && current.Distance >= hit.Distance) continue;

                // 只有已经命中的几何需要逐级调用 Canvas 射线过滤器。
                if (screenPoint.HasValue && !_series[index].PassesScreenFilters(screenPoint.Value, eventCamera))
                    continue;
                hit = current;
                found = true;
            }

            // 让调用方区分默认值和真实命中。
            return found;
        }

        /// <summary>创建与当前绘图区同尺寸的系列图层。</summary>
        /// <param name="name">对应系列的可读名称。</param>
        /// <returns>由当前绘图区拥有的 Unity 图层。</returns>
        internal GameObject CreateLayer(string name)
        {
            // 各系列共享左下角为原点的坐标基准。
            var layer = new GameObject(name, typeof(RectTransform));
#if UNITY_EDITOR
            // 预览图层由图表重建，编辑场景只保存搭图对象和配置。
            if (!Application.IsPlaying(gameObject)) layer.hideFlags = HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild;
#endif
            // 所有系列与标签使用相同的局部坐标系。
            var rect = (RectTransform)layer.transform;
            rect.SetParent(transform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = Vector2.zero;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return layer;
        }

        /// <summary>销毁当前绘图区创建并管理的图层。</summary>
        /// <param name="layer">由绘图区创建的 Unity 对象。</param>
        internal static void ReleaseLayer(GameObject layer)
        {
            // 编辑模式需要立即释放，运行时交给 Unity 在帧尾销毁。
            if (Application.isPlaying) Destroy(layer);
            else DestroyImmediate(layer);
        }

        /// <summary>启用新一轮刷新周期。</summary>
        private void OnEnable()
        {
            // 序列化的定义在第一次启用时安装，后续开关保留运行时数据。
            if (Application.isPlaying)
            {
                // 启用调度后提交已经写入或建立的首帧数据。
                Scheduler.Enable();
                if (definition && !_definitionApplied) ApplyDefinition(definition);
            }
            _forceSeriesPresentation = true;
            RequestPlotRefresh();
        }

        /// <summary>按图表自有刷新频率更新正在播放的可见动画。</summary>
        private void Update()
        {
            // 动画和数据更新共享调度时钟，只有动画更新时可以复用静态图层。
            foreach (var series in _series)
            {
                // 首个持续动画足以为绘图区安排一次显示提交。
                if (!series.RequestsAnimation) continue;
                Scheduler.Request();
                return;
            }
        }

        /// <summary>停止提交尚未绘制的画面。</summary>
        private void OnDisable()
        {
            // 复用与既有图表相同的生命周期取消策略。
            _scheduler?.Disable();
#if UNITY_EDITOR
            // 停用图表组件时同一绘图区的原生预览也应关闭。
            _columnImagePreview?.Clear();
#endif
        }

        /// <summary>解除坐标轴和系列对当前绘图区的引用。</summary>
        private void OnDestroy()
        {
            // 清理期间屏蔽刷新并按归属释放运行时对象。
            _destroying = true;
            _scheduler?.Disable();
            _axisLayer?.Release();
            foreach (var series in _series) series.Detach();
            foreach (var axis in _axes.Values) axis.Detach();

            // 外部已经持有的系列列表随后只表示空绘图区。
            _series.Clear();
            _seriesById.Clear();
            _axes.Clear();
        }

        /// <summary>绘图区尺寸变化后重新投影现有记录。</summary>
        private void OnRectTransformDimensionsChange()
        {
            // 禁用期间等待下一次启用后提交新布局。
            if (isActiveAndEnabled) RequestPlotRefresh();
        }

        /// <summary>检查本轮是否可以修改图表组件的集合。</summary>
        private void EnsureStructureWritable()
        {
            // 防止自定义系列在遍历期间移除或替换正在处理的图层。
            if (_submitting || _changingStructure || _destroying)
                throw new InvalidOperationException("图表正在提交、绑定或销毁。");
        }

        /// <summary>按顺序运行各可见系列共享的布局。</summary>
        /// <param name="collector">接收组合布局范围的当前收集器。</param>
        private void PrepareSharedLayouts(ChartRangeCollector collector)
        {
            // 每种布局实例在同一次提交中只运行一次。
            _activeLayouts.Clear();
            foreach (var series in _series)
            {
                // 各布局实例按其第一个系列的注册次序排列。
                var layout = series.SharedLayout;
                if (layout != null && !_activeLayouts.Contains(layout)) _activeLayouts.Add(layout);
            }

            // 所有系列数据都已准备完成，布局现在可以组合它们的结果。
            foreach (var layout in _activeLayouts) layout.Prepare(this, collector);
        }

        /// <summary>合并可见系列的范围并提交同一时刻的几何。</summary>
        private void Submit()
        {
            // 编辑器同步请求也必须等当前提交完成。
            if (_submitting || _destroying || !isActiveAndEnabled) return;
            _submitting = true;
            try
            {
                // 尺寸变化和任何数据或配置变更都需要重新解释全部实际轴范围。
                var size = ((RectTransform)transform).rect.size;
                if (_fullRefreshRequested || !size.Equals(_submittedSize))
                {
                    // 先清除标记，提交回调里产生的新数据会预约下一轮完整提交。
                    _fullRefreshRequested = false;
                    SubmitFull(size);
                }
                else
                {
                    // 只有时钟变化时保留已确认的轴和静态网格。
                    var frame = new ChartFrame(size, PlotRect, _axes);
                    foreach (var series in _series)
                        if (series.RequestsAnimation) series.Submit(frame);
                }
            }
            catch
            {
                // 某一图层失败时，下次刷新重新建立整图一致状态。
                _fullRefreshRequested = true;
                _forceSeriesPresentation = true;
                throw;
            }
            finally
            {
                // 系列自定义逻辑异常后仍允许调整配置和重新提交。
                _submitting = false;
            }
        }

        /// <summary>重新准备数据、范围及所有系列的画面。</summary>
        /// <param name="size">当前绘图区图层的完整大小。</param>
        private void SubmitFull(Vector2 size)
        {
            // 消耗本轮重绘请求，保留回调期间新产生的强制刷新。
            bool force = _forceSeriesPresentation;
            _forceSeriesPresentation = false;

            // 所有可见系列先准备数据并汇总轴范围。
            foreach (var axis in _axes.Values) axis.BeginRange();
            var collector = new ChartRangeCollector(_axes);
            foreach (var series in _series) series.PrepareForChart(collector);

            // 正负堆叠等跨系列布局在本轮数据就绪后贡献最终范围。
            PrepareSharedLayouts(collector);
            foreach (var axis in _axes.Values) axis.ResolveRange();

            // 每个图层使用相同绘图区尺寸，并按自己的轴绑定投影。
            float width = Mathf.Max(0f, size.x - plotPadding.Left - plotPadding.Right);
            float height = Mathf.Max(0f, size.y - plotPadding.Bottom - plotPadding.Top);
            var plot = new Rect(plotPadding.Left, plotPadding.Bottom, width, height);
            bool allowReuse = !force && size.Equals(_submittedSize) && plot.Equals(PlotRect);
            PlotRect = plot;
            var frame = new ChartFrame(size, PlotRect, _axes);

            // 坐标轴与几何组件从同一次解析读取范围和边距。
            if (_axes.Count != 0)
            {
                // 无轴的图种不需要创建轴图层。
                if (_axisLayer is null) _axisLayer = new ChartAxisLayer(this);
            }

            // 最后一根轴被移除时同时清空之前的轴标签和网格。
            _axisLayer?.Submit(_axes, PlotRect);

#if UNITY_EDITOR
            // 原生图像需要收到本轮全部布局位置，包含显隐变化和裁剪结果。
            var columnPreview = _columnImagePreview;
            if (columnPreview != null)
            {
                // 发生异常时也收回这一轮未成功布局的原生图形。
                columnPreview.BeginFrame();
                try
                {
                    // 每个可见系列都会重新报告它拥有的柱形。
                    foreach (var series in _series) series.Submit(frame);
                }
                finally
                {
                    // 已离开视图的原生组件不再保留旧尺寸。
                    columnPreview.EndFrame();
                }
                _submittedSize = size;
                return;
            }
#endif

            // 运行时与普通预览继续按系列依赖复用已经存在的几何。
            foreach (var series in _series) series.Submit(frame, allowReuse);
            _submittedSize = size;
        }

        /// <summary>由绘图区序列化并以局部单位表达的四侧边距。</summary>
        [Serializable]
        private struct PlotMargins
        {
            /// <summary>绘图区左侧的边距。</summary>
            [SerializeField, Min(0f)] internal float Left;

            /// <summary>绘图区右侧的边距。</summary>
            [SerializeField, Min(0f)] internal float Right;

            /// <summary>绘图区上方的边距。</summary>
            [SerializeField, Min(0f)] internal float Top;

            /// <summary>绘图区下方的边距。</summary>
            [SerializeField, Min(0f)] internal float Bottom;

            /// <summary>创建绘图区默认边距。</summary>
            /// <param name="left">左侧边距。</param>
            /// <param name="right">右侧边距。</param>
            /// <param name="top">上方边距。</param>
            /// <param name="bottom">下方边距。</param>
            internal PlotMargins(float left, float right, float top, float bottom)
            {
                // 用纯值类型保存数据，Unity 初始化组件时不调用任何原生对象。
                Left = left;
                Right = right;
                Top = top;
                Bottom = bottom;
            }
        }
    }
}

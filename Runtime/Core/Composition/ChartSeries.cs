using System;
using UnityEngine;
using UnityEngine.UI;

namespace JH
{
    /// <summary>标识命中索引在业务输入中的所属集合。</summary>
    public enum ChartHitSource
    {
        /// <summary>普通图种的原始记录集合。</summary>
        Point,

        /// <summary>网络图的原始节点集合。</summary>
        Node,

        /// <summary>网络图的原始关系集合。</summary>
        Link
    }

    /// <summary>当前画面上命中的系列与原始记录位置。</summary>
    public readonly struct ChartHit
    {
        /// <summary>命中的系列标识。</summary>
        public string SeriesId { get; }

        /// <summary>系列在当前画面中保存的原始记录位置。</summary>
        public int DataIndex { get; }

        /// <summary>该索引所引用的原始输入集合。</summary>
        public ChartHitSource Source { get; }

        /// <summary>数据提供方用于跨刷新追踪记录的稳定标识。</summary>
        public long? RecordId { get; }

        /// <summary>命中位置对应的轴值或图种原始值。</summary>
        public Vector2 Value { get; }

        /// <summary>三维图的原始深度值，普通二维图使用空值。</summary>
        public float? DepthValue { get; }

        /// <summary>记录的可选可读名称。</summary>
        public string Label { get; }

        /// <summary>指针到可见图形的局部距离。</summary>
        public float Distance { get; }

        /// <summary>记录一次图形命中的来源。</summary>
        /// <param name="seriesId">所属系列。</param>
        /// <param name="dataIndex">提交画面时的源记录位置。</param>
        /// <param name="value">命中对应的数据值。</param>
        /// <param name="distance">指针到可见图形的距离。</param>
        /// <param name="recordId">数据提供方可选的稳定记录标识。</param>
        /// <param name="label">当前命中记录供提示框使用的名称。</param>
        public ChartHit(string seriesId, int dataIndex, Vector2 value, float distance, long? recordId = null,
            string label = null) : this(seriesId, dataIndex, value, distance, recordId, label, ChartHitSource.Point)
        {
        }

        /// <summary>记录来源可以在多个原始输入集合中区分的图形命中。</summary>
        /// <param name="seriesId">所属系列。</param>
        /// <param name="dataIndex">提交画面时在对应原始集合中的位置。</param>
        /// <param name="value">命中对应的数据值。</param>
        /// <param name="distance">指针到可见图形的距离。</param>
        /// <param name="recordId">数据提供方可选的稳定记录标识。</param>
        /// <param name="label">提示框可以使用的记录名称。</param>
        /// <param name="source">当前命中的原始输入集合。</param>
        /// <param name="depthValue">三维记录的可选原始深度。</param>
        public ChartHit(string seriesId, int dataIndex, Vector2 value, float distance, long? recordId, string label,
            ChartHitSource source, float? depthValue = null)
        {
            // 将画面上的值与其具体业务记录和数据集合关联。
            SeriesId = seriesId;
            DataIndex = dataIndex;
            RecordId = recordId;
            Label = label;
            Source = source;
            DepthValue = depthValue;
            Value = value;
            Distance = distance;
        }
    }

    /// <summary>在一次图表刷新中处理多个系列之间的共用布局。</summary>
    public interface IChartSeriesLayout
    {
        /// <summary>在系列数据全部就绪后计算布局与范围。</summary>
        /// <param name="chart">当前提交中的绘图区。</param>
        /// <param name="ranges">这轮提交使用的范围收集器。</param>
        void Prepare(PlotChart chart, ChartRangeCollector ranges);
    }

    /// <summary>
    ///  在同一绘图区注册的独立系列，管理自己的数据和图层。
    /// </summary>
    public abstract class ChartSeries
    {
        /// <summary>用于保存运行时绘图组件的图层对象。</summary>
        private GameObject _layer;

        /// <summary>当前图层持有的可选标签池。</summary>
        private ChartLabels _layerLabels;

        /// <summary>使用每次挂载专属的标签图层。</summary>
        private protected ChartLabels LayerLabels => _layerLabels ?? (_layerLabels = new ChartLabels(Graphic.transform));

        /// <summary>下次准备时是否需要重新计算原始数据。</summary>
        private bool _dataDirty = true;

        /// <summary>下次完整提交是否需要绘制新的系列画面。</summary>
        private bool _presentationDirty = true;

        /// <summary>系列是否参与绘制和自动范围。</summary>
        private bool _visible = true;

        /// <summary>所有图层与交互使用的稳定系列标识。</summary>
        public string Id { get; }

        /// <summary>供图例和提示框显示的系列名称。</summary>
        public string Name { get; }

        /// <summary>当前持有此系列的绘图区。</summary>
        public PlotChart Chart { get; private set; }

        /// <summary>系列是否需要在数据不变时持续更新一段画面。</summary>
        protected virtual bool IsAnimating => false;

        /// <summary>让图表只在有可见动画时持续申请刷新。</summary>
        internal bool RequestsAnimation => Visible && IsAnimating;

        /// <summary>此系列参与的可选共用布局。</summary>
        protected virtual IChartSeriesLayout Layout => null;

        /// <summary>给图表提交顺序使用的共用布局。</summary>
        internal IChartSeriesLayout SharedLayout => Visible ? Layout : null;

        /// <summary>当前可见画面使用的图形组件。</summary>
        protected MaskableGraphic Graphic { get; private set; }

        /// <summary>获取或修改系列的可见性。</summary>
        public bool Visible
        {
            // 当前配置由下一次图表提交统一使用。
            get => _visible;
            set
            {
                // 可见性变化需要重新合并轴范围。
                if (value == _visible) return;
                _visible = value;
                RequestRefresh();
            }
        }

        /// <summary>创建具有稳定身份的图表系列。</summary>
        /// <param name="id">在一个绘图区内唯一的系列标识。</param>
        /// <param name="name">图例名称，空值时使用标识。</param>
        protected ChartSeries(string id, string name)
        {
            // 拒绝在同一绘图区中无法可靠查询的空标识。
            if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("系列需要标识。", nameof(id));
            Id = id;
            Name = string.IsNullOrWhiteSpace(name) ? id : name;
        }

        /// <summary>创建此系列需要的 UI 图形组件。</summary>
        /// <param name="layer">由绘图区创建并拥有的图层对象。</param>
        /// <returns>安装在指定图层上的图形组件。</returns>
        protected virtual MaskableGraphic CreateGraphic(GameObject layer)
        {
            // 普通二维图种共用支持分批和网格效果的 Canvas 图层。
            return layer.AddComponent<ChartGeometryGraphic>();
        }

        /// <summary>将更改过的原始数据转换成系列专用的准备结果。</summary>
        protected abstract void PrepareData();

        /// <summary>将该系列的有效范围贡献给已绑定的坐标轴。</summary>
        /// <param name="collector">当前绘图区的范围收集器。</param>
        protected virtual void CollectRanges(ChartRangeCollector collector)
        {
            // 饼图等图形可以直接使用绘图区尺寸。
        }

        /// <summary>按本轮确认的范围和绘图区提交系列图形。</summary>
        /// <param name="frame">当前绘图区的提交阶段参数。</param>
        protected abstract void Present(ChartFrame frame);

        /// <summary>判断在数据和系列设置没变时能否复用当前画面。</summary>
        /// <param name="frame">当前解析轴范围后的图表画面。</param>
        /// <returns>该类型的全部绘制依赖保持相同时返回 true。</returns>
        internal virtual bool CanReusePresentation(ChartFrame frame)
        {
            // 默认保留自定义系列与共享布局的完整提交行为。
            return false;
        }

        /// <summary>在系列当前可见画面中寻找命中。</summary>
        /// <param name="localPoint">相对于图层左下角的指针位置。</param>
        /// <param name="radius">使用的图层局部命中半径。</param>
        /// <param name="hit">命中来源。</param>
        /// <returns>该系列存在可见图形命中时返回 true。</returns>
        protected virtual bool TryHit(Vector2 localPoint, float radius, out ChartHit hit)
        {
            // 未实现交互的系列不参加指针拾取。
            hit = default;
            return false;
        }

        /// <summary>标记原始数据或映射规则已经改变。</summary>
        protected void InvalidateData()
        {
            // 保持准备工作与图表提交频率一致。
            _dataDirty = true;
            RequestRefresh();
        }

        /// <summary>请求使用现有数据重新布局或绘制。</summary>
        protected void RequestRefresh()
        {
            // 未注册时保留标记，挂载后按自己的数据和设置建立首帧。
            _presentationDirty = true;
            if (Chart) Chart.RequestPlotRefresh();
        }

        /// <summary>在指定绘图区创建该系列的图层。</summary>
        /// <param name="chart">拥有图层的图表。</param>
        internal void Attach(PlotChart chart)
        {
            // 先声明归属，再创建由当前图表管理的图层。
            if (Chart) throw new InvalidOperationException("系列已经属于一个绘图区。");
            Chart = chart;
            try
            {
                // 类型专用组件安装在统一尺寸的系列图层上。
                _layer = chart.CreateLayer(Name);
                var graphic = CreateGraphic(_layer);
                if (!graphic || graphic.gameObject != _layer)
                    throw new InvalidOperationException("系列图形必须安装到由图表提供的图层。");
                Graphic = graphic;
                Graphic.raycastTarget = false;
                _layer.SetActive(false);
            }
            catch
            {
                // 创建失败时释放归属和已经创建的 Unity 对象。
                Detach();
                throw;
            }
        }

        /// <summary>移除归属并释放由此系列创建的图层。</summary>
        internal void Detach()
        {
            // 先清除引用和可见性，再销毁 Unity 图层。
            Chart = null;
            _presentationDirty = true;
            Graphic = null;
            _layerLabels = null;
            if (!_layer) return;
            _layer.SetActive(false);
            PlotChart.ReleaseLayer(_layer);
            _layer = null;
        }

        /// <summary>准备可见系列的数据并参与本轮范围收集。</summary>
        /// <param name="collector">提交阶段使用的范围收集器。</param>
        internal void PrepareForChart(ChartRangeCollector collector)
        {
            // 隐藏系列保留原始数据，范围由仍可见的系列计算。
            if (!Visible) return;

            // 布局与样式变化可以直接复用已经准备的数据。
            if (_dataDirty)
            {
                // 先清标记，准备过程中产生的新变更由下一次提交处理。
                _dataDirty = false;
                try
                {
                    // 每个系列可以有自己的排序、映射和布局数据。
                    PrepareData();
                }
                catch
                {
                    // 准备失败时保留重试所需的变更状态。
                    _dataDirty = true;
                    throw;
                }
            }

            // 轴范围始终按本次可见性重新合并。
            CollectRanges(collector);
        }

        /// <summary>向本系列的图形组件提交新画面。</summary>
        /// <param name="frame">本轮绘图的尺寸和范围。</param>
        /// <param name="allowReuse">当前尺寸和布局允许复用上次画面。</param>
        internal void Submit(ChartFrame frame, bool allowReuse = false)
        {
            // 新挂载和可见性变更都需要同步图层。
            if (!Graphic) return;
            if (allowReuse && !_presentationDirty && !RequestsAnimation && CanReusePresentation(frame)) return;

            // 先消耗本轮标记，以便保留提交回调中新产生的变更。
            _presentationDirty = false;
            _layer.SetActive(Visible);
            if (Visible) Present(frame);
        }

        /// <summary>判断屏幕坐标是否通过该系列的 uGUI 遮罩和射线过滤。</summary>
        /// <param name="point">当前鼠标在屏幕上的位置。</param>
        /// <param name="camera">Canvas 的事件相机。</param>
        /// <returns>图层可见且允许此位置进入时返回 true。</returns>
        internal bool PassesScreenFilters(Vector2 point, Camera camera)
        {
            // 使用 Graphic 的实际祖先链，支持矩形遮罩和 CanvasGroup。
            return Graphic && Graphic.Raycast(point, camera);
        }

        /// <summary>向已提交的可见系列查询指针位置。</summary>
        /// <param name="localPoint">相对于图层左下角的指针位置。</param>
        /// <param name="radius">绘图区中的命中距离。</param>
        /// <param name="hit">当前命中记录。</param>
        /// <returns>可见系列中找到命中时返回 true。</returns>
        internal bool QueryHit(Vector2 localPoint, float radius, out ChartHit hit)
        {
            // 以实际显示状态为准，排队的显隐变化在提交后生效。
            if (Graphic && Graphic.isActiveAndEnabled) return TryHit(localPoint, radius, out hit);

            // 尚未提交或已经隐藏的系列不参与。
            hit = default;
            return false;
        }
    }
}

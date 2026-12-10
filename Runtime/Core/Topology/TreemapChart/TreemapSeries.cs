using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace JH
{
    /// <summary>以层级面积和可展开节点展示聚合构成。</summary>
    /// <typeparam name="TPoint">业务层级记录类型。</typeparam>
    public sealed class TreemapSeries<TPoint> : PointSeries<TPoint> where TPoint : struct
    {
        /// <summary>限制可读的内部标题条高度。</summary>
        private const float Header = 23f;

        /// <summary>顶层与内部标签文字。</summary>
        private static readonly Color32 LabelColor = new Color32(231, 244, 251, 255);

        /// <summary>将原始数据库记录映射为层级节点。</summary>
        private readonly ITreemapMapper<TPoint> _mapper;

        /// <summary>按稳定身份保存准备完成的树节点。</summary>
        private readonly Dictionary<string, Node> _nodes = new Dictionary<string, Node>(StringComparer.Ordinal);

        /// <summary>允许并排展示的可达树根。</summary>
        private readonly List<Node> _roots = new List<Node>();

        /// <summary>保存从根可到达的广度优先顺序。</summary>
        private readonly List<Node> _ordered = new List<Node>();

        /// <summary>实际交互中可以从前向后读取的矩形。</summary>
        private readonly ChartAreaHits _areas = new ChartAreaHits();

        /// <summary>用显式栈遍历层级以支持深树。</summary>
        private readonly List<Placement> _pending = new List<Placement>();

        /// <summary>与当前树图形共用生命周期的文字。</summary>
        private ChartLabels _labels;

        /// <summary>当前需要聚焦的可选节点。</summary>
        private string _focus;

        /// <summary>聚焦一个有效子树，空值回到所有根节点。</summary>
        public string FocusId
        {
            // 当前选择独立于原始节点记录与布局计算。
            get => _focus;
            set
            {
                // 已删除节点在下一次布局中会回退到整树。
                if (string.Equals(value, _focus, StringComparison.Ordinal)) return;
                _focus = value;
                RequestRefresh();
            }
        }

        /// <summary>创建可以按业务树展示面积的系列。</summary>
        /// <param name="id">绘图区内唯一的系列标识。</param>
        /// <param name="name">供图例显示的名称。</param>
        /// <param name="mapper">源数据转换规则。</param>
        /// <param name="storage">可选原始存储。</param>
        public TreemapSeries(string id, string name, ITreemapMapper<TPoint> mapper, IList<TPoint> storage = null)
            : base(id, name, storage)
        {
            // 树的身份关系由业务结构的映射决定。
            _mapper = mapper ?? throw new ArgumentNullException(nameof(mapper));
        }

        /// <summary>为树形矩区域创建统一的标签和图形。</summary>
        /// <param name="layer">图表创建的系列根。</param>
        /// <returns>可复用的 Canvas 图形组件。</returns>
        protected override MaskableGraphic CreateGraphic(GameObject layer)
        {
            // 树层级变化时复用当前系列拥有的文字对象。
            _labels = new ChartLabels(layer.transform);
            return base.CreateGraphic(layer);
        }

        /// <summary>准备有效父子关系并自下而上汇总权重。</summary>
        protected override void PrepareData()
        {
            // 同一稳定身份最后一次有效写入决定实际树节点。
            _nodes.Clear();
            _roots.Clear();
            _ordered.Clear();
            for (int index = 0; index < Data.Count; index++)
            {
                // 空键和非法源权重不能成为显示记录。
                var raw = Data[index];
                if (_mapper.TryMap(in raw, out var value) && !string.IsNullOrWhiteSpace(value.Id) &&
                    ChartRuntimeCompatibility.IsFinite(value.Weight) && value.Weight >= 0f)
                    _nodes[value.Id] = new Node(index, value);
            }

            // 只有声明为根或能找到直接父节点的记录才能加入树。
            foreach (var node in _nodes.Values)
            {
                // 循环内部节点和游离分支无法到达任何真实树根。
                string parent = node.Value.ParentId;
                if (string.IsNullOrEmpty(parent)) _roots.Add(node);
                else if (_nodes.TryGetValue(parent, out var entry)) entry.Children.Add(node);
            }

            // 按从根向叶的顺序收集，再倒序汇总，避免依赖递归深度。
            _ordered.AddRange(_roots);
            for (int index = 0; index < _ordered.Count; index++)
            {
                // 一个节点最多只有一个父关系，已到达节点不存在环。
                var node = _ordered[index];
                node.Reachable = true;
                _ordered.AddRange(node.Children);
            }

            // 内部面积来自有效孩子的总量，避免与汇总字段重复计数。
            for (int index = _ordered.Count - 1; index >= 0; index--)
            {
                // 同一级权重降序排列，权重相同时按稳定身份排序。
                var node = _ordered[index];
                if (node.Children.Count == 0) node.Weight = node.Value.Weight;
                else
                {
                    // 不保留没有正数有效子代的分配空间。
                    foreach (var child in node.Children) node.Weight += child.Weight;
                    node.Children.Sort(Compare);
                }
            }

            // 根层级应用同样的稳定比较规则。
            _roots.Sort(Compare);
        }

        /// <summary>在长宽比合适的一组相邻矩形内布局层次。</summary>
        /// <param name="frame">当前图层可用绘图区。</param>
        protected override void Present(ChartFrame frame)
        {
            // 使用独立的布局栈建立这一帧的画面。
            var graphic = (ChartGeometryGraphic)Graphic;
            var geometry = graphic.BeginFrame();
            _labels.Begin();
            _areas.Begin();
            _pending.Clear();
            var plot = frame.PlotRect;
            var bounds = Rect.MinMaxRect(plot.xMin + 10f, plot.yMin + 10f, plot.xMax - 10f, plot.yMax - 10f);
            if (bounds.width >= 2f && bounds.height >= 2f)
            {
                // 聚焦节点可显示自己的标题，并在完整空间内展开孩子。
                if (_focus != null && _nodes.TryGetValue(_focus, out var selected) && selected.Reachable && selected.Weight > 0d)
                    _pending.Add(new Placement(selected, bounds, 0));
                else
                    PlaceChildren(_roots, bounds, 0);
            }

            // 父矩形必须先于子矩形提交，标题保留真实区域。
            while (_pending.Count != 0)
            {
                // 每一个放置结果都可以继续分配其内部可用矩形。
                int index = _pending.Count - 1;
                var placement = _pending[index];
                _pending.RemoveAt(index);
                DrawPlacement(geometry, placement);
            }

            // 可见命中在几何成功提交后一起切换。
            graphic.CommitFrame();
            _areas.Commit();
            _labels.Commit();
        }

        /// <summary>为一个节点画出实际矩形、标题并准备内部子区域。</summary>
        /// <param name="geometry">当前画面构建器。</param>
        /// <param name="placement">本节点被分配的局部矩形与深度。</param>
        private void DrawPlacement(ChartGeometry geometry, Placement placement)
        {
            // 细分过小的区域停止继续绘制，保留父节点的可交互范围。
            var box = placement.Bounds;
            if (box.width < 1f || box.height < 1f) return;
            float gap = Mathf.Min(placement.Depth == 0 ? 3f : 2f, Mathf.Min(box.width, box.height) * 0.12f);
            box = Rect.MinMaxRect(box.xMin + gap, box.yMin + gap, box.xMax - gap, box.yMax - gap);
            var node = placement.Node;
            bool leaf = node.Children.Count == 0;
            bool showLabel = box.width >= 55f && box.height >= 23f;
            var color = node.Value.Color;

            // 内部节点采用暗色底来区分聚合标题和实际叶区。
            if (!leaf) color = Color32.Lerp(color, new Color32(23, 42, 61, 255), 0.70f);
            // 使用原记录身份取得图元的独立外观。
            using (geometry.BeginElement(this, node.Value.RecordId, ChartElementRole.Cell))
                geometry.AddRect(box, color);
            var amounts = new Vector2(ChartMagnitude.ToFloat(node.Weight), node.Value.Weight);
            _areas.AddRect(box, new ChartHit(Id, node.Index, amounts, 0f, node.Value.RecordId, node.Value.Label));
            float header = showLabel && !leaf ? Header : 0f;
            if (showLabel)
            {
                // 叶节点把文字放在矩形中央，内部节点固定在顶部标题条。
                var center = new Vector2(box.center.x, leaf ? box.center.y : box.yMax - Header * 0.5f);
                _labels.Add(node.Value.Label, center, leaf ? 13f : 14f, LabelColor, box.width - 8f);
            }

            // 留出父边框及标题之后的面积由其实际子代分配。
            var inner = Rect.MinMaxRect(box.xMin + gap, box.yMin + gap, box.xMax - gap, box.yMax - gap - header);
            if (!leaf && inner.width >= 3f && inner.height >= 3f)
                PlaceChildren(node.Children, inner, placement.Depth + 1);
        }

        /// <summary>按权重将兄弟节点依次放入尽量接近正方形的长条。</summary>
        /// <param name="siblings">已经按稳定规则排序的正权重节点集合。</param>
        /// <param name="bounds">兄弟节点可共享的全部面积。</param>
        /// <param name="depth">子节点相对于当前绘图根的深度。</param>
        private void PlaceChildren(List<Node> siblings, Rect bounds, int depth)
        {
            // 子区域只由正权重兄弟分享。
            double total = 0d;
            foreach (var node in siblings) total += node.Weight;
            int first = 0;
            while (first < siblings.Count && total > 0d && bounds.width >= 1f && bounds.height >= 1f)
            {
                // 首个成员决定本条的最大权重，沿较短一侧寻找接近正方形的分组。
                double firstWeight = siblings[first].Weight;
                if (firstWeight <= 0d) break;
                double shortSide = Mathf.Min(bounds.width, bounds.height);
                double squaredSide = shortSide * shortSide;
                double areaScale = (double)bounds.width * bounds.height / total;
                double weight = firstWeight;
                double ratio = LongestRatio(squaredSide, weight * areaScale, firstWeight * areaScale, firstWeight * areaScale);
                int end = first + 1;
                while (end < siblings.Count && siblings[end].Weight > 0d)
                {
                    // 只有继续加入不会降低最差矩形品质时才延长该条。
                    double next = siblings[end].Weight;
                    double nextRatio = LongestRatio(squaredSide, (weight + next) * areaScale,
                        firstWeight * areaScale, next * areaScale);
                    if (nextRatio > ratio) break;
                    weight += next;
                    ratio = nextRatio;
                    end++;
                }

                // 当前长条只消耗对应比例的面积，剩余部分供下一轮使用。
                WriteStrip(siblings, first, end, weight, Mathf.Clamp01((float)(weight / total)), depth, ref bounds);
                total -= weight;
                first = end;
            }
        }

        /// <summary>计算当前长条内最大矩形长宽比。</summary>
        /// <param name="sideSquared">长条固定短边的平方。</param>
        /// <param name="sum">长条所有节点面积合计。</param>
        /// <param name="largest">最大成员所占面积。</param>
        /// <param name="smallest">最小成员所占面积。</param>
        /// <returns>长边除以短边得到的最坏值。</returns>
        private static double LongestRatio(double sideSquared, double sum, double largest, double smallest)
        {
            // 最大和最小面积决定长宽比两端的最坏情况。
            double sumSquared = sum * sum;
            return Math.Max(sideSquared * largest / sumSquared, sumSquared / (sideSquared * smallest));
        }

        /// <summary>将一个长条按成员比重切割成实际矩形。</summary>
        /// <param name="siblings">当前被分配的同级节点。</param>
        /// <param name="first">参与长条的首个索引。</param>
        /// <param name="end">长条最后索引之后的位置。</param>
        /// <param name="weight">这个长条的总权重。</param>
        /// <param name="fraction">长条占用剩余面积的比例。</param>
        /// <param name="depth">兄弟节点的当前深度。</param>
        /// <param name="bounds">本次分配后更新剩余区域。</param>
        private void WriteStrip(List<Node> siblings, int first, int end, double weight, float fraction, int depth,
            ref Rect bounds)
        {
            // 形状更宽时消耗左侧区域，否则从顶部消耗。
            bool vertical = bounds.width >= bounds.height;
            float edge = vertical ? bounds.xMin + bounds.width * fraction : bounds.yMax - bounds.height * fraction;
            double position = 0d;
            for (int index = first; index < end; index++)
            {
                // 所有子矩形沿条宽共用相邻边界。
                float begin = (float)(position / weight);
                position += siblings[index].Weight;
                float finish = index == end - 1 ? 1f : Mathf.Clamp01((float)(position / weight));
                var box = vertical
                    ? Rect.MinMaxRect(bounds.xMin, Mathf.Lerp(bounds.yMax, bounds.yMin, finish), edge,
                        Mathf.Lerp(bounds.yMax, bounds.yMin, begin))
                    : Rect.MinMaxRect(Mathf.Lerp(bounds.xMin, bounds.xMax, begin), edge,
                        Mathf.Lerp(bounds.xMin, bounds.xMax, finish), bounds.yMax);
                _pending.Add(new Placement(siblings[index], box, depth));
            }

            // 裁去已消费的区域，同时保留剩余部分的原始局部坐标。
            if (vertical) bounds.xMin = edge;
            else bounds.yMax = edge;
        }

        /// <summary>按布局优先级比较同一层级的节点。</summary>
        /// <param name="left">待比较的一个节点。</param>
        /// <param name="right">待比较的另一个节点。</param>
        /// <returns>重量降序且同权重时身份升序的比较结果。</returns>
        private static int Compare(Node left, Node right)
        {
            // 权重平局时绕过来源数据写入次序。
            int order = right.Weight.CompareTo(left.Weight);
            return order == 0 ? StringComparer.Ordinal.Compare(left.Value.Id, right.Value.Id) : order;
        }

        /// <summary>找到当前实际矩形覆盖的最深可见节点。</summary>
        /// <param name="localPoint">绘图区中的局部指针。</param>
        /// <param name="radius">系列通用命中容差。</param>
        /// <param name="hit">来源、聚合权重和原业务值。</param>
        /// <returns>命中任何可见层级时返回 true。</returns>
        protected override bool TryHit(Vector2 localPoint, float radius, out ChartHit hit)
        {
            // 孩子在父节点之后绘制，因此拥有重叠范围的交互优先级。
            return _areas.TryHit(localPoint, out hit);
        }

        /// <summary>一条业务记录及其准备后的拓扑。</summary>
        private sealed class Node
        {
            /// <summary>源节点索引。</summary>
            internal readonly int Index;

            /// <summary>经过基础校验的原始节点。</summary>
            internal readonly TreemapValue Value;

            /// <summary>通过唯一父身份连接的直接子代。</summary>
            internal readonly List<Node> Children = new List<Node>();

            /// <summary>该节点或其所有叶子节点的总权重。</summary>
            internal double Weight;

            /// <summary>该节点是否可以从有效树根到达。</summary>
            internal bool Reachable;

            /// <summary>为新节点建立初始状态。</summary>
            /// <param name="index">业务记录位置。</param>
            /// <param name="value">节点内容。</param>
            internal Node(int index, TreemapValue value)
            {
                // 源信息固定，聚合权重和孩子在随后统一准备。
                Index = index;
                Value = value;
            }
        }

        /// <summary>一个等待写入图面的节点区域。</summary>
        private readonly struct Placement
        {
            /// <summary>图形对应的业务节点。</summary>
            internal readonly Node Node;

            /// <summary>本层分配给节点的未裁切矩形。</summary>
            internal readonly Rect Bounds;

            /// <summary>此节点在当前可视子树中的深度。</summary>
            internal readonly int Depth;

            /// <summary>保留同一轮布局中的业务节点与有效空间。</summary>
            /// <param name="node">原始节点记录和权重。</param>
            /// <param name="bounds">待分配的局部矩形。</param>
            /// <param name="depth">实际显示深度。</param>
            internal Placement(Node node, Rect bounds, int depth)
            {
                // 布局栈以结构值记录局部区域。
                Node = node;
                Bounds = bounds;
                Depth = depth;
            }
        }
    }
}

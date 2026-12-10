using System;
using System.Collections.Generic;
using UnityEngine;

namespace JH
{
    /// <summary>用共享宽度尺度和有向流带表示节点之间的真实流量。</summary>
    /// <typeparam name="TNode">原始节点业务类型。</typeparam>
    /// <typeparam name="TLink">原始流量记录类型。</typeparam>
    public sealed class SankeySeries<TNode, TLink> : NetworkSeries<TNode, TLink>
        where TNode : struct where TLink : struct
    {
        /// <summary>组成当前节点的已解析后继边。</summary>
        private List<int>[] _outgoing = Array.Empty<List<int>>();

        /// <summary>节点从起始列的最长有效距离。</summary>
        private int[] _depth = Array.Empty<int>();

        /// <summary>当前正在处理中还未处理的流入数量。</summary>
        private int[] _indegree = Array.Empty<int>();

        /// <summary>遍历是否已到达或者已经离开节点。</summary>
        private byte[] _visit = Array.Empty<byte>();

        /// <summary>可参与有向无环流向的边。</summary>
        private bool[] _accepted = Array.Empty<bool>();

        /// <summary>按图层的列号组织现有节点。</summary>
        private readonly List<List<int>> _columns = new List<List<int>>();

        /// <summary>准备阶段复用的深度优先遍历栈。</summary>
        private readonly Stack<(int Node, int Cursor)> _stack = new Stack<(int Node, int Cursor)>();

        /// <summary>准备有向无环图的层级队列。</summary>
        private readonly Queue<int> _ready = new Queue<int>();

        /// <summary>某节点参与显示的实际流入总量。</summary>
        private double[] _inputs = Array.Empty<double>();

        /// <summary>某节点参与显示的实际流出总量。</summary>
        private double[] _outputs = Array.Empty<double>();

        /// <summary>各节点相对所在列的由下到上顺序。</summary>
        private float[] _verticalOrder = Array.Empty<float>();

        /// <summary>按起点与对侧位置排序的有效关系。</summary>
        private readonly List<int> _sourceOrder = new List<int>();

        /// <summary>按终点与对侧位置排序的有效关系。</summary>
        private readonly List<int> _targetOrder = new List<int>();

        /// <summary>各流带在起点矩形内部的底边位置。</summary>
        private float[] _linkStart = Array.Empty<float>();

        /// <summary>各流带在终点矩形内部的底边位置。</summary>
        private float[] _linkEnd = Array.Empty<float>();

        /// <summary>当前画面中每个节点的局部矩形。</summary>
        private Rect[] _rects = Array.Empty<Rect>();

        /// <summary>各节点从底部已分配的输入流带位置。</summary>
        private float[] _inputEdges = Array.Empty<float>();

        /// <summary>各节点从底部已分配的输出流带位置。</summary>
        private float[] _outputEdges = Array.Empty<float>();

        /// <summary>这轮准备阶段排除的循环关系数量。</summary>
        public int SkippedCycleLinkCount { get; private set; }

        /// <summary>创建由节点和独立关系表描述的流量图。</summary>
        /// <param name="id">绘图区内稳定系列标识。</param>
        /// <param name="name">图例显示名称。</param>
        /// <param name="mapper">节点与流量记录转换规则。</param>
        /// <param name="storage">可选的原始节点存储。</param>
        public SankeySeries(string id, string name, INetworkMapper<TNode, TLink> mapper, IList<TNode> storage = null)
            : base(id, name, mapper, storage)
        {
        }

        /// <summary>读取网络并准备无环流向、每列的节点及其实际业务总量。</summary>
        protected override void PrepareNetwork()
        {
            // 先准备各个节点的输入缓冲和流向列表。
            int count = Vertices.Count;
            EnsureCapacity(count, Connections.Count);
            Array.Clear(_depth, 0, count);
            Array.Clear(_indegree, 0, count);
            Array.Clear(_visit, 0, count);
            Array.Clear(_inputs, 0, count);
            Array.Clear(_outputs, 0, count);
            Array.Clear(_accepted, 0, Connections.Count);
            for (int index = 0; index < count; index++) _outgoing[index].Clear();
            for (int index = 0; index < Connections.Count; index++) _outgoing[Connections[index].From].Add(index);

            // 从稳定节点顺序排除会形成环的边，再计算合法流量。
            ExcludeBackEdges(count);
            for (int index = 0; index < Connections.Count; index++)
            {
                // 出入总量采用双精度并排除无法形成向右流量的边。
                if (!_accepted[index]) continue;
                var edge = Connections[index];
                _indegree[edge.To]++;
                _outputs[edge.From] += edge.Value.Weight;
                _inputs[edge.To] += edge.Value.Weight;
            }

            // 最长有效路径决定节点列，所有有效关系均指向更右侧。
            int columns = AssignDepth(count);
            while (_columns.Count < columns) _columns.Add(new List<int>());
            foreach (var column in _columns) column.Clear();
            for (int index = 0; index < count; index++) _columns[_depth[index]].Add(index);
            SortEdges(columns);
        }

        /// <summary>为真实有效关系保留两端的上下排列顺序。</summary>
        /// <param name="columns">拓扑分配的实际列数。</param>
        private void SortEdges(int columns)
        {
            // 使用各列的相对位置安排带宽端点，减少单个节点两侧的可避免交叉。
            for (int index = 0; index < columns; index++)
            {
                // 当前列顶部节点拥有较大的归一化顺序。
                var column = _columns[index];
                for (int row = 0; row < column.Count; row++)
                    _verticalOrder[column[row]] = 1f - (row + 0.5f) / column.Count;
            }

            // 两端单独排序。同一对端点的平行关系按原始顺序分配。
            _sourceOrder.Clear();
            _targetOrder.Clear();
            for (int index = 0; index < Connections.Count; index++)
            {
                // 已剔除的环边不占据任何节点高度。
                if (!_accepted[index]) continue;
                _sourceOrder.Add(index);
                _targetOrder.Add(index);
            }
            _sourceOrder.Sort(CompareSources);
            _targetOrder.Sort(CompareTargets);
        }

        /// <summary>按原始起点及目标顺序排列出边。</summary>
        /// <param name="first">第一条有效关系的索引。</param>
        /// <param name="second">另一条关系的索引。</param>
        /// <returns>出边依实际目标排列的顺序。</returns>
        private int CompareSources(int first, int second)
        {
            // 同起点的边根据真实终点在其列内的位置排列。
            var a = Connections[first];
            var b = Connections[second];
            int order = a.From.CompareTo(b.From);
            if (order == 0) order = _verticalOrder[a.To].CompareTo(_verticalOrder[b.To]);
            return order == 0 ? first.CompareTo(second) : order;
        }

        /// <summary>按照原始终点及起始位置排列入边。</summary>
        /// <param name="first">第一条关系的索引。</param>
        /// <param name="second">另一条关系的索引。</param>
        /// <returns>入边按起点顺序排列的结果。</returns>
        private int CompareTargets(int first, int second)
        {
            // 同一终点的边根据起点在其列内的位置排列。
            var a = Connections[first];
            var b = Connections[second];
            int order = a.To.CompareTo(b.To);
            if (order == 0) order = _verticalOrder[a.From].CompareTo(_verticalOrder[b.From]);
            return order == 0 ? first.CompareTo(second) : order;
        }

        /// <summary>扩大布局工作区以容纳本次拓扑的实际规模。</summary>
        /// <param name="nodes">有效节点数量。</param>
        /// <param name="edges">有效端点连接数量。</param>
        private void EnsureCapacity(int nodes, int edges)
        {
            // 仅在新图规模超过既有容量时分配。
            if (_accepted.Length < edges)
            {
                // 拓扑有效性和两端几何都使用同一关系索引。
                _accepted = new bool[edges];
                _linkStart = new float[edges];
                _linkEnd = new float[edges];
            }

            // 节点工作区保留原规模，避免只增加关系时重新分配。
            if (_depth.Length >= nodes) return;
            Array.Resize(ref _outgoing, nodes);
            for (int index = _depth.Length; index < nodes; index++) _outgoing[index] = new List<int>();
            _depth = new int[nodes];
            _indegree = new int[nodes];
            _visit = new byte[nodes];
            _inputs = new double[nodes];
            _outputs = new double[nodes];
            _verticalOrder = new float[nodes];
            _rects = new Rect[nodes];
            _inputEdges = new float[nodes];
            _outputEdges = new float[nodes];
        }

        /// <summary>以确定性深度优先顺序识别会回到活动路径的连接。</summary>
        /// <param name="count">可用于检查的有效节点数量。</param>
        private void ExcludeBackEdges(int count)
        {
            // 显式栈避免有深链或意外环时占用运行时调用栈。
            SkippedCycleLinkCount = 0;
            _stack.Clear();
            for (int root = 0; root < count; root++)
            {
                // 按稳定节点顺序遍历所有连通分量。
                if (_visit[root] != 0) continue;
                _visit[root] = 1;
                _stack.Push((root, 0));
                while (_stack.Count != 0)
                {
                    // 保留每一个活跃节点已经处理的出边序号。
                    var cursor = _stack.Pop();
                    var outgoing = _outgoing[cursor.Node];
                    if (cursor.Cursor == outgoing.Count)
                    {
                        // 离开节点后，其他路径仍可合法连接到它。
                        _visit[cursor.Node] = 2;
                        continue;
                    }

                    // 下次返回这里继续检查尚未读取的出边。
                    int index = outgoing[cursor.Cursor];
                    int next = Connections[index].To;
                    _stack.Push((cursor.Node, cursor.Cursor + 1));
                    if (_visit[next] == 1)
                    {
                        // 指向当前路径的祖先或自身将形成循环。
                        SkippedCycleLinkCount++;
                        continue;
                    }

                    // 指向未打开或已结束分支的连接可参与流量。
                    _accepted[index] = true;
                    if (_visit[next] != 0) continue;
                    _visit[next] = 1;
                    _stack.Push((next, 0));
                }
            }
        }

        /// <summary>按无环流向计算每节点的横向列号。</summary>
        /// <param name="count">有效节点数量。</param>
        /// <returns>所需的非空列数。</returns>
        private int AssignDepth(int count)
        {
            // 入度为零的端点位于第一列。
            _ready.Clear();
            for (int index = 0; index < count; index++)
                if (_indegree[index] == 0) _ready.Enqueue(index);
            int maximum = 0;
            while (_ready.Count != 0)
            {
                // 一条关系允许跨多列，所有入边处理后节点列索引最终确定。
                int from = _ready.Dequeue();
                foreach (int index in _outgoing[from])
                {
                    // 忽略已确认无法参与无环流向的关系。
                    if (!_accepted[index]) continue;
                    int to = Connections[index].To;
                    _depth[to] = Math.Max(_depth[to], _depth[from] + 1);
                    maximum = Math.Max(maximum, _depth[to]);
                    if (--_indegree[to] == 0) _ready.Enqueue(to);
                }
            }

            // 没有有效节点时图层仍可以正常提交空网格。
            return count == 0 ? 0 : maximum + 1;
        }

        /// <summary>按面板尺寸画出节点矩形和守恒宽度的流带。</summary>
        /// <param name="frame">当前 Canvas 绘图区。</param>
        /// <param name="geometry">当前系列构造几何的缓冲。</param>
        protected override void DrawNetwork(ChartFrame frame, ChartGeometry geometry)
        {
            // 实际布局需要留出标签和面板边缘空间。
            var plot = frame.PlotRect;
            float horizontal = Mathf.Min(41f, plot.width * 0.12f);
            var bounds = Rect.MinMaxRect(plot.xMin + horizontal, plot.yMin + 19f, plot.xMax - horizontal, plot.yMax - 19f);
            if (bounds.width <= 2f || bounds.height <= 2f || Vertices.Count == 0) return;
            int columns = 0;
            int maximum = 1;
            foreach (var column in _columns)
            {
                // 空尾列来自可复用缓冲，不占用当前绘图区的横向空间。
                if (column.Count == 0) break;
                columns++;
                maximum = Math.Max(maximum, column.Count);
            }

            // 在各列中采用统一的垂直数值尺度。
            float gap = Mathf.Min(11f, bounds.height * 0.33f / maximum);
            float isolated = Mathf.Min(10f, bounds.height * 0.37f / maximum);
            double scale = GetSharedScale(bounds.height, gap, isolated, columns);
            float step = columns > 1 ? bounds.width / (columns - 1) : bounds.width;
            float width = Mathf.Min(24f, step * 0.28f);
            ArrangeColumns(bounds, gap, isolated, scale, width, columns);

            // 分配两端各自的显示高度，再提交曲线流带和顶层节点。
            PlaceFlows(scale);
            foreach (int index in _sourceOrder)
            {
                // 整条流带都绑定到一条独立的有向关系记录。
                using (geometry.BeginElement(this, Connections[index].Value.RecordId, ChartElementRole.Link))
                    DrawFlow(geometry, index, scale);
            }
            for (int index = 0; index < Vertices.Count; index++)
            {
                // 流量值与节点命中结果各自保留业务源的来源。
                var vertex = Vertices[index];
                var box = _rects[index];
                // 使用原记录身份取得图元的独立外观。
                using (geometry.BeginElement(this, vertex.Value.RecordId, ChartElementRole.Node))
                    geometry.AddRect(box, vertex.Value.Color);
                var value = new Vector2(ChartMagnitude.ToFloat(_inputs[index]), ChartMagnitude.ToFloat(_outputs[index]));
                Areas.AddRect(box, NodeHit(vertex, value));
                if (box.height >= 14f && step >= 111f)
                {
                    // 尾列标签靠内放置，避免越出画布。
                    float shift = _depth[index] == columns - 1 && columns > 1 ? -49f : 49f;
                    LayerLabels.Add(vertex.Value.Label, box.center + Vector2.right * shift, 12f,
                        new Color32(239, 248, 254, 255), 72f, recordId: vertex.Value.RecordId);
                }
            }
        }

        /// <summary>找出所有节点都能在本列显示的共同单位换算。</summary>
        /// <param name="height">允许使用的竖直画面高度。</param>
        /// <param name="gap">同列节点之间的共同间隔。</param>
        /// <param name="isolated">无关系节点保留的显示高度。</param>
        /// <param name="columns">非空列数量。</param>
        /// <returns>每个流量单位可以消耗的实际高度。</returns>
        private double GetSharedScale(float height, float gap, float isolated, int columns)
        {
            // 取最需要空间的列作为统一尺度上限。
            double scale = double.PositiveInfinity;
            for (int index = 0; index < columns; index++)
            {
                // 节点能容纳自身全部流入和流出中的较大者。
                var column = _columns[index];
                double sum = 0d;
                int empty = 0;
                foreach (int node in column)
                {
                    // 没有实际流量的独立节点保留有限的展示区域。
                    double amount = Math.Max(_inputs[node], _outputs[node]);
                    sum += amount;
                    if (amount <= 0d) empty++;
                }
                if (sum > 0d)
                    scale = Math.Min(scale, Math.Max(0, height - gap * (column.Count - 1) - isolated * empty) / sum);
            }

            // 完全由孤立节点组成的画面不使用流量尺度。
            return ChartRuntimeCompatibility.IsFinite(scale) ? scale : 0d;
        }

        /// <summary>在各列中安排实际节点及曲线的两个侧边。</summary>
        /// <param name="bounds">当前图种可用的局部矩形。</param>
        /// <param name="gap">节点之间的垂直间隔。</param>
        /// <param name="isolated">没有流量时的显示高度。</param>
        /// <param name="scale">统一流量换算单位。</param>
        /// <param name="width">各个节点共同的横向宽度。</param>
        /// <param name="columns">当前非空列数。</param>
        private void ArrangeColumns(Rect bounds, float gap, float isolated, double scale, float width, int columns)
        {
            // 同列的节点组整体居中，空位均分给两侧。
            for (int index = 0; index < columns; index++)
            {
                // 先计算对应真实层的横向中心和纵向总量。
                var column = _columns[index];
                float x = columns == 1 ? bounds.center.x :
                    Mathf.Lerp(bounds.xMin, bounds.xMax, (float)index / (columns - 1));
                float used = gap * (column.Count - 1);
                foreach (int node in column)
                {
                    // 一列内部采用同一个换算和孤立节点规则。
                    double amount = Math.Max(_inputs[node], _outputs[node]);
                    used += amount > 0d ? (float)(scale * amount) : isolated;
                }

                // 当前节点的进出边从各自对齐的底部中心开始分配。
                float y = bounds.center.y + used * 0.5f;
                foreach (int node in column)
                {
                    // 不同入出总量预留平衡空白，保持每条流带两端等宽。
                    double amount = Math.Max(_inputs[node], _outputs[node]);
                    float height = amount > 0d ? (float)(scale * amount) : isolated;
                    var rect = new Rect(x - width * 0.5f, y - height, width, height);
                    _rects[node] = rect;
                    _inputEdges[node] = rect.yMin + (height - (float)(_inputs[node] * scale)) * 0.5f;
                    _outputEdges[node] = rect.yMin + (height - (float)(_outputs[node] * scale)) * 0.5f;
                    y -= height + gap;
                }
            }
        }

        /// <summary>按当前尺度给每条有效关系分配两端的位置。</summary>
        /// <param name="scale">统一流量换算单位。</param>
        private void PlaceFlows(double scale)
        {
            // 从节点底部开始逐一堆放已经排序的出口。
            foreach (int index in _sourceOrder)
            {
                // 每条边完整保留其真实重量对应的区间。
                var edge = Connections[index];
                _linkStart[index] = _outputEdges[edge.From];
                _outputEdges[edge.From] += (float)(edge.Value.Weight * scale);
            }

            // 入边采用独立的源节点顺序，但厚度保持同一个尺度。
            foreach (int index in _targetOrder)
            {
                // 复用同样的方向与厚度，保留实际可见边界。
                var edge = Connections[index];
                _linkEnd[index] = _inputEdges[edge.To];
                _inputEdges[edge.To] += (float)(edge.Value.Weight * scale);
            }
        }

        /// <summary>将一条关系铺在两个矩形之间并保持厚度。</summary>
        /// <param name="geometry">当前图层输出的几何。</param>
        /// <param name="index">已验证的有向流量索引。</param>
        /// <param name="scale">整个图共享的权重尺度。</param>
        private void DrawFlow(ChartGeometry geometry, int index, double scale)
        {
            // 两端使用完全相同的厚度，由真实流量计算。
            var edge = Connections[index];
            float height = (float)(edge.Value.Weight * scale);
            if (height <= 0f) return;
            float left = _rects[edge.From].xMax;
            float right = _rects[edge.To].xMin;
            if (right <= left) return;
            float start = _linkStart[index];
            float end = _linkEnd[index];
            var color = edge.Value.Color ?? Vertices[edge.From].Value.Color;
            if (!edge.Value.Color.HasValue) color.a = (byte)(color.a * 0.55f);
            var value = new Vector2(edge.Value.Weight, (float)(edge.Value.Weight / _outputs[edge.From]));
            var hit = LinkHit(edge, value);

            // 采样平滑曲线，保持横向前进与可点击流带的对应。
            var previous = new Vector2(left, start);
            var rise = Vector2.up * height;
            int steps = Mathf.Clamp(Mathf.CeilToInt((right - left) * 0.04f), 8, 34);
            for (int step = 1; step <= steps; step++)
            {
                // 上下两边共享同一条曲线，只相差真实流带厚度。
                float t = (float)step / steps;
                var next = new Vector2(Mathf.Lerp(left, right, t), Mathf.Lerp(start, end, t * t * (3f - 2f * t)));
                geometry.AddQuad(previous, previous + rise, next + rise, next, color);
                Areas.AddQuad(previous, previous + rise, next + rise, next, hit);
                previous = next;
            }
        }
    }
}

using System;
using System.Collections.Generic;
using UnityEngine;

namespace JH
{
    /// <summary>绘制可定位、可自动排列且支持拾取的关系网络。</summary>
    /// <typeparam name="TNode">业务节点类型。</typeparam>
    /// <typeparam name="TLink">业务端点关系类型。</typeparam>
    public sealed class GraphSeries<TNode, TLink> : NetworkSeries<TNode, TLink>
        where TNode : struct where TLink : struct
    {
        /// <summary>控制成对排斥计算的规模。</summary>
        private const int ForceLimit = 192;

        /// <summary>固定位置采用归一化局部绘图区单位。</summary>
        private Dictionary<string, Vector2> _fixed = new Dictionary<string, Vector2>(StringComparer.Ordinal);

        /// <summary>节点布局的位置和短期迭代位移。</summary>
        private Vector2[] _positions = Array.Empty<Vector2>();

        /// <summary>固定节点在自动布局中保持位置。</summary>
        private bool[] _pinned = Array.Empty<bool>();

        /// <summary>力学布局用到的临时位移。</summary>
        private Vector2[] _movement = Array.Empty<Vector2>();

        /// <summary>每个节点连接的有效边数。</summary>
        private int[] _degrees = Array.Empty<int>();

        /// <summary>节点在当前面板中的局部位置。</summary>
        private Vector2[] _local = Array.Empty<Vector2>();

        /// <summary>每对节点的平行边顺序和数量。</summary>
        private readonly Dictionary<ulong, (int Total, int Seen)> _parallel = new Dictionary<ulong, (int Total, int Seen)>();

        /// <summary>平行边的曲率次序。</summary>
        private float[] _offsets = Array.Empty<float>();

        /// <summary>未固定节点默认按圆周初始化。</summary>
        private GraphLayout _layout = GraphLayout.ForceDirected;

        /// <summary>当前布局是否绘制指向目标的箭头。</summary>
        private bool _directed;

        /// <summary>选择自动布局及关系方向的显示规则。</summary>
        /// <param name="layout">用于未固定节点的自动布局。</param>
        /// <param name="directed">是否在有效端点绘制方向箭头。</param>
        public void SetLayout(GraphLayout layout, bool directed)
        {
            // 图形方向不需要重复计算数据，布局策略变化才重新准备。
            if (layout < GraphLayout.Circular || layout > GraphLayout.ForceDirected)
                throw new ArgumentOutOfRangeException(nameof(layout));
            _directed = directed;
            if (_layout == layout) RequestRefresh();
            else
            {
                // 已有业务数据用新的布局策略重新组织。
                _layout = layout;
                InvalidateData();
            }
        }

        /// <summary>设置由业务决定的节点位置，其他节点继续自动布局。</summary>
        /// <param name="positions">归一化位置映射，空值清除全部固定位置。</param>
        public void SetPositions(IReadOnlyDictionary<string, Vector2> positions)
        {
            // 先检查完整配置，以便遇到错误时保留可用位置映射。
            var copy = new Dictionary<string, Vector2>(StringComparer.Ordinal);
            if (positions != null)
            {
                // 未注册节点的位置可预先写入，以便后续添加数据。
                foreach (var item in positions)
                {
                    // 归一化坐标必须位于布局区域内部。
                    var value = item.Value;
                    if (string.IsNullOrWhiteSpace(item.Key) || !ChartRuntimeCompatibility.IsFinite(value.x) || !ChartRuntimeCompatibility.IsFinite(value.y) ||
                        value.x < 0f || value.x > 1f || value.y < 0f || value.y > 1f)
                        throw new ArgumentOutOfRangeException(nameof(positions));
                    copy.Add(item.Key, value);
                }
            }

            // 布局重新计算时不会读取调用方随后改动的输入。
            _fixed = copy;
            InvalidateData();
        }

        /// <summary>创建接受独立节点与边记录的网络图。</summary>
        /// <param name="id">稳定系列标识。</param>
        /// <param name="name">图例的显示名称。</param>
        /// <param name="mapper">读取两种业务结构的规则。</param>
        /// <param name="storage">可选的原始节点存储。</param>
        public GraphSeries(string id, string name, INetworkMapper<TNode, TLink> mapper, IList<TNode> storage = null)
            : base(id, name, mapper, storage)
        {
        }

        /// <summary>预先计算节点和边的布局次序。</summary>
        protected override void PrepareNetwork()
        {
            // 复用最近一次工作区，避免尺寸变化时重跑节点算法。
            int count = Vertices.Count;
            if (_positions.Length < count)
            {
                // 平行数组使用处于同一代的稠密节点索引。
                _positions = new Vector2[count];
                _pinned = new bool[count];
                _degrees = new int[count];
                _movement = new Vector2[count];
                _local = new Vector2[count];
            }
            if (_offsets.Length < Connections.Count) _offsets = new float[Connections.Count];

            // 自动布局从稳定的圆形位置开始，固定节点优先使用明确位置。
            Array.Clear(_degrees, 0, count);
            bool movable = false;
            for (int index = 0; index < count; index++)
            {
                // 单节点放在中心，多个节点沿顺时针方向层次展开。
                _pinned[index] = _fixed.TryGetValue(Vertices[index].Value.Id, out var position);
                movable |= !_pinned[index];
                _positions[index] = _pinned[index] ? position : count == 1 ? Vector2.one * 0.5f :
                    Vector2.one * 0.5f + RadialMath.Direction(90f - 360f * index / count) * 0.43f;
            }

            // 预先收集成对关系，给平行边独立的可见曲率。
            _parallel.Clear();
            foreach (var edge in Connections)
            {
                // 度数参与节点大小，同一个自环只计一次节点关系。
                _degrees[edge.From]++;
                if (edge.To != edge.From) _degrees[edge.To]++;
                ulong key = Pair(edge);
                _parallel.TryGetValue(key, out var record);
                _parallel[key] = (record.Total + 1, 0);
            }
            for (int index = 0; index < Connections.Count; index++)
            {
                // 两个方向按同一个无向配对预留曲率。
                ulong key = Pair(Connections[index]);
                var record = _parallel[key];
                _offsets[index] = record.Total <= 1 ? 0f :
                    (record.Seen / (record.Total - 1f) - 0.5f) * Mathf.Min(56f, (record.Total - 1f) * 14f);
                _parallel[key] = (record.Total, record.Seen + 1);
            }

            // 大规模图使用稳定圆形布局，限制成对力学求解的开销。
            if (movable && _layout == GraphLayout.ForceDirected && count > 1 && count <= ForceLimit) Settle(count);
        }

        /// <summary>在固定次数内对可移动节点应用排斥力和关系吸引力。</summary>
        /// <param name="count">已准备的真实节点数量。</param>
        private void Settle(int count)
        {
            // 稳定的顺序和固定迭代次数带来可复现的布局。
            for (int step = 0; step < 30; step++)
            {
                // 先计算所有成对排斥，再计算各个真实关系。
                Array.Clear(_movement, 0, count);
                for (int left = 0; left < count; left++)
                {
                    // 固定节点仍给其他节点提供排斥力。
                    for (int right = left + 1; right < count; right++)
                    {
                        // 距离过小时使用稳定方向，防止重合节点永久粘连。
                        var offset = _positions[left] - _positions[right];
                        float squared = offset.sqrMagnitude;
                        var direction = squared > 0.000001f ? offset / Mathf.Sqrt(squared) :
                            RadialMath.Direction((left * 37f + right * 73f) % 360f);
                        var force = direction * (0.00078f / Mathf.Max(0.018f, squared));
                        _movement[left] += force;
                        _movement[right] -= force;
                    }
                }

                // 真实关系收敛到适中的节点间距，外侧节点保持在边界内。
                foreach (var edge in Connections)
                {
                    // 自环不会改变该节点的自动位置。
                    var offset = _positions[edge.To] - _positions[edge.From];
                    float length = offset.magnitude;
                    if (length < 0.0001f) continue;
                    var force = offset * ((length - 0.32f) * 0.07f / length);
                    _movement[edge.From] += force;
                    _movement[edge.To] -= force;
                }

                // 逐步降低单轮位移，固定节点完全不移动。
                float limit = Mathf.Lerp(0.055f, 0.008f, step / 29f);
                for (int index = 0; index < count; index++)
                {
                    // 轻微向中心聚合，并把剩余运动约束在有限显示区。
                    if (_pinned[index]) continue;
                    var center = (Vector2.one * 0.5f - _positions[index]) * 0.026f;
                    var next = _positions[index] + Vector2.ClampMagnitude(_movement[index] + center, limit);
                    _positions[index] = new Vector2(Mathf.Clamp01(next.x), Mathf.Clamp01(next.y));
                }
            }
        }

        /// <summary>根据身份配对生成与关系方向无关的索引键。</summary>
        /// <param name="edge">需要成对计算的真实连接。</param>
        /// <returns>能区分两个稠密端点的键。</returns>
        private static ulong Pair(Edge edge)
        {
            // 两个三十二位端点都参与键计算。
            return ((ulong)(uint)Math.Min(edge.From, edge.To) << 32) | (uint)Math.Max(edge.From, edge.To);
        }

        /// <summary>以实际局部位置提交关系、箭头、节点及可用标签。</summary>
        /// <param name="frame">当前绘图边界。</param>
        /// <param name="geometry">准备提交的 Canvas 几何。</param>
        protected override void DrawNetwork(ChartFrame frame, ChartGeometry geometry)
        {
            // 保留边缘余量给尺寸较大节点、自环和下方名称。
            var plot = frame.PlotRect;
            float inset = Mathf.Min(39f, Mathf.Min(plot.width, plot.height) * 0.12f);
            var rect = Rect.MinMaxRect(plot.xMin + inset, plot.yMin + inset, plot.xMax - inset, plot.yMax - inset);
            if (rect.width < 3f || rect.height < 3f) return;
            for (int index = 0; index < Vertices.Count; index++)
                _local[index] = rect.min + Vector2.Scale(rect.size, _positions[index]);

            // 先输出全部关系，让画在最上层的节点拥有拾取优先级。
            for (int index = 0; index < Connections.Count; index++)
            {
                // 一条边的曲线与箭头共用同一图元外观。
                var edge = Connections[index];
                using (geometry.BeginElement(this, edge.Value.RecordId, ChartElementRole.Link))
                    DrawEdge(geometry, edge, _offsets[index], inset);
            }
            for (int index = 0; index < Vertices.Count; index++)
            {
                // 每个节点的拾取跟随真实圆形与原始记录。
                var vertex = Vertices[index];
                var center = _local[index];
                float size = Radius(index, inset);
                var hit = NodeHit(vertex, new Vector2(_degrees[index], 0));
                // 使用原记录身份取得图元的独立外观。
                using (geometry.BeginElement(this, vertex.Value.RecordId, ChartElementRole.Node))
                    geometry.AddSector(center, 0, size, 0, 360, vertex.Value.Color);
                Areas.AddRegularPolygon(center, size, 32, hit);
                // 文字和节点使用同一记录，更新布局后保留该节点的独立外观。
                if (Vertices.Count <= 38 && inset >= 15f)
                    LayerLabels.Add(vertex.Value.Label, center - Vector2.up * (size + 12f), 12f,
                        new Color32(223, 238, 249, 255), 91f, recordId: vertex.Value.RecordId);
            }
        }

        /// <summary>输出一条能区分方向与平行关系的实际路径。</summary>
        /// <param name="geometry">当前图层构造器。</param>
        /// <param name="edge">要呈现的原始边。</param>
        /// <param name="bend">为同端点关系分配的曲率。</param>
        /// <param name="inset">可供节点和曲线使用的空间。</param>
        private void DrawEdge(ChartGeometry geometry, Edge edge, float bend, float inset)
        {
            // 节点之间的关系具有独立颜色、线宽和可见身份。
            var from = _local[edge.From];
            var to = _local[edge.To];
            var hit = LinkHit(edge, new Vector2(edge.Value.Weight, 0));
            var color = edge.Value.Color ?? new Color32(105, 161, 191, 180);
            float width = Mathf.Min(inset * 0.24f, 1.8f + Mathf.Min(4.2f, Mathf.Log(1f + edge.Value.Weight) * 0.64f));
            float startRadius = Radius(edge.From, inset);
            float endRadius = Radius(edge.To, inset);
            if (edge.From == edge.To)
            {
                // 自环位于该节点上方，并在两端与圆形相连。
                float loop = Mathf.Min(inset * 0.45f, startRadius * 0.7f + Mathf.Abs(bend) * 0.12f);
                var origin = from + new Vector2(Mathf.Clamp(bend, -inset, inset) * 0.28f, startRadius + loop * 0.4f);
                var old = origin + RadialMath.Direction(-45f) * loop;
                for (int step = 1; step <= 15; step++)
                {
                    // 画开口朝下的圆弧以留出节点覆盖的底部。
                    var current = origin + RadialMath.Direction(-45f + 270f * step / 15f) * loop;
                    Areas.DrawStroke(geometry, old, current, width, color, hit);
                    old = current;
                }
                return;
            }

            // 只有两个不重合节点才有可区分的关系线。
            var between = to - from;
            float span = between.magnitude;
            if (span <= startRadius + endRadius) return;
            var heading = between / span;
            var normal = new Vector2(-heading.y, heading.x) * (edge.From < edge.To ? 1 : -1);
            var control = (from + to) * 0.5f + normal * Mathf.Clamp(bend, -inset, inset);
            var begin = from + (control - from).normalized * startRadius;
            var finish = to + (control - to).normalized * endRadius;
            var previous = begin;
            int steps = bend == 0f ? 1 : 12;
            for (int step = 1; step <= steps; step++)
            {
                // 曲线和它的点击形状共用逐段采样。
                float t = (float)step / steps;
                var next = Vector2.Lerp(Vector2.Lerp(begin, control, t), Vector2.Lerp(control, finish, t), t);
                Areas.DrawStroke(geometry, previous, next, width, color, hit);
                previous = next;
            }

            // 箭头与最后一段曲线保持相同朝向。
            if (!_directed) return;
            var aim = (finish - control).normalized;
            var side = new Vector2(-aim.y, aim.x);
            var root = finish - aim * Mathf.Min(inset * 0.32f, 9f);
            var a = root + side * Mathf.Max(2.8f, width);
            var b = root - side * Mathf.Max(2.8f, width);
            geometry.AddTriangle(a, b, finish, color);
            Areas.AddTriangle(a, b, finish, hit);
        }

        /// <summary>根据关系数量和画面尺寸决定当前节点半径。</summary>
        /// <param name="index">当前节点的稠密位置。</param>
        /// <param name="inset">当前画面允许的边缘余量。</param>
        /// <returns>可用于当前节点几何和端点裁切的半径。</returns>
        private float Radius(int index, float inset)
        {
            // 大度数节点适当突出，仍保留与边缘的清晰间距。
            return Mathf.Min(inset * 0.46f, 6f + Mathf.Min(9f, Mathf.Sqrt(_degrees[index]) * 2.3f));
        }
    }
}

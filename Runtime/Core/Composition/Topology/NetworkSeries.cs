using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using UnityEngine;
using UnityEngine.UI;

namespace JChart
{
    /// <summary>共享节点与关系的独立输入、解析和拾取来源。</summary>
    /// <typeparam name="TNode">原始业务节点类型。</typeparam>
    /// <typeparam name="TLink">原始业务关系类型。</typeparam>
    public abstract class NetworkSeries<TNode, TLink> : PointSeries<TNode>
        where TNode : struct where TLink : struct
    {
        /// <summary>业务节点和关系的映射规则。</summary>
        private readonly INetworkMapper<TNode, TLink> _mapper;

        /// <summary>原始关系的独立有序集合。</summary>
        private readonly List<TLink> _links = new List<TLink>();

        /// <summary>调用方可以持续读取的关系列表视图。</summary>
        private readonly ReadOnlyCollection<TLink> _linkView;

        /// <summary>读取一次批量关系时使用的独立暂存。</summary>
        private readonly List<TLink> _pending = new List<TLink>();

        /// <summary>禁止枚举源关系期间重新写入当前关系。</summary>
        private bool _reading;

        /// <summary>按稳定端点身份映射到当前图的稠密索引。</summary>
        private readonly Dictionary<string, int> _indices = new Dictionary<string, int>(StringComparer.Ordinal);

        /// <summary>可见图面使用的只读业务关系来源。</summary>
        public IReadOnlyList<TLink> Links => _linkView;

        /// <summary>经过解析后的节点，使用稠密索引供布局访问。</summary>
        private protected List<Vertex> Vertices { get; } = new List<Vertex>();

        /// <summary>通过端点和权重校验的关系集合。</summary>
        private protected List<Edge> Connections { get; } = new List<Edge>();

        /// <summary>与实际提交图形使用相同几何的拾取面片。</summary>
        private protected ChartAreaHits Areas { get; } = new ChartAreaHits();

        /// <summary>复用当前网络图的文字组。</summary>
        private protected ChartLabels Labels { get; private set; }

        /// <summary>为同一形态的拓扑输入建立准备生命周期。</summary>
        /// <param name="id">图表内稳定系列标识。</param>
        /// <param name="name">图例使用的名称。</param>
        /// <param name="mapper">读取两种业务记录的规则。</param>
        /// <param name="storage">可选的原始节点存储。</param>
        protected NetworkSeries(string id, string name, INetworkMapper<TNode, TLink> mapper, IList<TNode> storage)
            : base(id, name, storage)
        {
            // 关系存储独立于节点集合，索引分别进入拾取记录。
            _mapper = mapper ?? throw new ArgumentNullException(nameof(mapper));
            _linkView = _links.AsReadOnly();
        }

        /// <summary>追加一条具有明确端点的原始关系。</summary>
        /// <param name="link">来自业务的关系。</param>
        public void AddLink(TLink link)
        {
            // 端点存在性将在节点与关系一同准备时检查。
            if (_reading) throw new InvalidOperationException("当前正在读取关系批次。");
            _links.Add(link);
            InvalidateData();
        }

        /// <summary>将关系集合替换成新的完整快照。</summary>
        /// <param name="links">关系的完整原始输入。</param>
        public void SetLinks(IEnumerable<TLink> links)
        {
            // 输入完全读取之后才改动当前可用存储。
            if (links is null) throw new ArgumentNullException(nameof(links));
            if (_reading) throw new InvalidOperationException("当前正在读取关系批次。");
            _reading = true;
            try
            {
                // 暂存允许直接读取调用方拿到的当前关系视图。
                foreach (var link in links) _pending.Add(link);
                _links.Clear();
                _links.AddRange(_pending);
                InvalidateData();
            }
            finally
            {
                // 枚举失败时下一次更新仍可以使用同一个暂存列表。
                _pending.Clear();
                _reading = false;
            }
        }

        /// <summary>安装网络图关联的文字池。</summary>
        /// <param name="layer">图表负责生命周期的图层对象。</param>
        /// <returns>双方共享的 Canvas 网格管理器。</returns>
        protected override MaskableGraphic CreateGraphic(GameObject layer)
        {
            // 文字和图形随系列一同切换显示。
            Labels = new ChartLabels(layer.transform);
            return base.CreateGraphic(layer);
        }

        /// <summary>解析所有有效端点和关系，再让各图种准备自己的布局。</summary>
        protected sealed override void PrepareData()
        {
            // 正常重复节点使用最后一个有效源记录并保留第一次出现的顺序。
            _indices.Clear();
            Vertices.Clear();
            for (int index = 0; index < Data.Count; index++)
            {
                // 网络的业务身份由节点映射器独立提供。
                var raw = Data[index];
                if (!_mapper.TryMapNode(in raw, out var node) || string.IsNullOrWhiteSpace(node.Id)) continue;
                var mapped = new Vertex(index, node);
                if (_indices.TryGetValue(node.Id, out int existing)) Vertices[existing] = mapped;
                else
                {
                    // 稠密索引不受无效输入或源数据身份格式影响。
                    _indices.Add(node.Id, Vertices.Count);
                    Vertices.Add(mapped);
                }
            }

            // 关系可以先于节点写入，只有真正缺少参与端点的记录被跳过。
            Connections.Clear();
            for (int index = 0; index < _links.Count; index++)
            {
                // 同一对节点可以保存多条独立的业务关系。
                var raw = _links[index];
                if (!_mapper.TryMapLink(in raw, out var link) || !ChartRuntimeCompatibility.IsFinite(link.Weight) || link.Weight <= 0f ||
                    link.From == null || link.To == null || !_indices.TryGetValue(link.From, out int from) ||
                    !_indices.TryGetValue(link.To, out int to)) continue;
                var label = link.Label ?? Vertices[from].Value.Label + " → " + Vertices[to].Value.Label;
                Connections.Add(new Edge(index, from, to, link, label));
            }

            // 解析后的节点和连接共享主键，但流程和关系布局可各自解释。
            PrepareNetwork();
        }

        /// <summary>根据已解析的拓扑准备该系列专用结果。</summary>
        protected abstract void PrepareNetwork();

        /// <summary>输出当前拓扑在实际面板中的可见区域。</summary>
        /// <param name="frame">统一绘图区与时间。</param>
        /// <param name="geometry">当前正在填充的 Canvas 网格。</param>
        protected abstract void DrawNetwork(ChartFrame frame, ChartGeometry geometry);

        /// <summary>在一次图层提交中发布图形与交互记录。</summary>
        /// <param name="frame">当前画面的共享参数。</param>
        protected sealed override void Present(ChartFrame frame)
        {
            // 关系与节点使用同一个可见区域提交序列。
            var graphic = (ChartGeometryGraphic)Graphic;
            Labels.Begin();
            Areas.Begin();
            DrawNetwork(frame, graphic.BeginFrame());
            graphic.CommitFrame();
            Areas.Commit();
            Labels.Commit();
        }

        /// <summary>建立当前可见节点的业务命中结果。</summary>
        /// <param name="vertex">已解析并可交互的节点。</param>
        /// <param name="value">该图种为节点提供的实际量。</param>
        /// <returns>带节点来源集合的命中。</returns>
        private protected ChartHit NodeHit(Vertex vertex, Vector2 value)
        {
            // 节点索引可直接对应 Data。
            return new ChartHit(Id, vertex.Index, value, 0f, vertex.Value.RecordId, vertex.Value.Label, ChartHitSource.Node);
        }

        /// <summary>建立当前可见关系的业务命中结果。</summary>
        /// <param name="edge">已解析并可交互的关系记录。</param>
        /// <param name="value">图种需要说明的关系量。</param>
        /// <returns>带关系来源集合的命中。</returns>
        private protected ChartHit LinkHit(Edge edge, Vector2 value)
        {
            // 关系索引来自 Links，与节点索引可以重复使用同一个整数。
            return new ChartHit(Id, edge.Index, value, 0f, edge.Value.RecordId, edge.Label, ChartHitSource.Link);
        }

        /// <summary>在当前实际覆盖区拾取节点或关系。</summary>
        /// <param name="localPoint">画面局部坐标。</param>
        /// <param name="radius">系列通用拾取容差。</param>
        /// <param name="hit">拾取到的原始节点或关系。</param>
        /// <returns>实际有图元覆盖该位置时返回 true。</returns>
        protected override bool TryHit(Vector2 localPoint, float radius, out ChartHit hit)
        {
            // 节点最后提交，因此重叠关系不会遮蔽端点。
            return Areas.TryHit(localPoint, out hit);
        }

        /// <summary>关联节点源位置与解析后的业务字段。</summary>
        private protected readonly struct Vertex
        {
            /// <summary>原始节点存储中的位置。</summary>
            internal readonly int Index;

            /// <summary>可供网络布局解释的节点内容。</summary>
            internal readonly NetworkNode Value;

            /// <summary>记录稳定源位置和节点内容。</summary>
            /// <param name="index">源节点索引。</param>
            /// <param name="value">已解析的节点内容。</param>
            internal Vertex(int index, NetworkNode value)
            {
                // 保留正确的映射记录，避免命中时重新解析源对象。
                Index = index;
                Value = value;
            }
        }

        /// <summary>关联关系的两个端点与原始业务值。</summary>
        private protected readonly struct Edge
        {
            /// <summary>关系在原始输入中的索引。</summary>
            internal readonly int Index;

            /// <summary>稠密节点集合中的起点。</summary>
            internal readonly int From;

            /// <summary>稠密节点集合中的终点。</summary>
            internal readonly int To;

            /// <summary>已经解析的业务关系数据。</summary>
            internal readonly NetworkLink Value;

            /// <summary>展示或拾取时可阅读的关系名称。</summary>
            internal readonly string Label;

            /// <summary>保存关系的原始来源和已经确定的两个端点。</summary>
            /// <param name="index">关系输入索引。</param>
            /// <param name="from">起点的稠密索引。</param>
            /// <param name="to">终点的稠密索引。</param>
            /// <param name="value">原始已映射业务信息。</param>
            /// <param name="label">关系的可读名称。</param>
            internal Edge(int index, int from, int to, NetworkLink value, string label)
            {
                // 布局无需在每次绘制时回到输入中查找端点。
                Index = index;
                From = from;
                To = to;
                Value = value;
                Label = label;
            }
        }
    }
}

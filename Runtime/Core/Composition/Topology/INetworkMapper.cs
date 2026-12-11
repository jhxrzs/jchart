namespace JChart
{
    /// <summary>将源模型的节点与关系映射成同一个拓扑模型。</summary>
    /// <typeparam name="TNode">源业务节点结构。</typeparam>
    /// <typeparam name="TLink">源业务边结构。</typeparam>
    public interface INetworkMapper<TNode, TLink> where TNode : struct where TLink : struct
    {
        /// <summary>从原始记录读取节点 ID、名称和样式。</summary>
        /// <param name="source">业务节点记录。</param>
        /// <param name="node">布局使用的节点。</param>
        /// <returns>成功读取可参与处理的节点时返回 true。</returns>
        bool TryMapNode(in TNode source, out NetworkNode node);

        /// <summary>从关系记录读取端点、权重与来源。</summary>
        /// <param name="source">原始的关系记录。</param>
        /// <param name="link">布局使用的关系。</param>
        /// <returns>成功读取关系时返回 true。</returns>
        bool TryMapLink(in TLink source, out NetworkLink link);
    }
}

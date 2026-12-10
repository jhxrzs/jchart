using System;

namespace JH
{
    /// <summary>将节点和带权连线解释为一组桑基流向。</summary>
    [Serializable]
    public sealed class SankeySeriesDefinition : NetworkSeriesDefinition
    {
        /// <summary>建立负责节点与流带布局的桑基系列。</summary>
        /// <returns>可以接收节点及连线的实际系列。</returns>
        protected override NetworkSeries<NetworkNode, NetworkLink> CreateNetwork()
        {
            // 使用和编程式创建相同的桑基布局。
            return new SankeySeries<NetworkNode, NetworkLink>(Id, Label, this);
        }
    }
}

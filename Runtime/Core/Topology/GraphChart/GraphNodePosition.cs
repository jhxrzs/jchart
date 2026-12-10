using System;
using UnityEngine;

namespace JH
{
    /// <summary>为关系图的指定业务节点保存一处固定位置。</summary>
    [Serializable]
    public struct GraphNodePosition
    {
        /// <summary>网络中需要固定位置的节点标识。</summary>
        [SerializeField] private string nodeId;

        /// <summary>绘图区内的归一化位置。</summary>
        [SerializeField] private Vector2 position;

        /// <summary>网络中需要固定位置的节点标识。</summary>
        public string NodeId => nodeId;

        /// <summary>绘图区内的归一化位置。</summary>
        public Vector2 Position => position;

        /// <summary>指定一个节点在关系图上的位置。</summary>
        /// <param name="nodeId">网络中实际节点的标识。</param>
        /// <param name="position">相对于绘图区的位置。</param>
        public GraphNodePosition(string nodeId, Vector2 position)
        {
            // 固定坐标以业务身份查找，与显示名称无关。
            this.nodeId = nodeId;
            this.position = position;
        }
    }
}

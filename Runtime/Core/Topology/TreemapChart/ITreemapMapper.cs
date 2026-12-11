namespace JChart
{
    /// <summary>从业务记录中读取可以参与树形矩布局的节点。</summary>
    /// <typeparam name="TPoint">原始树节点记录的值类型。</typeparam>
    public interface ITreemapMapper<TPoint> where TPoint : struct
    {
        /// <summary>把一个源节点转换成统一的树记录。</summary>
        /// <param name="point">来自业务存储的原始节点。</param>
        /// <param name="value">参与面积和层级布局的记录。</param>
        /// <returns>成功读取节点时返回 true。</returns>
        bool TryMap(in TPoint point, out TreemapValue value);
    }
}

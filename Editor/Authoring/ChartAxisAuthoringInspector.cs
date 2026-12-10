using UnityEditor;

namespace JH
{
    /// <summary>编辑一根坐标轴，并安排对应图表立即预览。</summary>
    [CustomEditor(typeof(ChartAxisAuthoring))]
    internal sealed class ChartAxisAuthoringInspector : Editor
    {
        /// <summary>显示坐标轴实际保存的所有字段。</summary>
        public override void OnInspectorGUI()
        {
            // 由 Unity 记录数组、类目和其他轴设置的修改。
            if (!DrawDefaultInspector()) return;
            var source = ChartAuthoringHierarchy.FindAncestor<ChartAuthoring>((ChartAxisAuthoring)target);
            if (source) source.NotifyChanged();
        }
    }
}

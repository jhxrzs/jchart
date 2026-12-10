#if UNITY_EDITOR
using UnityEngine;

namespace JH
{
    /// <summary>在 Scene 视图中展示图表编辑源的预览画布。</summary>
    [ExecuteAlways]
    [RequireComponent(typeof(Canvas))]
    [DisallowMultipleComponent]
    public sealed class ChartAuthoringCanvas : MonoBehaviour
    {
        /// <summary>按编辑状态启用画布，供选择持久化的图元对象。</summary>
        private void OnEnable()
        {
            // 只有实际编辑中的画布显示预览。
            var canvas = GetComponent<Canvas>();
            canvas.enabled = !Application.IsPlaying(gameObject);
        }
    }
}
#endif

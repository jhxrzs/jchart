using UnityEngine;

namespace JH
{
    /// <summary>
    ///  图表中任意继承自Mono的组件的基类
    /// </summary>
    public abstract class BasicMono<TPoint> :
#if ODIN_INSPECTOR
        Sirenix.OdinInspector.SerializedMonoBehaviour,
#else
        UnityEngine.MonoBehaviour,
#endif
        IChartBase
        where TPoint : struct
    {
        /// <summary>
        ///  更新子组件布局并请求所属图表刷新。
        /// </summary>
        protected virtual void OnValidate()
        {
            // 图表根保留自己的布局，其他组件延展到父物体。
            if (GetComponent<IChartRoot>() == null) this.SetRectTransform();

            // 组件参数变更后，请求所属图表刷新。
            RefreshChart();
        }

        /// <summary>
        ///  刷新图表
        /// </summary>
        protected void RefreshChart()
        {
            // 沿父级找到最近的图表，再请求刷新。
            this.FindChartRoot()?.Refresh();
        }
    }
}
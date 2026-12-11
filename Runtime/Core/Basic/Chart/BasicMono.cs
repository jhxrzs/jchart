using UnityEngine;

namespace JChart
{
    /// <summary>
    ///  挂在 Unity 对象上的图表及其子组件的基类。
    /// </summary>
    /// <typeparam name="TPoint">组件所用的图表数据点类型。</typeparam>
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
            // 子组件拉伸到父对象的范围，图表继续使用自己的布局。
            if (GetComponent<IChart>() == null) this.SetRectTransform();

            // 组件参数变更后，请求所属图表刷新。
            RefreshChart();
        }

        /// <summary>
        ///  刷新图表
        /// </summary>
        protected void RefreshChart()
        {
            // 沿父级找到最近的图表，再请求刷新。
            this.FindOwningChart()?.Refresh();
        }
    }
}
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

            // 用与数据类型无关的图表入口触发刷新。
            RefreshChart();
        }

        /// <summary>
        ///  刷新图表
        /// </summary>
        protected void RefreshChart()
        {
            // 坐标轴和交互组件可以挂在任意数据类型的图表上。
            this.FindChartRoot()?.Refresh();
        }
    }
}
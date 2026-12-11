using UnityEngine;
using UnityEngine.UI;

namespace JChart
{
    /// <summary>
    ///  图表中可被 uGUI 遮罩的绘制组件。
    /// </summary>
    /// <typeparam name="TPoint">组件所需的图表数据点类型。</typeparam>
    [RequireComponent(typeof(CanvasRenderer))]
    public abstract class BasicGraphic<TPoint> : ChartCanvasGraphic, IChartBase
        where TPoint : struct
    {
        /// <summary>
        ///  所属图表的数据接口，数据点类型匹配时才有值。
        /// </summary>
        public IChart<TPoint> Chart => this.FindOwningChart() as IChart<TPoint>;

#if UNITY_EDITOR
        /// <summary>
        ///  更新 UI 布局并刷新当前所属图表。
        /// </summary>
        protected override void OnValidate()
        {
            // 拉伸矩形以覆盖父对象，再执行 uGUI 的校验。
            this.SetRectTransform();
            base.OnValidate();

            // 找到所属图表后请求刷新。
            this.FindOwningChart()?.Refresh();
        }
#endif
    }
}

#if ODIN_INSPECTOR
using Sirenix.OdinInspector;
#endif
using UnityEngine;

namespace JH
{
    /// <summary>
    ///  挂在图表上的数据处理组件。
    /// </summary>
    /// <typeparam name="TPoint">处理器所用的原始数据点类型。</typeparam>
    public abstract class EachProcessor<TPoint> : BasicMono<TPoint>, IProcessor<TPoint>, IChartChildComponent
        where TPoint : struct
    {
        /// <summary>
        ///  所属图表的数据接口，组件移到另一张图表后随之更新。
        /// </summary>
        public IChart<TPoint> Data => this.FindOwningChart() as IChart<TPoint>;

        /// <summary>
        ///  处理顺序，数值越小越先执行。
        /// </summary>
        [field: SerializeField]
#if ODIN_INSPECTOR
        [field:LabelText("处理器优先级")]
#endif
        public int Priority { get; set; }

        /// <summary>
        ///  处理所属图表当前的数据。
        /// </summary>
        public abstract void Process();
    }
}

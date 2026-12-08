#if ODIN_INSPECTOR
using Sirenix.OdinInspector;
#endif
using UnityEngine;

namespace JH
{
    /// <summary>
    ///  单个数据处理器的基类，在数据添加和移除时进行处理
    /// </summary>
    public abstract class EachProcessor<TPoint> : BasicMono<TPoint>, IProcessor<TPoint>
        where TPoint : struct
    {
        /// <summary>
        ///  当前最近的图表数据，运行时移动后随图表根重新解析。
        /// </summary>
        public IChart<TPoint> Data => this.FindChartRoot() as IChart<TPoint>;

        /// <summary>
        ///  处理器优先级
        /// </summary>
        [field: SerializeField]
#if ODIN_INSPECTOR
        [field:LabelText("处理器优先级")]
#endif
        public int Priority { get; set; }

        /// <summary>
        ///  加工图表数据
        /// </summary>
        public abstract void Process();
    }
}
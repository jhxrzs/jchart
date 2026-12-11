#if ODIN_INSPECTOR
using Sirenix.OdinInspector;
#endif
using UnityEngine;

namespace JChart
{
    /// <summary>
    ///  通过 Unity 脚本更新画面的图表渲染组件。
    /// </summary>
    /// <typeparam name="TPoint">渲染组件所用的图表数据点类型。</typeparam>
    public abstract class BasicMonoRender<TPoint> : BasicMono<TPoint>, IChartRender
        where TPoint : struct
    {
        /// <summary>
        ///  渲染优先级，数值越小，渲染越靠前
        /// </summary>
        [field:SerializeField]
#if ODIN_INSPECTOR
        [field: LabelText("渲染优先级")]
#endif
        public int Priority { get; set; }

        /// <summary>
        ///  渲染
        /// </summary>
#if ODIN_INSPECTOR
        [Button("绘制")]
#endif
        public virtual void Render()
        {
                
        }
    }
}
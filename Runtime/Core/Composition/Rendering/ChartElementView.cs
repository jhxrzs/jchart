using UnityEngine;
using UnityEngine.UI;

namespace JH
{
    /// <summary>标明实际绘制对象所对应的业务图元。</summary>
    [DisallowMultipleComponent]
    public sealed class ChartElementView : MonoBehaviour
    {
        /// <summary>为图表定位这一个实际绘制对象的记录身份。</summary>
        [SerializeField] private ChartElementKey key;

        /// <summary>负责在 Canvas 中绘制这个图元的实际组件。</summary>
        [SerializeField] private Graphic graphic;

        /// <summary>该图元在当前图表内的业务身份。</summary>
        public ChartElementKey Key => key;

        /// <summary>可由用户和业务脚本控制的原生绘制组件。</summary>
        public Graphic Graphic => graphic;

        /// <summary>把原生渲染对象绑定到图表的一项记录。</summary>
        /// <param name="identity">当前绘制元素的稳定身份。</param>
        /// <param name="renderer">直接承担显示的 Image 或其他 Graphic。</param>
        internal void Bind(ChartElementKey identity, Graphic renderer)
        {
            // 后续数据和布局更新继续操作同一个绘制组件。
            key = identity;
            graphic = renderer;
        }
    }
}

using UnityEngine;
using UnityEngine.UI;

namespace JH
{
    /// <summary>
    ///  图表中任意继承自MaskableGraphic的组件的基类
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public abstract class BasicGraphic<TPoint> : MaskableGraphic, IChartBase
        where TPoint : struct
    {
        /// <summary>
        ///  从最近的图表根读取对应类型的数据，支持运行时重绑。
        /// </summary>
        public IChart<TPoint> Chart => this.FindChartRoot() as IChart<TPoint>;

#if UNITY_EDITOR
        /// <summary>
        ///  更新 UI 布局并刷新当前所属图表。
        /// </summary>
        protected override void OnValidate()
        {
            // 保持 Graphic 的编辑器布局和校验入口。
            this.SetRectTransform();
            base.OnValidate();

            // 渲染组件的坐标类型无需与原始数据类型一致。
            this.FindChartRoot()?.Refresh();
        }
#endif
    }
}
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
        ///  图表实例
        /// </summary>
        private IChart<TPoint> _chart;

        /// <summary>
        ///  获取当前图表组件的图表
        /// </summary>
        public IChart<TPoint> Chart => _chart ??= this.GetChart<TPoint>();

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
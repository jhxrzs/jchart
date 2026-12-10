using System;
using UnityEngine;

namespace JH
{
    /// <summary>创建一个系列及其起始数据所需的设置。</summary>
    [Serializable]
    public abstract class ChartSeriesDefinition
    {
        /// <summary>这张图表内用于引用系列的标识。</summary>
        [SerializeField] private string id = "series";

        /// <summary>在图例及编辑层级中显示的名称。</summary>
        [SerializeField] private string label = "系列";

        /// <summary>图表初次展示时是否绘制这个系列。</summary>
        [SerializeField] private bool visible = true;

        /// <summary>这张图表内用于引用系列的标识。</summary>
        public string Id => id;

        /// <summary>在图例及编辑层级中显示的名称。</summary>
        public string Label => label;

        /// <summary>配置 Inspector 和图例使用的系列身份。</summary>
        /// <param name="id">这张图表内用于引用系列的标识。</param>
        /// <param name="label">系列的展示名称。</param>
        /// <param name="visible">图表初次展示时是否绘制此系列。</param>
        public void SetIdentity(string id, string label, bool visible = true)
        {
            // 更新创建系列时所用的名称和初始可见性。
            this.id = id;
            this.label = label;
            this.visible = visible;
        }

        /// <summary>读取这个图种允许为指定图元设置的形状。</summary>
        /// <param name="role">需要在图元上独立设置的绘制用途。</param>
        /// <returns>该图元使用的枚举类型，使用固定图形时返回空值。</returns>
        public virtual Type GetElementShapeType(ChartElementRole role)
        {
            // 由拥有该几何语义的图种公开实际支持的轮廓。
            return null;
        }

        /// <summary>为一张图表创建一个拥有独立数据的可运行系列。</summary>
        /// <param name="context">当前图表可以绑定的轴与共享布局。</param>
        /// <returns>构建完成且等待注册的系列。</returns>
        internal ChartSeries Create(ChartSeriesBuildContext context)
        {
            // 构建期的可见性与具体绘图类型分开应用。
            var series = CreateSeries(context);
            series.Visible = visible;
            return series;
        }

        /// <summary>根据具体图种的设置建立系列和起始记录。</summary>
        /// <param name="context">当前图表可以绑定的轴与共享布局。</param>
        /// <returns>尚未安装到 Unity 绘图区的系列。</returns>
        protected abstract ChartSeries CreateSeries(ChartSeriesBuildContext context);
    }
}

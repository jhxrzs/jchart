using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace JH
{
    /// <summary>共用三维观察、可见面排序、主线程提交和命中的图种。</summary>
    /// <typeparam name="TPoint">系列保存的业务结构。</typeparam>
    public abstract class SpatialSeries<TPoint> : PointSeries<TPoint>, IChartSpatialView where TPoint : struct
    {
        /// <summary>当前图种所用的观察者配置。</summary>
        private ChartView3D _view = new ChartView3D(-29f, -26f, true);

        /// <summary>复用当前系列的空间拓扑与投影工作区。</summary>
        private readonly ChartSpatialGeometry _world = new ChartSpatialGeometry();

        /// <summary>已经实际提交的表面及原始来源。</summary>
        private readonly ChartAreaHits _areas = new ChartAreaHits();

        /// <summary>与系列图层共同释放的文字池。</summary>
        private ChartLabels _labels;

        /// <summary>调整图表相机角度或观察方式。</summary>
        public ChartView3D View
        {
            // 切换视角只需要重新投影已有的准备数据。
            get => _view;
            set
            {
                // 角度和观察方式相同时继续使用当前几何。
                if (_view.Yaw == value.Yaw && _view.Pitch == value.Pitch && _view.Perspective == value.Perspective)
                    return;
                _view = value;
                RequestRefresh();
            }
        }

        /// <summary>创建有统一空间观察交互的系列。</summary>
        /// <param name="id">图表中唯一的系列身份。</param>
        /// <param name="name">图表图例显示的名称。</param>
        /// <param name="storage">可选的原始记录存储。</param>
        protected SpatialSeries(string id, string name, IList<TPoint> storage = null) : base(id, name, storage)
        {
        }

        /// <summary>使用实际系列图层的组件实现空间图形提交。</summary>
        /// <param name="layer">由绘图区拥有的图层根。</param>
        /// <returns>用于空间图形显示的组件。</returns>
        protected override MaskableGraphic CreateGraphic(GameObject layer)
        {
            // 文字池随系列图层进行资源管理。
            _labels = new ChartLabels(layer.transform);
            return base.CreateGraphic(layer);
        }

        /// <summary>按当前业务数据生成单位空间内的各个图形。</summary>
        /// <param name="world">本轮使用的空间几何构造器。</param>
        protected abstract void DrawWorld(ChartSpatialGeometry world);

        /// <summary>输出可见空间表面和实际交互区域。</summary>
        /// <param name="frame">图表本轮有效绘图区。</param>
        protected sealed override void Present(ChartFrame frame)
        {
            // 图形刷新、轴标签与拾取都采用本次绘图区和观察设置。
            var graphic = (ChartGeometryGraphic)Graphic;
            var geometry = graphic.BeginFrame();
            _labels.Begin();
            _areas.Begin();
            if (frame.PlotRect.width > 2f && frame.PlotRect.height > 2f)
            {
                // 让形状提供业务世界空间，统一组件完成投影和排序。
                _world.Begin(_view, frame.PlotRect, _labels);
                DrawWorld(_world);
                _world.Write(geometry, _areas, this);
            }

            // 网格切换后发布同一版已投影面积。
            graphic.CommitFrame();
            _areas.Commit();
            _labels.Commit();
        }

        /// <summary>在已提交的表面顺序中读取原始记录。</summary>
        /// <param name="localPoint">实际 Canvas 局部坐标。</param>
        /// <param name="radius">系列通用的局部拾取容差。</param>
        /// <param name="hit">盖住该位置的可见表面来源。</param>
        /// <returns>当前指针覆盖已显示数据时返回 true。</returns>
        protected override bool TryHit(Vector2 localPoint, float radius, out ChartHit hit)
        {
            // 使用相同绘制深度，优先命中遮盖在前面的实际面。
            return _areas.TryHit(localPoint, out hit);
        }
    }
}

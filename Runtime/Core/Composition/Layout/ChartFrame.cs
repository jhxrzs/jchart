using System.Collections.Generic;
using UnityEngine;

namespace JChart
{
    /// <summary>
    ///  单次绘制中使用的局部绘图区和坐标系。
    /// </summary>
    public readonly struct ChartFrame
    {
        /// <summary>在本轮提交阶段读取的轴。</summary>
        private readonly IReadOnlyDictionary<string, ChartAxis> _axes;

        /// <summary>同尺寸叠放的图层使用的局部尺寸。</summary>
        internal Vector2 Size { get; }

        /// <summary>本轮用于所有图层动画的统一时间。</summary>
        public double TimeSeconds { get; }

        /// <summary>相对于图层左下角的有效绘图区。</summary>
        public Rect PlotRect { get; }

        /// <summary>创建当前绘制阶段的上下文。</summary>
        /// <param name="size">包含轴标签与边距的图层尺寸。</param>
        /// <param name="plotRect">应用边距后的绘图区。</param>
        /// <param name="axes">按标识绑定的轴。</param>
        internal ChartFrame(Vector2 size, Rect plotRect, IReadOnlyDictionary<string, ChartAxis> axes)
        {
            // 图层共用本轮绘图区，在提交期间读取已解析的轴范围。
            Size = size;
            PlotRect = plotRect;
            _axes = axes;
            TimeSeconds = Application.isPlaying ? ChartRuntimeCompatibility.Realtime : 0d;
        }

        /// <summary>根据两根已绑定的数值轴创建二维投影。</summary>
        /// <param name="horizontalAxisId">负责 X 值的轴标识。</param>
        /// <param name="verticalAxisId">负责 Y 值的轴标识。</param>
        /// <param name="projection">当前图层可保留的值类型投影。</param>
        /// <returns>两根轴存在且方向正确时返回 true。</returns>
        public bool TryGetProjection(string horizontalAxisId, string verticalAxisId, out ChartProjection projection)
        {
            // 两根轴必须存在并分别承担横向和纵向映射。
            if (_axes != null && horizontalAxisId != null && verticalAxisId != null &&
                _axes.TryGetValue(horizontalAxisId, out var horizontal) && horizontal.IsHorizontal &&
                _axes.TryGetValue(verticalAxisId, out var vertical) && !vertical.IsHorizontal)
            {
                // 复制范围值，图层可在 Canvas 重建或命中查询时继续使用。
                projection = new ChartProjection(new BoundaryHandler.Projection(Size, PlotRect.position,
                    PlotRect.size, horizontal.Range, vertical.Range));
                return true;
            }

            // 当前图层缺少有效的轴绑定。
            projection = default;
            return false;
        }
    }
}

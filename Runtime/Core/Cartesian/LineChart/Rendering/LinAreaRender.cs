using UnityEngine;

namespace JH
{
    /// <summary>为每段可见折线准备可以单独控制的填充区域。</summary>
    public class LinAreaRender : BasicGraphicRender<Vector2>
    {
        /// <summary>负责绘制同一图表线身的组件。</summary>
        private Vector2LineRender _lineRender;

        /// <summary>从折线的已提交坐标生成对应的独立填充图元。</summary>
        /// <param name="geometry">存放一段段填充区域的几何缓冲。</param>
        protected override void WriteElements(ChartGeometry geometry)
        {
            // 同一图表的线身和填充共用已经完成投影的点。
            _lineRender = this.FindOwningChart().ResolveChildComponent(_lineRender);
            var points = _lineRender ? _lineRender.NoWidthVertexList : null;
            if (points == null || points.Count < 2) return;
            Color32 fill = color;

            // 面积区域与相邻记录绑定，材质可以为每段独立替换。
            for (int index = 1; index < points.Count; index++)
            {
                // 画面上同一条竖线的两个点无法围出可见面积。
                var start = points[index - 1];
                var end = points[index];
                if (start.OSPosition.x == end.OSPosition.x) continue;

                // 渐变和展示进度使用整个绘图区的纹理坐标。
                using (geometry.BeginElement(ChartCartesianElementKeys.Area(start.OriginPoint.x, end.OriginPoint.x),
                    $"面积 {start.OriginPoint.x:G} → {end.OriginPoint.x:G}"))
                    geometry.AddAreaStrip(start.OSPosition, end.OSPosition, start.UV.x, end.UV.x, fill);
            }
        }

#if UNITY_EDITOR
        /// <summary>使编辑器预览先为线身准备投影。</summary>
        protected override void OnValidate()
        {
            // 与场景中的线渲染器保持一致的数据准备顺序。
            Priority = 1;
            base.OnValidate();
        }
#endif
    }
}

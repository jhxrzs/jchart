using System;
using System.Collections.Generic;
using UnityEngine;

namespace JH
{
    /// <summary>将单位三维空间里的表面和描边按观察深度提交到画布。</summary>
    public sealed class ChartSpatialGeometry
    {
        /// <summary>本轮已准备的观察表面，按绘制顺序复用。</summary>
        private readonly List<Face> _faces = new List<Face>();

        /// <summary>当前轮使用的空间坐标投影。</summary>
        private SpatialCamera _camera;

        /// <summary>当前系列允许写入的注释池。</summary>
        private ChartLabels _labels;

        /// <summary>由空间系列创建当前投影的几何缓冲。</summary>
        internal ChartSpatialGeometry()
        {
        }

        /// <summary>准备新的观察配置和可写显示区域。</summary>
        /// <param name="view">统一的空间观察配置。</param>
        /// <param name="bounds">实际绘图区。</param>
        /// <param name="labels">系列负责的标签。</param>
        internal void Begin(ChartView3D view, Rect bounds, ChartLabels labels)
        {
            // 面片缓存可以直接重用，投影参数与本次视口一致。
            _faces.Clear();
            _camera = new SpatialCamera(view, bounds);
            _labels = labels;
        }

        /// <summary>记录以外法线顶点顺序定义的三角形表面。</summary>
        /// <param name="a">世界空间第一个顶点。</param>
        /// <param name="b">世界空间第二个顶点。</param>
        /// <param name="c">世界空间第三个顶点。</param>
        /// <param name="color">表面颜色。</param>
        /// <param name="hit">可选的业务拾取记录。</param>
        /// <param name="cullBack">是否去除远离观察方向的背面。</param>
        public void AddTriangle(Vector3 a, Vector3 b, Vector3 c, Color32 color, ChartHit? hit = null, bool cullBack = true)
        {
            // 同一条投影路径同时准备渲染坐标与深度。
            if (color.a == 0 || !_camera.TryProject(a, out var pa, out float da) ||
                !_camera.TryProject(b, out var pb, out float db) || !_camera.TryProject(c, out var pc, out float dc)) return;
            float area = Cross(pb - pa, pc - pa);
            if (!Visible(area, cullBack)) return;
            _faces.Add(new Face(pa, pb, pc, default, (da + db + dc) / 3f, color, hit, false, _faces.Count));
        }

        /// <summary>记录以外法线顶点顺序定义的四边形表面。</summary>
        /// <param name="a">沿轮廓的第一个顶点。</param>
        /// <param name="b">沿轮廓的第二个顶点。</param>
        /// <param name="c">沿轮廓的第三个顶点。</param>
        /// <param name="d">沿轮廓的第四个顶点。</param>
        /// <param name="color">表面的显示色。</param>
        /// <param name="hit">该表面对应的可选业务记录。</param>
        /// <param name="cullBack">是否排除背向观察点的面。</param>
        public void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color32 color, ChartHit? hit = null,
            bool cullBack = true)
        {
            // 首尾边可能在棱锥尖端重合，利用两组三角面积判断方向。
            if (color.a == 0 || !_camera.TryProject(a, out var pa, out float da) ||
                !_camera.TryProject(b, out var pb, out float db) || !_camera.TryProject(c, out var pc, out float dc) ||
                !_camera.TryProject(d, out var pd, out float dd)) return;
            float area = Cross(pb - pa, pc - pa) + Cross(pc - pa, pd - pa);
            if (!Visible(area, cullBack)) return;
            _faces.Add(new Face(pa, pb, pc, pd, (da + db + dc + dd) * 0.25f, color, hit, true, _faces.Count));
        }

        /// <summary>把空间折线的一段绘制为保持局部宽度的若干子段。</summary>
        /// <param name="a">空间线段的开始位置。</param>
        /// <param name="b">空间线段的结束位置。</param>
        /// <param name="width">实际 Canvas 局部宽度。</param>
        /// <param name="color">描边颜色。</param>
        /// <param name="hit">与线段对应的可选拾取结果。</param>
        /// <param name="otherRecordId">线段另一端独立的业务记录标识。</param>
        public void AddLine(Vector3 a, Vector3 b, float width, Color32 color, ChartHit? hit = null,
            long otherRecordId = 0)
        {
            // 将长段分割后按各个子区间排序，能保留多次深度遮挡变化。
            if (!ChartRuntimeCompatibility.IsFinite(width) || width <= 0f || color.a == 0 ||
                !_camera.TryProject(a, out var from, out float depth)) return;
            int segments = Mathf.Clamp(Mathf.CeilToInt((b - a).magnitude * 12f), 1, 20);
            for (int step = 1; step <= segments; step++)
            {
                // 当前子段使用四角固定宽度，同时保留两端的空间深度。
                if (!_camera.TryProject(Vector3.Lerp(a, b, (float)step / segments), out var next, out float current))
                    return;
                var direction = next - from;
                if (direction.sqrMagnitude > 0.000001f)
                {
                    // 用实际描边四角作为拾取边界。
                    var normal = new Vector2(-direction.y, direction.x).normalized * (width * 0.5f);
                    _faces.Add(new Face(from - normal, from + normal, next + normal, next - normal,
                        (depth + current) * 0.5f, color, hit, true, _faces.Count, ChartElementRole.Segment, otherRecordId));
                }

                // 下一小段从已经投影的端点继续。
                from = next;
                depth = current;
            }
        }

        /// <summary>在空间位置放置始终面向图表的文字。</summary>
        /// <param name="label">可读的轴名称或数据名称。</param>
        /// <param name="position">空间标签锚点。</param>
        /// <param name="size">Canvas 局部字体大小。</param>
        /// <param name="color">文字颜色。</param>
        /// <param name="width">文字可占用的局部宽度。</param>
        public void AddLabel(string label, Vector3 position, float size, Color32 color, float width = 90f)
        {
            // 标签使用与几何同一坐标投影，文字本身保持可读。
            if (_camera.TryProject(position, out var screen, out _)) _labels.Add(label, screen, size, color, width);
        }

        /// <summary>绘制任意上下矩形截面之间的长方体或棱台。</summary>
        /// <param name="center">两个截面共享的水平中心，包括 X 和 Z。</param>
        /// <param name="bottom">底部的空间高度。</param>
        /// <param name="bottomHalf">底部在两个水平方向的半边长。</param>
        /// <param name="top">顶部的空间高度。</param>
        /// <param name="topHalf">顶部在两个水平方向的半边长。</param>
        /// <param name="color">决定各个面的基础颜色。</param>
        /// <param name="hit">这块形状对应的数据来源。</param>
        public void AddFrustum(Vector2 center, float bottom, Vector2 bottomHalf, float top, Vector2 topHalf,
            Color32 color, ChartHit hit)
        {
            // 两端共用中心，上下截面独立决定四条边的位置。
            var b0 = new Vector3(center.x - bottomHalf.x, bottom, center.y - bottomHalf.y);
            var b1 = new Vector3(center.x + bottomHalf.x, bottom, center.y - bottomHalf.y);
            var b2 = new Vector3(center.x + bottomHalf.x, bottom, center.y + bottomHalf.y);
            var b3 = new Vector3(center.x - bottomHalf.x, bottom, center.y + bottomHalf.y);
            var t0 = new Vector3(center.x - topHalf.x, top, center.y - topHalf.y);
            var t1 = new Vector3(center.x + topHalf.x, top, center.y - topHalf.y);
            var t2 = new Vector3(center.x + topHalf.x, top, center.y + topHalf.y);
            var t3 = new Vector3(center.x - topHalf.x, top, center.y + topHalf.y);

            // 统一外侧面绕序，亮度使相邻立体面可区分。
            AddQuad(b0, b1, b2, b3, Tint(color, 0.61f), hit);
            AddQuad(t0, t3, t2, t1, Tint(color, 1.12f), hit);
            AddQuad(b0, t0, t1, b1, Tint(color, 0.94f), hit);
            AddQuad(b1, t1, t2, b2, Tint(color, 0.75f), hit);
            AddQuad(b2, t2, t3, b3, Tint(color, 0.83f), hit);
            AddQuad(b3, t3, t0, b0, Tint(color, 1.02f), hit);
        }

        /// <summary>按从远到近的顺序提交真实面片和它们的命中区域。</summary>
        /// <param name="geometry">Canvas 网格组合器。</param>
        /// <param name="areas">当前显示帧的交互面积。</param>
        /// <param name="series">当前输出空间几何的业务系列。</param>
        internal void Write(ChartGeometry geometry, ChartAreaHits areas, ChartSeries series)
        {
            // 等深度使用待绘制顺序作为稳定规则。
            _faces.Sort(CompareFaces);
            foreach (var face in _faces)
            {
                // 数据面片按深度依次绘制。网格和装饰面独立于任何业务记录。
                using (face.Hit.HasValue
                    ? geometry.BeginElement(series, face.Hit.Value.RecordId, face.Role, otherRecordId: face.OtherRecordId)
                    : default(ChartGeometry.ElementScope))
                {
                    // 几何与拾取都沿用已经计算的投影和表面排序。
                    if (face.Quad)
                    {
                        // 保留四边形共同使用的绘制对角线。
                        geometry.AddQuad(face.A, face.B, face.C, face.D, face.Color);
                        if (face.Hit.HasValue) areas.AddQuad(face.A, face.B, face.C, face.D, face.Hit.Value);
                    }
                    else
                    {
                        // 三角形按投影后的三个角进行判断。
                        geometry.AddTriangle(face.A, face.B, face.C, face.Color);
                        if (face.Hit.HasValue) areas.AddTriangle(face.A, face.B, face.C, face.Hit.Value);
                    }
                }
            }
        }

        /// <summary>按深度与生成先后比较两个投影面。</summary>
        /// <param name="left">当前候选面。</param>
        /// <param name="right">另一个候选面。</param>
        /// <returns>用于远到近排序的比较值。</returns>
        private static int CompareFaces(Face left, Face right)
        {
            // 相同深度下保持系列添加顺序。
            int byDepth = right.Depth.CompareTo(left.Depth);
            return byDepth == 0 ? left.Order.CompareTo(right.Order) : byDepth;
        }

        /// <summary>获得三维面片相对于观察面的位置方向。</summary>
        /// <param name="a">第一个平面方向。</param>
        /// <param name="b">第二个平面方向。</param>
        /// <returns>用于背面剔除和退化判断的有符号面积分量。</returns>
        private static float Cross(Vector2 a, Vector2 b)
        {
            // 二维向量的叉积等于屏幕法线分量。
            return a.x * b.y - a.y * b.x;
        }

        /// <summary>判断投影面是否有可见面积并通过背面裁剪。</summary>
        /// <param name="area">当前观察方向的有符号面积。</param>
        /// <param name="cullBack">是否排除背面。</param>
        /// <returns>有实际可见面积时返回 true。</returns>
        private static bool Visible(float area, bool cullBack)
        {
            // 面向从负深度观察的观察点时投影绕序为顺时针。
            return ChartRuntimeCompatibility.IsFinite(area) && (cullBack ? area < -0.0001f : Mathf.Abs(area) > 0.0001f);
        }

        /// <summary>调整取向不同的面色，保留透明度。</summary>
        /// <param name="color">业务数据的基础色。</param>
        /// <param name="factor">各个通道同时乘以的明度。</param>
        /// <returns>可显示在当前 Canvas 的面颜色。</returns>
        internal static Color32 Tint(Color32 color, float factor)
        {
            // 各面共享同一透明度，明度限制在可表示范围。
            return new Color32((byte)Mathf.Clamp(color.r * factor, 0, 255), (byte)Mathf.Clamp(color.g * factor, 0, 255),
                (byte)Mathf.Clamp(color.b * factor, 0, 255), color.a);
        }

        /// <summary>准备好画面的单个三角形或四边形。</summary>
        private readonly struct Face
        {
            /// <summary>第一个画布投影角点。</summary>
            internal readonly Vector2 A;

            /// <summary>第二个画布投影角点。</summary>
            internal readonly Vector2 B;

            /// <summary>第三个画布投影角点。</summary>
            internal readonly Vector2 C;

            /// <summary>可选四边形的最后一个投影角点。</summary>
            internal readonly Vector2 D;

            /// <summary>用于与周围面排序的中心深度。</summary>
            internal readonly float Depth;

            /// <summary>三角面或四边面的实际填充色。</summary>
            internal readonly Color32 Color;

            /// <summary>这一面对应的可选源记录。</summary>
            internal readonly ChartHit? Hit;

            /// <summary>面片是否由四个角组成。</summary>
            internal readonly bool Quad;

            /// <summary>面片所属的物体或三维线段。</summary>
            internal readonly ChartElementRole Role;

            /// <summary>三维线段另一端的业务记录标识。</summary>
            internal readonly long OtherRecordId;

            /// <summary>等深时所用的声明顺序。</summary>
            internal readonly int Order;

            /// <summary>保存已经计算好的屏幕面片与来源。</summary>
            /// <param name="a">第一个角。</param>
            /// <param name="b">第二个角。</param>
            /// <param name="c">第三个角。</param>
            /// <param name="d">第四个角，用于四边形。</param>
            /// <param name="depth">面中心的观察深度。</param>
            /// <param name="color">这一面显示的颜色。</param>
            /// <param name="hit">可选的业务记录。</param>
            /// <param name="quad">面片是否使用第四个角。</param>
            /// <param name="order">记录生成顺序。</param>
            /// <param name="role">此投影面的图元用途。</param>
            /// <param name="otherRecordId">三维线段另一端的业务标识。</param>
            internal Face(Vector2 a, Vector2 b, Vector2 c, Vector2 d, float depth, Color32 color, ChartHit? hit,
                bool quad, int order, ChartElementRole role = ChartElementRole.SpatialItem, long otherRecordId = 0)
            {
                // 顶点、排序和交互数据使用同一个记录。
                A = a;
                B = b;
                C = c;
                D = d;
                Depth = depth;
                Color = color;
                Hit = hit;
                Quad = quad;
                Order = order;

                // 不相邻的面片仍可以找到同一个图元的外观。
                Role = role;
                OtherRecordId = otherRecordId;
            }
        }
    }
}

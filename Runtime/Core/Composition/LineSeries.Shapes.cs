using System;
using System.Collections.Generic;
using UnityEngine;

namespace JH
{
    /// <summary>两条连续业务记录之间的连接方式。</summary>
    public enum ChartLineInterpolation
    {
        /// <summary>连接两个记录位置的直线。</summary>
        Straight,

        /// <summary>进入区间后立即变更数值。</summary>
        StepBefore,

        /// <summary>采用两个横向位置的中点变更数值。</summary>
        StepMiddle,

        /// <summary>延续原值到下一个记录位置再变更。</summary>
        StepAfter,

        /// <summary>在有序横向位置之间采用保留单调性的平滑插值。</summary>
        Smooth
    }

    /// <summary>按图种选择具体连接和区域样式的折线实现。</summary>
    /// <typeparam name="TPoint">原始业务记录类型。</typeparam>
    public sealed partial class LineSeries<TPoint> where TPoint : struct
    {
#if !UNITY_2021_2_OR_NEWER
        /// <summary>旧版 Unity 用于裁剪输入的可复用顶点缓冲。</summary>
        private readonly Vector2[] _clipPolygon = new Vector2[10];

        /// <summary>旧版 Unity 用于接收裁剪结果的可复用顶点缓冲。</summary>
        private readonly Vector2[] _clipBuffer = new Vector2[10];
#endif

        /// <summary>当前需要绘制的连接方式。</summary>
        private ChartLineInterpolation _interpolation;

        /// <summary>从曲线向基线铺设的可选颜色。</summary>
        private Color32 _fill;

        /// <summary>对面积区间使用的可选业务基线。</summary>
        private float _baseline;

        /// <summary>选择直线、阶梯或保持单调性的平滑插值。</summary>
        public ChartLineInterpolation Interpolation
        {
            // 读取当前布局配置以便外部重复设置。
            get => _interpolation;
            set
            {
                // 插值方式只更改几何，不重复解释业务记录。
                if (value < ChartLineInterpolation.Straight || value > ChartLineInterpolation.Smooth)
                    throw new ArgumentOutOfRangeException(nameof(value));
                if (value == _interpolation) return;
                _interpolation = value;
                RequestRefresh();
            }
        }

        /// <summary>在实际曲线与基线之间显示面积。</summary>
        /// <param name="color">面积颜色，透明时不绘制面积。</param>
        /// <param name="baseline">当前 Y 轴原始单位中的参考位置。</param>
        public void SetArea(Color32 color, float baseline = 0f)
        {
            // 基线独立于原始数据、显示范围及折线颜色。
            if (!ChartRuntimeCompatibility.IsFinite(baseline)) throw new ArgumentOutOfRangeException(nameof(baseline));
            if (_fill.Equals(color) && _baseline == baseline) return;
            _fill = color;
            _baseline = baseline;
            RequestRefresh();
        }

        /// <summary>按选定图形风格绘制已经准备的数据路径。</summary>
        /// <param name="geometry">当前画面的复用网格。</param>
        /// <param name="projection">已解析的双轴投影。</param>
        /// <param name="points">会出现在画面上的业务记录。</param>
        private void DrawPath(ChartGeometry geometry, in ChartProjection projection, List<PreparedPoint> points)
        {
            // 使用同一个轴范围求基线的实际可见位置，缺测不改变分段。
            var yRange = projection.YRange;
            float baseline = Mathf.Clamp(_baseline, Mathf.Min(yRange.x, yRange.y), Mathf.Max(yRange.x, yRange.y));
            for (int index = 1; index < points.Count; index++)
            {
                // 缺测后的首点开启新路径，图形之间不插值。
                var first = points[index - 1];
                var next = points[index];
                if (next.BreakBefore) continue;
                var pair = new LinePair(first, next, baseline);
                switch (_interpolation)
                {
                    // 同一连接规则可以同时输出可见描边与面积。
                    case ChartLineInterpolation.Straight:
                        DrawPiece(geometry, in projection, in pair, first.Value, next.Value, 0f, 1f);
                        break;
                    case ChartLineInterpolation.Smooth:
                        DrawSmooth(geometry, in projection, in pair, points, index);
                        break;
                    default:
                        DrawStep(geometry, in projection, in pair);
                        break;
                }
            }
        }

        /// <summary>根据当前选择在线段前部、中间或后部完成数值阶跃。</summary>
        /// <param name="geometry">这个图层的网格。</param>
        /// <param name="projection">两根轴的可见投影。</param>
        /// <param name="pair">当前的两条原始记录。</param>
        private void DrawStep(ChartGeometry geometry, in ChartProjection projection, in LinePair pair)
        {
            // 根据接收方对保持时间的选择确定唯一竖线位置。
            var a = pair.First.Value;
            var b = pair.Last.Value;
            if (_interpolation == ChartLineInterpolation.StepMiddle)
            {
                // 中间阶梯依次保留前值、竖直跃迁与后值。
                float middle = (float)(((double)a.x + b.x) * 0.5d);
                var low = new Vector2(middle, a.y);
                var high = new Vector2(middle, b.y);
                DrawPiece(geometry, in projection, in pair, a, low, 0f, 0.35f);
                DrawPiece(geometry, in projection, in pair, low, high, 0.35f, 0.65f);
                DrawPiece(geometry, in projection, in pair, high, b, 0.65f, 1f);
                return;
            }

            // 两端阶梯只需要其真正的转换拐点。
            var corner = _interpolation == ChartLineInterpolation.StepBefore ? new Vector2(a.x, b.y) : new Vector2(b.x, a.y);
            DrawPiece(geometry, in projection, in pair, a, corner, 0f, 0.5f);
            DrawPiece(geometry, in projection, in pair, corner, b, 0.5f, 1f);
        }

        /// <summary>以两端切线保证插值保留区间原始幅值范围。</summary>
        /// <param name="geometry">当前画面正在生成的网格。</param>
        /// <param name="projection">双轴固定或自动范围投影。</param>
        /// <param name="pair">需要插值的业务数据区间。</param>
        /// <param name="points">保留连续段和原始索引的数据列表。</param>
        /// <param name="index">区间末尾在显示列表中的位置。</param>
        private void DrawSmooth(ChartGeometry geometry, in ChartProjection projection, in LinePair pair,
            List<PreparedPoint> points, int index)
        {
            // 水平线与同一横坐标上的竖线直接采用真实端点。
            var a = pair.First.Value;
            var b = pair.Last.Value;
            double dx = (double)b.x - a.x;
            double dy = (double)b.y - a.y;
            if (dx == 0d || dy == 0d)
            {
                // 原有平坦段不额外增加采样或形状。
                DrawPiece(geometry, in projection, in pair, a, b, 0f, 1f);
                return;
            }

            // 在同一个有效连续段内读取两侧切线，视窗边缘继续使用原有邻点。
            double slope = dy / dx;
            Vector2? left = pair.First.BreakBefore ? AdjacentPoint(pair.First.Position, -1) : points[index - 2].Value;
            Vector2? right = index + 1 >= points.Count || points[index + 1].BreakBefore ?
                AdjacentPoint(pair.Last.Position, 1) : points[index + 1].Value;
            double first = left.HasValue ? Tangent((double)a.x - left.Value.x, (double)a.y - left.Value.y, dx, slope) : 1d;
            double last = right.HasValue ? Tangent((double)right.Value.x - b.x, (double)right.Value.y - b.y, dx, slope) : 1d;
            double length = first * first + last * last;
            if (length > 9d)
            {
                // 调整切线幅度，保证当前区间不会制造过冲。
                double scale = 3d / Math.Sqrt(length);
                first *= scale;
                last *= scale;
            }

            // 把同一个曲线定义离散为有限几何，拾取使用相同离散片段。
            const int steps = 9;
            var previous = a;
            for (int step = 1; step <= steps; step++)
            {
                // 按原始跨度的比例插值，可在反向轴同样保持正确。
                double t = step / (double)steps;
                double t2 = t * t;
                double t3 = t2 * t;
                double blend = ChartRuntimeCompatibility.Clamp(3d * t2 - 2d * t3 + first * (t3 - 2d * t2 + t) + last * (t3 - t2), 0d, 1d);
                var next = step == steps ? b : new Vector2((float)(a.x + dx * t), (float)(a.y + dy * blend));
                DrawPiece(geometry, in projection, in pair, previous, next, (step - 1f) / steps, (float)t);
                previous = next;
            }
        }

        /// <summary>取出同一原始连续路径中的相邻位置。</summary>
        /// <param name="position">当前点在排序后序列中的位置。</param>
        /// <param name="direction">前一个位置为 -1，后一个位置为 1。</param>
        /// <returns>仍在同一连续区段时返回实际邻点，否则返回空。</returns>
        private Vector2? AdjacentPoint(int position, int direction)
        {
            // 从原始路径找回视窗筛除的邻点，真实的缺测边界仍然结束插值。
            int neighbor = position + direction;
            if ((uint)neighbor >= (uint)_points.Count || _points[Math.Max(position, neighbor)].BreakBefore) return null;
            return _points[neighbor].Value;
        }

        /// <summary>从相邻区间计算相对于当前边的切线权重。</summary>
        /// <param name="neighborX">相邻区间的横向跨度。</param>
        /// <param name="neighborY">相邻区间的纵向跨度。</param>
        /// <param name="dx">当前区间的横向跨度。</param>
        /// <param name="slope">当前业务区间非零斜率。</param>
        /// <returns>可用于单调插值的相对切线。</returns>
        private static double Tangent(double neighborX, double neighborY, double dx, double slope)
        {
            // 方向返回、平坦段和局部极值都应当在共用顶点停止变化。
            if (neighborX == 0d || Math.Sign(neighborX) != Math.Sign(dx)) return 0d;
            double neighborSlope = neighborY / neighborX;
            if (Math.Sign(neighborSlope) != Math.Sign(slope)) return 0d;

            // 采用两段斜率的调和平均，归一化后直接与当前区间跨度叠加。
            return 2d * neighborSlope / (neighborSlope + slope);
        }

        /// <summary>把路径的一小段裁切显示并关联到正确的源区间。</summary>
        /// <param name="geometry">当前正在提交的 Canvas 几何。</param>
        /// <param name="projection">该图的轴投影。</param>
        /// <param name="pair">交互需要的源点组合及基线。</param>
        /// <param name="a">当前几何片段的原始开始位置。</param>
        /// <param name="b">当前几何片段的原始结束位置。</param>
        /// <param name="from">该小段起点在源区间中的比例。</param>
        /// <param name="to">该小段终点在源区间中的比例。</param>
        private void DrawPiece(ChartGeometry geometry, in ChartProjection projection, in LinePair pair, Vector2 a,
            Vector2 b, float from, float to)
        {
            // 面积可与绘图区相交，即使它的描边位于整个视口之外。
            if (_fill.a != 0 && a.x != b.x) DrawFill(geometry, in projection, a, b, pair.Baseline);
            if (_width <= 0f || !projection.TryProjectSegment(a, b, out var start, out var end,
                out double enter, out double exit) || (end - start).sqrMagnitude < 0.000001f) return;

            // 裁剪后的局部段与原始插值进度同时发布。
            geometry.AddLine(start, end, _width, _color);
            _pending.Add(new VisibleSegment(pair.First, pair.Last, start, end,
                Mathf.LerpUnclamped(from, to, (float)enter), Mathf.LerpUnclamped(from, to, (float)exit)));
        }

        /// <summary>用两个独立区域解释跨过业务基线的路径。</summary>
        /// <param name="geometry">本轮图形的网格。</param>
        /// <param name="projection">当前视口的轴值范围。</param>
        /// <param name="a">原始路径片段的首点。</param>
        /// <param name="b">原始路径片段的末点。</param>
        /// <param name="baseline">当前视口中的有效 Y 轴基线。</param>
        private void DrawFill(ChartGeometry geometry, in ChartProjection projection, Vector2 a, Vector2 b, float baseline)
        {
            // 跨越基线的四边形先按交点拆分，避免出现自交。
            if ((a.y < baseline && b.y > baseline) || (a.y > baseline && b.y < baseline))
            {
                // 同一真实交点连接基线上下的两片图形。
                double fraction = ((double)baseline - a.y) / ((double)b.y - a.y);
                var cross = new Vector2((float)(a.x + ((double)b.x - a.x) * fraction), baseline);
                DrawClippedFill(geometry, in projection, a, cross, baseline);
                DrawClippedFill(geometry, in projection, cross, b, baseline);
                return;
            }

            // 同一侧的区域直接构造一个凸轮廓。
            DrawClippedFill(geometry, in projection, a, b, baseline);
        }

        /// <summary>将曲线及基线之间的凸轮廓裁切到实际视口。</summary>
        /// <param name="geometry">当前面积形状的画布几何。</param>
        /// <param name="projection">当前折线的坐标轴投影。</param>
        /// <param name="a">位于基线一侧的路径起点。</param>
        /// <param name="b">位于基线同侧的路径终点。</param>
        /// <param name="baseline">用于面积的实际基线高度。</param>
        private void DrawClippedFill(ChartGeometry geometry, in ChartProjection projection, Vector2 a, Vector2 b,
            float baseline)
        {
            // 不为垂直边和贴合基线的区域准备退化图形。
            if (a.x == b.x || a.y == baseline && b.y == baseline) return;
#if UNITY_2021_2_OR_NEWER
            Span<Vector2> polygon = stackalloc Vector2[10];
            Span<Vector2> buffer = stackalloc Vector2[10];
#else
            var polygon = _clipPolygon;
            var buffer = _clipBuffer;
#endif
            polygon[0] = a;
            polygon[1] = b;
            polygon[2] = new Vector2(b.x, baseline);
            polygon[3] = new Vector2(a.x, baseline);
            var x = projection.XRange;
            var y = projection.YRange;

            // 同时裁切数值和类目边界，兼容固定和反向的任一轴。
            int count = ChartPolygonClip.Clip(polygon, 4, buffer, 0, Mathf.Min(x.x, x.y), true);
            count = ChartPolygonClip.Clip(buffer, count, polygon, 0, Mathf.Max(x.x, x.y), false);
            count = ChartPolygonClip.Clip(polygon, count, buffer, 1, Mathf.Min(y.x, y.y), true);
            count = ChartPolygonClip.Clip(buffer, count, polygon, 1, Mathf.Max(y.x, y.y), false);
            if (count < 3) return;

            // 面积采用三角扇绘制，交互仍指向业务曲线本身。
            var root = projection.Project(polygon[0]);
            var previous = projection.Project(polygon[1]);
            for (int index = 2; index < count; index++)
            {
                // 跳过共线或重复顶点产生的空三角形。
                var next = projection.Project(polygon[index]);
                var ab = previous - root;
                var ac = next - root;
                if (Mathf.Abs(ab.x * ac.y - ab.y * ac.x) > 0.0001f)
                    geometry.AddTriangle(root, previous, next, _fill);
                previous = next;
            }
        }

        /// <summary>一个相邻区间的业务记录和当前可见基线。</summary>
        private readonly struct LinePair
        {
            /// <summary>已准备的前一条业务记录。</summary>
            internal readonly PreparedPoint First;

            /// <summary>已准备的后一条业务记录。</summary>
            internal readonly PreparedPoint Last;

            /// <summary>该系列本轮用于面积解释的参考轴值。</summary>
            internal readonly float Baseline;

            /// <summary>把源区间和当前布局基线保留在一起。</summary>
            /// <param name="first">前一条业务记录。</param>
            /// <param name="last">后一条业务记录。</param>
            /// <param name="baseline">可见业务基线。</param>
            internal LinePair(PreparedPoint first, PreparedPoint last, float baseline)
            {
                // 生成多个几何片段时保持原始业务区间一致。
                First = first;
                Last = last;
                Baseline = baseline;
            }
        }
    }
}

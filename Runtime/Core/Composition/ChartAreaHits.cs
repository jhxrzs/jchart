using System.Collections.Generic;
using UnityEngine;

namespace JH
{
    /// <summary>保存已经提交的凸面拾取区域，使布局重建与指针读取相互独立。</summary>
    internal sealed class ChartAreaHits
    {
        /// <summary>当前实际画面采用的面片及来源。</summary>
        private List<Area> _displayed = new();

        /// <summary>本轮正在写入的面片。</summary>
        private List<Area> _pending = new();

        /// <summary>开始布置本次画面的有效区域。</summary>
        internal void Begin()
        {
            // 保留上次提交结果，直到本次网格成功替换。
            _pending.Clear();
        }

        /// <summary>增加能够支持有方向顶点的可交互三角形。</summary>
        /// <param name="a">第一个局部顶点。</param>
        /// <param name="b">第二个局部顶点。</param>
        /// <param name="c">第三个局部顶点。</param>
        /// <param name="hit">覆盖该区域的业务记录。</param>
        internal void AddTriangle(Vector2 a, Vector2 b, Vector2 c, ChartHit hit)
        {
            // 没有面积的几何不会形成整条边界上的假拾取。
            if (Mathf.Abs(Cross(b - a, c - a)) > 0.0001f)
                _pending.Add(new Area(a, b, c, hit));
        }

        /// <summary>按网格使用的对角线登记一个凸四边形。</summary>
        /// <param name="a">沿轮廓的第一个角。</param>
        /// <param name="b">沿轮廓的第二个角。</param>
        /// <param name="c">沿轮廓的第三个角。</param>
        /// <param name="d">沿轮廓的第四个角。</param>
        /// <param name="hit">和该区域一起提交的原始记录。</param>
        internal void AddQuad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, ChartHit hit)
        {
            // 与实际画面共同使用从第一个顶点到第三个顶点的对角线。
            AddTriangle(a, b, c, hit);
            AddTriangle(a, c, d, hit);
        }

        /// <summary>登记直角有效区间。</summary>
        /// <param name="bounds">实际绘制的矩形边界。</param>
        /// <param name="hit">覆盖该区域的业务记录。</param>
        internal void AddRect(Rect bounds, ChartHit hit)
        {
            // 每条边使用与几何提交相同的局部位置。
            AddQuad(bounds.min, new Vector2(bounds.xMin, bounds.yMax), bounds.max,
                new Vector2(bounds.xMax, bounds.yMin), hit);
        }

        /// <summary>图形提交后交换可交互区域。</summary>
        internal void Commit()
        {
            // 两个列表轮流保存可见结果，连续刷新可以复用存储。
            (_displayed, _pending) = (_pending, _displayed);
        }

        /// <summary>从最后绘制的可见面片往下查找业务记录。</summary>
        /// <param name="point">当前指针的局部位置。</param>
        /// <param name="hit">当前最上层实际覆盖指针的业务记录。</param>
        /// <returns>指针位于真实面积内时返回 true。</returns>
        internal bool TryHit(Vector2 point, out ChartHit hit)
        {
            // 非有限的指针位置不属于任何已绘制的局部面片。
            if (!float.IsFinite(point.x) || !float.IsFinite(point.y))
            {
                // 保持无命中的输出与正常空白区域一致。
                hit = default;
                return false;
            }

            // 视觉上后绘制的图形具有优先交互权。
            for (int index = _displayed.Count - 1; index >= 0; index--)
            {
                // 同时支持顺时针和逆时针的顶点顺序。
                var area = _displayed[index];
                float a = Cross(area.B - area.A, point - area.A);
                float b = Cross(area.C - area.B, point - area.B);
                float c = Cross(area.A - area.C, point - area.C);
                bool mixed = (a < 0 || b < 0 || c < 0) && (a > 0 || b > 0 || c > 0);
                if (mixed) continue;
                hit = area.Hit;
                return true;
            }

            // 没有可见面积覆盖当前位置。
            hit = default;
            return false;
        }

        /// <summary>计算两个方向向量的有符号平面叉积。</summary>
        /// <param name="a">第一个方向。</param>
        /// <param name="b">第二个方向。</param>
        /// <returns>可用于计算面片面积及判断方向的叉积。</returns>
        private static float Cross(Vector2 a, Vector2 b)
        {
            // 二维叉积等于三维结果的深度分量。
            return a.x * b.y - a.y * b.x;
        }

        /// <summary>一个三角形与盖住它的业务来源。</summary>
        private readonly struct Area
        {
            /// <summary>第一个局部顶点。</summary>
            internal readonly Vector2 A;

            /// <summary>第二个局部顶点。</summary>
            internal readonly Vector2 B;

            /// <summary>第三个局部顶点。</summary>
            internal readonly Vector2 C;

            /// <summary>用于拾取的业务标识与数值。</summary>
            internal readonly ChartHit Hit;

            /// <summary>将当前面片与其业务记录一起保存。</summary>
            /// <param name="a">第一个局部顶点。</param>
            /// <param name="b">第二个局部顶点。</param>
            /// <param name="c">第三个局部顶点。</param>
            /// <param name="hit">该面片对应的业务内容。</param>
            internal Area(Vector2 a, Vector2 b, Vector2 c, ChartHit hit)
            {
                // 面片和来源通过值类型一次保存。
                A = a;
                B = b;
                C = c;
                Hit = hit;
            }
        }
    }
}

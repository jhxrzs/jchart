using UnityEngine;

namespace JChart
{
    /// <summary>一条二维描边在同一个中心点进出时的两截边缘。</summary>
    internal readonly struct ChartStrokeJoin
    {
        /// <summary>入射段下侧相对于中心点的偏移。</summary>
        internal readonly Vector2 IncomingLower;

        /// <summary>入射段上侧相对于中心点的偏移。</summary>
        internal readonly Vector2 IncomingUpper;

        /// <summary>出射段下侧相对于中心点的偏移。</summary>
        internal readonly Vector2 OutgoingLower;

        /// <summary>出射段上侧相对于中心点的偏移。</summary>
        internal readonly Vector2 OutgoingUpper;

        /// <summary>内角缩至中心点时用于抗锯齿的共同方向。</summary>
        internal readonly Vector2 InsideNormal;

        /// <summary>斜切补面所在的一侧，下侧为负，上侧为正。</summary>
        internal readonly int BevelSide;

        /// <summary>准确折返时两段各自使用端头。</summary>
        internal readonly bool SplitsStroke;

        /// <summary>保存进出两段在接头处的边缘偏移。</summary>
        /// <param name="incomingLower">入射段下侧偏移。</param>
        /// <param name="incomingUpper">入射段上侧偏移。</param>
        /// <param name="outgoingLower">出射段下侧偏移。</param>
        /// <param name="outgoingUpper">出射段上侧偏移。</param>
        /// <param name="insideNormal">内角使用的共同方向。</param>
        /// <param name="bevelSide">需要补面的侧边，普通接头为零。</param>
        /// <param name="splitsStroke">是否分别使用两段端头。</param>
        private ChartStrokeJoin(Vector2 incomingLower, Vector2 incomingUpper, Vector2 outgoingLower,
            Vector2 outgoingUpper, Vector2 insideNormal, int bevelSide, bool splitsStroke)
        {
            // 保留两对边缘，使线身和补面共享相同的接缝位置。
            IncomingLower = incomingLower;
            IncomingUpper = incomingUpper;
            OutgoingLower = outgoingLower;
            OutgoingUpper = outgoingUpper;
            InsideNormal = insideNormal;
            BevelSide = bevelSide;
            SplitsStroke = splitsStroke;
        }

        /// <summary>在端头或普通斜接处给两段返回同一对边缘。</summary>
        /// <param name="offset">中心点到描边上侧的偏移。</param>
        /// <param name="normal">上侧的抗锯齿方向。</param>
        /// <returns>两段可以共用的描边截面。</returns>
        private static ChartStrokeJoin Shared(Vector2 offset, Vector2 normal)
        {
            // 两侧分布在中心线两边，出射段沿用同一截面。
            return new ChartStrokeJoin(-offset, offset, -offset, offset, normal, 0, false);
        }

        /// <summary>用相邻两段的方向、长度和半线宽求接头。</summary>
        /// <param name="incoming">指向中心点的入射段，缺少时为零。</param>
        /// <param name="outgoing">离开中心点的出射段，缺少时为零。</param>
        /// <param name="halfWidth">局部坐标中的半线宽。</param>
        /// <param name="allowExtraVertices">当前顶点缓冲是否容得下额外的接头顶点。</param>
        /// <returns>包含两段边缘和补面方向的接头。</returns>
        internal static ChartStrokeJoin Create(Vector2 incoming, Vector2 outgoing, float halfWidth,
            bool allowExtraVertices = true)
        {
            // 将相邻线段转成各自的单位法线，路径端头直接沿唯一可用的方向。
            float incomingLength = incoming.magnitude;
            float outgoingLength = outgoing.magnitude;
            var left = incomingLength > 0f ? new Vector2(-incoming.y, incoming.x) / incomingLength : Vector2.zero;
            var right = outgoingLength > 0f ? new Vector2(-outgoing.y, outgoing.x) / outgoingLength : Vector2.zero;
            if (left == Vector2.zero) return Shared(right * halfWidth, right);
            if (right == Vector2.zero) return Shared(left * halfWidth, left);

            // 折返时平分方向无定义，分别使用两段自己的端头。
            var bisector = (left + right).normalized;
            float turn = left.x * right.y - left.y * right.x;
            if (bisector == Vector2.zero || (Vector2.Dot(left, right) < 0f && Mathf.Abs(turn) <= 0.00001f))
            {
                // 顶点接近容量上限时保留有效截面，其余情况使用分开的端头。
                if (!allowExtraVertices) return Shared(right * halfWidth, right);
                return new ChartStrokeJoin(-left * halfWidth, left * halfWidth, -right * halfWidth,
                    right * halfWidth, right, 0, true);
            }

            // 斜接最多延伸到两倍半线宽，沿短边的退让最多占该段一半。
            float alignment = Vector2.Dot(bisector, right);
            float extension = halfWidth / Mathf.Max(alignment, 0.00001f);
            float tangent = Mathf.Abs(bisector.x * right.y - bisector.y * right.x);
            float available = Mathf.Min(incomingLength, outgoingLength) * 0.5f;
            float insideExtension = tangent > 0.00001f ? Mathf.Min(extension, available / tangent) : extension;
            if (alignment >= 0.5f && insideExtension >= extension)
                return Shared(bisector * extension, bisector);

            // 容量不足时限制斜接长度，避免交换短线段两端的截面次序。
            if (!allowExtraVertices)
                return Shared(bisector * Mathf.Min(insideExtension, halfWidth * 2f), bisector);

            // 两侧线身保持法线宽度，内角共享交点，外角留给斜切三角形。
            var inside = bisector * insideExtension;
            if (turn > 0f)
                return new ChartStrokeJoin(-left * halfWidth, inside, -right * halfWidth, inside, bisector, -1, false);
            return new ChartStrokeJoin(-inside, left * halfWidth, -inside, right * halfWidth, bisector, 1, false);
        }

        /// <summary>求与某一侧顶点共用的描边方向。</summary>
        /// <param name="offset">中心点到当前边缘的偏移。</param>
        /// <param name="side">下侧为负，上侧为正。</param>
        /// <returns>由着色器用于计算屏幕覆盖率的方向。</returns>
        internal Vector2 GetEdgeNormal(Vector2 offset, int side)
        {
            // 同一偏移在入射段、出射段和补面中得到相同方向。
            var normal = offset.normalized;
            return normal == Vector2.zero ? InsideNormal : normal * side;
        }
    }
}

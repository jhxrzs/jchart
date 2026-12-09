using System;
using UnityEngine;

namespace JH
{
    /// <summary>一个空间图可以共享的观察角度和投影方式。</summary>
    public readonly struct ChartView3D
    {
        /// <summary>绕竖直方向旋转的角度。</summary>
        public float Yaw { get; }

        /// <summary>绕水平方向的观察角度，负值显示上方。</summary>
        public float Pitch { get; }

        /// <summary>是否使用远小近大的透视投影。</summary>
        public bool Perspective { get; }

        /// <summary>建立图表相对于画布的三维观察配置。</summary>
        /// <param name="yaw">绕竖轴的旋转角度。</param>
        /// <param name="pitch">俯仰角，允许从负八十五到正八十五度。</param>
        /// <param name="perspective">是否使用透视。</param>
        public ChartView3D(float yaw, float pitch, bool perspective = false)
        {
            // 限制俯仰角并对旋转角取模，使任意有效输入保持稳定。
            if (!ChartRuntimeCompatibility.IsFinite(yaw)) throw new ArgumentOutOfRangeException(nameof(yaw));
            if (!ChartRuntimeCompatibility.IsFinite(pitch) || pitch < -85f || pitch > 85f)
                throw new ArgumentOutOfRangeException(nameof(pitch));
            Yaw = yaw % 360f;
            Pitch = pitch;
            Perspective = perspective;
        }
    }

    /// <summary>由观察交互设置不同空间系列的视角。</summary>
    public interface IChartSpatialView
    {
        /// <summary>定义下次空间场景提交使用的观察配置。</summary>
        ChartView3D View { get; set; }
    }

    /// <summary>把符合单位观察空间的顶点变换到 Canvas 局部位置。</summary>
    internal readonly struct SpatialCamera
    {
        /// <summary>透视观察点到场景中心的距离。</summary>
        private const float Distance = 3.2f;

        /// <summary>三维坐标转到观察空间的旋转。</summary>
        private readonly Quaternion _rotation;

        /// <summary>当前视角是否使用透视。</summary>
        private readonly bool _perspective;

        /// <summary>把投影适配到面板的统一缩放比。</summary>
        private readonly float _scale;

        /// <summary>视野适配后的局部平移。</summary>
        private readonly Vector2 _origin;

        /// <summary>为观察方向和单位空间建立实际显示范围。</summary>
        /// <param name="view">相机旋转与投影方式。</param>
        /// <param name="bounds">图形可使用的 Canvas 局部区域。</param>
        internal SpatialCamera(ChartView3D view, Rect bounds)
        {
            // 先投影单位立方体的八个角，从实际轮廓推导一致的屏幕尺度。
            _rotation = Quaternion.Euler(view.Pitch, view.Yaw, 0f);
            _perspective = view.Perspective;
            var min = Vector2.one * float.PositiveInfinity;
            var max = Vector2.one * float.NegativeInfinity;
            for (int index = 0; index < 8; index++)
            {
                // 每位索引选择一个维度的正端或负端。
                var corner = new Vector3((index & 1) == 0 ? -0.5f : 0.5f,
                    (index & 2) == 0 ? -0.5f : 0.5f, (index & 4) == 0 ? -0.5f : 0.5f);
                var projected = ProjectRotated(_rotation * corner, _perspective);
                min = Vector2.Min(min, projected);
                max = Vector2.Max(max, projected);
            }

            // 为画布轴注释和旋转边界保留适量余量。
            var span = max - min;
            _scale = Mathf.Min(bounds.width / span.x, bounds.height / span.y) * 0.86f;
            _origin = bounds.center - (max + min) * (0.5f * _scale);
        }

        /// <summary>输出一个顶点的真实局部位置与相机距离方向。</summary>
        /// <param name="point">单位场景空间中的位置。</param>
        /// <param name="screen">投影后的 Canvas 坐标。</param>
        /// <param name="depth">观察空间中的深度，越大越远。</param>
        /// <returns>顶点能形成有限有效投影时返回 true。</returns>
        internal bool TryProject(Vector3 point, out Vector2 screen, out float depth)
        {
            // 在透视近面后侧的有限顶点才可以交给绘图层。
            var camera = _rotation * point;
            depth = camera.z;
            screen = default;
            if (!ChartRuntimeCompatibility.IsFinite(depth) || _perspective && depth <= 0.02f - Distance) return false;
            screen = _origin + ProjectRotated(camera, _perspective) * _scale;
            return ChartRuntimeCompatibility.IsFinite(screen.x) && ChartRuntimeCompatibility.IsFinite(screen.y);
        }

        /// <summary>使用观察坐标计算平面位置。</summary>
        /// <param name="value">旋转后的三维位置。</param>
        /// <param name="perspective">是否根据观察距离缩放。</param>
        /// <returns>适配 Canvas 尺寸之前的平面位置。</returns>
        private static Vector2 ProjectRotated(Vector3 value, bool perspective)
        {
            // 正交投影保持各深度的比例一致。
            float factor = perspective ? Distance / (Distance + value.z) : 1f;
            return new Vector2(value.x, value.y) * factor;
        }
    }
}

using System;

namespace JChart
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
}

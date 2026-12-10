using System;
using UnityEngine;

namespace JH
{
    /// <summary>可序列化的三维图表观察方向及投影方式。</summary>
    [Serializable]
    public struct ChartViewDefinition
    {
        /// <summary>相机观察方向的水平转角。</summary>
        [SerializeField] private float yaw;

        /// <summary>相机观察方向的垂直转角。</summary>
        [SerializeField] private float pitch;

        /// <summary>是否使用透视投影。</summary>
        [SerializeField] private bool perspective;

        /// <summary>设置一个三维图表的初始观察方式。</summary>
        /// <param name="yaw">观察方向的水平转角。</param>
        /// <param name="pitch">观察方向的垂直转角。</param>
        /// <param name="perspective">是否使用透视投影。</param>
        public ChartViewDefinition(float yaw, float pitch, bool perspective = false)
        {
            // 同时保存角度与投影方式供预览和播放器使用。
            this.yaw = yaw;
            this.pitch = pitch;
            this.perspective = perspective;
        }

        /// <summary>生成已有空间图表可以读取的观察配置。</summary>
        /// <returns>当前保存的观察方向及投影方式。</returns>
        public ChartView3D CreateView()
        {
            // 由空间图表统一处理角度约束和投影算法。
            return new ChartView3D(yaw, pitch, perspective);
        }
    }
}

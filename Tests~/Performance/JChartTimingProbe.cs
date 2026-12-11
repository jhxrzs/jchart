using System.Diagnostics;
using UnityEngine;

namespace JChart
{
    /// <summary>
    ///  记录验证工程中一次图表刷新准备的实际耗时。
    /// </summary>
    public static class JChartTimingProbe
    {
        /// <summary>
        ///  已经完成的刷新准备次数。
        /// </summary>
        public static int Count { get; private set; }

        /// <summary>
        ///  最近一次准备耗费的 Stopwatch 计数。
        /// </summary>
        public static long Ticks { get; private set; }

        /// <summary>
        ///  基准主动提交 Canvas 的耗时。
        /// </summary>
        public static long CanvasTicks { get; private set; }

        /// <summary>
        ///  最近一次提交结束的 Stopwatch 计数。
        /// </summary>
        public static long Finished { get; private set; }

        /// <summary>
        ///  指示端到端基准是否正在计时。
        /// </summary>
        public static bool MeasureCanvas { get; set; }

        /// <summary>
        ///  记录一次已经完成的图表刷新准备。
        /// </summary>
        /// <param name="started">准备开始的 Stopwatch 计数。</param>
        public static void Complete(long started)
        {
            // 在 Canvas 自己的帧末重建之前度量这次提交。
            Ticks = Stopwatch.GetTimestamp() - started;
            long canvasStarted = Stopwatch.GetTimestamp();
            if (MeasureCanvas) Canvas.ForceUpdateCanvases();
            Finished = Stopwatch.GetTimestamp();
            CanvasTicks = Finished - canvasStarted;

            // 更新耗时后再发布完成计数。
            Count++;
        }
    }
}

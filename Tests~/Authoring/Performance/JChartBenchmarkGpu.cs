#if UNITY_2020_2_OR_NEWER
using System;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>通过测试专用的 D3D11 查询读取完整图表帧的 GPU 时间。</summary>
internal sealed class JChartBenchmarkGpu
{
    /// <summary>上一条已经记录到当前测试窗口的 GPU 采样序号。</summary>
    private ulong _sequence;

    /// <summary>构建中可用的 Unity 渲染线程事件入口。</summary>
    private readonly IntPtr _event;

    /// <summary>创建可选的 GPU 计时器，普通压力测试仍可独立运行。</summary>
    internal JChartBenchmarkGpu()
    {
        // 此插件只在用 D3D11 构建的独立性能测试中使用。
        if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Direct3D11) return;
        try
        {
            // Player 已加载测试插件时才能获取原生渲染线程回调。
            _event = GetBenchmarkEvent();
        }
        catch (DllNotFoundException)
        {
            // 开发者未复制可选测量插件时继续报告 CPU、GC 及网格批次。
            _event = IntPtr.Zero;
        }
    }

    /// <summary>将开始查询排在实际画布准备与提交之前。</summary>
    internal void Begin()
    {
        // 由 Unity 渲染线程发出 GPU 时间戳。
        if (_event != IntPtr.Zero) GL.IssuePluginEvent(_event, 1);
    }

    /// <summary>将结束查询排在最终相机渲染命令之后。</summary>
    internal void End()
    {
        // 同一图表帧的所有图元提交和抗锯齿解析均位于区间内。
        if (_event != IntPtr.Zero) GL.IssuePluginEvent(_event, 2);
    }

    /// <summary>读取 GPU 已经自然完成的最新绘制区间。</summary>
    /// <param name="milliseconds">D3D11 GPU 时间戳换算的毫秒数。</param>
    /// <param name="primitives">同一段区间中实际进入管线的图元数量。</param>
    /// <returns>存在新完成且包含实际图形的 GPU 查询时返回 true。</returns>
    internal bool TryRead(out double milliseconds, out ulong primitives)
    {
        // 等待由独立渲染线程发布的数据，本线程不阻塞 GPU。
        milliseconds = 0;
        primitives = 0;
        if (_event == IntPtr.Zero) return false;
        ulong current = ReadBenchmarkSample(out ulong nanoseconds, out primitives);
        if (current == 0 || current == _sequence) return false;
        _sequence = current;
        milliseconds = nanoseconds / 1000000d;
        return milliseconds > 0d && primitives > 0;
    }

    /// <summary>取得在 D3D11 渲染线程执行的测试回调。</summary>
    /// <returns>可由 Unity 排入渲染队列的函数地址。</returns>
    [DllImport("JChartGpuTiming", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr GetBenchmarkEvent();

    /// <summary>读取已经完成的最新一组原生 GPU 查询。</summary>
    /// <param name="nanoseconds">这一帧 GPU 工作的纳秒数。</param>
    /// <param name="primitives">该采样区间实际绘制的图元数。</param>
    /// <returns>发布的数据序号。</returns>
    [DllImport("JChartGpuTiming", CallingConvention = CallingConvention.Cdecl)]
    private static extern ulong ReadBenchmarkSample(out ulong nanoseconds, out ulong primitives);
}
#endif

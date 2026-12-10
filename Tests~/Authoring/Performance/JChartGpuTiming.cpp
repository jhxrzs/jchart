#include <d3d11.h>
#include "IUnityGraphics.h"
#include "IUnityGraphicsD3D11.h"
#include <array>
#include <atomic>
#include <cstdint>
#include <wrl/client.h>

namespace
{
    using Microsoft::WRL::ComPtr;

    /// <summary>记录一段图表帧渲染需要的 D3D11 查询。</summary>
    struct FrameQueries
    {
        /// <summary>返回此区间的计时频率和时钟是否跳变。</summary>
        ComPtr<ID3D11Query> interval;

        /// <summary>首条图表绘制命令之前的时间戳。</summary>
        ComPtr<ID3D11Query> start;

        /// <summary>最后一条画布命令之后的时间戳。</summary>
        ComPtr<ID3D11Query> finish;

        /// <summary>用于确认这一帧实际绘制了图元的流水线统计。</summary>
        ComPtr<ID3D11Query> statistics;

        /// <summary>结束标记是否已提交，查询结果尚未取走。</summary>
        bool submitted = false;
    };

    /// <summary>允许异步等待结果的最大帧槽数量。</summary>
    constexpr size_t FrameSlots = 32;

    /// <summary>在 GPU 返回结果前复用的查询环。</summary>
    std::array<FrameQueries, FrameSlots> frames;

    /// <summary>Unity 运行时提供的 D3D11 设备入口。</summary>
    IUnityGraphicsD3D11* graphics = nullptr;

    /// <summary>只由 Unity 渲染线程使用的设备上下文。</summary>
    ComPtr<ID3D11DeviceContext> context;

    /// <summary>准备提交下一段绘制的查询槽编号。</summary>
    size_t current = 0;

    /// <summary>当前渲染区间已经发出开始信号。</summary>
    bool writing = false;

    /// <summary>最近一次有效查询的 GPU 耗时。</summary>
    std::atomic<uint64_t> nanoseconds{0};

    /// <summary>最近一次有效查询统计的实际图元数。</summary>
    std::atomic<uint64_t> primitives{0};

    /// <summary>通知主线程已经有一条完成读数的发布序号。</summary>
    std::atomic<uint64_t> serial{0};

    /// <summary>读取已经自然结束的 GPU 查询。</summary>
    void ReadCompleted()
    {
        // 只检查已经排队的帧，避免人为阻塞下一帧。
        for (auto& frame : frames)
        {
            // 请求频率、时间和流水线统计时禁止刷新命令队列。
            if (!frame.submitted) continue;
            D3D11_QUERY_DATA_TIMESTAMP_DISJOINT frequency{};
            D3D11_QUERY_DATA_PIPELINE_STATISTICS stats{};
            uint64_t begin = 0;
            uint64_t end = 0;
            constexpr UINT noFlush = D3D11_ASYNC_GETDATA_DONOTFLUSH;
            if (context->GetData(frame.interval.Get(), &frequency, sizeof(frequency), noFlush) != S_OK ||
                context->GetData(frame.start.Get(), &begin, sizeof(begin), noFlush) != S_OK ||
                context->GetData(frame.finish.Get(), &end, sizeof(end), noFlush) != S_OK ||
                context->GetData(frame.statistics.Get(), &stats, sizeof(stats), noFlush) != S_OK) continue;
            // 回收已完成的查询槽，只发布时间戳稳定且有图形的区间。
            frame.submitted = false;
            if (frequency.Disjoint || frequency.Frequency == 0 || end <= begin || stats.IAPrimitives == 0) continue;
            nanoseconds.store(static_cast<uint64_t>(static_cast<double>(end - begin) * 1e9 / frequency.Frequency),
                std::memory_order_relaxed);
            primitives.store(stats.IAPrimitives, std::memory_order_relaxed);
            serial.fetch_add(1, std::memory_order_release);
        }
    }

    /// <summary>在渲染线程为这一帧提交起止时间戳。</summary>
    /// <param name="phase">一表示开始区间，二表示结束区间。</param>
    void UNITY_INTERFACE_API OnRender(int phase)
    {
        // 用 Unity 实际正在绘制的设备提交查询。
        if (!graphics || !graphics->GetDevice()) return;
        auto* device = graphics->GetDevice();
        if (!context) device->GetImmediateContext(context.GetAddressOf());

        // 开始阶段先回收已经完成的旧查询。
        if (phase == 1)
        {
            // 查询槽正在等待上次结果时跳过本次采样。
            ReadCompleted();
            auto& frame = frames[current];
            writing = !frame.submitted;
            if (!writing) return;
            // 每个槽按需创建计时和管线统计查询，后续帧继续使用。
            if (!frame.interval)
            {
                // 依次创建频率区间、两个时间戳和几何图元计数。
                D3D11_QUERY_DESC desc{D3D11_QUERY_TIMESTAMP_DISJOINT, 0};
                HRESULT result = device->CreateQuery(&desc, frame.interval.GetAddressOf());
                desc.Query = D3D11_QUERY_TIMESTAMP;
                result |= device->CreateQuery(&desc, frame.start.GetAddressOf());
                result |= device->CreateQuery(&desc, frame.finish.GetAddressOf());
                desc.Query = D3D11_QUERY_PIPELINE_STATISTICS;
                result |= device->CreateQuery(&desc, frame.statistics.GetAddressOf());
                if (FAILED(result))
                {
                    // 释放本次只成功初始化了一部分的查询。
                    frame = FrameQueries{};
                    writing = false;
                    return;
                }
            }
            // 将开始标记排在后续的完整画布和相机绘制之前。
            context->Begin(frame.interval.Get());
            context->Begin(frame.statistics.Get());
            context->End(frame.start.Get());
        }
        else if (phase == 2 && writing)
        {
            // 关闭与当前帧配对的查询并让出下一槽。
            auto& frame = frames[current];
            context->End(frame.finish.Get());
            context->End(frame.statistics.Get());
            context->End(frame.interval.Get());
            frame.submitted = true;
            current = (current + 1) % FrameSlots;
            writing = false;
        }
    }
}

/// <summary>在独立测试 Player 加载时取得原生图形接口。</summary>
/// <param name="interfaces">Unity 注册的插件接口集合。</param>
extern "C" UNITY_INTERFACE_EXPORT void UNITY_INTERFACE_API UnityPluginLoad(IUnityInterfaces* interfaces)
{
    // 这份计时插件只服务 Windows D3D11 的独立压力测试。
    graphics = interfaces->Get<IUnityGraphicsD3D11>();
}

/// <summary>随 Unity 卸载插件时释放持有的 D3D11 查询。</summary>
extern "C" UNITY_INTERFACE_EXPORT void UNITY_INTERFACE_API UnityPluginUnload()
{
    // 结束测试后不再保留设备和查询接口。
    frames = {};
    context.Reset();
    graphics = nullptr;
}

/// <summary>向 Unity 主线程公开可以投递到渲染队列的回调。</summary>
/// <returns>接收开始或结束计时事件的函数地址。</returns>
extern "C" UNITY_INTERFACE_EXPORT UnityRenderingEvent UNITY_INTERFACE_API GetBenchmarkEvent()
{
    // 事件实际执行于 Unity 渲染线程。
    return OnRender;
}

/// <summary>从 Unity 主线程读出最近完成的 GPU 样本。</summary>
/// <param name="time">绘图在 GPU 上消耗的纳秒数。</param>
/// <param name="drawPrimitives">与该图表帧采样对应的流水线图元数。</param>
/// <returns>发布样本的序号，用于下一帧跳过重复读数。</returns>
extern "C" UNITY_INTERFACE_EXPORT uint64_t UNITY_INTERFACE_API ReadBenchmarkSample(uint64_t* time, uint64_t* drawPrimitives)
{
    // 先读取发布序号，再取得渲染线程生成的数据。
    auto stamp = serial.load(std::memory_order_acquire);
    *time = nanoseconds.load(std::memory_order_relaxed);
    *drawPrimitives = primitives.load(std::memory_order_relaxed);
    return stamp;
}
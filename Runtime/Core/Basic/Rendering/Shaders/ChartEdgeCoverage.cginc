#ifndef JCHART_EDGE_COVERAGE_INCLUDED
#define JCHART_EDGE_COVERAGE_INCLUDED

/// <summary>将轮廓外扩的屏幕像素数换算为局部距离。</summary>
/// <param name="position">扩张前的局部位置。</param>
/// <param name="normal">局部轮廓的单位法线。</param>
/// <param name="screenPixels">轮廓朝外需要覆盖的屏幕像素数。</param>
/// <returns>允许的局部外扩距离和对应的屏幕像素数。</returns>
float2 GetEdgeExpansion(float4 position, float2 normal, float screenPixels)
{
    // 利用当前 Canvas 的投影换算局部法线和切线。
    float2 tangent = float2(normal.y, -normal.x);
    float4 centerClip = UnityObjectToClipPos(position);
    float4 normalClip = UnityObjectToClipPos(position + float4(normal, 0, 0));
    float4 tangentClip = UnityObjectToClipPos(position + float4(tangent, 0, 0));
    if (min(centerClip.w, min(normalClip.w, tangentClip.w)) <= 0.0001) return 0;

    // 将扩张量换算成垂直于轮廓的实际屏幕像素。
    float2 halfScreen = _ScreenParams.xy * 0.5;
    float2 center = centerClip.xy / centerClip.w;
    float2 normalPixels = (normalClip.xy / normalClip.w - center) * halfScreen;
    float2 tangentPixels = (tangentClip.xy / tangentClip.w - center) * halfScreen;
    float pixelsPerUnit = abs(tangentPixels.x * normalPixels.y - tangentPixels.y * normalPixels.x)
        / max(length(tangentPixels), 0.0001);
    if (pixelsPerUnit <= 0.0001) return 0;

    // 将极小投影的外扩限制在 Mesh 包围盒预留的范围内。
    float expansion = min(screenPixels / pixelsPerUnit, 8.0);
    return float2(expansion, expansion * pixelsPerUnit);
}


/// <summary>读取一个像素与实际描边的交叠比例。</summary>
/// <param name="coordinate">已外扩描边内从零到一的横向坐标。</param>
/// <param name="expansion">描边每侧新增的屏幕像素数。</param>
/// <returns>像素被原始描边覆盖的比例。</returns>
float GetStrokeCoverage(float coordinate, float expansion)
{
    // 从投影后的坐标梯度恢复像素宽度，再扣除两侧外扩。
    float width = rcp(max(length(float2(ddx(coordinate), ddy(coordinate))), 0.00001));
    float halfWidth = max(0, width * 0.5 - expansion);
    float offset = (coordinate - 0.5) * width;

    // 取像素宽度与原描边的交集，使不足一像素的线保持比例亮度。
    return saturate(min(0.5, halfWidth - offset) - max(-0.5, -halfWidth - offset));
}

#endif

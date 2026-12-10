// Derived from Unity UI/Default and UnityUI.cginc, Copyright (c) 2016 Unity Technologies.
// MIT license (see UnityBuiltinShaderLicense.txt).
#ifndef JCHART_UI_DEFAULT_INCLUDED
#define JCHART_UI_DEFAULT_INCLUDED

#include "UnityCG.cginc"
#include "UnityUI.cginc"
#if !defined(JCHART_EDGE_COVERAGE_OFF)
#include "ChartEdgeCoverage.cginc"
#endif

/// <summary>Canvas 传入的 UI 顶点和图表边缘数据。</summary>
struct JChartUiVertex
{
    float4 position : POSITION;
    float4 color : COLOR;
    float2 uv : TEXCOORD0;
    float2 coverage : TEXCOORD1;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

/// <summary>Unity UI 采样、遮罩和可选描边计算所需的插值数据。</summary>
struct JChartUiFragment
{
    float4 position : SV_POSITION;
    fixed4 color : COLOR;
    float2 textureUv : TEXCOORD0;
    float4 mask : TEXCOORD1;
    #if !defined(JCHART_EDGE_COVERAGE_OFF)
    float4 edge : TEXCOORD2;
    float shape : TEXCOORD3;
    #endif
    #if defined(JCHART_UI_PLOT_STROKE)
    float chartU : TEXCOORD4;
    #endif
    UNITY_VERTEX_OUTPUT_STEREO
};

// 这些参数由原生 CanvasRenderer 或与 UI/Default 对齐的材质提供。
sampler2D _MainTex;
float4 _MainTex_ST;
fixed4 _TextureSampleAdd;
fixed4 _Color;
float4 _ClipRect;
float _UIMaskSoftnessX;
float _UIMaskSoftnessY;
int _UIVertexColorAlwaysGammaSpace;
#if defined(JCHART_UI_PLOT_STROKE)
float _ChartEffectAmount;
#else
// 图元标记与 ChartGeometry 的 UV0 约定一致。
static const float FilledSectorMarker = 10.0;

/// <summary>实心扇区径向边沿逆时针法线内缩时的标记基值。</summary>
static const float FilledCounterclockwiseCut = 11.0;

/// <summary>实心扇区径向边沿顺时针法线内缩时的标记基值。</summary>
static const float FilledClockwiseCut = 12.0;

/// <summary>实心扇区中参与径向边内缩的填充圆心标记。</summary>
static const float FilledCutApex = 13.0;

/// <summary>径向覆盖带中靠近填充区的圆心标记。</summary>
static const float GapCutApex = -14.0;
static const float RingAngleBias = 6.0;
static const float MinimumRingMarker = 2.0;

/// <summary>圆环径向边编码的下界。</summary>
static const float MinimumRingCutMarker = 16.0;

/// <summary>圆环径向边沿逆时针法线内缩时的弧角偏移。</summary>
static const float RingCounterclockwiseCut = 20.0;

/// <summary>圆环径向边沿顺时针法线内缩时的弧角偏移。</summary>
static const float RingClockwiseCut = 30.0;
static const float GapNormalAngleBias = 6.0;
static const float MaximumGapEdgeMarker = -2.0;

/// <summary>判断 UV0 是否记录了圆环半径与弧角。</summary>
/// <param name="marker">UV0.z 中的图元标记。</param>
/// <returns>该顶点是否属于圆环填充区。</returns>
bool IsRingVertex(float marker)
{
    // 圆环的常规弧点与径向边端点各占一个编码区间。
    return marker >= MinimumRingCutMarker || (marker >= MinimumRingMarker && marker < FilledSectorMarker);
}
#endif

/// <summary>使用 Unity UI 的分段近似转换 Canvas 传入的 Gamma 顶点颜色。</summary>
/// <param name="value">保持在 Gamma 空间的三个颜色通道。</param>
/// <returns>转换后的线性颜色。</returns>
half3 JChartUiGammaToLinear(half3 value)
{
    // 采用 UI/Default 所用的低值和高值近似，保留深色精度。
    half3 low = 0.0849710 * value - 0.000163029;
    half3 high = value * (value * (value * 0.265885 + 0.736584) - 0.00980184) + 0.00319697;
    return value < (half3)0.0725490 ? low : high;
}

/// <summary>还原 Canvas 用于普通纹理采样的坐标。</summary>
/// <param name="uv">顶点提供的原始材质坐标和附加参数。</param>
/// <returns>应用材质纹理偏移前的 UV。</returns>
float2 GetJChartTextureUv(float4 uv)
{
    #if !defined(JCHART_UI_PLOT_STROKE)
    // 实心扇区的覆盖带与填充区都在圆心采样纹理中心。
    if (uv.z == FilledCutApex || uv.z == GapCutApex) return float2(0.5, 0.5);

    // 圆环复用了 UV0.xy 传输两个半径，纹理坐标按内外弧恢复。
    if (IsRingVertex(uv.z))
        return uv.w < 0 ? float2(0, 0) : float2(1, 1);
    #endif

    // 普通图元和独立折线直接传入原来的材质坐标。
    return uv.xy;
}

#if !defined(JCHART_EDGE_COVERAGE_OFF)
#if !defined(JCHART_UI_PLOT_STROKE)
/// <summary>计算两条径向边内缩半个屏幕像素后的圆心交点。</summary>
/// <param name="position">扇区在 CPU 上的圆心位置。</param>
/// <param name="angles">两条边内法线相对于横轴的弧度。</param>
/// <param name="radius">扇区的实际外半径。</param>
/// <returns>供填充区和两条覆盖带共用的局部位移。</returns>
float2 GetSectorApexShift(float4 position, float2 angles, float radius)
{
    // 两条边以同一个圆心投影，各自换算屏幕半像素对应的局部距离。
    float2 first = float2(cos(angles.x), sin(angles.x));
    float2 last = float2(cos(angles.y), sin(angles.y));
    float firstInset = GetEdgeExpansion(position, first, 0.5).x;
    float lastInset = GetEdgeExpansion(position, last, 0.5).x;
    float determinant = first.x * last.y - first.y * last.x;
    float limit = min(radius * 0.25, 8.0);
    float2 offset;

    // 求两条内缩边的交点，让两条覆盖带在同一位置交会。
    if (abs(determinant) > 0.001)
    {
        offset = (firstInset * float2(last.y, -last.x) - lastInset * float2(first.y, -first.x)) / determinant;
    }
    else
    {
        // 半圆使用共同法线，接近重合的反向法线继续共用原圆心。
        float2 common = first + last;
        float magnitude = length(common);
        if (magnitude < 0.001) return 0;
        float2 normal = common / magnitude;
        offset = normal * max(firstInset, lastInset);
    }

    // 极窄扇区的交点停止在填充区内，避免尖角穿过外弧。
    return offset * min(1.0, limit / max(length(offset), 0.00001));
}

/// <summary>求圆弧端点向扇区内缩时的局部位移。</summary>
/// <param name="position">CPU 上的圆弧端点。</param>
/// <param name="direction">从圆心到该端点的单位向量。</param>
/// <param name="side">逆时针为正，顺时针为负。</param>
/// <param name="limit">此端点在扇区内允许移动的距离。</param>
/// <returns>沿径向边内法线的局部位移。</returns>
float2 GetSectorCutInset(float4 position, float2 direction, float side, float limit)
{
    // 在屏幕中覆盖实际边界两侧，过窄的扇区按自身宽度限制内缩。
    float2 inward = float2(-direction.y, direction.x) * side;
    return inward * min(limit, GetEdgeExpansion(position, inward, 0.5).x);
}
#endif

/// <summary>为带有描边参数的图元外扩顶点并输出覆盖数据。</summary>
/// <param name="position">允许在轮廓法线方向外扩的原始位置。</param>
/// <param name="uv">由图表网格传入的边缘参数。</param>
/// <param name="edge">计算像素覆盖率时使用的插值。</param>
/// <param name="shape">用于选择线段或圆弧覆盖的标志。</param>
void ExpandJChartUiEdge(inout float4 position, float4 uv, out float4 edge, out float shape)
{
    // 普通填充图形只使用原始位置，覆盖率保持为一。
    edge = 0;
    shape = 0;

    #if defined(JCHART_UI_PLOT_STROKE)
    if (abs(uv.z) > 1.5)
    {
        // 独立折线沿共享接头法线外扩，并保留接头需要的余量。
        float side = sign(uv.z);
        float2 normal = float2(uv.z - side * 3.0, uv.w);
        float2 expansion = GetEdgeExpansion(position, normal, 1.0);
        position.xy += normal * side * expansion.x;
        edge = float4(side > 0 ? 1.0 : 0.0, expansion.y, 0, 0);
        shape = 1;
    }
    #else
    if (uv.z == FilledCutApex || uv.z == GapCutApex)
    {
        // 两条覆盖带的内端与扇区填充区使用同一个圆心交点。
        float2 offset = GetSectorApexShift(position, uv.xy, uv.w);
        position.xy += offset;
        bool feather = uv.z == GapCutApex;
        edge = feather ? float4(1, 0, 0, 0) : float4(offset, 0, uv.w);
        shape = feather ? 3 : 2;
    }
    else if (IsRingVertex(uv.z))
    {
        // 常规圆环以有符号半径区分内外，径向端点兼用其绝对值记录内缩上限。
        bool cut = uv.z >= MinimumRingCutMarker;
        bool clockwise = uv.z > (RingCounterclockwiseCut + RingClockwiseCut) * 0.5;
        float bias = cut ? (clockwise ? RingClockwiseCut : RingCounterclockwiseCut) : RingAngleBias;
        float angle = uv.z - bias;
        float2 direction = float2(cos(angle), sin(angle));
        bool inner = uv.w < 0;
        float radius = inner ? uv.x : uv.y;

        // 内外弧沿径向外扩，有缝端点再沿径向边的内法线移动。
        float expansion = GetEdgeExpansion(position, direction, 1.0).x;
        expansion = inner ? -min(expansion, radius) : expansion;
        float2 inset = cut ? GetSectorCutInset(position, direction, clockwise ? -1.0 : 1.0, abs(uv.w)) : 0;
        position.xy += direction * expansion + inset;
        edge = float4(direction * (radius + expansion) + inset, uv.xy);
        shape = 2;
    }
    else if (uv.z >= FilledSectorMarker)
    {
        // 常规圆心维持原位，外缘按实际半径扩张一个候选像素。
        float2 direction = uv.xy * 2.0 - 1.0;
        float expansion = dot(direction, direction) > 0.25
            ? GetEdgeExpansion(position, direction, 1.0).x : 0;
        float2 inset = 0;

        // 有缝扇区的首尾从圆弧位置内缩，和覆盖带的内侧相接。
        if (uv.z >= FilledCounterclockwiseCut)
        {
            bool clockwise = uv.z >= FilledClockwiseCut;
            float marker = clockwise ? FilledClockwiseCut : FilledCounterclockwiseCut;
            inset = GetSectorCutInset(position, direction, clockwise ? -1.0 : 1.0, (uv.z - marker) * uv.w);
        }
        position.xy += direction * expansion + inset;
        edge = float4(direction * (uv.w + expansion) + inset, 0, uv.w);
        shape = 2;
    }
    else if (uv.z < MaximumGapEdgeMarker)
    {
        // 覆盖带横跨真实边界，负值为实色内侧，零和正值为透明外侧。
        float angle = -uv.z - GapNormalAngleBias;
        float2 normal = float2(cos(angle), sin(angle));
        float padding = min(abs(uv.w), GetEdgeExpansion(position, normal, 0.5).x);
        position.xy += normal * sign(uv.w) * padding;
        edge.x = uv.w < 0 ? 1.0 : 0.0;
        shape = 3;
    }
    else if (dot(uv.zw, uv.zw) > 0.25)
    {
        // 线身只在描边两侧外扩半个像素。
        float side = uv.y < 0.5 ? -1.0 : 1.0;
        float2 expansion = GetEdgeExpansion(position, uv.zw, 0.5);
        position.xy += uv.zw * (side * expansion.x);
        edge = float4(uv.y, expansion.y, 0, 0);
        shape = 1;
    }
    #endif
}

/// <summary>求描边或圆弧对当前像素的覆盖比例。</summary>
/// <param name="edge">顶点着色器输出的线段或圆弧参数。</param>
/// <param name="shape">当前图元使用的覆盖公式。</param>
/// <returns>用于乘入 UI 透明度的覆盖比例。</returns>
float GetJChartUiCoverage(float4 edge, float shape)
{
    #if !defined(JCHART_UI_PLOT_STROKE)
    if (shape > 2.5)
    {
        // 径向边从边界内的实色过渡到边界外的透明。
        return saturate(edge.x);
    }

    if (shape > 1.5)
    {
        // 圆环用外圆覆盖减去内孔覆盖，窄环也保持相应亮度。
        float radius = length(edge.xy);
        float pixelWidth = max(length(float2(ddx(radius), ddy(radius))), 0.00001);
        float outer = saturate(0.5 + (edge.w - radius) / pixelWidth);
        float hole = edge.z > 0 ? saturate(0.5 + (edge.z - radius) / pixelWidth) : 0;
        return saturate(outer - hole);
    }
    #endif

    // 描边读取横向交叠，普通填充保留采样后的透明度。
    return shape > 0.5 ? GetStrokeCoverage(edge.x, edge.y) : 1;
}
#endif

/// <summary>沿用 UI/Default 的单通道立体绘制、颜色和矩形遮罩计算。</summary>
/// <param name="input">Canvas 提交的原始 UI 顶点。</param>
/// <returns>包含原生 UI 数据及可选边缘覆盖参数的顶点。</returns>
JChartUiFragment TransformJChartUiVertex(JChartUiVertex input)
{
    // 保留 Unity 为单通道立体绘制提供的实例和眼睛索引。
    JChartUiFragment output;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

    // 原生纹理仍使用自己的缩放和偏移，折线进度读取原始横坐标。
    float4 geometryUv = float4(input.uv, input.coverage);
    output.textureUv = TRANSFORM_TEX(GetJChartTextureUv(geometryUv), _MainTex);
    #if defined(JCHART_UI_PLOT_STROKE)
    output.chartU = input.uv.x;
    #endif

    // 只有开启抗锯齿的编译变体才外扩并携带边缘数据。
    #if !defined(JCHART_EDGE_COVERAGE_OFF)
    ExpandJChartUiEdge(input.position, geometryUv, output.edge, output.shape);
    #endif
    output.position = UnityObjectToClipPos(input.position);

    // UI/Default 使用画布中最终的定位结果计算矩形和软边裁切。
    float2 pixelSize = output.position.w;
    pixelSize /= abs(mul((float2x2)UNITY_MATRIX_P, _ScreenParams.xy));
    float4 clampedRect = clamp(_ClipRect, -2e10, 2e10);
    output.mask = float4(input.position.xy * 2 - clampedRect.xy - clampedRect.zw,
        0.25 / (0.25 * half2(_UIMaskSoftnessX, _UIMaskSoftnessY) + abs(pixelSize)));

    // 在使用 Gamma 顶点色的 Canvas 上复用 Unity UI 的转换方式。
    if (_UIVertexColorAlwaysGammaSpace && !IsGammaSpace())
        input.color.rgb = JChartUiGammaToLinear(input.color.rgb);
    output.color = input.color * _Color;
    return output;
}

/// <summary>按 UI/Default 的采样和遮罩流程合成图表片元。</summary>
/// <param name="input">当前像素接收到的 UI 数据。</param>
/// <returns>用于 Canvas 的预乘 Alpha 颜色。</returns>
fixed4 ShadeJChartUiFragment(JChartUiFragment input) : SV_Target
{
    // 对齐 Unity UI 的顶点 Alpha 精度及 Alpha8 纹理加色规则。
    input.color.a = round(input.color.a * half(255)) * half(1.0 / 255.0);
    half4 color = input.color * (tex2D(_MainTex, input.textureUv) + _TextureSampleAdd);

    // 旧折线的显示进度与抗锯齿开关彼此独立。
    #if defined(JCHART_UI_PLOT_STROKE)
    color.a *= step(0, _ChartEffectAmount - input.chartU);
    #endif
    #if !defined(JCHART_EDGE_COVERAGE_OFF)
    color.a *= GetJChartUiCoverage(input.edge, input.shape);
    #endif

    // 使用 UI/Default 的矩形软边和裁切阈值。
    #ifdef UNITY_UI_CLIP_RECT
    half2 mask = saturate((_ClipRect.zw - _ClipRect.xy - abs(input.mask.xy)) * input.mask.zw);
    color.a *= mask.x * mask.y;
    #endif
    #ifdef UNITY_UI_ALPHACLIP
    clip(color.a - 0.001);
    #endif

    // 依照 Unity 6 的原生 UI 输出预乘颜色。
    color.rgb *= color.a;
    return color;
}
#endif

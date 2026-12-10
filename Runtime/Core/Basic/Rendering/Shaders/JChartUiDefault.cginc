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
    float4 uv : TEXCOORD0;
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
    #if defined(JCHART_UI_LEGACY_STROKE)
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
#if defined(JCHART_UI_LEGACY_STROKE)
float _ChartEffectAmount;
#else
// 图元标记与 ChartGeometry 的 UV0 约定一致。
static const float FilledSectorMarker = 10.0;
static const float RingAngleBias = 6.0;
static const float MinimumRingMarker = 2.0;
static const float GapNormalAngleBias = 6.0;
static const float MaximumGapEdgeMarker = -2.0;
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
    #if !defined(JCHART_UI_LEGACY_STROKE)
    // 圆环复用了 UV0.xy 传输两个半径，纹理坐标按内外弧恢复。
    if (uv.z >= MinimumRingMarker && uv.z < FilledSectorMarker)
        return uv.w < 0 ? float2(0, 0) : float2(1, 1);
    #endif

    // 普通图元和独立折线直接传入原来的材质坐标。
    return uv.xy;
}

#if !defined(JCHART_EDGE_COVERAGE_OFF)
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

    #if defined(JCHART_UI_LEGACY_STROKE)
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
    if (uv.z >= FilledSectorMarker)
    {
        // 圆心维持原位，外缘按实际半径扩张一个候选像素。
        float2 direction = uv.xy * 2.0 - 1.0;
        float expansion = dot(direction, direction) > 0.25
            ? GetEdgeExpansion(position, direction, 1.0).x : 0;
        position.xy += direction * expansion;
        edge = float4(direction * (uv.w + expansion), 0, uv.w);
        shape = 2;
    }
    else if (uv.z >= MinimumRingMarker)
    {
        // 圆环内外弧朝相反方向外扩，保留实际的内外半径。
        float angle = uv.z - RingAngleBias;
        float2 direction = float2(cos(angle), sin(angle));
        float expansion = GetEdgeExpansion(position, direction, 1.0).x;
        expansion = uv.w < 0 ? -min(expansion, -uv.w) : expansion;
        position.xy += direction * expansion;
        edge = float4(direction * (abs(uv.w) + expansion), uv.xy);
        shape = 2;
    }
    else if (uv.z < MaximumGapEdgeMarker)
    {
        // 真实间隔中只外扩覆盖带的外侧，并保留相邻扇区间的背景。
        float angle = -uv.z - GapNormalAngleBias;
        float2 normal = float2(cos(angle), sin(angle));
        float padding = min(uv.w, GetEdgeExpansion(position, normal, 1.0).x);
        position.xy += normal * padding;
        edge.x = uv.w > 0 ? 0.0 : 1.0;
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
    #if !defined(JCHART_UI_LEGACY_STROKE)
    if (shape > 2.5)
    {
        // 覆盖带从原始边界的实色平滑过渡到透明。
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
    output.textureUv = TRANSFORM_TEX(GetJChartTextureUv(input.uv), _MainTex);
    #if defined(JCHART_UI_LEGACY_STROKE)
    output.chartU = input.uv.x;
    #endif

    // 只有开启抗锯齿的编译变体才外扩并携带边缘数据。
    #if !defined(JCHART_EDGE_COVERAGE_OFF)
    ExpandJChartUiEdge(input.position, input.uv, output.edge, output.shape);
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
    #if defined(JCHART_UI_LEGACY_STROKE)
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

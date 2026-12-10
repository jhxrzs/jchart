Shader "JChart/Grid Line"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0

        [Toggle(_VERTICAL_ON)] _Vertical ("Vertical", Float) = 0
        _DotCount ("DotCount", Range(0, 1000)) = 0
        _EachLength ("EachLength", Range(0, 1)) = 0.5
        _MinPixelWidth ("Minimum Screen Width (px)", Range(0, 8)) = 1.5
        [HideInInspector] _GridLocalWidth ("Grid Local Width", Float) = -1
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "CanUseSpriteAtlas"="True" }

        Stencil
        {
            Ref [_Stencil]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
            Comp [_StencilComp]
            Pass [_StencilOp]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend One OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            Name "GridLine"

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma shader_feature_local _VERTICAL_ON
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP
            #pragma multi_compile _ JCHART_EDGE_COVERAGE_OFF
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            // 保留 uGUI Image 的顶点输入和颜色通道。
            struct GridVertex
            {
                float4 position : POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            // 将横向距离和两侧扩张量传给片元，用于恢复原始线宽。
            struct GridFragment
            {
                float4 position : SV_POSITION;
                fixed4 color : COLOR;
                float2 lineUv : TEXCOORD0;
                float expansion : TEXCOORD1;
                float4 mask : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            fixed4 _Color;
            float _DotCount;
            float _EachLength;
            float _MinPixelWidth;
            float _GridLocalWidth;
            float4 _ClipRect;
            float _UIMaskSoftnessX;
            float _UIMaskSoftnessY;

            /// <summary>在网格线两侧留出足够的屏幕像素供片元阶段绘制。</summary>
            /// <param name="position">输入顶点的位置，沿横向厚度方向移动。</param>
            /// <param name="along">沿线条长度方向的单位向量。</param>
            /// <param name="across">沿线条厚度方向的单位向量。</param>
            /// <param name="side">当前顶点位于线条中心的哪一侧。</param>
            /// <returns>每一侧实际扩张的屏幕像素数量。</returns>
            float ExpandStrip(inout float4 position, float2 along, float2 across, float side)
            {
                // 未设最小宽度时直接使用 Image 原有的四边形。
                if (_MinPixelWidth <= 0) return 0;

                // 将长度和厚度方向分别投影到当前摄像机的渲染目标。
                float4 centerClip = UnityObjectToClipPos(position);
                float4 alongClip = UnityObjectToClipPos(position + float4(along, 0, 0));
                float4 acrossClip = UnityObjectToClipPos(position + float4(across, 0, 0));
                if (min(centerClip.w, min(alongClip.w, acrossClip.w)) <= 0.0001) return 0;

                // 求厚度方向在屏幕中垂直于线条的分量，抵消 Canvas 和摄像机的缩放。
                float2 targetHalfSize = _ScreenParams.xy * 0.5;
                float2 centerNdc = centerClip.xy / centerClip.w;
                float2 alongPixels = (alongClip.xy / alongClip.w - centerNdc) * targetHalfSize;
                float2 acrossPixels = (acrossClip.xy / acrossClip.w - centerNdc) * targetHalfSize;
                float pixelsPerUnit = abs(alongPixels.x * acrossPixels.y - alongPixels.y * acrossPixels.x)
                    / max(length(alongPixels), 0.0001);
                if (pixelsPerUnit <= 0.0001) return 0;

                #ifdef JCHART_EDGE_COVERAGE_OFF
                // 相机旁路只将实际图元加宽到最低宽度。
                float expansion = _GridLocalWidth >= 0 ? max(0, _MinPixelWidth - _GridLocalWidth * pixelsPerUnit) * 0.5 : 0;
                #else
                // 解析覆盖路径额外预留半像素。
                float expansion = _MinPixelWidth * 0.5 + 0.5;
                #endif
                position.xy += across * (side * expansion / pixelsPerUnit);
                return expansion;
            }

            /// <summary>将 Image 顶点转换为携带网格线方向和裁切信息的顶点。</summary>
            /// <param name="input">Image 提供的顶点、颜色和 UV。</param>
            /// <returns>用于屏幕栅格化的扩张顶点。</returns>
            GridFragment vert(GridVertex input)
            {
                // 建立顶点和 uGUI 的颜色、立体渲染状态。
                GridFragment output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                // 统一使用 U 沿线条、V 沿厚度的顺序。
                #ifdef _VERTICAL_ON
                output.lineUv = input.uv.yx;
                float2 along = float2(0, 1);
                float2 across = float2(1, 0);
                #else
                output.lineUv = input.uv.xy;
                float2 along = float2(1, 0);
                float2 across = float2(0, 1);
                #endif

                // 在最终投影前扩大网格，避免亚像素几何没有片元可绘制。
                float side = output.lineUv.y < 0.5 ? -1 : 1;
                output.expansion = ExpandStrip(input.position, along, across, side);
                output.position = UnityObjectToClipPos(input.position);
                output.color = input.color * _Color;

                // RectMask2D 使用扩张后的顶点计算裁切，保留原有遮罩边界。
                float2 pixelSize = output.position.w / max(abs(mul((float2x2)UNITY_MATRIX_P, _ScreenParams.xy)), 0.0001);
                float4 clipRect = clamp(_ClipRect, -2e10, 2e10);
                output.mask = float4(
                    input.position.xy * 2 - clipRect.xy - clipRect.zw,
                    0.25 / (0.25 * float2(_UIMaskSoftnessX, _UIMaskSoftnessY) + abs(pixelSize)));
                return output;
            }

            /// <summary>计算周期虚线从原点到指定相位的实线部分总长度。</summary>
            /// <param name="phase">所需积分位置对应的周期数。</param>
            /// <returns>该位置之前的实线长度。</returns>
            float DashIntegral(float phase)
            {
                // 每个完整周期贡献相同的长度，再累计当前周期中已覆盖的部分。
                return floor(phase) * _EachLength + min(frac(phase), _EachLength);
            }

            /// <summary>根据当前渲染目标的像素覆盖计算网格线颜色。</summary>
            /// <param name="input">插值后的颜色、线条坐标和裁切范围。</param>
            /// <returns>合成网格线所需的预乘颜色。</returns>
            fixed4 frag(GridFragment input) : SV_Target
            {
                float alpha = input.color.a;
                #ifdef JCHART_EDGE_COVERAGE_OFF
                // 旁路按虚线设置选择像素，不重复计算横向边缘和虚线覆盖率。
                if (_DotCount > 0) alpha *= step(frac(input.lineUv.x * _DotCount), _EachLength);
                #else
                // 通过厚度 UV 的屏幕导数得到扩张后网格的实际像素宽度。
                float widthInPixels = rcp(max(length(float2(ddx(input.lineUv.y), ddy(input.lineUv.y))), 0.00001));
                if (input.expansion > 0)
                {
                    // 去掉扩张量后恢复原始宽度，再按屏幕像素下限绘制。
                    float originalWidth = widthInPixels - 2 * input.expansion;
                    float halfWidth = max(originalWidth, _MinPixelWidth) * 0.5;
                    float distance = abs(input.lineUv.y - 0.5) * widthInPixels;
                    alpha *= saturate(halfWidth + 0.5 - distance);
                }

                // 缩小时按像素内的虚线覆盖率混合，避免整段虚线落在像素间。
                float phase = input.lineUv.x * _DotCount;
                float footprint = max(fwidth(phase), 0.0001);
                if (_DotCount > 0)
                {
                    float halfFootprint = footprint * 0.5;
                    alpha *= saturate((DashIntegral(phase + halfFootprint) - DashIntegral(phase - halfFootprint)) / footprint);
                }
                #endif

                // 保留 uGUI 的矩形裁切和 Alpha Clip。
                #ifdef UNITY_UI_CLIP_RECT
                half2 mask = saturate((_ClipRect.zw - _ClipRect.xy - abs(input.mask.xy)) * input.mask.zw);
                alpha *= mask.x * mask.y;
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                clip(alpha - 0.001);
                #endif

                // 输出预乘颜色，沿用材质现有的混合方式。
                return fixed4(input.color.rgb * alpha, alpha);
            }
            ENDCG
        }
    }

    Fallback Off
}

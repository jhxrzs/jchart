Shader "JChart/Line Edge Coverage"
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
        _ChartEffectAmount ("ChartEffectAmount", Range(0, 1)) = 0
        [HideInInspector] _JChartStrokeEdgeCoverage ("Stroke Edge Coverage", Float) = 1
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend One OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex TransformVertex
            #pragma fragment ShadeFragment
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP
            #include "UnityCG.cginc"
            #include "../../../Basic/Rendering/Shaders/ChartEdgeCoverage.cginc"

            /// <summary>旧折线提供的位置、颜色与材质坐标。</summary>
            struct StrokeVertex
            {
                float4 position : POSITION;
                fixed4 color : COLOR;
                float4 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            /// <summary>用于描边效果、边缘覆盖与裁切的插值数据。</summary>
            struct StrokeFragment
            {
                float4 position : SV_POSITION;
                fixed4 color : COLOR;
                float4 stroke : TEXCOORD0;
                float4 mask : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            fixed4 _Color;
            float _ChartEffectAmount;
            float4 _ClipRect;
            float _UIMaskSoftnessX;
            float _UIMaskSoftnessY;

            /// <summary>沿连接顶点的法线扩张描边两侧。</summary>
            /// <param name="input">折线写入的原始顶点。</param>
            /// <returns>保持图表材质坐标和遮罩信息的绘制顶点。</returns>
            StrokeFragment TransformVertex(StrokeVertex input)
            {
                // 保留旧材质按横坐标控制显示范围的语义。
                StrokeFragment output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.color = input.color * _Color;
                output.stroke = float4(input.uv.x, 0, 0, 0);

                // 连接处共享同一对顶点，自定义特效输出的普通顶点直接绘制。
                if (abs(input.uv.z) > 1.5)
                {
                    // 还原描边法线，给两段方向不同的连接位置留出覆盖余量。
                    float side = sign(input.uv.z);
                    float2 normal = float2(input.uv.z - side * 3.0, input.uv.w);
                    float2 expansion = GetEdgeExpansion(input.position, normal, 1.0);
                    input.position.xy += normal * side * expansion.x;
                    output.stroke.yzw = float3(side > 0 ? 1.0 : 0.0, expansion.y, 1.0);
                }

                // 对扩张后的可见范围执行标准 uGUI 矩形裁切。
                output.position = UnityObjectToClipPos(input.position);
                float2 pixelSize = output.position.w /
                    max(abs(mul((float2x2)UNITY_MATRIX_P, _ScreenParams.xy)), 0.0001);
                float4 clipRect = clamp(_ClipRect, -2e10, 2e10);
                output.mask = float4(input.position.xy * 2.0 - clipRect.xy - clipRect.zw,
                    0.25 / (0.25 * float2(_UIMaskSoftnessX, _UIMaskSoftnessY) + abs(pixelSize)));
                return output;
            }

            /// <summary>计算描边显示范围、边缘覆盖和遮罩以后的颜色。</summary>
            /// <param name="input">当前像素对应的折线参数。</param>
            /// <returns>用于 Canvas 透明合成的预乘颜色。</returns>
            fixed4 ShadeFragment(StrokeFragment input) : SV_Target
            {
                // 保留旧描边对图层透明度和横向显示进度的处理。
                float alpha = round(input.color.a * 255.0) / 255.0;
                alpha *= step(0, _ChartEffectAmount - input.stroke.x);
                if (input.stroke.w > 0.5) alpha *= GetStrokeCoverage(input.stroke.y, input.stroke.z);

                // 可见边缘仍受矩形遮罩和透明裁切限制。
                #ifdef UNITY_UI_CLIP_RECT
                half2 mask = saturate((_ClipRect.zw - _ClipRect.xy - abs(input.mask.xy)) * input.mask.zw);
                alpha *= mask.x * mask.y;
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                clip(alpha - 0.001);
                #endif

                // 使用与原材质相同的预乘颜色混合模式。
                return fixed4(input.color.rgb * alpha, alpha);
            }
            ENDCG
        }
    }

    Fallback Off
}

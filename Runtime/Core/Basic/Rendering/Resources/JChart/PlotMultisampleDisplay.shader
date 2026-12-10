// Derived from Unity UI/Default. See UnityBuiltinShaderLicense.txt.
Shader "Hidden/JChart/Plot Multisample Display"
{
    Properties
    {
        [PerRendererData] _MainTex ("Resolved Plot", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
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
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend One OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex TransformResolvedPlot
            #pragma fragment CompositePlot
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP
            #define JCHART_EDGE_COVERAGE_OFF
            #include "../../Shaders/JChartUiDefault.cginc"

            /// <summary>将解析四边形的纹理坐标直接交给原 Canvas。</summary>
            /// <param name="input">解析网格提供的顶点和纹理坐标。</param>
            /// <returns>用于合成和裁切的顶点数据。</returns>
            JChartUiFragment TransformResolvedPlot(JChartUiVertex input)
            {
                // 解析纹理满幅使用，材质纹理由 CanvasRenderer 直接绑定。
                JChartUiFragment output = TransformJChartUiVertex(input);
                output.textureUv = input.uv.xy;
                return output;
            }

            /// <summary>在原 Graphic 上合成已解析的图层纹理。</summary>
            /// <param name="input">原始 Canvas 的变换、颜色和遮罩数据。</param>
            /// <returns>保留软遮罩和 Canvas 透明度的预乘像素。</returns>
            half4 CompositePlot(JChartUiFragment input) : SV_Target
            {
                // 纹理已经过预乘，Canvas 的透明度同时乘到颜色和 Alpha。
                half4 color = tex2D(_MainTex, input.textureUv);
                color.rgb *= input.color.rgb;
                half opacity = input.color.a;
                #ifdef UNITY_UI_CLIP_RECT
                half2 mask = saturate((_ClipRect.zw - _ClipRect.xy - abs(input.mask.xy)) * input.mask.zw);
                opacity *= mask.x * mask.y;
                #endif

                // 模板遮罩由同一 Graphic 的原生材质派生流程处理。
                color *= opacity;
                #ifdef UNITY_UI_ALPHACLIP
                clip(color.a - 0.001);
                #endif
                return color;
            }
            ENDCG
        }
    }
}

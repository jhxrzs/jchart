Shader "JChart/Geometry Edge Coverage"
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
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" }

        Stencil
        {
            Ref [_Stencil]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
            Comp [_StencilComp]
            Pass [_StencilOp]
        }

        Cull Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend One OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            Name "EdgeCoverage"

            CGPROGRAM
            #pragma target 3.0
            #pragma vertex TransformVertex
            #pragma fragment ShadeFragment
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP
            #include "UnityCG.cginc"
            #include "../../../Basic/Rendering/Shaders/ChartEdgeCoverage.cginc"

            /// <summary>Canvas 提交的原始顶点和边缘参数。</summary>
            struct GeometryVertex
            {
                float4 position : POSITION;
                fixed4 color : COLOR;
                float4 geometry : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            /// <summary>绘制曲线边缘和 uGUI 裁切需要的插值数据。</summary>
            struct GeometryFragment
            {
                float4 position : SV_POSITION;
                fixed4 color : COLOR;
                float4 edge : TEXCOORD0;
                float4 mask : TEXCOORD1;
                float shape : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            fixed4 _Color;
            float4 _ClipRect;
            float _UIMaskSoftnessX;
            float _UIMaskSoftnessY;

            // UV0.z 的图元约定与 ChartGeometry 写入的标记一致。
            static const float FilledSectorMarker = 10.0;
            static const float RingAngleBias = 6.0;
            static const float MinimumRingMarker = 2.0;

            /// <summary>只外扩拥有边缘参数的图元，并带上裁切坐标。</summary>
            /// <param name="input">几何批次中的原始顶点。</param>
            /// <returns>供光栅化和片元处理的顶点。</returns>
            GeometryFragment TransformVertex(GeometryVertex input)
            {
                // 普通填充三角形只用原始位置和颜色。
                GeometryFragment output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.color = input.color * _Color;
                output.shape = 0;
                output.edge = 0;

                if (input.geometry.z >= FilledSectorMarker)
                {
                    // 圆的中心点维持原位，外缘沿原始半径扩大候选区域。
                    float2 direction = input.geometry.xy * 2.0 - 1.0;
                    float expansion = dot(direction, direction) > 0.25
                        ? GetEdgeExpansion(input.position, direction, 1.0).x : 0;
                    input.position.xy += direction * expansion;
                    output.edge = float4(direction * (input.geometry.w + expansion), 0, input.geometry.w);
                    output.shape = 2;
                }
                else if (input.geometry.z >= MinimumRingMarker)
                {
                    // 圆环的内外弧朝相反方向外扩，同时保留原先的实际半径。
                    float angle = input.geometry.z - RingAngleBias;
                    float2 direction = float2(cos(angle), sin(angle));
                    float expansion = GetEdgeExpansion(input.position, direction, 1.0).x;
                    expansion = input.geometry.w < 0 ? -min(expansion, -input.geometry.w) : expansion;
                    input.position.xy += direction * expansion;
                    output.edge = float4(direction * (abs(input.geometry.w) + expansion), input.geometry.xy);
                    output.shape = 2;
                }
                else if (dot(input.geometry.zw, input.geometry.zw) > 0.25)
                {
                    // 直边只需要半像素覆盖范围，端点和连接处继续使用原先的几何。
                    float side = input.geometry.y < 0.5 ? -1.0 : 1.0;
                    float2 expansion = GetEdgeExpansion(input.position, input.geometry.zw, 0.5);
                    input.position.xy += input.geometry.zw * (side * expansion.x);
                    output.edge = float4(input.geometry.y, expansion.y, 0, 0);
                    output.shape = 1;
                }

                // 用外扩后的位置进行原生 RectMask2D 裁切。
                output.position = UnityObjectToClipPos(input.position);
                float2 pixelSize = output.position.w /
                    max(abs(mul((float2x2)UNITY_MATRIX_P, _ScreenParams.xy)), 0.0001);
                float4 clipRect = clamp(_ClipRect, -2e10, 2e10);
                output.mask = float4(input.position.xy * 2.0 - clipRect.xy - clipRect.zw,
                    0.25 / (0.25 * float2(_UIMaskSoftnessX, _UIMaskSoftnessY) + abs(pixelSize)));
                return output;
            }

            /// <summary>按真实图元覆盖比例输出预乘颜色。</summary>
            /// <param name="input">当前像素的颜色、边缘参数和裁切信息。</param>
            /// <returns>用于和已有画面合成的颜色。</returns>
            fixed4 ShadeFragment(GeometryFragment input) : SV_Target
            {
                // 实心图元默认保留原有顶点 Alpha。
                float alpha = input.color.a;
                if (input.shape > 1.5)
                {
                    // 用外圆覆盖减去内孔覆盖，亚像素宽度的窄环仍保持正确亮度。
                    float radius = length(input.edge.xy);
                    float pixelWidth = max(length(float2(ddx(radius), ddy(radius))), 0.00001);
                    float outside = saturate(0.5 + (input.edge.w - radius) / pixelWidth);
                    float hole = input.edge.z > 0 ? saturate(0.5 + (input.edge.z - radius) / pixelWidth) : 0;
                    alpha *= saturate(outside - hole);
                }
                else if (input.shape > 0.5)
                {
                    // 用像素内的交叠长度覆盖线的两侧，极细线也保留正确亮度。
                    alpha *= GetStrokeCoverage(input.edge.x, input.edge.y);
                }

                // 用 uGUI 的矩形遮罩约束已抗锯齿的颜色。
                #ifdef UNITY_UI_CLIP_RECT
                half2 mask = saturate((_ClipRect.zw - _ClipRect.xy - abs(input.mask.xy)) * input.mask.zw);
                alpha *= mask.x * mask.y;
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                clip(alpha - 0.001);
                #endif

                // 与 Canvas 的透明图层按预乘 Alpha 混合。
                return fixed4(input.color.rgb * alpha, alpha);
            }
            ENDCG
        }
    }

    Fallback Off
}

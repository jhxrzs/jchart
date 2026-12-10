// Derived from Unity UI/Default. See UnityBuiltinShaderLicense.txt.
Shader "Hidden/JChart/Plot Multisample Capture"
{
    Properties
    {
        _MainTex ("Source", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        [HideInInspector] _PlotProjection ("Projection", Vector) = (1,1,0,0)
    }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Blend One OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex TransformPlotVertex
            #pragma fragment ShadePlot
            #define JCHART_EDGE_COVERAGE_OFF
            #include "../../Shaders/JChartUiDefault.cginc"

            int _PlotSource;
            float _ChartEffectAmount;
            half4 _BottomColor;
            half4 _TopColor;
            float _PlotAlphaClip;
            float4 _PlotProjection;

            /// <summary>将网格局部坐标映射到多采样目标的裁剪空间。</summary>
            /// <param name="input">来自组件的原始网格顶点。</param>
            /// <returns>直接交给离屏目标的顶点及原始纹理坐标。</returns>
            JChartUiFragment TransformPlotVertex(JChartUiVertex input)
            {
                // 保留原材质的采样规则，并独立传递动画所用的原始坐标。
                JChartUiFragment output = TransformJChartUiVertex(input);
                output.mask.xy = input.uv.xy;
                output.position = float4(input.position.xy * _PlotProjection.xy + _PlotProjection.zw, 0.5, 1);
                #if UNITY_UV_STARTS_AT_TOP
                output.position.y = -output.position.y;
                #endif
                return output;
            }

            /// <summary>以预乘颜色绘制原始几何，让目标保存每个覆盖样本。</summary>
            /// <param name="input">来自原图层网格的采样参数。</param>
            /// <returns>用于多样本目标的预乘颜色。</returns>
            half4 ShadePlot(JChartUiFragment input) : SV_Target
            {
                // 普通 UI 和组合几何沿用原有的纹理与颜色。
                half4 color = input.color * (tex2D(_MainTex, input.textureUv) + _TextureSampleAdd);

                // 独立折线与面积图继续遵守原材质的显示进度和渐变。
                if (_PlotSource == 1) color.a *= step(0, _ChartEffectAmount - input.mask.x);
                if (_PlotSource == 2)
                {
                    float progress = step(0, _ChartEffectAmount - input.mask.x) * input.mask.y;
                    color = lerp(_BottomColor, _TopColor, input.mask.y) * progress;
                }

                // 保存正确的透明度，使纹理可以再次叠加在任意底色上。
                if (_PlotAlphaClip > 0.5) clip(color.a - 0.001);
                color.rgb *= color.a;
                return color;
            }
            ENDCG
        }
    }
}

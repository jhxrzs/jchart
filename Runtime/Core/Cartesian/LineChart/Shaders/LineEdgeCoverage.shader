// Derived from Unity UI/Default, Copyright (c) 2016 Unity Technologies.
// MIT license (see Runtime/Core/Basic/Rendering/Shaders/UnityBuiltinShaderLicense.txt).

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

        [Toggle(JCHART_EDGE_COVERAGE_OFF)] _DisableEdgeCoverage ("Disable Edge Antialiasing", Float) = 0
        _ChartEffectAmount ("ChartEffectAmount", Range(0, 1)) = 0
        [HideInInspector] _JChartStrokeEdgeCoverage ("Stroke Edge Coverage", Float) = 1
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent"
            "IgnoreProjector"="True"
            "RenderType"="Transparent"
            "PreviewType"="Plane"
            "CanUseSpriteAtlas"="True"
        }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend One OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            Name "Default"
            CGPROGRAM
            #pragma vertex TransformJChartUiVertex
            #pragma fragment ShadeJChartUiFragment
            #pragma target 3.0
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP
            #pragma multi_compile _ JCHART_EDGE_COVERAGE_OFF
            #define JCHART_UI_LEGACY_STROKE 1
            #include "../../../Basic/Rendering/Shaders/JChartUiDefault.cginc"
            ENDCG
        }
    }

    Fallback "UI/Default"
}

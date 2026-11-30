Shader "TraitFall/UI/TutorialSpotlightDim"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)

        _DimColor ("Dim Color", Color) = (0, 0, 0, 0.75)
        _OverallAlpha ("Overall Alpha", Range(0, 1)) = 0.0
        _RectSize ("Rect Size (W, H, 0, 0)", Vector) = (1920, 1080, 0, 0)

        _Hole1 ("Hole 1 (cx, cy, halfW, halfH)", Vector) = (960, 540, 120, 120)
        _Hole1Params ("Hole 1 Params (radius, active, feather, unused)", Vector) = (120, 0, 10, 0)

        _Hole2 ("Hole 2 (cx, cy, halfW, halfH)", Vector) = (960, 540, 120, 90)
        _Hole2Params ("Hole 2 Params (radius, active, feather, unused)", Vector) = (28, 0, 12, 0)

        _Hole3 ("Hole 3 (cx, cy, halfW, halfH)", Vector) = (960, 540, 120, 90)
        _Hole3Params ("Hole 3 Params (radius, active, feather, unused)", Vector) = (28, 0, 12, 0)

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
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            Name "Default"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            #pragma shader_feature_local_fragment UNITY_UI_CLIP_RECT
            #pragma shader_feature_local_fragment UNITY_UI_ALPHACLIP

            struct Attributes
            {
                float4 positionOS   : POSITION;
                float4 color        : COLOR;
                float2 uv           : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS    : SV_POSITION;
                float4 color         : COLOR;
                float2 uv            : TEXCOORD0;
                float4 worldPosition : TEXCOORD1;
            };

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _Color;
                half4 _DimColor;
                float _OverallAlpha;
                float4 _RectSize;
                float4 _Hole1;
                float4 _Hole1Params;
                float4 _Hole2;
                float4 _Hole2Params;
                float4 _Hole3;
                float4 _Hole3Params;
            CBUFFER_END

            float4 _ClipRect;

            inline bool UnityGet2DClipping(in float2 position, in float4 clipRect)
            {
                return position.x < clipRect.x || position.x > clipRect.z || position.y < clipRect.y || position.y > clipRect.w;
            }

            inline float sdRoundedBox(float2 p, float2 center, float2 halfSize, float radius)
            {
                float2 hs = max(halfSize, float2(1.0, 1.0));
                float r = min(radius, min(hs.x, hs.y));
                float2 q = abs(p - center) - max(hs - r, 0.0);
                return length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - r;
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.worldPosition = input.positionOS;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = TRANSFORM_TEX(input.uv, _MainTex);
                output.color = input.color * _Color;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float2 rectSize = max(_RectSize.xy, float2(1.0, 1.0));
                float2 p = input.uv * rectSize;

                float d1 = sdRoundedBox(p, _Hole1.xy, _Hole1.zw, _Hole1Params.x);
                float f1 = max(_Hole1Params.z, 1.0);
                float vis1 = (1.0 - smoothstep(-f1, f1, d1)) * saturate(_Hole1Params.y);

                float d2 = sdRoundedBox(p, _Hole2.xy, _Hole2.zw, _Hole2Params.x);
                float f2 = max(_Hole2Params.z, 1.0);
                float vis2 = (1.0 - smoothstep(-f2, f2, d2)) * saturate(_Hole2Params.y);

                float d3 = sdRoundedBox(p, _Hole3.xy, _Hole3.zw, _Hole3Params.x);
                float f3 = max(_Hole3Params.z, 1.0);
                float vis3 = (1.0 - smoothstep(-f3, f3, d3)) * saturate(_Hole3Params.y);

                float cut = saturate(max(vis1, max(vis2, vis3)));
                float outA = _DimColor.a * (1.0 - cut) * _OverallAlpha * input.color.a;
                half4 col = half4(_DimColor.rgb, outA);

                #ifdef UNITY_UI_CLIP_RECT
                if (UnityGet2DClipping(input.worldPosition.xy, _ClipRect))
                {
                    col.a = 0;
                }
                #endif

                #ifdef UNITY_UI_ALPHACLIP
                clip(col.a - 0.001);
                #endif

                return col;
            }
            ENDHLSL
        }
    }
}

Shader "UI/UI_Grayscale"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _GrayscaleAmount ("Grayscale Amount", Range(0, 1)) = 1.0

        // UI Mask & Stencil 관련 필수 프로퍼티들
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

        // UI 마스킹을 위한 스텐실(Stencil) 설정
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
                float4 positionCS   : SV_POSITION;
                float4 color        : COLOR;
                float2 uv           : TEXCOORD0;
                float4 worldPosition : TEXCOORD1; // 마스킹 클리핑용 월드 좌표
            };

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _Color;
                half _GrayscaleAmount;
            CBUFFER_END

            // UI Mask Clip Rect를 위해 필요
            float4 _ClipRect;

            // Rect Clip 판정 함수 (Unity UI 기본 함수 대체)
            inline bool UnityGet2DClipping (in float2 position, in float4 clipRect)
            {
                return position.x < clipRect.x || position.x > clipRect.z || position.y < clipRect.y || position.y > clipRect.w;
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                // 월드 좌표는 UI 클리핑 연산에 사용됨
                output.worldPosition = input.positionOS;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = TRANSFORM_TEX(input.uv, _MainTex);
                output.color = input.color * _Color; // 틴트 컬러와 버텍스 컬러(Image의 Color 속성) 곱하기
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                half4 color = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv) * input.color;

                // UI Mask 클리핑 연산
                #ifdef UNITY_UI_CLIP_RECT
                if (UnityGet2DClipping(input.worldPosition.xy, _ClipRect))
                {
                    color.a = 0;
                }
                #endif

                // 흑백(Grayscale) 변환 및 보간 (Lerp)
                half3 grayscaleWeight = half3(0.299, 0.587, 0.114);
                half gray = dot(color.rgb, grayscaleWeight);
                
                // 보정된 색상 적용 (알파는 기존 투명도 유지)
                color.rgb = lerp(color.rgb, half3(gray, gray, gray), _GrayscaleAmount);

                #ifdef UNITY_UI_ALPHACLIP
                clip (color.a - 0.001);
                #endif

                return color;
            }
            ENDHLSL
        }
    }
}
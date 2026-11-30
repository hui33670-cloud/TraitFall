Shader "TraitFall/ToonTextured"
{
    Properties
    {
        [MainTexture] _BaseMap ("Base Map (UV)", 2D) = "white" {}
        [MainColor] _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        _DetailTex ("Stone Detail (Triplanar)", 2D) = "white" {}
        _DetailTile ("Detail Scale", Float) = 2.5
        _DetailStrength ("Detail Strength", Range(0, 1)) = 0.25
        _UseVertexColor ("Use Vertex Color (0/1)", Range(0, 1)) = 0
        _ShadowThreshold ("Shadow Threshold", Range(0, 1)) = 0.48
        _ShadowSoftness ("Shadow Softness", Range(0.001, 0.5)) = 0.05
        _ShadowColor ("Shadow Tint", Color) = (0.34, 0.30, 0.50, 1)
        _RimColor ("Rim Color", Color) = (0.14, 0.12, 0.22, 1)
        _RimPower ("Rim Power", Range(0.5, 8)) = 3.2
        _AmbientStrength ("Ambient Strength", Range(0, 2)) = 0.50
        [HDR] _EmissionColor ("Emission Color", Color) = (0, 0, 0, 1)
        _EmissionStrength ("Emission Strength", Range(0, 4)) = 0
        _Cutoff ("Alpha Cutoff", Range(0, 1)) = 0.5
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull Mode", Float) = 2
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

        Pass
        {
            Name "UniversalForward"
            Tags { "LightMode"="UniversalForward" }
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "TraitFallToonLighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_DetailTex);
            SAMPLER(sampler_DetailTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half4 _ShadowColor;
                half4 _RimColor;
                half4 _EmissionColor;
                half _ShadowThreshold;
                half _ShadowSoftness;
                half _RimPower;
                half _AmbientStrength;
                float _DetailTile;
                half _DetailStrength;
                half _EmissionStrength;
                half _UseVertexColor;
                half _Cutoff;
                float _Cull;
            CBUFFER_END

            // World-space triplanar stone detail overlay shared with TF_ToonVertexColor
            half SampleDetail(float3 w, half3 n)
            {
                half3 an = abs(n);
                half3 blend = an / max(an.x + an.y + an.z, 0.001h);
                half dXZ = SAMPLE_TEXTURE2D(_DetailTex, sampler_DetailTex, w.xz * _DetailTile * 0.2).r;
                half dXY = SAMPLE_TEXTURE2D(_DetailTex, sampler_DetailTex, w.xy * _DetailTile * 0.2).r;
                half dYZ = SAMPLE_TEXTURE2D(_DetailTex, sampler_DetailTex, w.zy * _DetailTile * 0.2).r;
                half d = dXZ * blend.y + dXY * blend.z + dYZ * blend.x;
                return lerp(1.0h, d, _DetailStrength);
            }

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half fog : TEXCOORD3;
                float3 positionLS : TEXCOORD4;
                half3 normalOS : TEXCOORD5;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes i)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_TRANSFER_INSTANCE_ID(i, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                VertexPositionInputs vp = GetVertexPositionInputs(i.positionOS.xyz);
                o.positionCS = vp.positionCS;
                o.positionWS = vp.positionWS;
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                float4x4 m = GetObjectToWorldMatrix();
                float3 objScale = float3(
                    length(float3(m[0][0], m[1][0], m[2][0])),
                    length(float3(m[0][1], m[1][1], m[2][1])),
                    length(float3(m[0][2], m[1][2], m[2][2]))
                );
                o.positionLS = i.positionOS.xyz * objScale;
                o.normalOS = i.normalOS;
                o.uv = TRANSFORM_TEX(i.uv, _BaseMap);
                o.fog = ComputeFogFactor(vp.positionCS.z);
                o.color = i.color;
                return o;
            }

            half4 frag(Varyings i, bool isFront : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                half3 n = normalize(i.normalWS) * (isFront ? 1.0h : -1.0h);
                half3 ln = normalize(i.normalOS) * (isFront ? 1.0h : -1.0h);
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                half3 vcol = lerp(half3(1.0h, 1.0h, 1.0h), SRGBToLinear(i.color.rgb), _UseVertexColor);
                half3 albedo = tex.rgb * _BaseColor.rgb * vcol * SampleDetail(i.positionLS, ln);
                half3 col = TF_ToonLighting(albedo, n, i.positionWS, i.positionCS,
                    _ShadowThreshold, _ShadowSoftness, _ShadowColor.rgb, _RimColor.rgb, _RimPower, _AmbientStrength);
                col += _EmissionColor.rgb * _EmissionStrength;
                col = MixFog(col, i.fog);
                return half4(col, 1);
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}

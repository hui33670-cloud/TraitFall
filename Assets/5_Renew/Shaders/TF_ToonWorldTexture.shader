// Cartoon platform shader with painted textures projected in WORLD space:
// top faces use the top texture, side faces use the side texture.
// Scaled cubes keep a constant texel size (no UV stretching).
Shader "TraitFall/ToonWorldTexture"
{
    Properties
    {
        _TopTex ("Top Texture", 2D) = "white" {}
        _SideTex ("Side Texture", 2D) = "white" {}
        _Tint ("Tint", Color) = (1,1,1,1)
        _TopTile ("Top Tile Size (world)", Float) = 1.6
        _SideTile ("Side Tile Size (world)", Float) = 1.6
        _ShadowColor ("Shadow Color", Color) = (0.55,0.5,0.72,1)
        _ShadowThreshold ("Shadow Threshold", Range(0,1)) = 0.5
        _ShadowSoftness ("Shadow Softness", Range(0.001,0.3)) = 0.04
        _RimColor ("Rim Color", Color) = (0.12,0.10,0.18,1)
        _RimPower ("Rim Power", Range(0.5,8)) = 3
        _AmbientStrength ("Ambient Strength", Range(0,2)) = 0.55
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #include "TraitFallToonLighting.hlsl"

            TEXTURE2D(_TopTex); SAMPLER(sampler_TopTex);
            TEXTURE2D(_SideTex); SAMPLER(sampler_SideTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _TopTex_ST, _SideTex_ST;
                half4 _Tint, _ShadowColor, _RimColor;
                float _TopTile, _SideTile;
                half _ShadowThreshold, _ShadowSoftness, _RimPower, _AmbientStrength;
            CBUFFER_END

            struct Attributes { float4 positionOS:POSITION; float3 normalOS:NORMAL; };
            struct Varyings { float4 positionCS:SV_POSITION; float3 positionWS:TEXCOORD0; half3 normalWS:TEXCOORD1; half fog:TEXCOORD2; float3 positionLS:TEXCOORD3; half3 normalOS:TEXCOORD4; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS; o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                float4x4 m = GetObjectToWorldMatrix();
                float3 objScale = float3(
                    length(float3(m[0][0], m[1][0], m[2][0])),
                    length(float3(m[0][1], m[1][1], m[2][1])),
                    length(float3(m[0][2], m[1][2], m[2][2]))
                );
                o.positionLS = v.positionOS.xyz * objScale;
                o.normalOS = v.normalOS;
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half3 n = normalize(i.normalWS);
                half3 ln = normalize(i.normalOS);
                float3 w = i.positionLS;
                half3 an = abs(ln);
                half3 albedo;
                if (an.y > an.x && an.y > an.z)
                    albedo = SAMPLE_TEXTURE2D(_TopTex, sampler_TopTex, w.xz / _TopTile * _TopTex_ST.xy + _TopTex_ST.zw).rgb;
                else if (an.x > an.z)
                    albedo = SAMPLE_TEXTURE2D(_SideTex, sampler_SideTex, float2(w.z * sign(ln.x), w.y) / _SideTile * _SideTex_ST.xy + _SideTex_ST.zw).rgb;
                else
                    albedo = SAMPLE_TEXTURE2D(_SideTex, sampler_SideTex, float2(-w.x * sign(ln.z), w.y) / _SideTile * _SideTex_ST.xy + _SideTex_ST.zw).rgb;
                albedo *= _Tint.rgb;

                half3 col = TF_ToonLighting(albedo, n, i.positionWS, i.positionCS,
                    _ShadowThreshold, _ShadowSoftness, _ShadowColor.rgb, _RimColor.rgb, _RimPower, _AmbientStrength);
                col = MixFog(col, i.fog);
                return half4(col, 1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}

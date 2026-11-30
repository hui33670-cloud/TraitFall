// Cartoon dungeon shader: vertex color albedo + cel lighting.
// Vertex color alpha = 0 marks emissive parts (hot rocks, torch bowls).
Shader "TraitFall/ToonVertexColor"
{
    Properties
    {
        [HDR] _BaseColor ("Tint (brightness)", Color) = (1,1,1,1)
        _ShadowColor ("Shadow Color", Color) = (0.42,0.38,0.62,1)
        _ShadowThreshold ("Shadow Threshold", Range(0,1)) = 0.5
        _ShadowSoftness ("Shadow Softness", Range(0.001,0.3)) = 0.04
        _RimColor ("Rim Color", Color) = (0.25,0.22,0.35,1)
        _RimPower ("Rim Power", Range(0.5,8)) = 3
        _AmbientStrength ("Ambient Strength", Range(0,2)) = 0.6
        [HDR] _EmissionColor ("Emission (alpha=0 verts)", Color) = (3,1.2,0.25,1)
        _EmissionPulse ("Emission Pulse Speed", Range(0,5)) = 1.5
        [Header(Painted Surface Detail)]
        _DetailTex ("Detail (gray 0.5 = neutral)", 2D) = "gray" {}
        _DetailTile ("Detail Tile Size (world)", Float) = 3
        _DetailStrength ("Detail Strength", Range(0,1)) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Cull Off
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

            TEXTURE2D(_DetailTex); SAMPLER(sampler_DetailTex);
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor, _ShadowColor, _RimColor, _EmissionColor;
                half _ShadowThreshold, _ShadowSoftness, _RimPower, _AmbientStrength, _EmissionPulse;
                float4 _DetailTex_ST; float _DetailTile; half _DetailStrength;
            CBUFFER_END

            // world-space triplanar detail (sharp blend so flat faces use one projection)
            half SampleDetail(float3 w, half3 n)
            {
                half3 bw = pow(abs(n), 8); bw /= (bw.x + bw.y + bw.z + 1e-4);
                float3 p = w / max(_DetailTile, 0.01);
                half dx = SAMPLE_TEXTURE2D(_DetailTex, sampler_DetailTex, p.zy).r;
                half dy = SAMPLE_TEXTURE2D(_DetailTex, sampler_DetailTex, p.xz).r;
                half dz = SAMPLE_TEXTURE2D(_DetailTex, sampler_DetailTex, p.xy).r;
                half d = dx * bw.x + dy * bw.y + dz * bw.z;
                return lerp(1.0h, d * 2.0h, _DetailStrength);
            }

            struct Attributes { float4 positionOS:POSITION; float3 normalOS:NORMAL; half4 color:COLOR; };
            struct Varyings { float4 positionCS:SV_POSITION; float3 positionWS:TEXCOORD0; half3 normalWS:TEXCOORD1; half4 color:COLOR; half fog:TEXCOORD2; float3 positionLS:TEXCOORD3; half3 normalOS:TEXCOORD4; };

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
                o.color = v.color;
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            half4 frag(Varyings i, bool isFront : SV_IsFrontFace) : SV_Target
            {
                half3 n = normalize(i.normalWS) * (isFront ? 1.0h : -1.0h);
                half3 ln = normalize(i.normalOS) * (isFront ? 1.0h : -1.0h);
                // FBX vertex colors arrive gamma-encoded; convert so contrast matches the authored palette
                half3 vcol = SRGBToLinear(i.color.rgb);
                half3 albedo = vcol * _BaseColor.rgb * SampleDetail(i.positionLS, ln);
                half3 col = TF_ToonLighting(albedo, n, i.positionWS, i.positionCS,
                    _ShadowThreshold, _ShadowSoftness, _ShadowColor.rgb, _RimColor.rgb, _RimPower, _AmbientStrength);
                half emissive = 1.0h - i.color.a;
                half pulse = 0.85h + 0.15h * sin(_Time.y * _EmissionPulse + i.positionLS.x * 0.7 + i.positionLS.z * 0.5);
                col = lerp(col, _EmissionColor.rgb * pulse, emissive);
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

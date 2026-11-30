// Cartoon lava: domain-warped flowing noise posterized into toon bands,
// floating dark crust patches with glowing rims, and popping bubbles.
// World-space UVs (no stretching on scaled planes/cubes).
Shader "TraitFall/ToonLava"
{
    Properties
    {
        [Header(Colors)]
        _DeepColor ("Deep (dark red)", Color) = (0.55,0.06,0.03,1)
        _MidColor ("Mid (orange)", Color) = (1.0,0.32,0.04,1)
        [HDR] _HotColor ("Hot (yellow)", Color) = (2.2,1.25,0.25,1)
        _CrustColor ("Crust", Color) = (0.12,0.05,0.05,1)
        _CrustHighlight ("Crust Highlight", Color) = (0.32,0.12,0.08,1)
        [HDR] _RimColor ("Crust Rim Glow", Color) = (3.0,1.6,0.35,1)

        [Header(Shape)]
        _Scale ("Scale (world)", Float) = 0.12
        _Warp ("Warp Strength", Range(0,6)) = 3.0
        _FlowSpeed ("Flow Direction/Speed", Vector) = (0.05,0.02,0,0)
        _Swirl ("Swirl Speed", Range(0,1)) = 0.12
        _Band1 ("Band Mid", Range(0,1)) = 0.42
        _Band2 ("Band Hot", Range(0,1)) = 0.62
        _BandSoft ("Band Softness", Range(0.001,0.1)) = 0.015

        [Header(Crust)]
        _CrustAmount ("Crust Amount", Range(0,1)) = 0.32
        _CrustScale ("Crust Scale", Float) = 0.07
        _RimWidth ("Rim Width", Range(0.005,0.2)) = 0.05

        [Header(Bubbles)]
        _BubbleScale ("Bubble Density", Float) = 0.6
        _BubbleSpeed ("Bubble Speed", Range(0,3)) = 0.7
        _BubbleSize ("Bubble Size", Range(0,0.5)) = 0.22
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
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _DeepColor, _MidColor, _HotColor, _CrustColor, _CrustHighlight, _RimColor;
                float _Scale, _Warp, _Swirl, _Band1, _Band2, _BandSoft;
                float4 _FlowSpeed;
                float _CrustAmount, _CrustScale, _RimWidth;
                float _BubbleScale, _BubbleSpeed, _BubbleSize;
            CBUFFER_END

            struct Attributes { float4 positionOS:POSITION; };
            struct Varyings { float4 positionCS:SV_POSITION; float3 positionWS:TEXCOORD0; half fog:TEXCOORD1; float3 positionLS:TEXCOORD2; };

            float hash12(float2 p) { float3 p3 = frac(float3(p.xyx) * 0.1031); p3 += dot(p3, p3.yzx + 33.33); return frac((p3.x + p3.y) * p3.z); }
            float2 hash22(float2 p) { float3 p3 = frac(float3(p.xyx) * float3(0.1031, 0.1030, 0.0973)); p3 += dot(p3, p3.yzx + 33.33); return frac((p3.xx + p3.yz) * p3.zy); }

            float vnoise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(hash12(i), hash12(i + float2(1, 0)), u.x),
                            lerp(hash12(i + float2(0, 1)), hash12(i + float2(1, 1)), u.x), u.y);
            }
            float fbm(float2 p)
            {
                float v = 0, a = 0.5;
                const float2x2 m = float2x2(1.6, 1.2, -1.2, 1.6);
                for (int k = 0; k < 3; k++) { v += a * vnoise(p); p = mul(m, p); a *= 0.5; }
                return v / 0.875;
            }
            float band(float x, float edge) { return smoothstep(edge - _BandSoft, edge + _BandSoft, x); }

            Varyings vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS; o.positionWS = p.positionWS;
                float4x4 m = GetObjectToWorldMatrix();
                float3 objScale = float3(
                    length(float3(m[0][0], m[1][0], m[2][0])),
                    length(float3(m[0][1], m[1][1], m[2][1])),
                    length(float3(m[0][2], m[1][2], m[2][2]))
                );
                o.positionLS = v.positionOS.xyz * objScale;
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float t = _Time.y;
                float2 w = i.positionLS.xz;

                // --- flowing molten surface (domain warping) ---
                float2 uv = w * _Scale + _FlowSpeed.xy * t;
                float2 q = float2(fbm(uv + float2(0.0, t * _Swirl)), fbm(uv + float2(5.2, 1.3) - t * _Swirl));
                float2 r = float2(fbm(uv + _Warp * q + float2(1.7, 9.2) + t * _Swirl * 0.7),
                                  fbm(uv + _Warp * q + float2(8.3, 2.8)));
                float h = fbm(uv + _Warp * r);
                h = saturate((h - 0.25) * 1.9);

                half3 col = _DeepColor.rgb;
                col = lerp(col, _MidColor.rgb, band(h, _Band1));
                col = lerp(col, _HotColor.rgb, band(h, _Band2));

                // --- bubbles: cells that grow and pop over time ---
                float2 bp = w * _BubbleScale + r * 1.5;
                float2 bc = floor(bp);
                float2 bo = hash22(bc);
                float phase = frac(t * _BubbleSpeed * (0.5 + bo.x) + bo.y);
                float rad = _BubbleSize * sin(phase * 3.14159) * step(0.55, hash12(bc + 7.0));
                float bd = length(frac(bp) - (0.25 + 0.5 * bo));
                half bubble = 1.0 - smoothstep(rad - 0.02, rad, bd);
                half bubbleRim = bubble * smoothstep(rad - 0.08, rad - 0.03, bd);
                col = lerp(col, _HotColor.rgb * 1.2, bubble * 0.6);
                col = lerp(col, _DeepColor.rgb, bubbleRim * 0.8);

                // --- floating crust patches (drift slower than the lava) ---
                float2 cuv = w * _CrustScale + _FlowSpeed.xy * t * 0.6 + q * 0.35;
                float c = fbm(cuv * 2.0 + 3.7);
                float crustEdge = 1.0 - _CrustAmount;
                half crust = smoothstep(crustEdge - _BandSoft, crustEdge + _BandSoft, c);
                half rim = smoothstep(crustEdge - _RimWidth - _BandSoft, crustEdge - _RimWidth + _BandSoft, c) * (1.0 - crust);
                // cartoon highlight on crust top
                half hi = step(0.6, fbm(cuv * 6.0)) * 0.5;
                half3 crustCol = lerp(_CrustColor.rgb, _CrustHighlight.rgb, hi);
                col = lerp(col, _RimColor.rgb, rim);
                col = lerp(col, crustCol, crust);

                col = MixFog(col, i.fog);
                return half4(col, 1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}

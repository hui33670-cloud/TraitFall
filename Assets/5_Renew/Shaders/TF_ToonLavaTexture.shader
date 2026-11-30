// Cartoon lava using a tileable painted texture.
// World-space UVs (no stretching), slow flow + gentle wobble distortion,
// glow only on the bright molten parts, brightness/saturation controls.
Shader "TraitFall/ToonLavaTexture"
{
    Properties
    {
        _MainTex ("Lava Texture", 2D) = "white" {}
        _Tint ("Tint", Color) = (1,1,1,1)
        _TileSize ("Tile Size (world units)", Float) = 8
        _Brightness ("Brightness", Range(0,2)) = 0.85
        _Saturation ("Saturation", Range(0,2)) = 0.9

        [Header(Motion)]
        _FlowSpeed ("Flow Direction/Speed", Vector) = (0.02,0.01,0,0)
        _WobbleStrength ("Wobble Strength", Range(0,0.05)) = 0.012
        _WobbleScale ("Wobble Scale", Float) = 3
        _WobbleSpeed ("Wobble Speed", Range(0,3)) = 0.6

        [Header(Glow)]
        [HDR] _GlowColor ("Glow Color", Color) = (1.2,0.55,0.12,1)
        _GlowThreshold ("Glow Threshold (luminance)", Range(0,1)) = 0.55
        _GlowSoftness ("Glow Softness", Range(0.01,0.5)) = 0.15
        _GlowStrength ("Glow Strength", Range(0,2)) = 0.35
        _PulseSpeed ("Pulse Speed", Range(0,5)) = 1.0

        [Header(Bubbles)]
        [Toggle(_LAVA_BUBBLES)] _Bubbles ("Enable Bubbles", Float) = 0
        _BubbleCell ("Bubble Cell Size (world)", Float) = 3
        _BubbleChance ("Bubble Chance per Cell", Range(0,1)) = 0.5
        [MinMaxSlider(0.03, 0.28)] _BubbleSize ("Bubble Size (cell fraction)", Vector) = (0.10, 0.22, 0, 0)
        [MinMaxSlider(0.2, 5.0)] _BubbleLife ("Bubble Life (s)", Vector) = (0.9, 2.4, 0, 0)
        _BubbleInterval ("Interval Between Pops (s, avg)", Float) = 6
        _BubbleIntervalJitter ("Interval Randomness", Range(0,0.9)) = 0.5
        _BubbleColor ("Bubble Color", Color) = (1.0,0.62,0.18,1)
        _BubbleHighlight ("Bubble Highlight", Color) = (1.0,0.92,0.6,1)
        _BubbleOutline ("Bubble Outline", Color) = (0.35,0.05,0.04,1)
        _BubbleOutlineWidth ("Outline Width (cell fraction)", Range(0.002,0.05)) = 0.018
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
            #pragma shader_feature_local _LAVA_BUBBLES
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _Tint, _GlowColor;
                float _TileSize, _Brightness, _Saturation;
                float4 _FlowSpeed;
                float _WobbleStrength, _WobbleScale, _WobbleSpeed;
                float _GlowThreshold, _GlowSoftness, _GlowStrength, _PulseSpeed;
                float _BubbleCell, _BubbleChance, _BubbleInterval, _BubbleIntervalJitter, _BubbleOutlineWidth;
                float4 _BubbleSize, _BubbleLife;   // x = min, y = max
                half4 _BubbleColor, _BubbleHighlight, _BubbleOutline;
            CBUFFER_END

            float hash12(float2 p) { float3 p3 = frac(float3(p.xyx) * 0.1031); p3 += dot(p3, p3.yzx + 33.33); return frac((p3.x + p3.y) * p3.z); }
            float2 hash22(float2 p) { float3 p3 = frac(float3(p.xyx) * float3(0.1031, 0.1030, 0.0973)); p3 += dot(p3, p3.yzx + 33.33); return frac((p3.xx + p3.yz) * p3.zy); }

            // Occasional cartoon bubbles: grow (bright dome + outline + highlight), then pop (expanding ring that fades).
            half3 ApplyBubbles(half3 col, float2 worldXZ, float t)
            {
                float2 g = worldXZ / max(_BubbleCell, 0.01);
                float2 cell = floor(g);
                float2 f = frac(g);
                float active = step(hash12(cell + 13.7), _BubbleChance);
                float2 rnd = hash22(cell);
                // each cell runs its own clock: random period and random start offset
                float period = max(_BubbleInterval, 0.1) * (1.0 + _BubbleIntervalJitter * (rnd.x * 2.0 - 1.0));
                float tc = t + rnd.y * period * 7.31;
                float local = fmod(tc, period);
                float cycle = floor(tc / period);
                // per-bubble randomness (changes every cycle): life, size, position, extra start delay
                float2 r1 = hash22(cell + cycle * 7.13);
                float2 r2 = hash22(cell * 1.7 + cycle * 3.91 + 11.0);
                float life = min(max(lerp(_BubbleLife.x, _BubbleLife.y, r1.x), 0.05), period * 0.95);
                float delay = (period - life) * r2.y;          // start somewhere inside the cycle
                float R = lerp(_BubbleSize.x, _BubbleSize.y, r2.x);
                float margin = max(0.5 - R * 1.75, 0.0);       // keep the pop ring inside the cell
                float2 center = 0.5 + (r1.yx * 2.0 - 1.0) * margin;
                float s = (local - delay) / life;              // 0..1 while alive
                float alive = active * step(0.0, s) * step(s, 1.0);
                float2 dv = f - center;
                float d = length(dv);
                float ow = _BubbleOutlineWidth * (0.6 + 0.4 * R / max(_BubbleSize.y, 0.001));

                // grow phase (0..0.78): ease-out radius
                float grow = saturate(s / 0.78);
                float r = R * (1.0 - (1.0 - grow) * (1.0 - grow));
                float growing = alive * step(s, 0.78);
                half body = growing * (1.0 - step(r, d));
                half outline = growing * step(r - ow, d) * (1.0 - step(r, d));
                half hl = growing * (1.0 - step(r * 0.28, length(dv - float2(-0.35, 0.35) * r)));
                col = lerp(col, _BubbleColor.rgb, body);
                col = lerp(col, _BubbleHighlight.rgb, hl);
                col = lerp(col, _BubbleOutline.rgb, outline);

                // pop phase (0.78..1): ring expands and fades
                float p = saturate((s - 0.78) / 0.22);
                float popping = alive * step(0.78, s);
                float rr = R * (1.0 + 0.7 * p);
                float ringW = ow * 1.6 * (1.0 - p);
                half ring = popping * step(rr - ringW, d) * (1.0 - step(rr, d));
                col = lerp(col, _BubbleHighlight.rgb, ring * (1.0 - p * 0.6));
                return col;
            }

            struct Attributes { float4 positionOS:POSITION; };
            struct Varyings { float4 positionCS:SV_POSITION; float3 positionWS:TEXCOORD0; half fog:TEXCOORD1; float3 positionLS:TEXCOORD2; };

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
                float2 uv = i.positionLS.xz / max(_TileSize, 0.01);
                uv += _FlowSpeed.xy * t;
                // gentle liquid wobble (keeps the painted shapes crisp)
                float2 wob = float2(sin(uv.y * _WobbleScale * 6.2831 + t * _WobbleSpeed),
                                    cos(uv.x * _WobbleScale * 6.2831 + t * _WobbleSpeed * 0.8));
                uv += wob * _WobbleStrength;
                uv = uv * _MainTex_ST.xy + _MainTex_ST.zw;

                half3 col = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv).rgb * _Tint.rgb;

                half lum = dot(col, half3(0.299h, 0.587h, 0.114h));
                col = lerp(lum.xxx, col, _Saturation) * _Brightness;

                // glow on bright molten areas only
                half g = smoothstep(_GlowThreshold - _GlowSoftness, _GlowThreshold + _GlowSoftness, lum);
                half pulse = 0.75h + 0.25h * sin(t * _PulseSpeed + (uv.x + uv.y) * 3.0);
                col += _GlowColor.rgb * g * _GlowStrength * pulse;

            #if defined(_LAVA_BUBBLES)
                col = ApplyBubbles(col, i.positionLS.xz, t);
            #endif

                col = MixFog(col, i.fog);
                return half4(col, 1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}

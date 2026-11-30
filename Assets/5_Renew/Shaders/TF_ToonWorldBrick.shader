// Cartoon platform shader: procedural bricks projected in WORLD space (triplanar),
// so any scaled cube gets evenly sized bricks with no UV stretching.
Shader "TraitFall/ToonWorldBrick"
{
    Properties
    {
        _BrickColorA ("Brick Color A", Color) = (0.55,0.52,0.62,1)
        _BrickColorB ("Brick Color B", Color) = (0.44,0.42,0.53,1)
        _TopColorA ("Top Tile Color A", Color) = (0.66,0.62,0.70,1)
        _TopColorB ("Top Tile Color B", Color) = (0.56,0.53,0.62,1)
        _MortarColor ("Mortar Color", Color) = (0.18,0.16,0.24,1)
        _BrickSize ("Side Brick Size (w,h)", Vector) = (0.8,0.4,0,0)
        _TileSize ("Top Tile Size", Float) = 0.8
        _Mortar ("Mortar Width", Range(0.005,0.2)) = 0.04
        _Bevel ("Bevel Highlight", Range(0,0.5)) = 0.18
        _EdgeColor ("Top Edge Highlight", Color) = (0.85,0.80,0.90,1)
        _ShadowColor ("Shadow Color", Color) = (0.42,0.38,0.62,1)
        _ShadowThreshold ("Shadow Threshold", Range(0,1)) = 0.5
        _ShadowSoftness ("Shadow Softness", Range(0.001,0.3)) = 0.04
        _RimColor ("Rim Color", Color) = (0.2,0.18,0.3,1)
        _RimPower ("Rim Power", Range(0.5,8)) = 3
        _AmbientStrength ("Ambient Strength", Range(0,2)) = 0.6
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

            CBUFFER_START(UnityPerMaterial)
                half4 _BrickColorA, _BrickColorB, _TopColorA, _TopColorB, _MortarColor, _EdgeColor;
                float4 _BrickSize; float _TileSize; half _Mortar, _Bevel;
                half4 _ShadowColor, _RimColor;
                half _ShadowThreshold, _ShadowSoftness, _RimPower, _AmbientStrength;
            CBUFFER_END

            struct Attributes { float4 positionOS:POSITION; float3 normalOS:NORMAL; };
            struct Varyings { float4 positionCS:SV_POSITION; float3 positionWS:TEXCOORD0; half3 normalWS:TEXCOORD1; float3 positionOS:TEXCOORD2; half fog:TEXCOORD3; float3 positionLS:TEXCOORD4; half3 normalOS:TEXCOORD5; };

            float hash21(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }

            // returns rgb; uv in world units, size = brick size, offsetRows staggers rows
            half3 bricks(float2 uv, float2 size, half3 ca, half3 cb, bool stagger)
            {
                float row = floor(uv.y / size.y);
                if (stagger) uv.x += fmod(abs(row), 2.0) * size.x * 0.5;
                float2 cell = floor(uv / size);
                float2 f = frac(uv / size) * size;              // local position in world units
                float2 d = min(f, size - f);                    // distance to edges
                half mortar = step(min(d.x, d.y), _Mortar);
                half3 c = lerp(ca, cb, hash21(cell));
                // cartoon bevel: upper edge lighter, lower edge darker
                half bev = _Mortar * 2.5;
                c *= 1.0 + _Bevel * step(size.y - f.y, bev) - _Bevel * step(f.y, bev);
                return lerp(c, _MortarColor.rgb, mortar);
            }

            Varyings vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS; o.positionWS = p.positionWS; o.positionOS = v.positionOS.xyz;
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
                {
                    albedo = bricks(w.xz, float2(_TileSize, _TileSize), _TopColorA.rgb, _TopColorB.rgb, false);
                    // light rim around the top face border (object space, works for scaled cubes)
                    float3 sc = float3(length(unity_ObjectToWorld._m00_m10_m20), 1, length(unity_ObjectToWorld._m02_m12_m22));
                    float2 edge = (0.5 - abs(i.positionOS.xz)) * sc.xz;
                    half e = step(min(edge.x, edge.y), 0.12);
                    albedo = lerp(albedo, _EdgeColor.rgb, e * 0.8);
                }
                else if (an.x > an.z)
                    albedo = bricks(float2(w.z, w.y), _BrickSize.xy, _BrickColorA.rgb, _BrickColorB.rgb, true);
                else
                    albedo = bricks(float2(w.x, w.y), _BrickSize.xy, _BrickColorA.rgb, _BrickColorB.rgb, true);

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

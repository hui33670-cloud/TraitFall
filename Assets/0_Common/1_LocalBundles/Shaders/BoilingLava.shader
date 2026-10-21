Shader "Custom/BoilingLava"
{
    Properties
    {
        _BaseMap ("Lava Base Map", 2D) = "white" {}
        _EmissionMap ("Lava Emission Map", 2D) = "black" {}
        _BumpMap ("Normal Map", 2D) = "bump" {}
        _ParallaxMap ("Height Map", 2D) = "gray" {}
        _BaseColor ("Base Color", Color) = (1.0, 1.0, 1.0, 1.0)
        _EmissionStrength ("Emission Strength", Range(0.0, 2.0)) = 0.75
        _ScrollSpeed1 ("Flow Speed (XY)", Vector) = (0.015, 0.010, 0, 0)
        _Distortion ("Subtle Heat Ripple", Range(0, 0.08)) = 0.015
        _TileScale ("World UV Tile Size", Float) = 6.0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        LOD 200
        Cull Back
        ZWrite On
        ZTest LEqual
        Blend Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"

            sampler2D _BaseMap;
            sampler2D _EmissionMap;
            sampler2D _BumpMap;
            sampler2D _ParallaxMap;

            float4 _BaseColor;
            float _EmissionStrength;
            float4 _ScrollSpeed1;
            float _Distortion;
            float _TileScale;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 worldUV : TEXCOORD0;
                float3 worldPos : TEXCOORD1;
                UNITY_FOG_COORDS(2)
            };

            v2f vert(appdata v)
            {
                v2f o;
                float3 worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.worldPos = worldPos;
                o.worldUV = worldPos.xz / max(0.5, _TileScale);
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float t = _Time.y;
                float2 uv = i.worldUV;

                // Very subtle, slow heat ripple using the normal map so the original lava texture stays crisp
                float2 rippleUV = uv * 0.5 - _ScrollSpeed1.xy * (t * 0.6);
                float3 n = UnpackNormal(tex2D(_BumpMap, rippleUV));
                float2 warp = n.xy * _Distortion;

                // Slow, steady drift of the original Stylized Lava texture
                float2 flowUV = uv + _ScrollSpeed1.xy * t + warp;

                fixed4 baseTex = tex2D(_BaseMap, flowUV) * _BaseColor;
                fixed4 emisTex = tex2D(_EmissionMap, flowUV);

                // Subtle, slow breathing glow on the red-orange lava cracks without blowing out into yellow/gold
                float gentlePulse = 0.92 + 0.08 * sin(t * 1.5 + i.worldPos.x * 0.25 + i.worldPos.z * 0.25);
                float3 finalColor = baseTex.rgb + emisTex.rgb * (_EmissionStrength * gentlePulse);

                UNITY_APPLY_FOG(i.fogCoord, finalColor);
                return fixed4(finalColor, 1.0);
            }
            ENDCG
        }
    }
    FallBack "Universal Render Pipeline/Unlit"
}

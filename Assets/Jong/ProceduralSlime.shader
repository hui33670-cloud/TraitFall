Shader "Custom/ProceduralSlime"
{
    Properties
    {
        [Header(Base Colors (From Blender Color Ramp))]
        _BaseColor ("Base Color Tint", Color) = (1.0, 1.0, 1.0, 1.0)
        _Color ("Color Tint", Color) = (1.0, 1.0, 1.0, 1.0)
        _ColorDark ("Dark Base (Stop 0)", Color) = (0.016, 0.18, 0.055, 1.0)
        _ColorMid ("Mid Toxic Green (Stop 1)", Color) = (0.0, 0.82, 0.24, 1.0)
        _ColorBright ("Bright Mint Core (Stop 2)", Color) = (0.58, 1.0, 0.72, 1.0)
        _ColorAccent ("Accent Neon Green (Mix B)", Color) = (0.22, 1.0, 0.08, 1.0)
        _AccentBlend ("Accent Mix Factor", Range(0.0, 1.0)) = 0.35

        [Header(Transparency and Translucency)]
        _TransparentColor ("Transparent Tint", Color) = (0.83, 1.0, 0.83, 0.88)
        _TranslucencyFresnel ("Edge Fresnel Translucency", Range(0.0, 2.0)) = 0.85
        _Alpha ("Overall Alpha / Opacity", Range(0.0, 1.0)) = 0.92

        [Header(Domain Warping (Noise to Linear Light))]
        _NoiseScale ("Noise Scale", Float) = 4.0
        _NoiseDetail ("Noise Detail (Octaves)", Range(1, 4)) = 2.0
        _NoiseRoughness ("Noise Roughness", Range(0.0, 1.0)) = 0.5
        _WarpStrength ("Linear Light Warp Factor", Range(0.0, 0.5)) = 0.12

        [Header(Primary Voronoi Cells)]
        _VoronoiScale ("Voronoi Scale", Float) = 3.0
        _VoronoiRandomness ("Cell Randomness", Range(0.0, 1.0)) = 1.0
        _InnerGlowPower ("Inner Cell Core Power", Range(0.5, 3.0)) = 1.3

        [Header(Surface Bumping)]
        _BumpStrength ("Bump Normal Strength", Range(0.0, 0.3)) = 0.045

        [Header(PBR Surface Finish)]
        _Smoothness ("Smoothness (1 - Roughness)", Range(0.0, 1.0)) = 0.76
        _Metallic ("Metallic", Range(0.0, 1.0)) = 0.0

        [Header(Gelatin Softness and Beveling)]
        _BevelRoundness ("Soft Edge Beveling", Range(0.0, 1.0)) = 0.65
        _SubsurfaceStrength ("Gelatin Translucency / SSS", Range(0.0, 1.0)) = 0.55

        [Header(Micro Cellular Displacement (Bottom Chain))]
        _MicroVoronoiScale ("Micro Voronoi Scale", Float) = 25.0
        _DisplacementStrength ("Vertex Displacement Strength", Range(0.0, 0.05)) = 0.02
        _FlowSpeed ("Flow / Breathing Speed", Float) = 0.22
    }

    SubShader
    {
        Tags 
        { 
            "RenderType"="Transparent" 
            "Queue"="Transparent" 
            "RenderPipeline"="UniversalPipeline" 
        }
        LOD 300

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag

            // URP keywords
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float4 _Color;
                float4 _ColorDark;
                float4 _ColorMid;
                float4 _ColorBright;
                float4 _ColorAccent;
                float _AccentBlend;

                float4 _TransparentColor;
                float _TranslucencyFresnel;
                float _Alpha;

                float _NoiseScale;
                float _NoiseDetail;
                float _NoiseRoughness;
                float _WarpStrength;

                float _VoronoiScale;
                float _VoronoiRandomness;
                float _InnerGlowPower;

                float _BumpStrength;
                float _Smoothness;
                float _Metallic;

                float _BevelRoundness;
                float _SubsurfaceStrength;

                float _MicroVoronoiScale;
                float _DisplacementStrength;
                float _FlowSpeed;
            CBUFFER_END

            // -------------------------------------------------------------
            // Procedural Hash, Noise, & Voronoi Utilities
            // -------------------------------------------------------------

            float3 Hash33(float3 p)
            {
                p = frac(p * float3(0.1031, 0.1030, 0.0973));
                p += dot(p, p.yxz + 33.33);
                return frac((p.xxy + p.yxx) * p.zyx);
            }

            float ValueNoise3D(float3 p)
            {
                float3 i = floor(p);
                float3 f = frac(p);
                float3 u = f * f * (3.0 - 2.0 * f);

                return lerp(
                    lerp(lerp(dot(Hash33(i + float3(0,0,0)) - 0.5, f - float3(0,0,0)),
                              dot(Hash33(i + float3(1,0,0)) - 0.5, f - float3(1,0,0)), u.x),
                         lerp(dot(Hash33(i + float3(0,1,0)) - 0.5, f - float3(0,1,0)),
                              dot(Hash33(i + float3(1,1,0)) - 0.5, f - float3(1,1,0)), u.x), u.y),
                    lerp(lerp(dot(Hash33(i + float3(0,0,1)) - 0.5, f - float3(0,0,1)),
                              dot(Hash33(i + float3(1,0,1)) - 0.5, f - float3(1,0,1)), u.x),
                         lerp(dot(Hash33(i + float3(0,1,1)) - 0.5, f - float3(0,1,1)),
                              dot(Hash33(i + float3(1,1,1)) - 0.5, f - float3(1,1,1)), u.x), u.y), u.z) + 0.5;
            }

            float3 Noise3D(float3 p)
            {
                float3 total = 0;
                float amp = 1.0;
                float maxAmp = 0.0001;
                float freq = 1.0;

                int octaves = clamp((int)_NoiseDetail, 1, 3);
                for (int i = 0; i < octaves; i++)
                {
                    float3 n = float3(
                        ValueNoise3D(p * freq),
                        ValueNoise3D(p * freq + float3(13.7, 37.1, 59.3)),
                        ValueNoise3D(p * freq + float3(71.9, 23.5, 87.1))
                    );
                    total += n * amp;
                    maxAmp += amp;
                    amp *= _NoiseRoughness;
                    freq *= 2.0;
                }
                return total / maxAmp;
            }

            // 3D Smooth Organic Voronoi (Soft liquid bubbles instead of sharp crystal facets)
            float SmoothVoronoi3D(float3 p, float randomness)
            {
                float3 n = floor(p);
                float3 f = frac(p);
                float dMin = 8.0;

                for (int k = -1; k <= 1; k++)
                {
                    for (int j = -1; j <= 1; j++)
                    {
                        for (int i = -1; i <= 1; i++)
                        {
                            float3 g = float3(i, j, k);
                            float3 o = Hash33(n + g) * randomness;
                            float3 diff = g + o - f;
                            float d = length(diff);
                            // Polynomial smooth minimum for organic, squishy gelatin bubbles
                            float h = saturate(0.5 + 0.5 * (dMin - d) / 0.35);
                            dMin = lerp(dMin, d, h) - 0.35 * h * (1.0 - h);
                        }
                    }
                }
                return dMin;
            }

            // Sample main slime cellular height with fluid caustics & organic liquid motion (World-Space scale invariant)
            float SampleSlimeHeight(float3 p)
            {
                float timeOffset = _Time.y * _FlowSpeed;
                float3 flowP = p + float3(0.0, timeOffset * 0.3, 0.0);

                // 1. Noise Texture
                float3 noiseCol = Noise3D(flowP * _NoiseScale);

                // 2. Linear Light blend with coordinates
                float3 warpedCoords = flowP + _WarpStrength * 2.0 * (noiseCol - 0.5);

                // 3. Smooth Voronoi
                float vDist = SmoothVoronoi3D(warpedCoords * _VoronoiScale, _VoronoiRandomness);

                // 4. Fluid Caustic Ripples (moving liquid wave bands across the surface!)
                float wave1 = sin(p.x * 2.6 + _Time.y * (_FlowSpeed * 4.0)) * cos(p.z * 2.6 + _Time.y * (_FlowSpeed * 3.2));
                float wave2 = sin((p.x + p.z) * 3.8 - _Time.y * (_FlowSpeed * 4.6));
                float fluidRipples = (wave1 + wave2 * 0.5) * 0.14;

                return saturate((vDist + fluidRipples) * 1.15);
            }

            // Sample micro cellular displacement
            float SampleMicroHeight(float3 objPos)
            {
                float mDist = SmoothVoronoi3D(objPos * _MicroVoronoiScale, 1.0);
                return smoothstep(0.15, 0.85, mDist);
            }

            // -------------------------------------------------------------
            // Vertex & Fragment Structs
            // -------------------------------------------------------------

            struct Attributes
            {
                float4 positionOS   : POSITION;
                float3 normalOS     : NORMAL;
                float4 tangentOS    : TANGENT;
                float2 uv           : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS   : SV_POSITION;
                float3 positionWS   : TEXCOORD0;
                float3 positionOS   : TEXCOORD1;
                float3 normalWS     : TEXCOORD2;
                float3 tangentWS    : TEXCOORD3;
                float3 bitangentWS  : TEXCOORD4;
                float2 uv           : TEXCOORD5;
                float fogFactor     : TEXCOORD6;
            };

            Varyings vert(Attributes input)
            {
                Varyings output = (Varyings)0;

                float3 objPos = input.positionOS.xyz;

                // Smooth Gelatin Breathing (Uniform scale oscillation maintains pristine, rounded mochi silhouette)
                float jiggleTime = _Time.y * (_FlowSpeed * 5.0);
                float breath = sin(jiggleTime) * 0.008;
                objPos *= (1.0 + breath);

                // Optional Micro Vertex Displacement (if enabled)
                if (_DisplacementStrength > 0.001)
                {
                    float3 radialNorm = normalize(objPos);
                    float microH = SampleMicroHeight(objPos);
                    objPos += radialNorm * (microH * _DisplacementStrength);
                }

                VertexPositionInputs vertexInput = GetVertexPositionInputs(objPos);
                VertexNormalInputs normalInput = GetVertexNormalInputs(input.normalOS, input.tangentOS);

                output.positionCS = vertexInput.positionCS;
                output.positionWS = vertexInput.positionWS;
                output.positionOS = objPos;
                output.normalWS = normalInput.normalWS;
                output.tangentWS = normalInput.tangentWS;
                output.bitangentWS = normalInput.bitangentWS;
                output.uv = input.uv;
                output.fogFactor = ComputeFogFactor(vertexInput.positionCS.z);

                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 objPos = input.positionOS;
                float3 worldPos = input.positionWS;

                // 1. Procedural Soft Beveled Normals (Turns sharp cube edges into soft gummy pillowy edges)
                float3 baseNormalWS = normalize(input.normalWS);
                if (_BevelRoundness > 0.001)
                {
                    float3 p = objPos * 2.0; // range [-1, 1] for unit cube
                    float maxCoord = max(max(abs(p.x), abs(p.y)), abs(p.z));
                    float edgeBlend = smoothstep(0.60, 0.98, maxCoord) * _BevelRoundness;
                    if (edgeBlend > 0.001)
                    {
                        float3 squircleNormOS = normalize(p * p * p);
                        float3 squircleNormWS = normalize(TransformObjectToWorldDir(squircleNormOS));
                        baseNormalWS = normalize(lerp(baseNormalWS, squircleNormWS, edgeBlend * 0.85));
                    }
                }

                // 2. Procedural Slime Height Map in World Space (Scale Invariant on wide/long platforms)
                float3 samplePos = worldPos;
                float height = SampleSlimeHeight(samplePos);

                // 3. Procedural Bump Normal Mapping (Finite Differences in World Space)
                float eps = 0.02;
                float hCenter = height;
                float hT = SampleSlimeHeight(samplePos + input.tangentWS * eps);
                float hB = SampleSlimeHeight(samplePos + input.bitangentWS * eps);

                float dHt = (hT - hCenter) / eps;
                float dHb = (hB - hCenter) / eps;

                float3 normalWS = normalize(baseNormalWS - (input.tangentWS * dHt + input.bitangentWS * dHb) * _BumpStrength);

                // 4. Color Ramp & S-Curve Evaluation (Juicy Lime & Mint Gelatin)
                float cellFactor = pow(height, _InnerGlowPower);
                float curvedT = smoothstep(0.06, 0.94, cellFactor);
                curvedT = pow(curvedT, 0.80);

                float3 baseCol;
                if (curvedT < 0.5)
                {
                    baseCol = lerp(_ColorDark.rgb, _ColorMid.rgb, curvedT * 2.0);
                }
                else
                {
                    baseCol = lerp(_ColorMid.rgb, _ColorBright.rgb, (curvedT - 0.5) * 2.0);
                }

                baseCol = lerp(baseCol, _ColorAccent.rgb, _AccentBlend);

                // 5. View Direction & Fresnel Translucency (Glowing Jelly Rim)
                float3 viewDirWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                float NdotV = saturate(dot(normalWS, viewDirWS));
                float fresnel = pow(1.0 - NdotV, 2.2);

                // Bright translucent edge rim
                float3 finalAlbedo = lerp(baseCol, _TransparentColor.rgb, fresnel * _TranslucencyFresnel * 0.45) * _BaseColor.rgb * _Color.rgb;

                // 6. Gelatinous Subsurface Scattering (Internal light diffusion)
                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.normalWS = normalWS;
                inputData.viewDirectionWS = viewDirWS;
                inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                inputData.fogCoord = input.fogFactor;
                inputData.bakedGI = SampleSH(normalWS);

                Light mainLight = GetMainLight(inputData.shadowCoord);
                float3 backLightDir = -mainLight.direction;
                // Soft wrap lighting / SSS for squishy translucency
                float sssWrap = saturate((dot(normalWS, mainLight.direction) + 0.6) / 1.6);
                float sssBack = pow(saturate(dot(viewDirWS, backLightDir) * 0.5 + 0.5), 2.2);
                float sss = (sssWrap * 0.45 + sssBack * 0.65) * _SubsurfaceStrength;
                float3 sssColor = _ColorBright.rgb * mainLight.color * (sss * 0.85);

                // 7. Internal 3D Volumetric Suspended Parallax Bubbles
                float3 parallaxPos = samplePos - viewDirWS * 0.12;
                float innerBubbles = SmoothVoronoi3D(parallaxPos * (_VoronoiScale * 1.6), 1.0);
                float bubbleGlow = pow(saturate(1.0 - innerBubbles * 1.15), 3.5) * 0.85;

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = finalAlbedo;
                surfaceData.metallic = _Metallic;
                surfaceData.specular = half3(0.14, 0.14, 0.14); // Wet liquid specular sheen
                surfaceData.smoothness = _Smoothness;
                surfaceData.normalTS = half3(0, 0, 1);
                // Glowing internal core + SSS + floating bubbles + neon fresnel rim
                surfaceData.emission = baseCol * 0.28 + sssColor + _ColorBright.rgb * bubbleGlow + _ColorAccent.rgb * (fresnel * 0.65);
                surfaceData.occlusion = lerp(0.75, 1.0, height);
                surfaceData.alpha = saturate(_Alpha * lerp(0.85, 1.0, NdotV));

                half4 finalColor = UniversalFragmentPBR(inputData, surfaceData);
                finalColor.rgb = MixFog(finalColor.rgb, input.fogFactor);

                return finalColor;
            }
            ENDHLSL
        }

        // Shadow Caster Pass (allows slime to cast realistic contact shadows)
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }

            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            struct Attributes
            {
                float4 positionOS   : POSITION;
                float3 normalOS     : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS   : SV_POSITION;
            };

            float3 _LightDirection;

            Varyings ShadowPassVertex(Attributes input)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, _LightDirection));
                return output;
            }

            half4 ShadowPassFragment(Varyings input) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }

        // Depth Only Pass (for depth-based effects & post-processing)
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }

            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS   : POSITION;
            };

            struct Varyings
            {
                float4 positionCS   : SV_POSITION;
            };

            Varyings DepthOnlyVertex(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return output;
            }

            half4 DepthOnlyFragment(Varyings input) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }
    }

    FallBack "Universal Render Pipeline/Lit"
}

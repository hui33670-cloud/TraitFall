Shader "Custom/ProceduralMonsterPlatform"
{
    Properties
    {
        [Header(Monster Archetype)]
        [IntRange] _MonsterType ("Monster Type (1..16)", Range(1, 16)) = 1

        [Header(Monster Color Ramp)]
        _BaseColor ("Base Color Tint", Color) = (1.0, 1.0, 1.0, 1.0)
        _Color ("Color Tint", Color) = (1.0, 1.0, 1.0, 1.0)
        _ColorDark ("Dark Base (Stop 0)", Color) = (0.05, 0.05, 0.08, 1.0)
        _ColorMid ("Mid Tone (Stop 1)", Color) = (0.2, 0.6, 0.8, 1.0)
        _ColorBright ("Bright Core (Stop 2)", Color) = (0.7, 0.95, 1.0, 1.0)
        _ColorAccent ("Accent / Energy Glow", Color) = (1.0, 0.8, 0.2, 1.0)
        _AccentBlend ("Accent Intensity", Range(0.0, 2.0)) = 0.65

        [Header(Transparency and Rim)]
        _TransparentColor ("Fresnel Rim Tint", Color) = (0.9, 0.95, 1.0, 1.0)
        _TranslucencyFresnel ("Fresnel Rim Strength", Range(0.0, 2.5)) = 0.85
        _Alpha ("Overall Opacity", Range(0.5, 1.0)) = 1.0

        [Header(Procedural Pattern Parameters)]
        _NoiseScale ("Primary Pattern Scale", Float) = 3.5
        _VoronoiScale ("Secondary Cell Scale", Float) = 4.0
        _WarpStrength ("Domain Warp Strength", Range(0.0, 0.6)) = 0.15
        _InnerGlowPower ("Contrast / Core Power", Range(0.4, 3.0)) = 1.25

        [Header(Surface Relief and PBR)]
        _BumpStrength ("3D Bump Normal Strength", Range(0.0, 0.3)) = 0.07
        _Smoothness ("Smoothness", Range(0.0, 1.0)) = 0.72
        _Metallic ("Metallic", Range(0.0, 1.0)) = 0.1
        _BevelRoundness ("Soft Edge Beveling", Range(0.0, 1.0)) = 0.65
        _SubsurfaceStrength ("Subsurface / Inner Glow", Range(0.0, 1.5)) = 0.55
        _FlowSpeed ("Animation / Flow Speed", Float) = 0.35
        _DisplacementStrength ("Vertex Pulse Strength", Range(0.0, 0.03)) = 0.005
        _ConveyorDir ("Conveyor Local XZ Dir", Vector) = (0.0, 0.0, 1.0, 0.0)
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

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _MonsterType;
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
                float _VoronoiScale;
                float _WarpStrength;
                float _InnerGlowPower;

                float _BumpStrength;
                float _Smoothness;
                float _Metallic;
                float _BevelRoundness;
                float _SubsurfaceStrength;
                float _FlowSpeed;
                float _DisplacementStrength;
                float4 _ConveyorDir;
            CBUFFER_END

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

            // Unified 3D Voronoi: returns float4(smoothVoronoi, sharpF1, crackF2minusF1, cellId) in ONE 3x3x3 pass
            float4 VoronoiAllInOne3D(float3 p)
            {
                float3 n = floor(p);
                float3 f = frac(p);
                float smoothD = 8.0;
                float d1 = 8.0;
                float d2 = 8.0;
                float cellId = 0.0;

                for (int k = -1; k <= 1; k++)
                {
                    for (int j = -1; j <= 1; j++)
                    {
                        for (int i = -1; i <= 1; i++)
                        {
                            float3 g = float3(i, j, k);
                            float3 o = Hash33(n + g);
                            float3 diff = g + o - f;
                            float d = length(diff);

                            float h = saturate(0.5 + 0.5 * (smoothD - d) / 0.32);
                            smoothD = lerp(smoothD, d, h) - 0.32 * h * (1.0 - h);

                            if (d < d1)
                            {
                                d2 = d1;
                                d1 = d;
                                cellId = o.x;
                            }
                            else if (d < d2)
                            {
                                d2 = d;
                            }
                        }
                    }
                }
                return float4(saturate(smoothD), saturate(d1), saturate(d2 - d1), cellId);
            }

            // Fast monster surface evaluation (Single Voronoi + Dual ValueNoise shared across all 12 archetypes)
            float2 EvaluateMonsterSurface(float3 objPos, float3 posWS)
            {
                int mType = (int)round(_MonsterType);
                float t = _Time.y * _FlowSpeed;
                float2 faceUV = objPos.xz * 2.0;
                float r = length(faceUV);
                float angle = atan2(faceUV.y, faceUV.x);

                // Coordinate pre-warping per archetype before the single Voronoi lookup
                float3 p = objPos * float3(1.0, 0.48, 1.0) * _NoiseScale;
                if (mType == 1) // King Slime upward bubble flow
                    p += float3(0.0, t * 0.35, 0.0);
                else if (mType == 5) // Shadow Fiend spiral vortex
                {
                    float spA = angle + r * 3.8 - t * 2.0;
                    p = float3(cos(spA) * r, objPos.y * 0.7, sin(spA) * r) * _NoiseScale;
                }
                else if (mType == 7 || mType == 11) // Ghost / Harpy rising current
                    p -= float3(sin(objPos.y * 6.0 + t * 2.2) * 0.22, t * 1.6, cos(objPos.x * 6.0 + t * 2.0) * 0.22);

                float n1 = ValueNoise3D(p * 1.35);
                float n2 = ValueNoise3D(p * 2.75 + float3(17.3, t * 0.6, 31.7));
                float fbm = n1 * 0.65 + n2 * 0.35;

                float3 vorCoord = (p + (fbm - 0.5) * (_WarpStrength * 2.2)) * (_VoronoiScale / 3.2);
                float4 vor = VoronoiAllInOne3D(vorCoord);
                float smoothV = vor.x;
                float sharpF1 = vor.y;
                float crackDist = vor.z;
                float cellId = vor.w;

                // 1: KING SLIME (SuperBounce) - Royal Golden Jelly + Crown Emblem + Gem Cores
                if (mType == 1)
                {
                    float gemSparkle = smoothstep(0.28, 0.05, sharpF1);
                    float crownRadius = 0.48 + 0.08 * cos(angle * 6.0 - t * 1.2);
                    float crownRing = smoothstep(0.09, 0.015, abs(r - crownRadius)) * step(0.1, objPos.y);
                    float h = saturate(smoothV * 0.85 + gemSparkle * 0.25 + crownRing * 0.2);
                    float accent = saturate(gemSparkle * 0.85 + crownRing * 1.1);
                    return float2(h, accent);
                }
                // 2: ROCK GOLEM (Scale) - Chiseled Granite Slabs + Glowing Earth Rune Cracks
                else if (mType == 2)
                {
                    float slabMask = smoothstep(0.04, 0.14, crackDist);
                    float runeGlow = smoothstep(0.09, 0.01, crackDist) * (0.75 + 0.25 * sin(t * 4.0 + cellId * 12.0));
                    float h = saturate(slabMask * (0.45 + cellId * 0.35 + fbm * 0.25));
                    return float2(h, runeGlow);
                }
                // 3: GEAR DEMON (Rotate) - Counter-Rotating Clockwork Brass Cogs & Furnace Core
                else if (mType == 3)
                {
                    float a1 = angle + t * 1.5;
                    float a2 = angle - t * 2.4;
                    float outerTeeth = smoothstep(-0.15, 0.15, cos(a1 * 12.0));
                    float outerGear = smoothstep(0.86, 0.82, r + outerTeeth * 0.07) * smoothstep(0.46, 0.50, r);
                    float innerTeeth = smoothstep(-0.15, 0.15, cos(a2 * 8.0));
                    float innerGear = smoothstep(0.42, 0.38, r + innerTeeth * 0.05) * smoothstep(0.16, 0.20, r);
                    float spokes = smoothstep(0.06, 0.02, abs(sin(a1 * 3.0)) * r) * step(r, 0.52);
                    float latheGrooves = sin(r * 75.0) * 0.06;
                    float gearHeight = max(outerGear * 0.85, max(innerGear * 0.65, spokes * 0.55));
                    float h = saturate(lerp(smoothV * 0.35, gearHeight + latheGrooves, step(0.15, abs(objPos.y))));
                    float coreVent = smoothstep(0.18, 0.04, r) + smoothstep(0.04, 0.0, abs(r - 0.45)) * 0.7;
                    return float2(h, saturate(coreVent * (0.8 + 0.2 * sin(t * 6.0))));
                }
                // 4: GOBLIN (Conveyor) - Nitro Speed Chevrons (>>>) + Studded Side Rails
                else if (mType == 4)
                {
                    float topDeck = smoothstep(0.20, 0.42, abs(objPos.y));
                    float3 worldCenter = TransformObjectToWorld(float3(0.0, 0.0, 0.0));
                    float3 localMeters = posWS - worldCenter;
                    float2 fwd2D = normalize(length(_ConveyorDir.xz) > 0.01 ? _ConveyorDir.xz : float2(0.0, 1.0));
                    float2 right2D = float2(fwd2D.y, -fwd2D.x);
                    float2 convUV = float2(dot(localMeters.xz, right2D), dot(localMeters.xz, fwd2D));
                    float railMask = smoothstep(0.95, 1.15, abs(convUV.x));
                    float studs = smoothstep(0.35, 0.1, length(frac(convUV * float2(2.0, 3.0)) - 0.5)) * railMask;
                    float chevCoord = convUV.y * 1.5 + abs(convUV.x) * 0.95 - t * 3.5;
                    float chevWave = frac(chevCoord);
                    float chevron = smoothstep(0.28, 0.08, abs(chevWave - 0.5)) * (1.0 - railMask) * topDeck;
                    float sidePlates = (1.0 - topDeck) * (smoothV * 0.45 + smoothstep(0.08, 0.02, abs(objPos.y)) * 0.35);
                    float h = saturate(topDeck * (railMask * 0.65 + studs * 0.35 + chevron * 0.45) + sidePlates + fbm * 0.22);
                    float accent = chevron * (0.75 + 0.25 * sin(chevCoord * 6.2831));
                    return float2(h, saturate(accent));
                }
                // 5: SHADOW FIEND (Teleport) - Swirling Abyssal Portal Vortex & Void Lightning Tendrils
                else if (mType == 5)
                {
                    float voidTendrils = smoothstep(0.14, 0.01, crackDist);
                    float eventHorizon = smoothstep(0.55, 0.05, r);
                    float h = saturate((1.0 - sharpF1) * 0.6 + voidTendrils * 0.4);
                    float spiralRing = smoothstep(0.08, 0.0, abs(r - 0.42 + 0.04 * sin(angle * 3.0 - t * 3.0)));
                    float accent = saturate(voidTendrils * 0.95 + spiralRing * 0.8 + eventHorizon * 0.35);
                    return float2(h, accent);
                }
                // 6: OGRE (Catapult) - Jagged Charred Volcanic Basalt + Boiling Molten Magma Rivers
                else if (mType == 6)
                {
                    float magmaCrack = smoothstep(0.15, 0.015, crackDist);
                    float rockCrust = (1.0 - magmaCrack) * (0.4 + 0.4 * cellId + 0.2 * fbm);
                    float accent = saturate(magmaCrack * (0.65 + 0.55 * n2));
                    return float2(saturate(rockCrust), accent);
                }
                // 7: GHOST (Float) - Weightless Rising Ectoplasm Wisps & Soul Orbs
                else if (mType == 7)
                {
                    float soulOrbs = 1.0 - smoothV;
                    float h = saturate(fbm * 0.55 + soulOrbs * 0.5);
                    float accent = smoothstep(0.52, 0.85, soulOrbs) * 0.9;
                    return float2(h, accent);
                }
                // 8: TOXIC SPIDER (SlowMovingBlock) - Crisscrossing Sticky Web Filaments + Acid Venom Sacs
                else if (mType == 8)
                {
                    float web1 = pow(saturate(1.0 - abs(n1 * 2.0 - 1.0) * 2.2), 4.0);
                    float web2 = pow(saturate(1.0 - abs(n2 * 2.0 - 1.0) * 2.2), 4.0);
                    float webStrands = saturate(web1 + web2 * 0.75);
                    float venomSacs = 1.0 - smoothV;
                    float h = saturate(venomSacs * 0.65 + webStrands * 0.45);
                    float accent = saturate(smoothstep(0.60, 0.86, venomSacs) * 0.85 + webStrands * 0.55);
                    return float2(h, accent);
                }
                // 9: EARTH ELEMENTAL (Bridge) - Velvety Forest Moss Cushions + Root Bark + Jade Ley-Lines
                else if (mType == 9)
                {
                    float mossCushions = 1.0 - smoothV;
                    float jadeVein = smoothstep(0.08, 0.01, crackDist) * (0.7 + 0.3 * sin(t * 3.0));
                    float h = saturate(mossCushions * 0.65 + fbm * 0.35);
                    return float2(h, jadeVein);
                }
                // 10: BLACK HOLE (Magnet) - Singularity Event Horizon + Inward Accretion Spiral & Starfield
                else if (mType == 10)
                {
                    float pullWave = frac(r * 2.8 + t * 1.2);
                    float spiralArm = sin(angle * 3.0 - 3.5 / (r + 0.18) - t * 3.0) * 0.5 + 0.5;
                    float photonRing = smoothstep(0.09, 0.01, abs(r - 0.28));
                    float singularityMask = smoothstep(0.24, 0.32, r);
                    float stars = smoothstep(0.18, 0.02, sharpF1) * step(0.65, cellId);
                    float accretion = (spiralArm * 0.65 + (1.0 - pullWave) * 0.35) * singularityMask * smoothstep(0.95, 0.35, r);
                    float h = saturate(accretion * 0.75 + photonRing * 0.9);
                    float accent = saturate(photonRing * 1.3 + accretion * 0.85 + stars * 1.1);
                    return float2(h * singularityMask, accent);
                }
                // 11: HARPY (Updraft) - Overlapping Feather Plumes & Swirling Upward Sky-Wind Ribbons
                else if (mType == 11)
                {
                    float featherPlumes = 1.0 - smoothV;
                    float galeSwirl = smoothstep(0.2, 0.8, sin(angle * 4.0 + r * 6.0 - t * 4.5) * 0.5 + 0.5);
                    float h = saturate(featherPlumes * 0.55 + fbm * 0.45);
                    float accent = saturate(smoothstep(0.55, 0.82, fbm) * 0.75 + galeSwirl * 0.45);
                    return float2(h, accent);
                }
                // 12: GUARDIAN SPIDER (SafetyNet) - Golden Spiderweb Mandala + Amber Silk Pearls
                else if (mType == 12)
                {
                    float spokeWave = abs(sin(angle * 8.0)) * r;
                    float spokes = smoothstep(0.032, 0.006, spokeWave) * step(r, 0.92);
                    float sagR = r + 0.03 * abs(sin(angle * 8.0));
                    float rings = smoothstep(0.045, 0.01, abs(frac(sagR * 5.0 - t * 0.4) - 0.5)) * step(r, 0.92);
                    float webLattice = saturate(spokes + rings);
                    float dewPearls = spokes * rings * 2.0;
                    float silkCushion = 1.0 - smoothV;
                    float h = saturate(silkCushion * 0.55 + webLattice * 0.45);
                    float accent = saturate(webLattice * 0.85 + dewPearls);
                    return float2(h, accent);
                }
                // 13: OGRE ALT 1 (Catapult) - Heavy Siege War Timber & Forged Iron Reinforcement Brackets
                else if (mType == 13)
                {
                    float topDeck = smoothstep(0.20, 0.42, abs(objPos.y));
                    float plankCoord = objPos.z * 1.8;
                    float plankSeam = smoothstep(0.04, 0.005, abs(frac(plankCoord) - 0.5));
                    float woodGrain = ValueNoise3D(float3(objPos.x * 0.7, objPos.y * 3.0, objPos.z * 9.0) * _NoiseScale);
                    float woodPlank = (1.0 - plankSeam * 0.45) * (0.55 + 0.35 * woodGrain + 0.1 * fbm);

                    float bandL = smoothstep(0.18, 0.12, abs(objPos.x + 1.25));
                    float bandR = smoothstep(0.18, 0.12, abs(objPos.x - 1.25));
                    float bandC = smoothstep(0.15, 0.10, abs(objPos.x));
                    float ironBands = saturate(bandL + bandR + bandC);

                    float rivetZ = frac(objPos.z * 1.8 + 0.5) - 0.5;
                    float rivets = smoothstep(0.08, 0.02, abs(rivetZ)) * ironBands;
                    float launchChev = smoothstep(0.12, 0.02, abs(objPos.z * 1.5 + abs(objPos.x) * 1.2 - 0.25)) * step(abs(objPos.z), 0.7);

                    float h = saturate(topDeck * (woodPlank * (1.0 - ironBands * 0.4) + ironBands * 0.65 + rivets * 0.35) + (1.0 - topDeck) * woodPlank);
                    float accent = saturate(launchChev * (0.85 + 0.15 * sin(t * 5.0)) + rivets * 0.4);
                    return float2(h, accent);
                }
                // 14: OGRE ALT 2 (Catapult) - Giant Projectile Boulder & Tensioned Leather Sling Straps
                else if (mType == 14)
                {
                    float topDeck = smoothstep(0.20, 0.42, abs(objPos.y));
                    float cradleR = length(float2(objPos.x * 0.8, objPos.z));
                    float boulderRock = smoothstep(0.85, 0.45, cradleR) * (0.55 + 0.45 * (1.0 - sharpF1));
                    
                    float slingA = smoothstep(0.10, 0.02, abs(objPos.x * 0.7 + objPos.z - 0.1));
                    float slingB = smoothstep(0.10, 0.02, abs(objPos.x * 0.7 - objPos.z + 0.1));
                    float slingStraps = saturate(slingA + slingB) * step(cradleR, 1.1);

                    float frameBevel = smoothstep(0.75, 0.95, cradleR);
                    float woodFrame = (1.0 - frameBevel) * 0.4 + frameBevel * (0.6 + 0.4 * fbm);
                    float tensionPulse = smoothstep(0.08, 0.01, abs(cradleR - 0.78)) * (0.7 + 0.3 * sin(t * 4.0));

                    float h = saturate(topDeck * (woodFrame * 0.4 + boulderRock * 0.6 + slingStraps * 0.3) + (1.0 - topDeck) * (0.4 + 0.6 * fbm));
                    float accent = saturate(tensionPulse + slingStraps * 0.5 * tensionPulse);
                    return float2(h, accent);
                }
                // 15: OGRE ALT 3 (Catapult) - Brutal Spiked Iron Plate & Spring Catapult Trough
                else if (mType == 15)
                {
                    float topDeck = smoothstep(0.20, 0.42, abs(objPos.y));
                    float ironBase = 0.5 + 0.35 * fbm + 0.15 * cellId;

                    float edgeX = abs(objPos.x) / 1.8;
                    float edgeZ = abs(objPos.z) / 1.2;
                    float rim = smoothstep(0.78, 0.95, max(edgeX, edgeZ));
                    float spikePattern = abs(sin(atan2(objPos.z, objPos.x) * 14.0)) * rim;

                    float trough = smoothstep(0.45, 0.35, abs(objPos.x));
                    float springCoils = sin(objPos.z * 18.0 - t * 3.0) * 0.5 + 0.5;
                    float springDeck = trough * (0.4 + springCoils * 0.4);

                    float fwdArrow = smoothstep(0.12, 0.02, abs(objPos.z * 1.8 + abs(objPos.x) * 1.4 - 0.4)) * trough;

                    float h = saturate(topDeck * (ironBase * (1.0 - rim * 0.3) + spikePattern * 0.5 + springDeck * 0.4) + (1.0 - topDeck) * ironBase);
                    float accent = saturate(fwdArrow * (0.9 + 0.1 * sin(t * 6.0)) + spikePattern * 0.4);
                    return float2(h, accent);
                }
                // 16: GOBLIN ALT (Conveyor) - Patchwork Scrap Iron Treadmill & Crude Hazard Chevrons
                else
                {
                    float topDeck = smoothstep(0.20, 0.42, abs(objPos.y));
                    float3 worldCenter = TransformObjectToWorld(float3(0.0, 0.0, 0.0));
                    float3 localMeters = posWS - worldCenter;
                    float2 fwd2D = normalize(length(_ConveyorDir.xz) > 0.01 ? _ConveyorDir.xz : float2(0.0, 1.0));
                    float2 right2D = float2(fwd2D.y, -fwd2D.x);
                    float2 convUV = float2(dot(localMeters.xz, right2D), dot(localMeters.xz, fwd2D));

                    float2 patchGrid = float2(convUV.x * 0.5, convUV.y * 0.8);
                    float weldSeams = smoothstep(0.06, 0.01, abs(frac(patchGrid.x) - 0.5) * abs(frac(patchGrid.y) - 0.5));
                    
                    float chevCoord = convUV.y * 1.5 + abs(convUV.x) * 0.95 - t * 3.2;
                    float hazardBand = smoothstep(0.38, 0.48, frac(chevCoord)) * (1.0 - smoothstep(0.52, 0.62, frac(chevCoord)));

                    float rust = saturate(fbm * 1.4 - 0.2);

                    float h = saturate(topDeck * ((1.0 - weldSeams * 0.3) * (0.5 + rust * 0.3) + hazardBand * 0.3) + (1.0 - topDeck) * (0.4 + 0.6 * fbm));
                    float accent = saturate(hazardBand * 0.95);
                    return float2(h, accent);
                }
            }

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

                float pulse = sin(_Time.y * (_FlowSpeed * 4.0) + objPos.y * 3.0) * _DisplacementStrength;
                objPos *= (1.0 + pulse);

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

                // 1. Procedural Soft Beveled Normals
                float3 baseNormalWS = normalize(input.normalWS);
                if (_BevelRoundness > 0.001)
                {
                    float3 p = objPos * 2.0;
                    float maxCoord = max(max(abs(p.x), abs(p.y)), abs(p.z));
                    float edgeBlend = smoothstep(0.65, 0.98, maxCoord) * _BevelRoundness;
                    if (edgeBlend > 0.001)
                    {
                        float3 squircleNormOS = normalize(p * p * p + p * 0.05);
                        float3 squircleNormWS = normalize(TransformObjectToWorldDir(squircleNormOS));
                        baseNormalWS = normalize(lerp(baseNormalWS, squircleNormWS, edgeBlend * 0.75));
                    }
                }

                // 2. Evaluate 3D Monster Surface & Finite-Difference 3D Bump Normals
                float2 centerEval = EvaluateMonsterSurface(objPos, input.positionWS);
                float height = centerEval.x;
                float accentMask = centerEval.y;

                float eps = 0.018;
                float3 tangOS = normalize(TransformWorldToObjectDir(input.tangentWS));
                float3 bitangOS = normalize(TransformWorldToObjectDir(input.bitangentWS));
                float hT = EvaluateMonsterSurface(objPos + tangOS * eps, input.positionWS + input.tangentWS * eps).x;
                float hB = EvaluateMonsterSurface(objPos + bitangOS * eps, input.positionWS + input.bitangentWS * eps).x;

                float dHt = (hT - height) / eps;
                float dHb = (hB - height) / eps;
                float3 normalWS = normalize(baseNormalWS - (input.tangentWS * dHt + input.bitangentWS * dHb) * _BumpStrength);

                // 3. 4-Stop Monster Color Ramp Evaluation
                float curvedT = pow(saturate(height), _InnerGlowPower);
                float3 baseCol;
                if (curvedT < 0.5)
                {
                    baseCol = lerp(_ColorDark.rgb, _ColorMid.rgb, curvedT * 2.0);
                }
                else
                {
                    baseCol = lerp(_ColorMid.rgb, _ColorBright.rgb, (curvedT - 0.5) * 2.0);
                }

                float accentFactor = saturate(accentMask * _AccentBlend);
                baseCol = lerp(baseCol, _ColorAccent.rgb, accentFactor);

                // 4. View Fresnel & Rim Translucency
                float3 viewDirWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                float NdotV = saturate(dot(normalWS, viewDirWS));
                float fresnel = pow(1.0 - NdotV, 2.3);

                float3 finalAlbedo = lerp(baseCol, _TransparentColor.rgb, saturate(fresnel * _TranslucencyFresnel * 0.4));

                // 5. URP PBR + Subsurface Scattering + Monster Core Emission
                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.normalWS = normalWS;
                inputData.viewDirectionWS = viewDirWS;
                inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                inputData.fogCoord = input.fogFactor;
                inputData.bakedGI = SampleSH(normalWS);

                Light mainLight = GetMainLight(inputData.shadowCoord);
                float3 backLightDir = -mainLight.direction;
                float sssWrap = saturate((dot(normalWS, mainLight.direction) + 0.5) / 1.5);
                float sssBack = pow(saturate(dot(viewDirWS, backLightDir) * 0.5 + 0.5), 2.0);
                float sss = (sssWrap * 0.45 + sssBack * 0.55) * _SubsurfaceStrength;
                float3 sssColor = lerp(_ColorMid.rgb, _ColorBright.rgb, 0.6) * mainLight.color * (sss * 0.45);
                float3 accentEmission = _ColorAccent.rgb * (accentFactor * 0.55);

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = finalAlbedo;
                surfaceData.metallic = _Metallic;
                surfaceData.specular = half3(0.05, 0.05, 0.05);
                surfaceData.smoothness = _Smoothness;
                surfaceData.normalTS = half3(0, 0, 1);
                surfaceData.emission = baseCol * 0.10 + sssColor + accentEmission;
                surfaceData.occlusion = lerp(0.75, 1.0, height);
                surfaceData.alpha = saturate(_Alpha * lerp(0.88, 1.0, NdotV));

                half4 finalColor = UniversalFragmentPBR(inputData, surfaceData);
                finalColor.rgb = MixFog(finalColor.rgb, input.fogFactor);
                return finalColor;
            }
            ENDHLSL
        }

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

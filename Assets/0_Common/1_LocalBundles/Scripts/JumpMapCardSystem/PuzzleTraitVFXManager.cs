using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 패시브 카드 부여 시 블록의 고유 재질(Material/Texture), 상시 지속 이펙트(Ambient Multi-VFX),
/// 카드 적용 순간의 임팩트 연출(Burst & Pop), 물리적 젤리 워블(Spring-Damper Jiggle),
/// 그리고 풍성한 사운드와 게임 플레이 상호작용 피드백을 총괄하는 매니저.
/// </summary>
public static class PuzzleTraitVFXManager
{
    private static readonly Dictionary<E_CardEffect, Material> _traitMaterialCache = new Dictionary<E_CardEffect, Material>();
    private static readonly Dictionary<string, Texture2D> _proceduralTextureCache = new Dictionary<string, Texture2D>();
    private static readonly Dictionary<string, Material> _particleMaterialCache = new Dictionary<string, Material>();
    private static readonly Dictionary<string, AudioClip> _audioClipCache = new Dictionary<string, AudioClip>();

    // =========================================================================
    // 1. 고해상도 절차적 파티클 텍스처 및 머티리얼 캐시
    // =========================================================================

    public static Material GetParticleMaterial(string key, System.Func<Texture2D> textureGenerator)
    {
        if (_particleMaterialCache.TryGetValue(key, out var mat) && mat != null)
            return mat;

        Texture2D tex = GetOrCreateProceduralTexture($"Particle_{key}", textureGenerator);

        var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null) shader = Shader.Find("Particles/Standard Unlit");
        if (shader == null) shader = Shader.Find("Mobile/Particles/Alpha Blended");
        if (shader == null) shader = Shader.Find("Sprites/Default");

        mat = new Material(shader);
        mat.name = $"MAT_Particle_{key}";
        if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
        if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
        mat.SetColor("_BaseColor", Color.white);
        mat.SetColor("_Color", Color.white);
        mat.SetFloat("_Surface", 1f);
        mat.SetFloat("_Blend", 0f);
        mat.SetFloat("_ZWrite", 0f);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.renderQueue = 3000;

        _particleMaterialCache[key] = mat;
        return mat;
    }

    // [Bubble] 젤리 슬라임 전용 입체 거품 텍스처 (투명 코어 + 림 프레넬 + 상단 초승달 광택 하이라이트)
    public static Texture2D CreateBubbleTexture()
    {
        int size = 64;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float nx = (x - (size - 1) * 0.5f) / ((size - 1) * 0.5f);
                float ny = (y - (size - 1) * 0.5f) / ((size - 1) * 0.5f);
                float r = Mathf.Sqrt(nx * nx + ny * ny);

                if (r > 1.0f)
                {
                    tex.SetPixel(x, y, Color.clear);
                    continue;
                }

                // 외곽 림 프레넬 발광 (r: 0.75 ~ 0.98)
                float rim = Mathf.Exp(-Mathf.Pow((r - 0.88f) * 12f, 2f)) * 0.95f;
                // 내부 부드러운 투명도 (중심부는 맑게 비쳐보임)
                float centerTrans = Mathf.Clamp01(1.0f - r) * 0.25f;

                // 좌상단 반짝이는 구면 유리/젤리 반사광 (Specular Glint)
                float hx = nx - (-0.35f);
                float hy = ny - (0.35f);
                float highlight = Mathf.Exp(-Mathf.Pow(Mathf.Sqrt(hx * hx + hy * hy) * 6.5f, 2f)) * 1.4f;

                // 우하단 은은한 2차 바운스 반사
                float bx = nx - (0.28f);
                float by = ny - (-0.28f);
                float bounceRim = Mathf.Exp(-Mathf.Pow(Mathf.Sqrt(bx * bx + by * by) * 8.0f, 2f)) * 0.45f;

                float alpha = Mathf.Clamp01(rim + centerTrans + highlight + bounceRim);
                Color col = Color.Lerp(new Color(0.85f, 1.0f, 0.9f, alpha), Color.white, highlight);
                col.a = alpha;
                tex.SetPixel(x, y, col);
            }
        }
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.Apply();
        return tex;
    }

    // [GlowOrb] 가우시안 소프트 라이트 글로우 구체
    public static Texture2D CreateGlowOrbTexture()
    {
        int size = 64;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float nx = (x - (size - 1) * 0.5f) / ((size - 1) * 0.5f);
                float ny = (y - (size - 1) * 0.5f) / ((size - 1) * 0.5f);
                float r = Mathf.Sqrt(nx * nx + ny * ny);

                float alpha = Mathf.Exp(-Mathf.Pow(r * 2.6f, 2f));
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.Apply();
        return tex;
    }

    // [ShockwaveRing] 선명한 수평 확산 충격파 링
    public static Texture2D CreateShockwaveRingTexture()
    {
        int size = 64;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float nx = (x - (size - 1) * 0.5f) / ((size - 1) * 0.5f);
                float ny = (y - (size - 1) * 0.5f) / ((size - 1) * 0.5f);
                float r = Mathf.Sqrt(nx * nx + ny * ny);

                // r = 0.85 지점을 정점으로 안팎 부드러운 감쇠
                float ring = Mathf.Exp(-Mathf.Pow((r - 0.82f) * 10f, 2f));
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, ring));
            }
        }
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.Apply();
        return tex;
    }

    // [JetStreak] 초고속 추진 제트 스트림 화살표 라인
    public static Texture2D CreateJetStreakTexture()
    {
        int size = 64;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        for (int y = 0; y < size; y++)
        {
            float v = (float)y / (size - 1);
            for (int x = 0; x < size; x++)
            {
                float u = (float)x / (size - 1);
                float core = Mathf.Exp(-Mathf.Pow(Mathf.Abs(v - 0.5f) * 8f, 2f));
                float head = Mathf.Pow(u, 1.8f);
                float alpha = Mathf.Clamp01(core * head);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.Apply();
        return tex;
    }

    // [RuneGlyph] 차원 마법진 룬 기호
    public static Texture2D CreateRuneGlyphTexture()
    {
        int size = 64;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float nx = (x - (size - 1) * 0.5f) / ((size - 1) * 0.5f);
                float ny = (y - (size - 1) * 0.5f) / ((size - 1) * 0.5f);
                float r = Mathf.Sqrt(nx * nx + ny * ny);

                float ring = Mathf.Exp(-Mathf.Pow((r - 0.82f) * 14f, 2f));
                float diamond = Mathf.Exp(-Mathf.Pow((Mathf.Abs(nx) + Mathf.Abs(ny) - 0.55f) * 12f, 2f));
                float core = Mathf.Exp(-Mathf.Pow(r * 5f, 2f));
                float alpha = Mathf.Clamp01(ring + diamond + core);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.Apply();
        return tex;
    }

    public static Material GetBubbleMaterial() => GetParticleMaterial("Bubble", CreateBubbleTexture);
    public static Material GetGlowOrbMaterial() => GetParticleMaterial("GlowOrb", CreateGlowOrbTexture);
    public static Material GetShockwaveRingMaterial() => GetParticleMaterial("ShockwaveRing", CreateShockwaveRingTexture);
    public static Material GetJetStreakMaterial() => GetParticleMaterial("JetStreak", CreateJetStreakTexture);
    public static Material GetRuneGlyphMaterial() => GetParticleMaterial("RuneGlyph", CreateRuneGlyphTexture);

    // =========================================================================
    // 2. 패시브별 고해상도 절차적 PBR 텍스처 (256x256, 세밀한 디테일)
    // =========================================================================

    private static Texture2D GetOrCreateProceduralTexture(string key, System.Func<Texture2D> generator)
    {
        if (_proceduralTextureCache.TryGetValue(key, out var tex) && tex != null)
            return tex;

        tex = generator();
        _proceduralTextureCache[key] = tex;
        return tex;
    }

    // [Conveyor] 고대비 하이테크 네온 쉐브론 부스터 트랙 (256x256)
    private static Texture2D CreateConveyorBoosterTexture()
    {
        int size = 256;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Color metalDark = new Color(0.08f, 0.09f, 0.12f, 1.0f);
        Color metalPlate = new Color(0.14f, 0.16f, 0.20f, 1.0f);
        Color neonGold = new Color(1.0f, 0.82f, 0.12f, 1.0f);
        Color neonOrange = new Color(1.0f, 0.38f, 0.05f, 1.0f);
        Color hazardCyan = new Color(0.12f, 0.88f, 1.0f, 1.0f);

        for (int y = 0; y < size; y++)
        {
            float v = (float)y / size;
            for (int x = 0; x < size; x++)
            {
                float u = (float)x / size;

                // 1. 카본 브러시드 메탈 격자 베이스
                float grid = (Mathf.Repeat(u * 16f, 1.0f) < 0.1f || Mathf.Repeat(v * 16f, 1.0f) < 0.1f) ? 0.08f : 0.0f;
                Color baseC = Color.Lerp(metalDark, metalPlate, grid);

                // 2. 좌우 사이드 고전압 사이버 해저드 라인 (u < 0.12 또는 u > 0.88)
                float sideHazard = 0f;
                if (u < 0.12f || u > 0.88f)
                {
                    float stripe = Mathf.Sin((u * 40f + v * 30f)) > 0f ? 1.0f : 0.15f;
                    baseC = Color.Lerp(baseC, hazardCyan, stripe * 0.85f);
                    sideHazard = 1.0f;
                }

                // 3. 중앙 3연속 V자 네온 쉐브론 화살표 (>> >> >>)
                if (sideHazard < 0.5f)
                {
                    float chevron = Mathf.Abs(u - 0.5f) * 2.2f;
                    float pattern = Mathf.Repeat(v * 3.0f + chevron, 1.0f);
                    float arrowGlow = Mathf.Exp(-Mathf.Pow((pattern - 0.45f) * 14f, 2f));
                    float arrowCore = Mathf.Exp(-Mathf.Pow((pattern - 0.45f) * 28f, 2f));

                    // 중심 고속 에너지 코어 빔
                    float centerBeam = Mathf.Exp(-Mathf.Pow((u - 0.5f) * 22f, 2f)) * 0.45f;

                    float intensity = Mathf.Clamp01(arrowGlow * 0.9f + arrowCore * 1.0f + centerBeam);
                    Color arrowCol = Color.Lerp(neonOrange, neonGold, pattern);
                    baseC = Color.Lerp(baseC, arrowCol, intensity);
                }

                tex.SetPixel(x, y, baseC);
            }
        }
        tex.wrapMode = TextureWrapMode.Repeat;
        tex.Apply();
        return tex;
    }

    // [Teleport] 차원 왜곡 마법진 & 별자리 룬 텍스처 (256x256)
    private static Texture2D CreateTeleportRuneTexture()
    {
        int size = 256;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Color voidDark = new Color(0.04f, 0.02f, 0.10f, 1.0f);
        Color obsidian = new Color(0.09f, 0.06f, 0.18f, 1.0f);
        Color runeViolet = new Color(0.78f, 0.32f, 1.0f, 1.0f);
        Color runeCyan = new Color(0.18f, 0.92f, 1.0f, 1.0f);

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float nx = (x - size * 0.5f) / (size * 0.5f);
                float ny = (y - size * 0.5f) / (size * 0.5f);
                float r = Mathf.Sqrt(nx * nx + ny * ny);
                float angle = Mathf.Atan2(ny, nx);

                // 1. 삼중 동심원 룬 궤도링
                float ring1 = Mathf.Exp(-Mathf.Pow((r - 0.90f) * 22f, 2f));
                float ring2 = Mathf.Exp(-Mathf.Pow((r - 0.62f) * 20f, 2f));
                float ring3 = Mathf.Exp(-Mathf.Pow((r - 0.35f) * 24f, 2f));

                // 2. 8각 별자리 룬 살 (Spokes)
                float spokes = Mathf.Pow(Mathf.Abs(Mathf.Cos(angle * 4.0f)), 14f) * (1.0f - Mathf.Clamp01(r));

                // 3. 중심 차원문 특이점 (Singularity Eye)
                float centerVortex = Mathf.Exp(-Mathf.Pow(r * 4.2f, 2f));

                // 4. 회전하는 나선형 성운 은하 아암
                float spiral = Mathf.Sin(angle * 2.0f + r * 8.0f);
                float spiralGlow = Mathf.Exp(-Mathf.Pow((spiral - 0.65f) * 8f, 2f)) * (1.0f - r * 0.6f);

                float emission = Mathf.Clamp01(ring1 * 0.95f + ring2 * 0.9f + ring3 * 0.85f + spokes * 0.8f + centerVortex * 1.2f + spiralGlow * 0.5f);
                Color runeCol = Color.Lerp(runeViolet, runeCyan, r * 0.8f + centerVortex * 0.5f);
                Color pixel = Color.Lerp(Color.Lerp(voidDark, obsidian, r), runeCol, emission);
                tex.SetPixel(x, y, pixel);
            }
        }
        tex.wrapMode = TextureWrapMode.Repeat;
        tex.Apply();
        return tex;
    }

    // [Catapult] 용암 화산석 균열 & 발사 타겟 텍스처 (256x256)
    private static Texture2D CreateCatapultMagmaTexture()
    {
        int size = 256;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Color basaltDark = new Color(0.08f, 0.05f, 0.06f, 1.0f);
        Color basaltRock = new Color(0.18f, 0.12f, 0.14f, 1.0f);
        Color magmaDeep = new Color(1.0f, 0.18f, 0.05f, 1.0f);
        Color magmaYellow = new Color(1.0f, 0.88f, 0.22f, 1.0f);

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float nx = (x - size * 0.5f) / (size * 0.5f);
                float ny = (y - size * 0.5f) / (size * 0.5f);
                float r = Mathf.Sqrt(nx * nx + ny * ny);

                // 1. 거친 화산암 현무암 노이즈
                float rockNoise = Mathf.Sin(x * 0.22f) * Mathf.Cos(y * 0.22f);
                Color baseC = Color.Lerp(basaltDark, basaltRock, (rockNoise + 1f) * 0.5f);

                // 2. 중심 기계식 피스톤 도약 타겟 링
                float targetRing = Mathf.Exp(-Mathf.Pow((r - 0.55f) * 14f, 2f));
                float targetBullseye = Mathf.Exp(-Mathf.Pow(r * 4.5f, 2f));

                // 3. 방사형 유기적 용암 균열
                float crackNoise = Mathf.Sin(x * 0.18f + y * 0.14f) * Mathf.Cos(x * 0.12f - y * 0.20f);
                float crack = (Mathf.Abs(crackNoise) > 0.55f) ? 0.85f : 0.0f;

                float emission = Mathf.Clamp01(targetRing * 0.9f + targetBullseye * 1.3f + crack * 0.9f);
                Color magmaCol = Color.Lerp(magmaDeep, magmaYellow, targetBullseye * 0.8f + crack * 0.3f);
                Color pixel = Color.Lerp(baseC, magmaCol, emission);
                tex.SetPixel(x, y, pixel);
            }
        }
        tex.wrapMode = TextureWrapMode.Repeat;
        tex.Apply();
        return tex;
    }

    // [Float] 천상 윈드 크리스탈 소용돌이 텍스처 (256x256)
    private static Texture2D CreateFloatWindTexture()
    {
        int size = 256;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Color airDark = new Color(0.05f, 0.16f, 0.24f, 1.0f);
        Color airGlass = new Color(0.12f, 0.45f, 0.65f, 1.0f);
        Color windCyan = new Color(0.15f, 0.92f, 1.0f, 1.0f);
        Color windWhite = new Color(0.92f, 0.98f, 1.0f, 1.0f);

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float nx = (x - size * 0.5f) / (size * 0.5f);
                float ny = (y - size * 0.5f) / (size * 0.5f);
                float r = Mathf.Sqrt(nx * nx + ny * ny);
                float angle = Mathf.Atan2(ny, nx);

                // 4갈래 허리케인 소용돌이
                float spiral = Mathf.Sin(angle * 4.0f + r * 7.0f);
                float spiralGlow = Mathf.Exp(-Mathf.Pow((spiral - 0.7f) * 7f, 2f)) * (1.0f - r * 0.5f);
                float rimGlow = Mathf.Exp(-Mathf.Pow((r - 0.88f) * 12f, 2f));

                float glow = Mathf.Clamp01(spiralGlow + rimGlow * 0.85f);
                Color pixel = Color.Lerp(Color.Lerp(airDark, airGlass, r), Color.Lerp(windCyan, windWhite, glow), glow);
                tex.SetPixel(x, y, pixel);
            }
        }
        tex.wrapMode = TextureWrapMode.Repeat;
        tex.Apply();
        return tex;
    }

    // =========================================================================
    // 3. 패시브별 고유 재질(Material) 생성 및 PBR 설정
    // =========================================================================
    public static Material GetTraitMaterial(E_CardEffect trait)
    {
        if (_traitMaterialCache.TryGetValue(trait, out var cached) && cached != null)
            return cached;

        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
        if (urpLit == null) urpLit = Shader.Find("Standard");

        Material mat = new Material(urpLit);
        mat.name = $"MAT_Trait_{trait}";

        switch (trait)
        {
            case E_CardEffect.Conveyor:
                Texture2D convTex = GetOrCreateProceduralTexture("ConveyorBooster", CreateConveyorBoosterTexture);
                mat.SetTexture("_BaseMap", convTex);
                mat.SetTexture("_EmissionMap", convTex);
                mat.SetColor("_BaseColor", new Color(0.22f, 0.24f, 0.28f, 1.0f));
                mat.SetFloat("_Smoothness", 0.88f);
                mat.SetFloat("_Metallic", 0.72f);
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", new Color(1.0f, 0.65f, 0.08f) * 3.4f);
                break;

            case E_CardEffect.Teleport:
                Texture2D teleTex = GetOrCreateProceduralTexture("TeleportRune", CreateTeleportRuneTexture);
                mat.SetTexture("_BaseMap", teleTex);
                mat.SetTexture("_EmissionMap", teleTex);
                mat.SetColor("_BaseColor", new Color(0.10f, 0.06f, 0.18f, 1.0f));
                mat.SetFloat("_Smoothness", 0.92f);
                mat.SetFloat("_Metallic", 0.85f);
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", new Color(0.78f, 0.35f, 1.0f) * 3.2f);
                break;

            case E_CardEffect.Catapult:
                Texture2D cataTex = GetOrCreateProceduralTexture("CatapultMagma", CreateCatapultMagmaTexture);
                mat.SetTexture("_BaseMap", cataTex);
                mat.SetTexture("_EmissionMap", cataTex);
                mat.SetColor("_BaseColor", new Color(0.18f, 0.08f, 0.10f, 1.0f));
                mat.SetFloat("_Smoothness", 0.72f);
                mat.SetFloat("_Metallic", 0.40f);
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", new Color(1.0f, 0.32f, 0.10f) * 3.8f);
                break;

            case E_CardEffect.Float:
                Texture2D floatTex = GetOrCreateProceduralTexture("FloatWind", CreateFloatWindTexture);
                mat.SetTexture("_BaseMap", floatTex);
                mat.SetTexture("_EmissionMap", floatTex);
                mat.SetColor("_BaseColor", new Color(0.15f, 0.65f, 0.85f, 0.92f));
                mat.SetFloat("_Smoothness", 0.95f);
                mat.SetFloat("_Metallic", 0.20f);
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", new Color(0.15f, 0.92f, 1.0f) * 2.5f);
                break;

            case E_CardEffect.Magnet:
                mat.SetColor("_BaseColor", new Color(0.10f, 0.22f, 0.48f, 1.0f));
                mat.SetFloat("_Smoothness", 0.95f);
                mat.SetFloat("_Metallic", 0.95f);
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", new Color(0.20f, 0.60f, 1.0f) * 3.6f);
                break;

            case E_CardEffect.Bridge:
                mat.SetColor("_BaseColor", new Color(0.14f, 0.32f, 0.22f, 1.0f));
                mat.SetFloat("_Smoothness", 0.65f);
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", new Color(0.22f, 0.95f, 0.55f) * 2.2f);
                break;

            case E_CardEffect.SafetyNet:
                mat.SetColor("_BaseColor", new Color(0.35f, 0.28f, 0.08f, 0.95f));
                mat.SetFloat("_Smoothness", 0.90f);
                mat.SetFloat("_Metallic", 0.65f);
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", new Color(1.0f, 0.88f, 0.20f) * 3.0f);
                break;

            case E_CardEffect.Jump:
            case E_CardEffect.SuperBounce:
            default:
                mat.SetColor("_BaseColor", new Color(0.15f, 0.90f, 0.45f, 0.92f));
                mat.SetFloat("_Smoothness", 0.95f);
                mat.SetFloat("_Metallic", 0.05f);
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", new Color(0.18f, 0.95f, 0.42f) * 2.0f);
                break;
        }

        _traitMaterialCache[trait] = mat;
        return mat;
    }

    // =========================================================================
    // 4. 패시브 부여 시 시각 & 재질 & 지속 이펙트 통합 적용
    // =========================================================================
    public static void ApplyTraitVisuals(PuzzleInteractableObject target, E_CardEffect trait)
    {
        if (target == null) return;

        // 1. 블록 메인 렌더러 재질 교체
        var renderer = target.GetComponentInChildren<Renderer>();
        if (renderer != null)
        {
            if (trait == E_CardEffect.Jump || trait == E_CardEffect.SuperBounce)
            {
                if (target.slimeMaterial != null)
                {
                    renderer.sharedMaterial = target.slimeMaterial;
                }
                else
                {
#if UNITY_EDITOR
                    var slimeMat = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/Jong/MT_Slime.mat");
                    if (slimeMat != null)
                        renderer.sharedMaterial = slimeMat;
                    else
                        renderer.sharedMaterial = GetTraitMaterial(trait);
#else
                    renderer.sharedMaterial = GetTraitMaterial(trait);
#endif
                }
            }
            else
            {
                renderer.sharedMaterial = GetTraitMaterial(trait);
            }

            renderer.SetPropertyBlock(null);
        }

        // 2. 상시 지속 앰비언트 VFX 생성
        CreateOrUpdateAmbientVFX(target, trait);

        // 3. 카드 적용 순간의 화려한 버스트 파티클 & 통통 튀는 젤리 팝 애니메이션
        TriggerCardApplyImpact(target, trait);
    }

    public static void RemoveTraitVisuals(PuzzleInteractableObject target)
    {
        if (target == null) return;

        var ambientVfx = target.transform.Find("Trait_Ambient_VFX");
        if (ambientVfx != null)
        {
            Object.Destroy(ambientVfx.gameObject);
        }
    }

    // =========================================================================
    // 5. 패시브별 고퀄리티 앰비언트 이펙트 (Ambient Multi-Layered VFX)
    // =========================================================================
    private static void CreateOrUpdateAmbientVFX(PuzzleInteractableObject target, E_CardEffect trait)
    {
        RemoveTraitVisuals(target);

        GameObject vfxRoot = new GameObject("Trait_Ambient_VFX");
        vfxRoot.transform.SetParent(target.transform, false);

        Collider col = target.GetComponent<Collider>();
        float topY = col != null ? (col.bounds.extents.y / target.transform.localScale.y) + 0.05f : 0.55f;
        vfxRoot.transform.localPosition = new Vector3(0f, topY, 0f);

        switch (trait)
        {
            case E_CardEffect.Jump:
            case E_CardEffect.SuperBounce:
                SetupSlimeAmbientVFX(vfxRoot);
                break;

            case E_CardEffect.Conveyor:
                SetupConveyorAmbientVFX(vfxRoot);
                break;

            case E_CardEffect.Teleport:
                SetupTeleportAmbientVFX(vfxRoot);
                break;

            case E_CardEffect.Catapult:
                SetupCatapultAmbientVFX(vfxRoot);
                break;

            case E_CardEffect.Float:
                SetupFloatAmbientVFX(vfxRoot);
                break;

            case E_CardEffect.Magnet:
                SetupMagnetAmbientVFX(vfxRoot);
                break;

            case E_CardEffect.SafetyNet:
                SetupSafetyNetAmbientVFX(vfxRoot);
                break;
        }
    }

    // [Slime Ambient] 입체 투명 슬라임 거품 방울 + 유기적 바이오 포자 안개
    private static void SetupSlimeAmbientVFX(GameObject root)
    {
        // 1. 입체 거품 파티클 (Bubble Emitter)
        GameObject bubbleObj = new GameObject("Slime_Bubbles");
        bubbleObj.transform.SetParent(root.transform, false);
        ParticleSystem psBubble = bubbleObj.AddComponent<ParticleSystem>();

        var mainB = psBubble.main;
        mainB.loop = true;
        mainB.playOnAwake = true;
        mainB.simulationSpace = ParticleSystemSimulationSpace.World;
        mainB.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.6f);
        mainB.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.1f);
        mainB.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.42f);
        mainB.startColor = new Color(0.65f, 1.0f, 0.75f, 0.95f);
        mainB.gravityModifier = -0.15f; // 부드러운 부력

        var emitB = psBubble.emission;
        emitB.rateOverTime = 14f;

        var shapeB = psBubble.shape;
        shapeB.shapeType = ParticleSystemShapeType.Box;
        shapeB.scale = new Vector3(1.6f, 0.1f, 1.6f);

        var psrB = psBubble.GetComponent<ParticleSystemRenderer>();
        psrB.renderMode = ParticleSystemRenderMode.Billboard;
        psrB.sharedMaterial = GetBubbleMaterial();
        psrB.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        // 크기 곡선: 솟아오르며 팽창 후 "POP" 사라짐
        var sizeB = psBubble.sizeOverLifetime;
        sizeB.enabled = true;
        AnimationCurve curveB = new AnimationCurve(new Keyframe(0f, 0.3f), new Keyframe(0.85f, 1.1f), new Keyframe(1f, 0f));
        sizeB.size = new ParticleSystem.MinMaxCurve(1f, curveB);

        // 2. 표면 형광 포자 미스트 (Spores Emitter)
        GameObject sporeObj = new GameObject("Slime_Spores");
        sporeObj.transform.SetParent(root.transform, false);
        ParticleSystem psSpore = sporeObj.AddComponent<ParticleSystem>();

        var mainS = psSpore.main;
        mainS.loop = true;
        mainS.playOnAwake = true;
        mainS.simulationSpace = ParticleSystemSimulationSpace.Local;
        mainS.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.0f);
        mainS.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.35f);
        mainS.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.22f);
        mainS.startColor = new Color(0.35f, 1.0f, 0.25f, 0.75f);

        var emitS = psSpore.emission;
        emitS.rateOverTime = 10f;

        var shapeS = psSpore.shape;
        shapeS.shapeType = ParticleSystemShapeType.Circle;
        shapeS.radius = 1.2f;

        var psrS = psSpore.GetComponent<ParticleSystemRenderer>();
        psrS.renderMode = ParticleSystemRenderMode.Billboard;
        psrS.sharedMaterial = GetGlowOrbMaterial();
        psrS.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        psBubble.Play();
        psSpore.Play();
    }

    // [Conveyor Ambient] 전방을 향해 쏜살같이 발사되는 네온 제트 스트림 & 코너 스파크
    private static void SetupConveyorAmbientVFX(GameObject root)
    {
        // 1. 고속 제트 스트림 라인
        GameObject jetObj = new GameObject("Conveyor_Jet");
        jetObj.transform.SetParent(root.transform, false);
        ParticleSystem psJet = jetObj.AddComponent<ParticleSystem>();

        var mainJ = psJet.main;
        mainJ.loop = true;
        mainJ.playOnAwake = true;
        mainJ.simulationSpace = ParticleSystemSimulationSpace.Local;
        mainJ.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.45f);
        mainJ.startSpeed = new ParticleSystem.MinMaxCurve(4.5f, 7.5f);
        mainJ.startSize = new ParticleSystem.MinMaxCurve(0.15f, 0.32f);
        mainJ.startColor = new Color(1.0f, 0.78f, 0.12f, 0.95f);

        var emitJ = psJet.emission;
        emitJ.rateOverTime = 25f;

        var shapeJ = psJet.shape;
        shapeJ.shapeType = ParticleSystemShapeType.Box;
        shapeJ.scale = new Vector3(1.5f, 0.1f, 0.3f);
        jetObj.transform.localRotation = Quaternion.Euler(0f, 0f, 0f); // 전방 Z축 분출

        var psrJ = psJet.GetComponent<ParticleSystemRenderer>();
        psrJ.renderMode = ParticleSystemRenderMode.Billboard;
        psrJ.sharedMaterial = GetJetStreakMaterial();
        psrJ.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        // 2. 전기 스파크 엠버
        GameObject sparkObj = new GameObject("Conveyor_Sparks");
        sparkObj.transform.SetParent(root.transform, false);
        ParticleSystem psSpark = sparkObj.AddComponent<ParticleSystem>();

        var mainS = psSpark.main;
        mainS.loop = true;
        mainS.playOnAwake = true;
        mainS.startLifetime = new ParticleSystem.MinMaxCurve(0.15f, 0.35f);
        mainS.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 3.5f);
        mainS.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.18f);
        mainS.startColor = new Color(0.25f, 0.92f, 1.0f, 0.95f);

        var emitS = psSpark.emission;
        emitS.rateOverTime = 12f;

        var shapeS = psSpark.shape;
        shapeS.shapeType = ParticleSystemShapeType.Circle;
        shapeS.radius = 1.0f;

        var psrS = psSpark.GetComponent<ParticleSystemRenderer>();
        psrS.renderMode = ParticleSystemRenderMode.Billboard;
        psrS.sharedMaterial = GetGlowOrbMaterial();
        psrS.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        psJet.Play();
        psSpark.Play();
    }

    // [Teleport Ambient] 원통형 나선 궤도 공전 차원문 보텍스 + 부유 룬 기호
    private static void SetupTeleportAmbientVFX(GameObject root)
    {
        // 1. 공전하는 성운 스파클 보텍스
        GameObject vortexObj = new GameObject("Teleport_Vortex");
        vortexObj.transform.SetParent(root.transform, false);
        ParticleSystem psVortex = vortexObj.AddComponent<ParticleSystem>();

        var mainV = psVortex.main;
        mainV.loop = true;
        mainV.playOnAwake = true;
        mainV.simulationSpace = ParticleSystemSimulationSpace.Local;
        mainV.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 1.8f);
        mainV.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.45f);
        mainV.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.28f);
        mainV.startColor = new Color(0.82f, 0.38f, 1.0f, 0.9f);

        var emitV = psVortex.emission;
        emitV.rateOverTime = 20f;

        var shapeV = psVortex.shape;
        shapeV.shapeType = ParticleSystemShapeType.Circle;
        shapeV.radius = 1.25f;

        var velV = psVortex.velocityOverLifetime;
        velV.enabled = true;
        velV.orbitalZ = new ParticleSystem.MinMaxCurve(2.0f, 3.2f);
        velV.y = new ParticleSystem.MinMaxCurve(0.4f, 0.8f);

        var psrV = psVortex.GetComponent<ParticleSystemRenderer>();
        psrV.renderMode = ParticleSystemRenderMode.Billboard;
        psrV.sharedMaterial = GetGlowOrbMaterial();
        psrV.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        // 2. 부유 룬 글리프
        GameObject runeObj = new GameObject("Teleport_Runes");
        runeObj.transform.SetParent(root.transform, false);
        ParticleSystem psRune = runeObj.AddComponent<ParticleSystem>();

        var mainR = psRune.main;
        mainR.loop = true;
        mainR.playOnAwake = true;
        mainR.startLifetime = new ParticleSystem.MinMaxCurve(1.5f, 2.2f);
        mainR.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.5f);
        mainR.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.45f);
        mainR.startColor = new Color(0.25f, 0.95f, 1.0f, 0.85f);

        var emitR = psRune.emission;
        emitR.rateOverTime = 5f;

        var shapeR = psRune.shape;
        shapeR.shapeType = ParticleSystemShapeType.Circle;
        shapeR.radius = 0.85f;

        var psrR = psRune.GetComponent<ParticleSystemRenderer>();
        psrR.renderMode = ParticleSystemRenderMode.Billboard;
        psrR.sharedMaterial = GetRuneGlyphMaterial();
        psrR.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        psVortex.Play();
        psRune.Play();
    }

    // [Catapult Ambient] 타오르는 화산 마그마 불꽃 & 솟구치는 열기 엠버
    private static void SetupCatapultAmbientVFX(GameObject root)
    {
        GameObject emberObj = new GameObject("Catapult_Embers");
        emberObj.transform.SetParent(root.transform, false);
        ParticleSystem psEmber = emberObj.AddComponent<ParticleSystem>();

        var mainE = psEmber.main;
        mainE.loop = true;
        mainE.playOnAwake = true;
        mainE.simulationSpace = ParticleSystemSimulationSpace.Local;
        mainE.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.2f);
        mainE.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 2.5f);
        mainE.startSize = new ParticleSystem.MinMaxCurve(0.10f, 0.28f);
        mainE.startColor = new Color(1.0f, 0.42f, 0.10f, 0.95f);
        mainE.gravityModifier = -0.2f;

        var emitE = psEmber.emission;
        emitE.rateOverTime = 22f;

        var shapeE = psEmber.shape;
        shapeE.shapeType = ParticleSystemShapeType.Circle;
        shapeE.radius = 0.9f;

        var psrE = psEmber.GetComponent<ParticleSystemRenderer>();
        psrE.renderMode = ParticleSystemRenderMode.Billboard;
        psrE.sharedMaterial = GetGlowOrbMaterial();
        psrE.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        psEmber.Play();
    }

    // [Float Ambient] 나선형 상승 윈드 볼텍스
    private static void SetupFloatAmbientVFX(GameObject root)
    {
        GameObject windObj = new GameObject("Float_Wind");
        windObj.transform.SetParent(root.transform, false);
        ParticleSystem psWind = windObj.AddComponent<ParticleSystem>();

        var mainW = psWind.main;
        mainW.loop = true;
        mainW.playOnAwake = true;
        mainW.simulationSpace = ParticleSystemSimulationSpace.Local;
        mainW.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.5f);
        mainW.startSpeed = new ParticleSystem.MinMaxCurve(1.0f, 2.2f);
        mainW.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.40f);
        mainW.startColor = new Color(0.18f, 0.90f, 1.0f, 0.80f);

        var emitW = psWind.emission;
        emitW.rateOverTime = 16f;

        var shapeW = psWind.shape;
        shapeW.shapeType = ParticleSystemShapeType.Cone;
        shapeW.angle = 12f;
        shapeW.radius = 1.0f;

        var psrW = psWind.GetComponent<ParticleSystemRenderer>();
        psrW.renderMode = ParticleSystemRenderMode.Billboard;
        psrW.sharedMaterial = GetGlowOrbMaterial();
        psrW.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        psWind.Play();
    }

    // [Magnet Ambient] 번쩍이는 코발트 일렉트릭 아크
    private static void SetupMagnetAmbientVFX(GameObject root)
    {
        GameObject magObj = new GameObject("Magnet_Arcs");
        magObj.transform.SetParent(root.transform, false);
        ParticleSystem psMag = magObj.AddComponent<ParticleSystem>();

        var mainM = psMag.main;
        mainM.loop = true;
        mainM.playOnAwake = true;
        mainM.startLifetime = new ParticleSystem.MinMaxCurve(0.2f, 0.45f);
        mainM.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.8f);
        mainM.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.30f);
        mainM.startColor = new Color(0.35f, 0.70f, 1.0f, 0.95f);

        var emitM = psMag.emission;
        emitM.rateOverTime = 18f;

        var shapeM = psMag.shape;
        shapeM.shapeType = ParticleSystemShapeType.Circle;
        shapeM.radius = 1.4f;

        var psrM = psMag.GetComponent<ParticleSystemRenderer>();
        psrM.renderMode = ParticleSystemRenderMode.Billboard;
        psrM.sharedMaterial = GetGlowOrbMaterial();
        psrM.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        psMag.Play();
    }

    // [SafetyNet Ambient] 황금 수호 별빛 오라
    private static void SetupSafetyNetAmbientVFX(GameObject root)
    {
        GameObject shieldObj = new GameObject("Shield_Stardust");
        shieldObj.transform.SetParent(root.transform, false);
        ParticleSystem psShield = shieldObj.AddComponent<ParticleSystem>();

        var mainS = psShield.main;
        mainS.loop = true;
        mainS.playOnAwake = true;
        mainS.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.6f);
        mainS.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.7f);
        mainS.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.28f);
        mainS.startColor = new Color(1.0f, 0.88f, 0.25f, 0.90f);

        var emitS = psShield.emission;
        emitS.rateOverTime = 14f;

        var shapeS = psShield.shape;
        shapeS.shapeType = ParticleSystemShapeType.Circle;
        shapeS.radius = 1.6f;

        var psrS = psShield.GetComponent<ParticleSystemRenderer>();
        psrS.renderMode = ParticleSystemRenderMode.Billboard;
        psrS.sharedMaterial = GetGlowOrbMaterial();
        psrS.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        psShield.Play();
    }

    // =========================================================================
    // 6. 패시브 장착 순간의 임팩트 (Card Apply Impact)
    // =========================================================================
    private static void TriggerCardApplyImpact(PuzzleInteractableObject target, E_CardEffect trait)
    {
        if (target == null) return;

        Color traitColor = target.GetTraitColor(trait);
        Vector3 burstPos = target.transform.position + Vector3.up * 0.8f;
        SpawnBurstFX(burstPos, traitColor, 35);

        // 물리적 젤리 탄성 팝 코루틴 실행
        target.StartCoroutine(CoSlimeJellyWobble(target.transform, 0.35f, 18.0f, 6.0f));
    }

    // [Spring-Damper Jiggle] 질량과 체적(Volume)이 보존되는 감쇠 조화 진동자 물리 워블
    public static IEnumerator CoSlimeJellyWobble(Transform tr, float squashAmp, float frequency, float damping)
    {
        if (tr == null) yield break;
        Vector3 baseScale = tr.localScale;

        float elapsed = 0f;
        float duration = 0.8f;

        while (elapsed < duration)
        {
            if (tr == null) yield break;
            elapsed += Time.deltaTime;

            // Damped harmonic oscillation: exp(-gamma * t) * cos(omega * t)
            float envelope = Mathf.Exp(-damping * elapsed);
            float osc = Mathf.Cos(frequency * elapsed);
            float deform = -squashAmp * envelope * osc;

            // 체적 보존 푸아송 비율: Y축이 압축(-deform)되면 X/Z축은 절반씩 팽창(+deform * 0.5)
            float scaleY = baseScale.y * (1.0f + deform);
            float scaleXZ = baseScale.x * (1.0f - deform * 0.45f);

            tr.localScale = new Vector3(scaleXZ, Mathf.Max(baseScale.y * 0.25f, scaleY), scaleXZ);
            yield return null;
        }

        if (tr != null) tr.localScale = baseScale;
    }

    // =========================================================================
    // 7. 실시간 텍스처 애니메이션 (Conveyor UV 스크롤 등)
    // =========================================================================
    public static void UpdateTraitAnimation(PuzzleInteractableObject target, E_CardEffect trait)
    {
        if (target == null) return;

        if (trait == E_CardEffect.Conveyor)
        {
            var renderer = target.GetComponentInChildren<Renderer>();
            if (renderer != null && renderer.sharedMaterial != null)
            {
                float scroll = -Time.time * 2.8f;
                renderer.sharedMaterial.SetTextureOffset("_BaseMap", new Vector2(0f, scroll));
                renderer.sharedMaterial.SetTextureOffset("_EmissionMap", new Vector2(0f, scroll));
            }
        }
    }

    // =========================================================================
    // 8. 게임 플레이 상호작용 피드백 (Juice FX & Sound)
    // =========================================================================
    public static void TriggerInteractionFX(PuzzleInteractableObject target, HPlatformerPlayer player, E_CardEffect trait)
    {
        if (target == null || player == null) return;
        Vector3 contactPos = player.GetFootPosition();

        switch (trait)
        {
            case E_CardEffect.Jump:
            case E_CardEffect.SuperBounce:
                // 1. 슬라임 물리 푸딩 워블 발동
                float forceAmp = (trait == E_CardEffect.SuperBounce) ? 0.45f : 0.32f;
                target.StartCoroutine(CoSlimeJellyWobble(target.transform, forceAmp, 16.0f, 5.0f));

                // 2. 바닥 슬라임 스플래시 링 충격파 + 청키 젤리 파편 버스트
                SpawnRingShockwave(contactPos, new Color(0.25f, 1.0f, 0.45f), 2.8f);
                SpawnDropletSplatter(contactPos, new Color(0.35f, 1.0f, 0.50f), 28);

                // 3. 쫀득한 슬라임 사운드 재생
                PlaySoundEffect("etfx_explosion_slime.wav", contactPos);

                if (HQuarterViewCamera.I != null)
                {
                    HQuarterViewCamera.I.TriggerLandingDip(0.35f);
                }
                break;

            case E_CardEffect.Conveyor:
                // 고속 대시 제트 버스트
                SpawnBurstFX(contactPos + target.transform.forward * 0.5f, new Color(1.0f, 0.75f, 0.15f), 20);
                PlaySoundEffect("etfx_shoot_energy01.wav", contactPos);
                break;

            case E_CardEffect.Teleport:
                // 차원 임플로전 버스트 + 신비로운 워프 사운드
                SpawnBurstFX(target.transform.position + Vector3.up * 0.5f, new Color(0.80f, 0.35f, 1.0f), 25);
                PlaySoundEffect("etfx_explosion_mystic.wav", contactPos);

                if (HQuarterViewCamera.I != null)
                {
                    HQuarterViewCamera.I.TriggerLandingDip(0.35f);
                }
                break;

            case E_CardEffect.Catapult:
                // 쾅! 화산 폭발 충격파 링 + 마그마 파편 분출 + 용암 폭발 사운드
                SpawnRingShockwave(contactPos, new Color(1.0f, 0.35f, 0.10f), 3.5f);
                SpawnBurstFX(contactPos, new Color(1.0f, 0.55f, 0.15f), 30);
                PlaySoundEffect("etfx_explosion_lava.wav", contactPos);

                if (HQuarterViewCamera.I != null)
                {
                    HQuarterViewCamera.I.TriggerShake(0.30f, 0.22f);
                    HQuarterViewCamera.I.TriggerFovPunch(5.5f);
                }
                break;
        }
    }

    // 텔레포트 전용 워프 라이트 필러 (출발지 임플로전 + 도착지 빛의 기둥)
    public static void PlayTeleportWarpFX(Vector3 fromPos, Vector3 toPos)
    {
        SpawnBurstFX(fromPos + Vector3.up * 0.5f, new Color(0.85f, 0.40f, 1.0f), 25);
        SpawnBurstFX(toPos + Vector3.up * 0.5f, new Color(0.20f, 0.92f, 1.0f), 32);
        SpawnRingShockwave(toPos + Vector3.up * 0.05f, new Color(0.30f, 0.88f, 1.0f), 2.8f);
        PlaySoundEffect("etfx_explosion_mystic.wav", toPos);
    }

    // =========================================================================
    // 9. 원샷 파티클 유틸리티 (입체 물방울 버스트, 수평 충격파 링)
    // =========================================================================

    // 포물선 호를 그리며 사방으로 튀는 청키 젤리 물방울 스플래터
    private static void SpawnDropletSplatter(Vector3 pos, Color color, int count)
    {
        GameObject go = new GameObject("Slime_Splatter_VFX");
        go.transform.position = pos;

        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.loop = false;
        main.playOnAwake = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.85f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(3.0f, 6.5f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.38f);
        main.startColor = color;
        main.gravityModifier = 0.85f; // 중력에 의해 바닥으로 떨어짐

        var emit = ps.emission;
        emit.enabled = false;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 45f;
        shape.radius = 0.3f;

        var psr = ps.GetComponent<ParticleSystemRenderer>();
        psr.renderMode = ParticleSystemRenderMode.Billboard;
        psr.sharedMaterial = GetBubbleMaterial();
        psr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        ps.Emit(count);
        Object.Destroy(go, 0.95f);
    }

    private static void SpawnBurstFX(Vector3 pos, Color color, int count)
    {
        GameObject go = new GameObject("Burst_VFX");
        go.transform.position = pos;

        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.loop = false;
        main.playOnAwake = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.75f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(2.5f, 5.5f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.32f);
        main.startColor = color;
        main.gravityModifier = 0.35f;

        var emit = ps.emission;
        emit.enabled = false;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.25f;

        var psr = ps.GetComponent<ParticleSystemRenderer>();
        psr.renderMode = ParticleSystemRenderMode.Billboard;
        psr.sharedMaterial = GetGlowOrbMaterial();
        psr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        ps.Emit(count);
        Object.Destroy(go, 0.85f);
    }

    private static void SpawnRingShockwave(Vector3 pos, Color color, float maxRadius)
    {
        GameObject go = new GameObject("Shockwave_Ring_VFX");
        go.transform.position = pos;

        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.loop = false;
        main.playOnAwake = true;
        main.startLifetime = 0.38f;
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.5f, maxRadius);
        main.startColor = color;

        var emit = ps.emission;
        emit.enabled = false;

        var sizeOverLife = ps.sizeOverLifetime;
        sizeOverLife.enabled = true;
        AnimationCurve curve = new AnimationCurve(new Keyframe(0f, 0.2f), new Keyframe(1f, 1.0f));
        sizeOverLife.size = new ParticleSystem.MinMaxCurve(maxRadius, curve);

        var colOverLife = ps.colorOverLifetime;
        colOverLife.enabled = true;
        Gradient grad = new Gradient();
        grad.SetKeys(
            new GradientColorKey[] { new GradientColorKey(color, 0f), new GradientColorKey(color, 1f) },
            new GradientAlphaKey[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0f, 1f) }
        );
        colOverLife.color = new ParticleSystem.MinMaxGradient(grad);

        var psr = ps.GetComponent<ParticleSystemRenderer>();
        psr.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
        psr.sharedMaterial = GetShockwaveRingMaterial();
        psr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        ps.Emit(1);
        Object.Destroy(go, 0.45f);
    }

    // =========================================================================
    // 10. 사운드 이펙트 유틸리티 (3D 공간 음향 피드백)
    // =========================================================================
    private static void PlaySoundEffect(string soundFileName, Vector3 pos)
    {
        if (!_audioClipCache.TryGetValue(soundFileName, out var clip) || clip == null)
        {
#if UNITY_EDITOR
            clip = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>($"Assets/0_Common/1_LocalBundles/Sounds/{soundFileName}");
            if (clip != null)
                _audioClipCache[soundFileName] = clip;
#endif
        }

        if (clip != null)
        {
            AudioSource.PlayClipAtPoint(clip, pos, 0.85f);
        }
    }
}

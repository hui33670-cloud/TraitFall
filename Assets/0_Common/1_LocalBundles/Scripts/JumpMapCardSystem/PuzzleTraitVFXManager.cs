using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 패시브 카드 부여 시 블록의 고유 재질(Material/Texture), 상시 지속 이펙트(Ambient VFX),
/// 카드 적용 순간의 임팩트 연출(Burst & Squash Pop), 플레이어 상호작용 피드백을 총괄하는 매니저.
/// </summary>
public static class PuzzleTraitVFXManager
{
    private static readonly Dictionary<E_CardEffect, Material> _traitMaterialCache = new Dictionary<E_CardEffect, Material>();
    private static readonly Dictionary<string, Texture2D> _proceduralTextureCache = new Dictionary<string, Texture2D>();
    private static Material _sharedParticleUnlitMat;

    // =========================================================================
    // 1. 공용 파티클 언릿 머티리얼
    // =========================================================================
    public static Material GetParticleUnlitMaterial()
    {
        if (_sharedParticleUnlitMat != null) return _sharedParticleUnlitMat;

        Texture2D dotTex = new Texture2D(32, 32, TextureFormat.RGBA32, false);
        for (int y = 0; y < 32; y++)
        {
            for (int x = 0; x < 32; x++)
            {
                float dx = (x - 15.5f) / 15.5f;
                float dy = (y - 15.5f) / 15.5f;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(1.0f - dist);
                a = a * a * (3f - 2f * a); // smoothstep
                dotTex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }
        dotTex.Apply();

        var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null) shader = Shader.Find("Particles/Standard Unlit");
        if (shader == null) shader = Shader.Find("Mobile/Particles/Alpha Blended");
        if (shader == null) shader = Shader.Find("Sprites/Default");

        _sharedParticleUnlitMat = new Material(shader);
        if (_sharedParticleUnlitMat.HasProperty("_BaseMap")) _sharedParticleUnlitMat.SetTexture("_BaseMap", dotTex);
        if (_sharedParticleUnlitMat.HasProperty("_MainTex")) _sharedParticleUnlitMat.SetTexture("_MainTex", dotTex);
        _sharedParticleUnlitMat.SetColor("_BaseColor", Color.white);
        _sharedParticleUnlitMat.SetColor("_Color", Color.white);
        _sharedParticleUnlitMat.SetFloat("_Surface", 1f);
        _sharedParticleUnlitMat.SetFloat("_Blend", 0f);
        _sharedParticleUnlitMat.SetFloat("_ZWrite", 0f);
        _sharedParticleUnlitMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        _sharedParticleUnlitMat.renderQueue = 3000;
        return _sharedParticleUnlitMat;
    }

    // =========================================================================
    // 2. 패시브별 고유 텍스처 생성기 (절차적 고해상도 패턴)
    // =========================================================================
    private static Texture2D GetOrCreateProceduralTexture(string key, System.Func<Texture2D> generator)
    {
        if (_proceduralTextureCache.TryGetValue(key, out var tex) && tex != null)
            return tex;

        tex = generator();
        _proceduralTextureCache[key] = tex;
        return tex;
    }

    // [Teleport] 차원 왜곡 마법진 텍스처 (동심원 룬 + 십자 포탈 글리프)
    private static Texture2D CreateTeleportRuneTexture()
    {
        int size = 128;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Color baseCol = new Color(0.08f, 0.04f, 0.16f, 1.0f);
        Color runeViolet = new Color(0.70f, 0.35f, 0.98f, 1.0f);
        Color runeCyan = new Color(0.15f, 0.90f, 0.95f, 1.0f);

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float nx = (x - size * 0.5f) / (size * 0.5f);
                float ny = (y - size * 0.5f) / (size * 0.5f);
                float r = Mathf.Sqrt(nx * nx + ny * ny);

                // 바깥 링 (r: 0.85 ~ 0.92) & 안쪽 링 (r: 0.45 ~ 0.52)
                float ring1 = Mathf.Exp(-Mathf.Pow((r - 0.88f) * 16f, 2f));
                float ring2 = Mathf.Exp(-Mathf.Pow((r - 0.48f) * 18f, 2f));
                float centerCore = Mathf.Exp(-Mathf.Pow(r * 3.5f, 2f));

                // 십자/대각선 룬 빔
                float crossX = Mathf.Exp(-Mathf.Pow(nx * 18f, 2f)) * (1.0f - Mathf.Clamp01(r));
                float crossY = Mathf.Exp(-Mathf.Pow(ny * 18f, 2f)) * (1.0f - Mathf.Clamp01(r));

                float glow = Mathf.Clamp01(ring1 * 0.8f + ring2 * 0.9f + centerCore * 1.0f + (crossX + crossY) * 0.6f);
                Color c = Color.Lerp(baseCol, Color.Lerp(runeViolet, runeCyan, r), glow);
                tex.SetPixel(x, y, c);
            }
        }
        tex.wrapMode = TextureWrapMode.Repeat;
        tex.Apply();
        return tex;
    }

    // [Conveyor] 네온 고속 가속 화살표 텍스처 (>> >> >>)
    private static Texture2D CreateConveyorBoosterTexture()
    {
        int size = 128;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Color baseDark = new Color(0.11f, 0.13f, 0.16f, 1.0f);
        Color neonGold = new Color(1.0f, 0.72f, 0.05f, 1.0f);
        Color neonOrange = new Color(1.0f, 0.38f, 0.12f, 1.0f);

        for (int y = 0; y < size; y++)
        {
            float v = (float)y / size;
            for (int x = 0; x < size; x++)
            {
                float u = (float)x / size;
                // V자 형태의 쉐브론 화살표 계산
                float chevron = Mathf.Abs(u - 0.5f) * 1.8f;
                // Y축을 따라 3개의 반복 화살표
                float arrowPattern = Mathf.Repeat(v * 3f + chevron, 1.0f);
                float arrowLine = Mathf.Exp(-Mathf.Pow((arrowPattern - 0.45f) * 12f, 2f));

                // 외곽 사이드 가이드 라인
                float edgeGuide = (u < 0.08f || u > 0.92f) ? 0.75f : 0.0f;

                float intensity = Mathf.Clamp01(arrowLine + edgeGuide);
                Color arrowCol = Color.Lerp(neonOrange, neonGold, v);
                Color pixel = Color.Lerp(baseDark, arrowCol, intensity);
                tex.SetPixel(x, y, pixel);
            }
        }
        tex.wrapMode = TextureWrapMode.Repeat;
        tex.Apply();
        return tex;
    }

    // [Catapult] 용암 화산석 균열 텍스처
    private static Texture2D CreateCatapultMagmaTexture()
    {
        int size = 128;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Color rockDark = new Color(0.12f, 0.07f, 0.09f, 1.0f);
        Color magmaHot = new Color(1.0f, 0.28f, 0.18f, 1.0f);
        Color magmaYellow = new Color(1.0f, 0.82f, 0.20f, 1.0f);

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float nx = (x - size * 0.5f) / (size * 0.5f);
                float ny = (y - size * 0.5f) / (size * 0.5f);
                float r = Mathf.Sqrt(nx * nx + ny * ny);

                // 중심 발사대 서클
                float core = Mathf.Exp(-Mathf.Pow((r - 0.55f) * 10f, 2f));
                float centerBullseye = Mathf.Exp(-Mathf.Pow(r * 4.5f, 2f));

                // 절차적 용암 노이즈 크랙
                float noise = Mathf.Sin(x * 0.35f) * Mathf.Cos(y * 0.35f);
                float crack = Mathf.Clamp01(Mathf.Abs(noise) > 0.65f ? 0.85f : 0f);

                float emission = Mathf.Clamp01(core * 0.9f + centerBullseye * 1.0f + crack * 0.7f);
                Color col = Color.Lerp(rockDark, Color.Lerp(magmaHot, magmaYellow, centerBullseye), emission);
                tex.SetPixel(x, y, col);
            }
        }
        tex.wrapMode = TextureWrapMode.Repeat;
        tex.Apply();
        return tex;
    }

    // [Float] 하늘빛 윈드 크리스탈 소용돌이 텍스처
    private static Texture2D CreateFloatWindTexture()
    {
        int size = 128;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Color crystalBase = new Color(0.06f, 0.18f, 0.25f, 1.0f);
        Color windCyan = new Color(0.0f, 0.85f, 0.95f, 1.0f);
        Color windWhite = new Color(0.85f, 0.95f, 1.0f, 1.0f);

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float nx = (x - size * 0.5f) / (size * 0.5f);
                float ny = (y - size * 0.5f) / (size * 0.5f);
                float r = Mathf.Sqrt(nx * nx + ny * ny);
                float angle = Mathf.Atan2(ny, nx);

                // 3갈래 소용돌이 스파이럴 패턴
                float spiral = Mathf.Sin(angle * 3f + r * 6f);
                float spiralGlow = Mathf.Clamp01(Mathf.Exp(-Mathf.Pow((spiral - 0.7f) * 6f, 2f)) * (1f - r * 0.7f));
                float edgeRim = Mathf.Exp(-Mathf.Pow((r - 0.85f) * 8f, 2f));

                float glow = Mathf.Clamp01(spiralGlow + edgeRim * 0.75f);
                Color pixel = Color.Lerp(crystalBase, Color.Lerp(windCyan, windWhite, glow), glow);
                tex.SetPixel(x, y, pixel);
            }
        }
        tex.wrapMode = TextureWrapMode.Repeat;
        tex.Apply();
        return tex;
    }

    // =========================================================================
    // 3. 패시브별 고유 재질(Material) 캐시 및 생성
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
            case E_CardEffect.Jump:
            case E_CardEffect.SuperBounce:
                // 슬라임 머티리얼 (초록색 반투명 젤리 질감)
                mat.SetColor("_BaseColor", new Color(0.18f, 0.88f, 0.42f, 0.92f));
                mat.SetFloat("_Smoothness", 0.92f);
                mat.SetFloat("_Metallic", 0.05f);
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", new Color(0.12f, 0.75f, 0.32f) * 1.6f);
                break;

            case E_CardEffect.Teleport:
                // 차원 포탈 머티리얼 (신비로운 흑요석 & 보라빛 룬 발광)
                Texture2D teleTex = GetOrCreateProceduralTexture("TeleportRune", CreateTeleportRuneTexture);
                mat.SetTexture("_BaseMap", teleTex);
                mat.SetTexture("_EmissionMap", teleTex);
                mat.SetColor("_BaseColor", new Color(0.12f, 0.06f, 0.22f, 1.0f));
                mat.SetFloat("_Smoothness", 0.88f);
                mat.SetFloat("_Metallic", 0.82f);
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", new Color(0.72f, 0.35f, 0.98f) * 2.8f);
                break;

            case E_CardEffect.Conveyor:
                // 네온 가속 부스터 패드 (다크 스틸 & 주황 네온 쉐브론)
                Texture2D convTex = GetOrCreateProceduralTexture("ConveyorBooster", CreateConveyorBoosterTexture);
                mat.SetTexture("_BaseMap", convTex);
                mat.SetTexture("_EmissionMap", convTex);
                mat.SetColor("_BaseColor", new Color(0.15f, 0.18f, 0.22f, 1.0f));
                mat.SetFloat("_Smoothness", 0.75f);
                mat.SetFloat("_Metallic", 0.45f);
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", new Color(1.0f, 0.65f, 0.08f) * 3.0f);
                break;

            case E_CardEffect.Float:
                // 천상 윈드 크리스탈 (하늘빛 청록 에어 글래스)
                Texture2D floatTex = GetOrCreateProceduralTexture("FloatWind", CreateFloatWindTexture);
                mat.SetTexture("_BaseMap", floatTex);
                mat.SetTexture("_EmissionMap", floatTex);
                mat.SetColor("_BaseColor", new Color(0.15f, 0.65f, 0.85f, 0.9f));
                mat.SetFloat("_Smoothness", 0.95f);
                mat.SetFloat("_Metallic", 0.15f);
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", new Color(0.10f, 0.88f, 0.98f) * 2.0f);
                break;

            case E_CardEffect.Catapult:
                // 오우거 화산 발사대 (타오르는 마그마 균열 현무암)
                Texture2D cataTex = GetOrCreateProceduralTexture("CatapultMagma", CreateCatapultMagmaTexture);
                mat.SetTexture("_BaseMap", cataTex);
                mat.SetTexture("_EmissionMap", cataTex);
                mat.SetColor("_BaseColor", new Color(0.22f, 0.08f, 0.10f, 1.0f));
                mat.SetFloat("_Smoothness", 0.65f);
                mat.SetFloat("_Metallic", 0.35f);
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", new Color(1.0f, 0.28f, 0.15f) * 3.4f);
                break;

            case E_CardEffect.Bridge:
                // 고대 대지 룬스톤 (에메랄드 덩굴)
                mat.SetColor("_BaseColor", new Color(0.18f, 0.26f, 0.22f, 1.0f));
                mat.SetFloat("_Smoothness", 0.55f);
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", new Color(0.15f, 0.85f, 0.45f) * 1.8f);
                break;

            case E_CardEffect.Magnet:
                // 일렉트릭 코발트 메탈
                mat.SetColor("_BaseColor", new Color(0.10f, 0.18f, 0.38f, 1.0f));
                mat.SetFloat("_Smoothness", 0.92f);
                mat.SetFloat("_Metallic", 0.95f);
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", new Color(0.25f, 0.55f, 1.0f) * 3.2f);
                break;

            case E_CardEffect.SafetyNet:
                // 황금빛 수호 방벽
                mat.SetColor("_BaseColor", new Color(0.35f, 0.28f, 0.08f, 0.95f));
                mat.SetFloat("_Smoothness", 0.85f);
                mat.SetFloat("_Metallic", 0.60f);
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", new Color(1.0f, 0.85f, 0.20f) * 2.5f);
                break;

            case E_CardEffect.Scale:
            default:
                // 묵직한 화강암 바위
                mat.SetColor("_BaseColor", new Color(0.32f, 0.30f, 0.28f, 1.0f));
                mat.SetFloat("_Smoothness", 0.45f);
                mat.SetFloat("_Metallic", 0.10f);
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
            // Jump/SuperBounce의 경우 프로젝트의 MT_Slime.mat이 있으면 최우선 적용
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

            // MaterialPropertyBlock 플랫 컬러 초기화 (고유 텍스처와 PBR 광택이 선명하게 노출되도록 보장)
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

        // 앰비언트 이펙트 제거
        var ambientVfx = target.transform.Find("Trait_Ambient_VFX");
        if (ambientVfx != null)
        {
            Object.Destroy(ambientVfx.gameObject);
        }
    }

    // =========================================================================
    // 5. 패시브별 지속 앰비언트 이펙트 (Ambient VFX)
    // =========================================================================
    private static void CreateOrUpdateAmbientVFX(PuzzleInteractableObject target, E_CardEffect trait)
    {
        RemoveTraitVisuals(target);

        GameObject vfxRoot = new GameObject("Trait_Ambient_VFX");
        vfxRoot.transform.SetParent(target.transform, false);

        Collider col = target.GetComponent<Collider>();
        float topY = col != null ? (col.bounds.extents.y / target.transform.localScale.y) + 0.05f : 0.55f;
        vfxRoot.transform.localPosition = new Vector3(0f, topY, 0f);

        ParticleSystem ps = vfxRoot.AddComponent<ParticleSystem>();
        Material unlitMat = GetParticleUnlitMaterial();

        var main = ps.main;
        main.loop = true;
        main.playOnAwake = true;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.maxParticles = 60;

        var emission = ps.emission;
        emission.enabled = true;

        var shape = ps.shape;
        shape.enabled = true;

        var psr = ps.GetComponent<ParticleSystemRenderer>();
        psr.renderMode = ParticleSystemRenderMode.Billboard;
        psr.sharedMaterial = unlitMat;
        psr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        psr.receiveShadows = false;

        switch (trait)
        {
            case E_CardEffect.Teleport:
                // [차원문 소용돌이]: 보라/청록 룬 파티클이 플랫폼 위를 공전하며 위로 부유
                main.startLifetime = new ParticleSystem.MinMaxCurve(1.0f, 1.6f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.4f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.28f);
                main.startColor = new Color(0.75f, 0.4f, 1.0f, 0.85f);
                emission.rateOverTime = 16f;

                shape.shapeType = ParticleSystemShapeType.Circle;
                shape.radius = 1.2f;

                var velOverLife = ps.velocityOverLifetime;
                velOverLife.enabled = true;
                velOverLife.orbitalZ = new ParticleSystem.MinMaxCurve(1.5f, 2.5f);
                velOverLife.y = new ParticleSystem.MinMaxCurve(0.3f, 0.6f);
                break;

            case E_CardEffect.Conveyor:
                // [가속 윈드 스트림]: 플랫폼 상단에서 전방 방향으로 뿜어지는 네온 대시 라인
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.65f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(2.5f, 4.5f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.10f, 0.24f);
                main.startColor = new Color(1.0f, 0.70f, 0.15f, 0.9f);
                emission.rateOverTime = 22f;

                shape.shapeType = ParticleSystemShapeType.Box;
                shape.scale = new Vector3(1.8f, 0.1f, 0.4f);
                vfxRoot.transform.localRotation = Quaternion.Euler(0f, 0f, 0f); // 전방 Z축 분출
                break;

            case E_CardEffect.Float:
                // [상승 기류 볼텍스]: 하늘빛 바람 소용돌이가 위로 솟구침
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.4f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 1.6f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.15f, 0.35f);
                main.startColor = new Color(0.10f, 0.85f, 0.95f, 0.75f);
                emission.rateOverTime = 15f;

                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.angle = 15f;
                shape.radius = 1.0f;
                break;

            case E_CardEffect.Catapult:
                // [화산 마그마 스파크]: 붉은 불꽃과 열기 스파크가 톡톡 튐
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.8f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 2.2f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.22f);
                main.startColor = new Color(1.0f, 0.35f, 0.18f, 0.95f);
                emission.rateOverTime = 18f;

                shape.shapeType = ParticleSystemShapeType.Circle;
                shape.radius = 0.8f;
                break;

            case E_CardEffect.Jump:
            case E_CardEffect.SuperBounce:
                // [슬라임 젤리 버블]: 연두빛 슬라임 방울이 위로 톡톡 피어오름
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.1f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 0.9f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.32f);
                main.startColor = new Color(0.25f, 0.95f, 0.45f, 0.85f);
                emission.rateOverTime = 14f;

                shape.shapeType = ParticleSystemShapeType.Circle;
                shape.radius = 1.2f;
                break;

            case E_CardEffect.Magnet:
                // [일렉트릭 번개 아크]: 푸른 스파크
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.5f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 1.2f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.10f, 0.25f);
                main.startColor = new Color(0.35f, 0.65f, 1.0f, 0.95f);
                emission.rateOverTime = 15f;

                shape.shapeType = ParticleSystemShapeType.Circle;
                shape.radius = 1.5f;
                break;

            case E_CardEffect.SafetyNet:
                // [황금빛 별빛 쉴드]
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.5f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.6f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.10f, 0.25f);
                main.startColor = new Color(1.0f, 0.85f, 0.25f, 0.85f);
                emission.rateOverTime = 12f;

                shape.shapeType = ParticleSystemShapeType.Circle;
                shape.radius = 1.8f;
                break;
        }

        // 공통 컬러 & 크기 감쇠
        var colOverLife = ps.colorOverLifetime;
        colOverLife.enabled = true;
        Gradient grad = new Gradient();
        grad.SetKeys(
            new GradientColorKey[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new GradientAlphaKey[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.9f, 0.2f), new GradientAlphaKey(0.7f, 0.7f), new GradientAlphaKey(0f, 1f) }
        );
        colOverLife.color = new ParticleSystem.MinMaxGradient(grad);

        ps.Play();
    }

    // =========================================================================
    // 6. 패시브 장착 순간의 임팩트 연출 (Card Apply Pop & Burst)
    // =========================================================================
    private static void TriggerCardApplyImpact(PuzzleInteractableObject target, E_CardEffect trait)
    {
        if (target == null) return;

        // 1. 속성 색상 폭발 버스트 파티클
        Color traitColor = target.GetTraitColor(trait);
        Vector3 burstPos = target.transform.position + Vector3.up * 0.8f;
        SpawnBurstFX(burstPos, traitColor, 35);

        // 2. 쫀득한 젤리 스쿼시 & 스트레치 펀치 코루틴 실행
        target.StartCoroutine(CoJellyPopAnimation(target.transform));
    }

    private static IEnumerator CoJellyPopAnimation(Transform tr)
    {
        if (tr == null) yield break;
        Vector3 baseScale = tr.localScale;

        // 1단계: 쿵 눌림 (Squash: 높이 0.65배, 가로 1.18배)
        float t = 0f;
        while (t < 0.08f)
        {
            if (tr == null) yield break;
            t += Time.deltaTime;
            float p = t / 0.08f;
            tr.localScale = new Vector3(
                baseScale.x * Mathf.Lerp(1.0f, 1.18f, p),
                baseScale.y * Mathf.Lerp(1.0f, 0.65f, p),
                baseScale.z * Mathf.Lerp(1.0f, 1.18f, p)
            );
            yield return null;
        }

        // 2단계: 펑 튀어오름 (Stretch: 높이 1.25배, 가로 0.88배)
        t = 0f;
        while (t < 0.12f)
        {
            if (tr == null) yield break;
            t += Time.deltaTime;
            float p = t / 0.12f;
            tr.localScale = new Vector3(
                baseScale.x * Mathf.Lerp(1.18f, 0.88f, p),
                baseScale.y * Mathf.Lerp(0.65f, 1.25f, p),
                baseScale.z * Mathf.Lerp(1.18f, 0.88f, p)
            );
            yield return null;
        }

        // 3단계: 부드럽게 원복 (Settle)
        t = 0f;
        while (t < 0.15f)
        {
            if (tr == null) yield break;
            t += Time.deltaTime;
            float p = t / 0.15f;
            tr.localScale = Vector3.Lerp(
                new Vector3(baseScale.x * 0.88f, baseScale.y * 1.25f, baseScale.z * 0.88f),
                baseScale,
                Mathf.SmoothStep(0f, 1f, p)
            );
            yield return null;
        }

        if (tr != null) tr.localScale = baseScale;
    }

    // =========================================================================
    // 7. 실시간 애니메이션 (Conveyor UV 스크롤 등)
    // =========================================================================
    public static void UpdateTraitAnimation(PuzzleInteractableObject target, E_CardEffect trait)
    {
        if (target == null) return;

        if (trait == E_CardEffect.Conveyor)
        {
            var renderer = target.GetComponentInChildren<Renderer>();
            if (renderer != null && renderer.sharedMaterial != null)
            {
                // Y축 오프셋을 매 프레임 스크롤하여 네온 화살표가 전방으로 질주하게 연출!
                float scroll = -Time.time * 2.2f;
                renderer.sharedMaterial.SetTextureOffset("_BaseMap", new Vector2(0f, scroll));
                renderer.sharedMaterial.SetTextureOffset("_EmissionMap", new Vector2(0f, scroll));
            }
        }
    }

    // =========================================================================
    // 8. 게임 플레이 상호작용 피드백 (Juice FX)
    // =========================================================================
    public static void TriggerInteractionFX(PuzzleInteractableObject target, HPlatformerPlayer player, E_CardEffect trait)
    {
        if (target == null || player == null) return;
        Vector3 contactPos = player.GetFootPosition();

        switch (trait)
        {
            case E_CardEffect.Jump:
            case E_CardEffect.SuperBounce:
                // 슬라임 젤리 스플래시 링 분출
                SpawnRingShockwave(contactPos, new Color(0.2f, 0.95f, 0.4f), 2.2f);
                SpawnBurstFX(contactPos, new Color(0.3f, 1.0f, 0.5f), 18);
                break;

            case E_CardEffect.Teleport:
                // 차원 포탈 붕괴 & 도착지 빛의 기둥 연출
                SpawnBurstFX(target.transform.position + Vector3.up * 0.5f, new Color(0.75f, 0.35f, 1.0f), 25);
                if (HQuarterViewCamera.I != null)
                {
                    HQuarterViewCamera.I.TriggerLandingDip(0.35f);
                }
                break;

            case E_CardEffect.Catapult:
                // 쾅! 화산 발사 폭발 & 충격파
                SpawnRingShockwave(contactPos, new Color(1.0f, 0.3f, 0.15f), 3.0f);
                SpawnBurstFX(contactPos, new Color(1.0f, 0.5f, 0.2f), 24);
                if (HQuarterViewCamera.I != null)
                {
                    HQuarterViewCamera.I.TriggerLandingDip(0.45f);
                }
                break;
        }
    }

    // 텔레포트 전용 워프 라이트 필러 (출발지 붕괴 + 도착지 기둥 솟구침)
    public static void PlayTeleportWarpFX(Vector3 fromPos, Vector3 toPos)
    {
        // 1. 출발지 임플로전
        SpawnBurstFX(fromPos + Vector3.up * 0.5f, new Color(0.8f, 0.4f, 1.0f), 25);

        // 2. 도착지 빛의 기둥 및 스타더스트 버스트
        SpawnBurstFX(toPos + Vector3.up * 0.5f, new Color(0.2f, 0.9f, 1.0f), 30);
        SpawnRingShockwave(toPos + Vector3.up * 0.05f, new Color(0.3f, 0.85f, 1.0f), 2.5f);
    }

    // =========================================================================
    // 9. 원샷 파티클 유틸리티 (스폰 후 자동 소멸)
    // =========================================================================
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
        main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.30f);
        main.startColor = color;
        main.gravityModifier = 0.35f;

        var emission = ps.emission;
        emission.enabled = false;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.25f;

        var psr = ps.GetComponent<ParticleSystemRenderer>();
        psr.renderMode = ParticleSystemRenderMode.Billboard;
        psr.sharedMaterial = GetParticleUnlitMaterial();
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
        main.startLifetime = 0.35f;
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.5f, maxRadius);
        main.startColor = color;

        var emission = ps.emission;
        emission.enabled = false;

        var sizeOverLife = ps.sizeOverLifetime;
        sizeOverLife.enabled = true;
        AnimationCurve curve = new AnimationCurve(new Keyframe(0f, 0.2f), new Keyframe(1f, 1.0f));
        sizeOverLife.size = new ParticleSystem.MinMaxCurve(maxRadius, curve);

        var colOverLife = ps.colorOverLifetime;
        colOverLife.enabled = true;
        Gradient grad = new Gradient();
        grad.SetKeys(
            new GradientColorKey[] { new GradientColorKey(color, 0f), new GradientColorKey(color, 1f) },
            new GradientAlphaKey[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) }
        );
        colOverLife.color = new ParticleSystem.MinMaxGradient(grad);

        var psr = ps.GetComponent<ParticleSystemRenderer>();
        psr.renderMode = ParticleSystemRenderMode.HorizontalBillboard; // 수평 링
        psr.sharedMaterial = GetParticleUnlitMaterial();
        psr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        ps.Emit(1);
        Object.Destroy(go, 0.45f);
    }
}

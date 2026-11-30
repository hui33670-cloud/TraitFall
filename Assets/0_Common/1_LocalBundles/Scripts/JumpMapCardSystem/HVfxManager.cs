using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 텍스트 알림 대신 고품질 3D 메쉬 이펙트(충격파 링, 나선형 보텍스, 빛기둥)와
/// 절차적 텍스처 기반 파티클(4각 스타버스트, 소프트 글로우, 스피드 스트릭)로
/// 즉각적인 시각 피드백을 제공하는 전용 VFX 매니저입니다.
/// </summary>
public class HVfxManager : MonoBehaviour
{
    private static HVfxManager _instance;
    public static HVfxManager I
    {
        get
        {
            if (_instance == null)
            {
                var go = new GameObject("[HVfxManager]");
                DontDestroyOnLoad(go);
                _instance = go.AddComponent<HVfxManager>();
            }
            return _instance;
        }
    }

    private static Texture2D _starTexture;
    private static Texture2D _glowTexture;
    private static Texture2D _ringTexture;
    private static Texture2D _streakTexture;

    private static Material _starAdditiveMat;
    private static Material _glowAdditiveMat;
    private static Material _ringAdditiveMat;
    private static Material _streakAdditiveMat;
    private static Material _meshAdditiveMat;

    private static Mesh _shockwaveRingMesh;
    private static Mesh _spiralVortexMesh;
    private static Mesh _lightPillarMesh;

    private static MaterialPropertyBlock _meshPropBlock;
    private static readonly int BaseColorPropId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorPropId = Shader.PropertyToID("_Color");
    private static readonly ParticleSystem.Burst[] _burstBuffer = new ParticleSystem.Burst[1];
    private static AnimationCurve _cachedCometWidthCurve;
    private static AnimationCurve _cachedBurstSizeCurve;
    private static Gradient _cachedBurstAlphaGradient;
    private static AnimationCurve _cachedSparkSizeCurve;
    private static WaitForSeconds _cachedCometWait085;

    private const int BurstPoolSize = 6;
    private const int SparkPoolSize = 4;
    private ParticleSystem[] _burstPool;
    private int _burstPoolIndex;
    private ParticleSystem[] _sparkPool;
    private int _sparkPoolIndex;

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }
        _instance = this;
        DontDestroyOnLoad(gameObject);
        EnsureResources();
    }

    public static void EnsureResources()
    {
        if (_starTexture == null) _starTexture = CreateStarburstTexture(64);
        if (_glowTexture == null) _glowTexture = CreateSoftGlowTexture(64);
        if (_ringTexture == null) _ringTexture = CreateRingTexture(128);
        if (_streakTexture == null) _streakTexture = CreateStreakTexture(64);

        if (_starAdditiveMat == null) _starAdditiveMat = CreateAdditiveParticleMaterial(_starTexture);
        if (_glowAdditiveMat == null) _glowAdditiveMat = CreateAdditiveParticleMaterial(_glowTexture);
        if (_ringAdditiveMat == null) _ringAdditiveMat = CreateAdditiveParticleMaterial(_ringTexture);
        if (_streakAdditiveMat == null) _streakAdditiveMat = CreateAdditiveParticleMaterial(_streakTexture);
        if (_meshAdditiveMat == null) _meshAdditiveMat = CreateAdditiveParticleMaterial(_glowTexture);

        if (_shockwaveRingMesh == null) _shockwaveRingMesh = BuildHollowRingMesh(32, 0.62f, 1.0f);
        if (_spiralVortexMesh == null) _spiralVortexMesh = BuildSpiralVortexMesh(36, 1.8f, 0.95f, 1.35f);
        if (_lightPillarMesh == null) _lightPillarMesh = BuildOpenCylinderMesh(24, 1.0f, 0.65f, 3.2f);

        if (_cachedCometWidthCurve == null)
        {
            _cachedCometWidthCurve = new AnimationCurve(
                new Keyframe(0f, 0.55f),
                new Keyframe(0.4f, 0.28f),
                new Keyframe(1f, 0.0f));
        }
        if (_cachedBurstSizeCurve == null)
        {
            _cachedBurstSizeCurve = new AnimationCurve(
                new Keyframe(0f, 0.35f),
                new Keyframe(0.18f, 1.15f),
                new Keyframe(1f, 0.0f));
        }
        if (_cachedBurstAlphaGradient == null)
        {
            _cachedBurstAlphaGradient = new Gradient();
            _cachedBurstAlphaGradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.85f, 0.45f), new GradientAlphaKey(0f, 1f) }
            );
        }
        if (_cachedSparkSizeCurve == null)
        {
            _cachedSparkSizeCurve = AnimationCurve.EaseInOut(0f, 1f, 1f, 0f);
        }
    }

    private void OnDestroy()
    {
        if (_instance == this)
        {
            StopAllCoroutines();
            DestroyPool(ref _burstPool);
            DestroyPool(ref _sparkPool);
            _instance = null;
            DestroyStaticResource(ref _starTexture);
            DestroyStaticResource(ref _glowTexture);
            DestroyStaticResource(ref _ringTexture);
            DestroyStaticResource(ref _streakTexture);
            DestroyStaticResource(ref _starAdditiveMat);
            DestroyStaticResource(ref _glowAdditiveMat);
            DestroyStaticResource(ref _ringAdditiveMat);
            DestroyStaticResource(ref _streakAdditiveMat);
            DestroyStaticResource(ref _meshAdditiveMat);
            DestroyStaticResource(ref _shockwaveRingMesh);
            DestroyStaticResource(ref _spiralVortexMesh);
            DestroyStaticResource(ref _lightPillarMesh);
        }
    }

    private static void DestroyStaticResource<T>(ref T resource) where T : UnityEngine.Object
    {
        if (resource == null) return;
        Destroy(resource);
        resource = null;
    }

    public static Material GetStarMaterial() { EnsureResources(); return _starAdditiveMat; }
    public static Material GetGlowMaterial() { EnsureResources(); return _glowAdditiveMat; }
    public static Material GetStreakMaterial() { EnsureResources(); return _streakAdditiveMat; }

    // =========================================================================
    // 1. 절차적 고해상도 이펙트 텍스처 & 머티리얼 생성 (사각형 기본 입자 원천 배제)
    // =========================================================================

    private static Texture2D CreateStarburstTexture(int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        float center = (size - 1) * 0.5f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float nx = Mathf.Abs((x - center) / center);
                float ny = Mathf.Abs((y - center) / center);
                float dist = Mathf.Sqrt(nx * nx + ny * ny);

                float core = Mathf.Clamp01(1f - dist * 1.35f);
                core = core * core * core;

                // 십자 광채 (4-point star flare)
                float spikeX = Mathf.Exp(-ny * 9.0f) * Mathf.Clamp01(1f - nx);
                float spikeY = Mathf.Exp(-nx * 9.0f) * Mathf.Clamp01(1f - ny);
                // 대각 보조 광채
                float diag1 = Mathf.Abs(nx - ny);
                float spikeD = Mathf.Exp(-diag1 * 12.0f) * Mathf.Clamp01(1f - dist * 1.15f) * 0.45f;

                float alpha = Mathf.Clamp01(core + (spikeX + spikeY) * 0.85f + spikeD);
                alpha *= Mathf.Clamp01((1f - dist) * 2.2f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }
        tex.Apply();
        return tex;
    }

    private static Texture2D CreateSoftGlowTexture(int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        float center = (size - 1) * 0.5f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float nx = (x - center) / center;
                float ny = (y - center) / center;
                float d = Mathf.Clamp01(Mathf.Sqrt(nx * nx + ny * ny));
                float a = Mathf.Pow(1f - d, 2.4f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }
        tex.Apply();
        return tex;
    }

    private static Texture2D CreateRingTexture(int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        float center = (size - 1) * 0.5f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float nx = (x - center) / center;
                float ny = (y - center) / center;
                float d = Mathf.Sqrt(nx * nx + ny * ny);

                // 0.72 ~ 0.94 구간에서 날카롭게 빛나는 충격파 링
                float ring = Mathf.Exp(-Mathf.Pow((d - 0.80f) / 0.10f, 2f));
                float innerGlow = d < 0.80f ? Mathf.Pow(d / 0.80f, 3.0f) * 0.25f : 0f;
                float mask = d <= 1.0f ? Mathf.Clamp01((1f - d) * 6f) : 0f;
                float a = Mathf.Clamp01((ring + innerGlow) * mask);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }
        tex.Apply();
        return tex;
    }

    private static Texture2D CreateStreakTexture(int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        float center = (size - 1) * 0.5f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float nx = (x - center) / center;
                float ny = (y - center) / center;
                float widthFade = Mathf.Exp(-ny * ny * 14.0f);
                float lengthFade = Mathf.Clamp01(1f - nx * nx);
                float a = widthFade * lengthFade * lengthFade;
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }
        tex.Apply();
        return tex;
    }

    private static Material CreateAdditiveParticleMaterial(Texture2D tex)
    {
        var resMat = Resources.Load<Material>("Materials/M_TrapFireAdditive");
        if (resMat != null)
        {
            var fallback = new Material(resMat);
            if (tex != null)
            {
                fallback.SetTexture("_BaseMap", tex);
                fallback.SetTexture("_MainTex", tex);
            }
            return fallback;
        }

        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
            ?? Shader.Find("Universal Render Pipeline/Unlit")
            ?? Shader.Find("Sprites/Default");

        var mat = new Material(shader != null ? shader : Shader.Find("UI/Default"));
        if (tex != null)
        {
            mat.SetTexture("_BaseMap", tex);
            mat.SetTexture("_MainTex", tex);
        }
        mat.SetColor("_BaseColor", Color.white);
        mat.SetColor("_Color", Color.white);
        mat.SetFloat("_Surface", 1f); // Transparent
        mat.SetFloat("_Blend", 2f);   // Additive in URP Particles
        mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        mat.SetFloat("_DstBlend", (float)BlendMode.One); // Additive glow
        mat.SetFloat("_ZWrite", 0f);
        mat.SetFloat("_Cull", (float)CullMode.Off);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.renderQueue = (int)RenderQueue.Transparent + 10;
        return mat;
    }

    // =========================================================================
    // 2. 커스텀 3D 이펙트 메쉬 빌더 (중공 충격파 링, 나선 보텍스, 마력 기둥)
    // =========================================================================

    private static Mesh BuildHollowRingMesh(int segments, float innerRatio, float outerRadius)
    {
        var mesh = new Mesh { name = "VfxHollowRingMesh" };
        int vCount = (segments + 1) * 2;
        var verts = new Vector3[vCount];
        var uvs = new Vector2[vCount];
        var colors = new Color[vCount];
        var tris = new int[segments * 12]; // 양면 렌더링

        for (int i = 0; i <= segments; i++)
        {
            float t = i / (float)segments;
            float ang = t * Mathf.PI * 2f;
            float c = Mathf.Cos(ang);
            float s = Mathf.Sin(ang);

            verts[i * 2] = new Vector3(c * outerRadius * innerRatio, 0f, s * outerRadius * innerRatio);
            verts[i * 2 + 1] = new Vector3(c * outerRadius, 0f, s * outerRadius);

            uvs[i * 2] = new Vector2(0.5f, 0.1f);
            uvs[i * 2 + 1] = new Vector2(0.5f, 0.9f);

            colors[i * 2] = new Color(1f, 1f, 1f, 0.0f);
            colors[i * 2 + 1] = new Color(1f, 1f, 1f, 1.0f);
        }

        int ti = 0;
        for (int i = 0; i < segments; i++)
        {
            int i0 = i * 2;
            int i1 = i * 2 + 1;
            int i2 = (i + 1) * 2;
            int i3 = (i + 1) * 2 + 1;

            tris[ti++] = i0; tris[ti++] = i1; tris[ti++] = i3;
            tris[ti++] = i0; tris[ti++] = i3; tris[ti++] = i2;

            tris[ti++] = i0; tris[ti++] = i3; tris[ti++] = i1;
            tris[ti++] = i0; tris[ti++] = i2; tris[ti++] = i3;
        }

        mesh.vertices = verts;
        mesh.uv = uvs;
        mesh.colors = colors;
        mesh.triangles = tris;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    private static Mesh BuildSpiralVortexMesh(int segments, float turns, float bottomRadius, float topRadius)
    {
        var mesh = new Mesh { name = "VfxSpiralVortexMesh" };
        int vCount = (segments + 1) * 2;
        var verts = new Vector3[vCount];
        var uvs = new Vector2[vCount];
        var colors = new Color[vCount];
        var tris = new int[segments * 12];

        float height = 1.6f;
        float ribbonHalfWidth = 0.18f;

        for (int i = 0; i <= segments; i++)
        {
            float t = i / (float)segments;
            float ang = t * Mathf.PI * 2f * turns;
            float r = Mathf.Lerp(bottomRadius, topRadius, t);
            float y = t * height;

            float c = Mathf.Cos(ang);
            float s = Mathf.Sin(ang);

            verts[i * 2] = new Vector3(c * r, Mathf.Max(0f, y - ribbonHalfWidth), s * r);
            verts[i * 2 + 1] = new Vector3(c * r, y + ribbonHalfWidth, s * r);

            uvs[i * 2] = new Vector2(t, 0.2f);
            uvs[i * 2 + 1] = new Vector2(t, 0.8f);

            float fade = Mathf.Sin(t * Mathf.PI);
            colors[i * 2] = new Color(1f, 1f, 1f, fade * 0.35f);
            colors[i * 2 + 1] = new Color(1f, 1f, 1f, fade);
        }

        int ti = 0;
        for (int i = 0; i < segments; i++)
        {
            int i0 = i * 2;
            int i1 = i * 2 + 1;
            int i2 = (i + 1) * 2;
            int i3 = (i + 1) * 2 + 1;

            tris[ti++] = i0; tris[ti++] = i1; tris[ti++] = i3;
            tris[ti++] = i0; tris[ti++] = i3; tris[ti++] = i2;

            tris[ti++] = i0; tris[ti++] = i3; tris[ti++] = i1;
            tris[ti++] = i0; tris[ti++] = i2; tris[ti++] = i3;
        }

        mesh.vertices = verts;
        mesh.uv = uvs;
        mesh.colors = colors;
        mesh.triangles = tris;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    private static Mesh BuildOpenCylinderMesh(int segments, float bottomRadius, float topRadius, float height)
    {
        var mesh = new Mesh { name = "VfxLightPillarMesh" };
        int vCount = (segments + 1) * 2;
        var verts = new Vector3[vCount];
        var uvs = new Vector2[vCount];
        var colors = new Color[vCount];
        var tris = new int[segments * 12];

        for (int i = 0; i <= segments; i++)
        {
            float t = i / (float)segments;
            float ang = t * Mathf.PI * 2f;
            float c = Mathf.Cos(ang);
            float s = Mathf.Sin(ang);

            verts[i * 2] = new Vector3(c * bottomRadius, 0f, s * bottomRadius);
            verts[i * 2 + 1] = new Vector3(c * topRadius, height, s * topRadius);

            uvs[i * 2] = new Vector2(0.5f, 0.5f);
            uvs[i * 2 + 1] = new Vector2(0.5f, 0.5f);

            colors[i * 2] = new Color(1f, 1f, 1f, 0.95f);
            colors[i * 2 + 1] = new Color(1f, 1f, 1f, 0.0f);
        }

        int ti = 0;
        for (int i = 0; i < segments; i++)
        {
            int i0 = i * 2;
            int i1 = i * 2 + 1;
            int i2 = (i + 1) * 2;
            int i3 = (i + 1) * 2 + 1;

            tris[ti++] = i0; tris[ti++] = i1; tris[ti++] = i3;
            tris[ti++] = i0; tris[ti++] = i3; tris[ti++] = i2;

            tris[ti++] = i0; tris[ti++] = i3; tris[ti++] = i1;
            tris[ti++] = i0; tris[ti++] = i2; tris[ti++] = i3;
        }

        mesh.vertices = verts;
        mesh.uv = uvs;
        mesh.colors = colors;
        mesh.triangles = tris;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    // =========================================================================
    // 3. 액션별 고밀도 3D 이펙트 프리셋
    // =========================================================================

    public static Color GetTraitVfxColor(E_CardEffect effect)
    {
        return effect switch
        {
            E_CardEffect.Jump => new Color(0.20f, 1.0f, 0.48f, 1f),
            E_CardEffect.SuperBounce => new Color(1.0f, 0.28f, 0.68f, 1f),
            E_CardEffect.Conveyor => new Color(0.18f, 0.88f, 1.0f, 1f),
            E_CardEffect.Teleport => new Color(0.75f, 0.32f, 1.0f, 1f),
            E_CardEffect.Catapult => new Color(1.0f, 0.55f, 0.12f, 1f),
            E_CardEffect.Float => new Color(0.35f, 0.92f, 1.0f, 1f),
            E_CardEffect.Scale => new Color(1.0f, 0.82f, 0.20f, 1f),
            E_CardEffect.Bridge => new Color(0.95f, 0.72f, 0.25f, 1f),
            E_CardEffect.VineZip => new Color(0.38f, 0.82f, 0.46f, 1f),
            E_CardEffect.SporeFloat => new Color(0.56f, 0.86f, 0.88f, 1f),
            E_CardEffect.PurifyWind => new Color(0.70f, 0.94f, 0.78f, 1f),
            E_CardEffect.VineLadder => new Color(0.48f, 0.72f, 0.34f, 1f),
            E_CardEffect.AmberShield => new Color(0.92f, 0.74f, 0.34f, 1f),
            _ => new Color(1.0f, 0.85f, 0.28f, 1f)
        };
    }

    /// <summary>
    /// 발판에 카드를 드롭하여 특성을 부여했을 때 터지는 3D 마법진 충격파 + 빛기둥 + 스타버스트 파티클
    /// </summary>
    public static void PlayCardInstallVfx(Vector3 topCenter, E_CardEffect effect)
    {
        EnsureResources();
        Color primary = GetTraitVfxColor(effect);
        Color secondary = Color.Lerp(primary, Color.white, 0.55f);

        // 1. 이중 3D 충격파 링 (빠른 외곽 링 + 회전하는 내측 링)
        I.StartCoroutine(I.AnimateMeshEffect(_shockwaveRingMesh, _meshAdditiveMat,
            topCenter + Vector3.up * 0.05f, Quaternion.identity,
            new Vector3(0.5f, 1f, 0.5f), new Vector3(4.2f, 1f, 4.2f),
            primary, 0.36f, spinSpeedY: 180f));

        I.StartCoroutine(I.AnimateMeshEffect(_shockwaveRingMesh, _meshAdditiveMat,
            topCenter + Vector3.up * 0.10f, Quaternion.identity,
            new Vector3(0.3f, 1f, 0.3f), new Vector3(2.8f, 1f, 2.8f),
            secondary, 0.48f, spinSpeedY: -240f));

        // 2. 수직 상승 마력 기둥 (Light Pillar)
        I.StartCoroutine(I.AnimateMeshEffect(_lightPillarMesh, _meshAdditiveMat,
            topCenter, Quaternion.identity,
            new Vector3(1.8f, 0.2f, 1.8f), new Vector3(0.6f, 1.6f, 0.6f),
            primary * 0.85f, 0.38f, spinSpeedY: 320f));

        // 3. 스타버스트 스파클 & 상승 마력 입자 폭발
        SpawnParticleBurst(topCenter + Vector3.up * 0.15f, primary, secondary, count: 36, speedMin: 2.5f, speedMax: 7.5f, sizeMin: 0.22f, sizeMax: 0.52f, gravity: 0.35f, useStar: true);
    }

    /// <summary>
    /// 바운스 / 슈퍼바운스 도약 시 발밑 소닉 링 + 나선형 상승 기류(Spiral Vortex) + 스타 스파클 분수
    /// </summary>
    public static void PlayBounceVfx(Vector3 footPos, bool isSuper, bool isPerfect = false)
    {
        EnsureResources();
        Color primary = isSuper
            ? new Color(1.0f, 0.25f, 0.68f, 1f)
            : (isPerfect ? new Color(1.0f, 0.85f, 0.18f, 1f) : new Color(0.22f, 1.0f, 0.52f, 1f));
        Color secondary = isSuper
            ? new Color(1.0f, 0.88f, 0.32f, 1f)
            : new Color(0.65f, 1.0f, 0.88f, 1f);

        float scaleMult = isSuper ? 1.45f : (isPerfect ? 1.25f : 1.0f);

        // 1. 발밑 소닉 웨이브 링
        I.StartCoroutine(I.AnimateMeshEffect(_shockwaveRingMesh, _meshAdditiveMat,
            footPos + Vector3.up * 0.06f, Quaternion.identity,
            new Vector3(0.4f, 1f, 0.4f), new Vector3(3.4f * scaleMult, 1f, 3.4f * scaleMult),
            primary, 0.34f, spinSpeedY: 260f));

        // 2. 캐릭터 주변을 감싸며 치솟는 3D 나선형 바람 보텍스
        I.StartCoroutine(I.AnimateMeshEffect(_spiralVortexMesh, _meshAdditiveMat,
            footPos, Quaternion.identity,
            new Vector3(0.7f * scaleMult, 0.4f, 0.7f * scaleMult),
            new Vector3(1.5f * scaleMult, 1.8f * scaleMult, 1.5f * scaleMult),
            secondary, 0.42f, spinSpeedY: 720f));

        // 3. 상향 스타버스트 분수
        SpawnDirectionalSparkBurst(footPos + Vector3.up * 0.1f, Vector3.up, 42f, primary, secondary,
            count: isSuper ? 38 : 24, speedMin: 4.0f, speedMax: isSuper ? 11.5f : 8.0f,
            sizeMin: 0.22f, sizeMax: 0.48f * scaleMult);
    }

    /// <summary>
    /// 오우거 투석기(Catapult) 발사 시 발사 궤적 수직 방향의 소닉붐 고리 + 화염 스파크 폭발
    /// </summary>
    public static void PlayCatapultLaunchVfx(Vector3 originPos, Vector3 launchDir, HPlatformerPlayer player)
    {
        EnsureResources();
        Color primary = new Color(1.0f, 0.52f, 0.12f, 1f);
        Color secondary = new Color(1.0f, 0.90f, 0.35f, 1f);

        Vector3 flightDir = (launchDir.normalized + Vector3.up * 0.65f).normalized;
        Quaternion sonicRot = Quaternion.FromToRotation(Vector3.up, flightDir);

        // 1. 발사 궤적과 수직으로 퍼지는 이중 소닉붐 고리 (Sonic Boom Rings)
        I.StartCoroutine(I.AnimateMeshEffect(_shockwaveRingMesh, _meshAdditiveMat,
            originPos + flightDir * 0.6f, sonicRot,
            new Vector3(0.4f, 1f, 0.4f), new Vector3(3.8f, 1f, 3.8f),
            primary, 0.35f, spinSpeedY: 360f));

        I.StartCoroutine(I.AnimateMeshEffect(_shockwaveRingMesh, _meshAdditiveMat,
            originPos + flightDir * 1.6f, sonicRot,
            new Vector3(0.3f, 1f, 0.3f), new Vector3(2.8f, 1f, 2.8f),
            secondary, 0.42f, spinSpeedY: -360f));

        // 2. 발사 방향 화염/골드 스타버스트 폭발
        SpawnDirectionalSparkBurst(originPos + Vector3.up * 0.2f, flightDir, 35f, primary, secondary,
            count: 42, speedMin: 5.5f, speedMax: 14.0f, sizeMin: 0.26f, sizeMax: 0.56f);

        // 3. 플레이어 몸체에 0.85초간 혜성 꼬리(Comet Trail) 부착
        if (player != null)
        {
            I.StartCoroutine(I.AttachTemporaryCometTrail(player.transform, primary, secondary, 0.85f));
        }
    }

    /// <summary>
    /// 워프 포탈(Teleport) 발동 시 출발지 수축 보텍스 + 공간 연결 번개 빔 + 도착지 스타 노바 폭발
    /// </summary>
    public static void PlayTeleportVfx(Vector3 fromPos, Vector3 toPos)
    {
        EnsureResources();
        Color violet = new Color(0.72f, 0.28f, 1.0f, 1f);
        Color cyan = new Color(0.32f, 0.92f, 1.0f, 1f);

        // 출발지: 안쪽으로 빨려 들어가는 역방향 링 + 나선 보텍스
        I.StartCoroutine(I.AnimateMeshEffect(_shockwaveRingMesh, _meshAdditiveMat,
            fromPos + Vector3.up * 0.5f, Quaternion.identity,
            new Vector3(3.0f, 1f, 3.0f), new Vector3(0.2f, 1f, 0.2f),
            violet, 0.25f, spinSpeedY: 540f));

        // 도착지: 확장하는 아케인 노바 링 + 빛기둥 + 스타버스트
        I.StartCoroutine(I.AnimateMeshEffect(_shockwaveRingMesh, _meshAdditiveMat,
            toPos + Vector3.up * 0.15f, Quaternion.identity,
            new Vector3(0.3f, 1f, 0.3f), new Vector3(3.6f, 1f, 3.6f),
            cyan, 0.38f, spinSpeedY: -420f));

        I.StartCoroutine(I.AnimateMeshEffect(_lightPillarMesh, _meshAdditiveMat,
            toPos, Quaternion.identity,
            new Vector3(1.5f, 0.3f, 1.5f), new Vector3(0.4f, 1.8f, 0.4f),
            violet, 0.36f, spinSpeedY: 480f));

        SpawnParticleBurst(fromPos + Vector3.up * 0.8f, violet, cyan, 26, 2.0f, 6.0f, 0.20f, 0.42f, 0f, true);
        SpawnParticleBurst(toPos + Vector3.up * 0.8f, cyan, violet, 36, 3.0f, 8.5f, 0.24f, 0.50f, 0.2f, true);

        // 출발지 -> 도착지 공간 워프 아크 스트림
        I.StartCoroutine(I.AnimateWarpLightningArc(fromPos + Vector3.up * 0.9f, toPos + Vector3.up * 0.9f, cyan, violet));
    }

    /// <summary>
    /// 성소 마력 크리스탈(HStarCrystal) 획득 시: 크리스탈 파편 폭발 + 플레이어 몸으로 흡수되는 빛줄기 + 각성 오라 버스트
    /// </summary>
    public static void PlayCrystalCollectVfx(Vector3 crystalPos, HPlatformerPlayer player, int level)
    {
        EnsureResources();
        Color gold = new Color(1.0f, 0.84f, 0.20f, 1f);
        Color accent = level switch
        {
            1 => new Color(0.22f, 0.92f, 1.0f, 1f),
            2 => new Color(0.28f, 1.0f, 0.56f, 1f),
            _ => new Color(1.0f, 0.36f, 0.82f, 1f)
        };

        // 1. 크리스탈 위치 스타 노바 폭발
        SpawnParticleBurst(crystalPos, gold, accent, count: 44, speedMin: 3.2f, speedMax: 9.5f, sizeMin: 0.24f, sizeMax: 0.55f, gravity: 0.25f, useStar: true);

        I.StartCoroutine(I.AnimateMeshEffect(_shockwaveRingMesh, _meshAdditiveMat,
            crystalPos, Quaternion.Euler(25f, 0f, 25f),
            new Vector3(0.3f, 1f, 0.3f), new Vector3(3.2f, 1f, 3.2f),
            gold, 0.34f, spinSpeedY: 360f));

        if (player != null)
        {
            Vector3 foot = player.GetFootPosition();
            // 2. 플레이어 발밑 각성 마법진 & 나선 승천 기류
            I.StartCoroutine(I.AnimateMeshEffect(_spiralVortexMesh, _meshAdditiveMat,
                foot, Quaternion.identity,
                new Vector3(0.6f, 0.4f, 0.6f), new Vector3(1.65f, 1.9f, 1.65f),
                accent, 0.48f, spinSpeedY: 840f));

            I.StartCoroutine(I.AnimateMeshEffect(_lightPillarMesh, _meshAdditiveMat,
                foot, Quaternion.identity,
                new Vector3(1.4f, 0.2f, 1.4f), new Vector3(0.5f, 1.7f, 0.5f),
                gold * 0.9f, 0.42f, spinSpeedY: -360f));
        }
    }

    /// <summary>
    /// 중간 체크포인트 결계 돌파 시 성소 빛기둥 + 이중 확장 결계 링 + 상승 마력 입자
    /// </summary>
    public static void PlayCheckpointActivateVfx(Vector3 markerPos)
    {
        EnsureResources();
        Color cyan = new Color(0.22f, 0.94f, 1.0f, 1f);
        Color gold = new Color(1.0f, 0.86f, 0.28f, 1f);

        I.StartCoroutine(I.AnimateMeshEffect(_shockwaveRingMesh, _meshAdditiveMat,
            markerPos + Vector3.up * 0.1f, Quaternion.identity,
            new Vector3(0.5f, 1f, 0.5f), new Vector3(5.2f, 1f, 5.2f),
            cyan, 0.48f, spinSpeedY: 240f));

        I.StartCoroutine(I.AnimateMeshEffect(_spiralVortexMesh, _meshAdditiveMat,
            markerPos, Quaternion.identity,
            new Vector3(0.8f, 0.3f, 0.8f), new Vector3(2.2f, 2.2f, 2.2f),
            gold, 0.55f, spinSpeedY: 640f));

        I.StartCoroutine(I.AnimateMeshEffect(_lightPillarMesh, _meshAdditiveMat,
            markerPos, Quaternion.identity,
            new Vector3(2.2f, 0.2f, 2.2f), new Vector3(0.8f, 2.4f, 0.8f),
            cyan * 0.85f, 0.52f, spinSpeedY: -320f));

        SpawnDirectionalSparkBurst(markerPos + Vector3.up * 0.2f, Vector3.up, 38f, cyan, gold,
            count: 48, speedMin: 3.5f, speedMax: 10.5f, sizeMin: 0.25f, sizeMax: 0.55f);
    }

    // =========================================================================
    // 4. 내부 코루틴 및 파티클 방출 유틸리티
    // =========================================================================

    private IEnumerator AnimateMeshEffect(
        Mesh mesh, Material baseMat,
        Vector3 position, Quaternion initialRot,
        Vector3 startScale, Vector3 endScale,
        Color color, float duration, float spinSpeedY = 0f)
    {
        var go = new GameObject("VfxMeshInstance");
        go.transform.position = position;
        go.transform.rotation = initialRot;
        go.transform.localScale = startScale;

        var mf = go.AddComponent<MeshFilter>();
        mf.sharedMesh = mesh;

        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = baseMat;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;
        if (_meshPropBlock == null) _meshPropBlock = new MaterialPropertyBlock();

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float easeOut = 1f - Mathf.Pow(1f - t, 3f);

            if (go != null)
            {
                go.transform.localScale = Vector3.Lerp(startScale, endScale, easeOut);
                if (Mathf.Abs(spinSpeedY) > 0.01f)
                {
                    go.transform.Rotate(Vector3.up, spinSpeedY * Time.deltaTime, Space.Self);
                }

                float alpha = Mathf.Sin(t * Mathf.PI);
                if (t > 0.3f) alpha = Mathf.Pow(1f - (t - 0.3f) / 0.7f, 1.6f);
                Color c = new Color(color.r, color.g, color.b, color.a * alpha);
                mr.GetPropertyBlock(_meshPropBlock);
                _meshPropBlock.SetColor(BaseColorPropId, c);
                _meshPropBlock.SetColor(ColorPropId, c);
                mr.SetPropertyBlock(_meshPropBlock);
            }
            yield return null;
        }

        if (go != null) Destroy(go);
    }

    private IEnumerator AttachTemporaryCometTrail(Transform target, Color startCol, Color endCol, float duration)
    {
        if (target == null) yield break;

        var trailGo = new GameObject("CatapultCometTrail");
        trailGo.transform.SetParent(target, false);
        trailGo.transform.localPosition = new Vector3(0f, 0.1f, 0f);

        var tr = trailGo.AddComponent<TrailRenderer>();
        tr.time = 0.32f;
        tr.minVertexDistance = 0.08f;
        tr.sharedMaterial = _streakAdditiveMat;
        tr.shadowCastingMode = ShadowCastingMode.Off;
        tr.receiveShadows = false;

        tr.widthCurve = _cachedCometWidthCurve;

        var grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(startCol, 0f), new GradientColorKey(endCol, 0.5f), new GradientColorKey(startCol, 1f) },
            new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0.65f, 0.5f), new GradientAlphaKey(0f, 1f) }
        );
        tr.colorGradient = grad;

        if (Mathf.Approximately(duration, 0.85f))
        {
            if (_cachedCometWait085 == null) _cachedCometWait085 = new WaitForSeconds(0.85f);
            yield return _cachedCometWait085;
        }
        else
        {
            yield return new WaitForSeconds(duration);
        }

        if (trailGo != null)
        {
            trailGo.transform.SetParent(null, true);
            float detachElapsed = 0f;
            while (detachElapsed < 0.35f && trailGo != null)
            {
                detachElapsed += Time.unscaledDeltaTime;
                yield return null;
            }
            if (trailGo != null) Destroy(trailGo);
        }
    }

    private IEnumerator AnimateWarpLightningArc(Vector3 fromPos, Vector3 toPos, Color colA, Color colB)
    {
        var arcGo = new GameObject("WarpLightningArc");
        var lr = arcGo.AddComponent<LineRenderer>();
        lr.sharedMaterial = _streakAdditiveMat;
        lr.positionCount = 12;
        lr.startWidth = 0.32f;
        lr.endWidth = 0.18f;
        lr.shadowCastingMode = ShadowCastingMode.Off;
        lr.useWorldSpace = true;

        float duration = 0.24f;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float alpha = 1f - t;

            if (lr != null)
            {
                lr.startColor = new Color(colA.r, colA.g, colA.b, alpha);
                lr.endColor = new Color(colB.r, colB.g, colB.b, alpha);
                for (int i = 0; i < lr.positionCount; i++)
                {
                    float p = i / (float)(lr.positionCount - 1);
                    Vector3 basePt = Vector3.Lerp(fromPos, toPos, p);
                    basePt.y += Mathf.Sin(p * Mathf.PI) * 1.4f;
                    if (i > 0 && i < lr.positionCount - 1)
                    {
                        basePt += Random.insideUnitSphere * 0.22f * alpha;
                    }
                    lr.SetPosition(i, basePt);
                }
            }
            yield return null;
        }

        if (arcGo != null) Destroy(arcGo);
    }

    private static void DestroyPool(ref ParticleSystem[] pool)
    {
        if (pool == null) return;
        for (int i = 0; i < pool.Length; i++)
        {
            if (pool[i] != null)
                Destroy(pool[i].gameObject);
        }
        pool = null;
    }

    private ParticleSystem AcquirePooledParticleSystem(
        ref ParticleSystem[] pool, ref int nextIndex, int capacity, string childPrefix,
        System.Action<ParticleSystem, ParticleSystemRenderer> configureOnce)
    {
        if (pool == null || pool.Length != capacity)
            pool = new ParticleSystem[capacity];

        int slot = nextIndex;
        nextIndex = (nextIndex + 1) % capacity;

        ParticleSystem ps = pool[slot];
        if (ps == null)
        {
            var go = new GameObject(childPrefix + "_" + slot);
            go.transform.SetParent(transform, false);
            ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.8f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.stopAction = ParticleSystemStopAction.Disable;

            var emission = ps.emission;
            emission.rateOverTime = 0f;

            var psr = go.GetComponent<ParticleSystemRenderer>();
            if (psr != null)
            {
                psr.shadowCastingMode = ShadowCastingMode.Off;
                psr.receiveShadows = false;
            }

            configureOnce?.Invoke(ps, psr);
            pool[slot] = ps;
        }
        else
        {
            if (!ps.gameObject.activeSelf)
                ps.gameObject.SetActive(true);
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        return ps;
    }

    public static void SpawnParticleBurst(
        Vector3 pos, Color colorA, Color colorB,
        int count, float speedMin, float speedMax,
        float sizeMin, float sizeMax, float gravity, bool useStar)
    {
        EnsureResources();
        var mgr = I;
        ParticleSystem ps = mgr.AcquirePooledParticleSystem(
            ref mgr._burstPool, ref mgr._burstPoolIndex, BurstPoolSize, "VfxParticleBurst",
            (p, psr) =>
            {
                var pMain = p.main;
                pMain.startLifetime = new ParticleSystem.MinMaxCurve(0.32f, 0.72f);
                pMain.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);

                var shape = p.shape;
                shape.enabled = true;
                shape.shapeType = ParticleSystemShapeType.Sphere;
                shape.radius = 0.25f;

                var limitVel = p.limitVelocityOverLifetime;
                limitVel.enabled = true;
                limitVel.limit = 1.2f;
                limitVel.dampen = 0.22f;

                var sizeOverLife = p.sizeOverLifetime;
                sizeOverLife.enabled = true;
                sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, _cachedBurstSizeCurve);

                var colOverLife = p.colorOverLifetime;
                colOverLife.enabled = true;
                colOverLife.color = new ParticleSystem.MinMaxGradient(_cachedBurstAlphaGradient);
            });

        ps.transform.position = pos;

        var main = ps.main;
        main.startSpeed = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
        main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
        main.gravityModifier = gravity;
        main.startColor = new ParticleSystem.MinMaxGradient(colorA, colorB);

        var emission = ps.emission;
        _burstBuffer[0] = new ParticleSystem.Burst(0f, (short)count);
        emission.SetBursts(_burstBuffer);

        var renderer = ps.GetComponent<ParticleSystemRenderer>();
        if (renderer != null)
            renderer.sharedMaterial = useStar ? _starAdditiveMat : _glowAdditiveMat;

        ps.Play();
    }

    public static void SpawnDirectionalSparkBurst(
        Vector3 pos, Vector3 direction, float coneAngle,
        Color colorA, Color colorB, int count,
        float speedMin, float speedMax, float sizeMin, float sizeMax)
    {
        EnsureResources();
        var mgr = I;
        ParticleSystem ps = mgr.AcquirePooledParticleSystem(
            ref mgr._sparkPool, ref mgr._sparkPoolIndex, SparkPoolSize, "VfxDirectionalSparks",
            (p, psr) =>
            {
                var pMain = p.main;
                pMain.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.65f);
                pMain.gravityModifier = 0.45f;

                var shape = p.shape;
                shape.enabled = true;
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.radius = 0.22f;

                var sizeOverLife = p.sizeOverLifetime;
                sizeOverLife.enabled = true;
                sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, _cachedSparkSizeCurve);

                if (psr != null)
                {
                    psr.renderMode = ParticleSystemRenderMode.Stretch;
                    psr.velocityScale = 0.06f;
                    psr.lengthScale = 1.6f;
                    psr.sharedMaterial = _starAdditiveMat;
                }
            });

        ps.transform.position = pos;
        ps.transform.rotation = direction.sqrMagnitude > 0.001f
            ? Quaternion.LookRotation(direction.normalized)
            : Quaternion.identity;

        var main = ps.main;
        main.startSpeed = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
        main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
        main.startColor = new ParticleSystem.MinMaxGradient(colorA, colorB);

        var emission = ps.emission;
        _burstBuffer[0] = new ParticleSystem.Burst(0f, (short)count);
        emission.SetBursts(_burstBuffer);

        var shapeModule = ps.shape;
        shapeModule.angle = coneAngle;

        ps.Play();
    }
}

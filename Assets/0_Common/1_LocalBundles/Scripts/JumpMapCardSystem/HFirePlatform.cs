using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 고품질 던전 화염 트랩 발판 (HFirePlatform).
/// 일정 주기로 [대기(Idle) → 경고(Warning, 화로 내부 마그마 코어와 노즐이 붉게 달아오르며 열기 연기 분출) → 분출(Fire, 3연장 화구 노즐에서 고열 코어 불길과 소프트 애디티브 화염/불티 폭발)]을 반복합니다.
/// - 던전 석재 벽돌(M_DungeonBrickPlatform) 본체 + 상단 주철 화구 그레이트(Iron Grate) + 3연장 분사 노즐 + 다중 레이어 소프트 애디티브 화염 파티클로 구성됩니다.
/// </summary>
public class HFirePlatform : HStageObject
{
    private enum E_FirePhase
    {
        Idle,
        Warning,
        Fire
    }

    [Header("[발판 / 불꽃 설정]")]
    public Vector3 size = new Vector3(4f, 0.8f, 2.8f);
    public float flameHeight = 2.4f;

    [Header("[화염 이펙트 및 머티리얼]")]
    public Material flameMaterial;
    public GameObject fireVfxPrefab;

    [Header("[모델]")]
    public GameObject slabModel;

    [Header("[주기(초)]")]
    public float idleSeconds = 2.2f;
    public float warningSeconds = 1.2f;
    public float fireSeconds = 1.2f;
    [Tooltip("여러 개를 놓을 때 서로 타이밍이 어긋나도록 주는 시간 오프셋")]
    public float timeOffset = 0f;

    private Renderer _vent;
    private readonly List<Renderer> _nozzleRingRenderers = new List<Renderer>();
    private Light _fireLight;
    private readonly List<ParticleSystem> _fireParticleSystems = new List<ParticleSystem>();
    private ParticleSystem _emberParticles;
    private ParticleSystem _warningSmokeParticles;

    private E_FirePhase _phase = E_FirePhase.Idle;
    private float _currentFlameGrow = 0f;
    private float _currentFlameHeight = 0f;
    private static HPlatformerPlayer _cachedPlayer;
    private static Material _cachedBrickMaterial;
    private static Material _cachedSoftFireMaterial;
    private static Material _cachedSoftSmokeMaterial;

    private static readonly Color IronColor = new Color(0.10f, 0.11f, 0.14f, 1f);
    private static readonly Color IronEmission = new Color(0.01f, 0.01f, 0.02f, 1f);

    private void Awake()
    {
        // 2~5층 화염 발판 프리팹에 PuzzleInteractableObject가 아직 없는 경우에도 런타임 카드 설치를 보장합니다.
        if (GetComponent<PuzzleInteractableObject>() == null)
        {
            var pio = gameObject.AddComponent<PuzzleInteractableObject>();
            pio.startWithTrait = false;
            pio.normalColor = Color.white;
        }

        BuildFirePlatformVisuals();

        float topY = size.y * 0.5f;

        // 동적 포인트 라이트 생성 (주변 던전 바닥 및 플레이어에게 화염 반사광 투영)
        var lightObj = new GameObject("FireLight");
        lightObj.transform.SetParent(transform, false);
        lightObj.transform.localPosition = new Vector3(0f, topY + 0.9f, 0f);
        _fireLight = lightObj.AddComponent<Light>();
        _fireLight.type = LightType.Point;
        _fireLight.range = 6.5f;
        _fireLight.color = new Color(1.0f, 0.55f, 0.15f);
        _fireLight.intensity = 0f;
        _fireLight.shadows = LightShadows.None;

        // 화염 VFX 및 파티클 시스템 셋업
        SetupFireEffects(topY);

        // 루트 BoxCollider는 항상 단단한 물리 발판(isTrigger = false)으로 유지하여
        // 플레이어가 통과해 추락하는 버그와 브릿지/워프 높이 오차를 원천 차단합니다.
        EnsureSolidPlatformCollider();

        ApplyPhase(E_FirePhase.Idle, 0f);
    }

    public void EnsureSolidPlatformCollider()
    {
        var allBoxCols = GetComponents<BoxCollider>();
        BoxCollider solidCol = allBoxCols.Length > 0 ? allBoxCols[0] : gameObject.AddComponent<BoxCollider>();
        for (int i = 1; i < allBoxCols.Length; i++)
        {
            if (Application.isPlaying) Destroy(allBoxCols[i]);
            else DestroyImmediate(allBoxCols[i]);
        }
        solidCol.isTrigger = false;
        solidCol.size = size;
        solidCol.center = Vector3.zero;
    }

    public void BuildFirePlatformVisuals()
    {
        EnsureSolidPlatformCollider();

        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            var ch = transform.GetChild(i).gameObject;
            if (Application.isPlaying) Destroy(ch);
            else DestroyImmediate(ch);
        }
        _nozzleRingRenderers.Clear();

        float topY = size.y * 0.5f;

        // 1. 던전 석재 벽돌 본체 (다른 던전 발판과 이질감 없이 통일된 M_DungeonBrickPlatform 적용)
        var brickSlab = CreatePart(PrimitiveType.Cube, "FireSlab", transform, Vector3.zero, size, false);
        Material brickMat = GetDungeonBrickMaterial();
        if (brickMat != null)
        {
            brickSlab.sharedMaterial = brickMat;
            brickSlab.SetPropertyBlock(null);
        }
        else
        {
            Paint(brickSlab, new Color(0.24f, 0.25f, 0.29f, 1f), Color.black);
        }

        // 2. 상단 매립형 마그마 화구 코어 베드 (주철 창살 아래에서 붉게 달아오르는 용암 화덕)
        _vent = CreatePart(
            PrimitiveType.Cube,
            "Vent",
            transform,
            new Vector3(0f, topY + 0.012f, 0f),
            new Vector3(size.x * 0.84f, 0.025f, size.z * 0.78f),
            false
        );

        // 3. 상단 주철 화구 테두리 프레임 (4면 베벨 레일)
        float rimW = 0.15f;
        float rimH = 0.08f;
        float halfX = size.x * 0.45f;
        float halfZ = size.z * 0.43f;

        var rimN = CreatePart(PrimitiveType.Cube, "GrateRim_N", transform, new Vector3(0f, topY + rimH * 0.5f, halfZ), new Vector3(size.x * 0.94f, rimH, rimW), false);
        var rimS = CreatePart(PrimitiveType.Cube, "GrateRim_S", transform, new Vector3(0f, topY + rimH * 0.5f, -halfZ), new Vector3(size.x * 0.94f, rimH, rimW), false);
        var rimE = CreatePart(PrimitiveType.Cube, "GrateRim_E", transform, new Vector3(halfX, topY + rimH * 0.5f, 0f), new Vector3(rimW, rimH, size.z * 0.90f), false);
        var rimWGo = CreatePart(PrimitiveType.Cube, "GrateRim_W", transform, new Vector3(-halfX, topY + rimH * 0.5f, 0f), new Vector3(rimW, rimH, size.z * 0.90f), false);
        Paint(rimN, IronColor, IronEmission);
        Paint(rimS, IronColor, IronEmission);
        Paint(rimE, IronColor, IronEmission);
        Paint(rimWGo, IronColor, IronEmission);

        // 4. 화구 위를 가로지르는 단조 주철 창살 (Grate Bars)
        int barCountZ = 4;
        for (int i = 0; i < barCountZ; i++)
        {
            float t = (i + 1f) / (barCountZ + 1f);
            float z = Mathf.Lerp(-halfZ + rimW, halfZ - rimW, t);
            var bar = CreatePart(PrimitiveType.Cube, $"GrateBar_X_{i}", transform, new Vector3(0f, topY + 0.05f, z), new Vector3(size.x * 0.86f, 0.05f, 0.075f), false);
            Paint(bar, IronColor, IronEmission);
        }

        // 5. 3연장 화염 분사 노즐 포트
        int nozzleCount = 3;
        for (int i = 0; i < nozzleCount; i++)
        {
            float t = nozzleCount > 1 ? (float)i / (nozzleCount - 1) : 0.5f;
            float x = Mathf.Lerp(-size.x * 0.28f, size.x * 0.28f, t);

            var outerNozzle = CreatePart(PrimitiveType.Cylinder, $"NozzleOuter_{i}", transform, new Vector3(x, topY + 0.055f, 0f), new Vector3(0.70f, 0.055f, 0.70f), false);
            Paint(outerNozzle, IronColor, IronEmission);

            var innerNozzle = CreatePart(PrimitiveType.Cylinder, $"NozzleGlow_{i}", transform, new Vector3(x, topY + 0.068f, 0f), new Vector3(0.46f, 0.058f, 0.46f), false);
            _nozzleRingRenderers.Add(innerNozzle);
        }

        if (TryGetComponent<PuzzleInteractableObject>(out var pio))
        {
            pio.RefreshRendererCache(brickSlab);
        }
    }

    /// <summary>화염, 불티(Embers), 경고 연기 파티클을 고품질 반투명 애디티브 소프트 글로우 기반으로 구성합니다.</summary>
    private void SetupFireEffects(float topY)
    {
        _fireParticleSystems.Clear();

        Material softFireMat = GetSoftFireMaterial();
        Material softSmokeMat = GetSoftSmokeMaterial();

        // 1) 3연장 화구 노즐별 집중 화염 기둥 파티클 (고열 스트레치 화염 제트 + 소프트 화염 볼륨)
        int nozzleCount = 3;
        for (int i = 0; i < nozzleCount; i++)
        {
            float t = nozzleCount > 1 ? (float)i / (nozzleCount - 1) : 0.5f;
            float x = Mathf.Lerp(-size.x * 0.28f, size.x * 0.28f, t);

            var jetGo = new GameObject($"FlameJet_{i}");
            jetGo.transform.SetParent(transform, false);
            jetGo.transform.localPosition = new Vector3(x, topY + 0.08f, 0f);
            jetGo.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);

            var ps = ConfigureFlameParticleSystem(jetGo, softFireMat, isNozzleJet: true, isStretchedCore: false);
            _fireParticleSystems.Add(ps);

            var coreJetGo = new GameObject($"FlameCoreJet_{i}");
            coreJetGo.transform.SetParent(transform, false);
            coreJetGo.transform.localPosition = new Vector3(x, topY + 0.08f, 0f);
            coreJetGo.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);

            var corePs = ConfigureFlameParticleSystem(coreJetGo, softFireMat, isNozzleJet: true, isStretchedCore: true);
            _fireParticleSystems.Add(corePs);
        }

        // 발판 전체 화구 영역을 채우는 베이스 화염 커튼
        var curtainGo = new GameObject("FlameCurtain");
        curtainGo.transform.SetParent(transform, false);
        curtainGo.transform.localPosition = new Vector3(0f, topY + 0.06f, 0f);
        curtainGo.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
        var curtainPs = ConfigureFlameParticleSystem(curtainGo, softFireMat, isNozzleJet: false, isStretchedCore: false);
        _fireParticleSystems.Add(curtainPs);

        // 2) 허공으로 역동적으로 솟구치는 스트레치 불티(Embers / Sparks) 파티클
        var emberGo = new GameObject("FireEmbers");
        emberGo.transform.SetParent(transform, false);
        emberGo.transform.localPosition = new Vector3(0f, topY + 0.08f, 0f);
        emberGo.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);

        _emberParticles = emberGo.AddComponent<ParticleSystem>();
        _emberParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var eMain = _emberParticles.main;
        eMain.duration = 1.0f;
        eMain.loop = true;
        eMain.playOnAwake = false;
        eMain.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.95f);
        eMain.startSpeed = new ParticleSystem.MinMaxCurve(4.8f, 8.8f);
        eMain.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.18f);
        eMain.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.95f, 0.55f, 1f), new Color(1f, 0.48f, 0.10f, 1f));

        var eShape = _emberParticles.shape;
        eShape.shapeType = ParticleSystemShapeType.Box;
        eShape.scale = new Vector3(size.x * 0.78f, size.z * 0.70f, 0.1f);

        var eEmission = _emberParticles.emission;
        eEmission.rateOverTime = 45f;

        var eNoise = _emberParticles.noise;
        eNoise.enabled = true;
        eNoise.strength = 0.65f;
        eNoise.frequency = 1.8f;

        var eRend = emberGo.GetComponent<ParticleSystemRenderer>();
        eRend.renderMode = ParticleSystemRenderMode.Stretch;
        eRend.lengthScale = 2.4f;
        eRend.velocityScale = 0.06f;
        eRend.sharedMaterial = softFireMat;

        // 3) 예고(Warning) 구간용 피어오르는 열기 연기 & 아지랑이 파티클
        var smokeGo = new GameObject("WarningSmoke");
        smokeGo.transform.SetParent(transform, false);
        smokeGo.transform.localPosition = new Vector3(0f, topY + 0.07f, 0f);
        smokeGo.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);

        _warningSmokeParticles = smokeGo.AddComponent<ParticleSystem>();
        _warningSmokeParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var sMain = _warningSmokeParticles.main;
        sMain.duration = 1.0f;
        sMain.loop = true;
        sMain.playOnAwake = false;
        sMain.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.1f);
        sMain.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 2.4f);
        sMain.startSize = new ParticleSystem.MinMaxCurve(0.45f, 0.85f);
        sMain.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        sMain.startColor = new ParticleSystem.MinMaxGradient(
            new Color(1.0f, 0.45f, 0.12f, 0.45f),
            new Color(0.32f, 0.24f, 0.22f, 0.35f)
        );

        var sShape = _warningSmokeParticles.shape;
        sShape.shapeType = ParticleSystemShapeType.Box;
        sShape.scale = new Vector3(size.x * 0.76f, size.z * 0.68f, 0.1f);

        var sEmission = _warningSmokeParticles.emission;
        sEmission.rateOverTime = 24f;

        var sCol = _warningSmokeParticles.colorOverLifetime;
        sCol.enabled = true;
        Gradient sGrad = new Gradient();
        sGrad.SetKeys(
            new GradientColorKey[] {
                new GradientColorKey(new Color(1.0f, 0.50f, 0.15f), 0.0f),
                new GradientColorKey(new Color(0.45f, 0.25f, 0.18f), 0.5f),
                new GradientColorKey(new Color(0.20f, 0.18f, 0.18f), 1.0f)
            },
            new GradientAlphaKey[] {
                new GradientAlphaKey(0.0f, 0.0f),
                new GradientAlphaKey(0.48f, 0.25f),
                new GradientAlphaKey(0.0f, 1.0f)
            }
        );
        sCol.color = sGrad;

        var sRend = smokeGo.GetComponent<ParticleSystemRenderer>();
        sRend.sharedMaterial = softSmokeMat;
    }

    private ParticleSystem ConfigureFlameParticleSystem(GameObject go, Material mat, bool isNozzleJet, bool isStretchedCore)
    {
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.duration = 1.0f;
        main.loop = true;
        main.playOnAwake = false;
        main.startLifetime = isStretchedCore
            ? new ParticleSystem.MinMaxCurve(0.28f, 0.45f)
            : (isNozzleJet ? new ParticleSystem.MinMaxCurve(0.38f, 0.58f) : new ParticleSystem.MinMaxCurve(0.42f, 0.68f));
        main.startSpeed = isStretchedCore
            ? new ParticleSystem.MinMaxCurve(5.2f, 7.5f)
            : (isNozzleJet ? new ParticleSystem.MinMaxCurve(3.8f, 5.8f) : new ParticleSystem.MinMaxCurve(2.4f, 4.0f));
        main.startSize = isStretchedCore
            ? new ParticleSystem.MinMaxCurve(0.45f, 0.75f)
            : (isNozzleJet ? new ParticleSystem.MinMaxCurve(0.75f, 1.25f) : new ParticleSystem.MinMaxCurve(0.85f, 1.45f));
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = isStretchedCore
            ? new ParticleSystem.MinMaxGradient(new Color(1f, 0.96f, 0.65f, 0.95f), new Color(1f, 0.68f, 0.18f, 0.95f))
            : new ParticleSystem.MinMaxGradient(new Color(1f, 0.85f, 0.30f, 0.85f), new Color(1f, 0.35f, 0.05f, 0.85f));

        var shape = ps.shape;
        if (isNozzleJet)
        {
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = isStretchedCore ? 6f : 11f;
            shape.radius = isStretchedCore ? 0.14f : 0.22f;
        }
        else
        {
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(size.x * 0.74f, size.z * 0.62f, 0.1f);
        }

        var emission = ps.emission;
        emission.rateOverTime = isStretchedCore ? 38f : (isNozzleJet ? 42f : 55f);

        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.35f;
        noise.frequency = 1.6f;

        var sizeOverLife = ps.sizeOverLifetime;
        sizeOverLife.enabled = true;
        AnimationCurve sizeCurve = new AnimationCurve();
        sizeCurve.AddKey(0f, 0.65f);
        sizeCurve.AddKey(0.25f, 1.15f);
        sizeCurve.AddKey(0.75f, 0.60f);
        sizeCurve.AddKey(1.0f, 0.12f);
        sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, sizeCurve);

        var colOverLife = ps.colorOverLifetime;
        colOverLife.enabled = true;
        Gradient grad = new Gradient();
        grad.SetKeys(
            new GradientColorKey[] {
                new GradientColorKey(new Color(1f, 0.96f, 0.65f), 0.0f),
                new GradientColorKey(new Color(1f, 0.55f, 0.12f), 0.35f),
                new GradientColorKey(new Color(0.92f, 0.18f, 0.03f), 0.75f),
                new GradientColorKey(new Color(0.25f, 0.12f, 0.10f), 1.0f)
            },
            new GradientAlphaKey[] {
                new GradientAlphaKey(0.0f, 0.0f),
                new GradientAlphaKey(0.92f, 0.15f),
                new GradientAlphaKey(0.65f, 0.65f),
                new GradientAlphaKey(0.0f, 1.0f)
            }
        );
        colOverLife.color = grad;

        var rend = go.GetComponent<ParticleSystemRenderer>();
        if (isStretchedCore)
        {
            rend.renderMode = ParticleSystemRenderMode.Stretch;
            rend.lengthScale = 2.2f;
            rend.velocityScale = 0.05f;
        }
        rend.sharedMaterial = mat;
        return ps;
    }

    private static Material GetDungeonBrickMaterial()
    {
        if (_cachedBrickMaterial != null) return _cachedBrickMaterial;
        _cachedBrickMaterial = Resources.Load<Material>("Materials/M_DungeonBrickPlatform");
#if UNITY_EDITOR
        if (_cachedBrickMaterial == null)
            _cachedBrickMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/0_Common/1_LocalBundles/Materials/M_DungeonBrickPlatform.mat");
#endif
        return _cachedBrickMaterial;
    }

    private Material GetSoftFireMaterial()
    {
        if (_cachedSoftFireMaterial != null) return _cachedSoftFireMaterial;

        _cachedSoftFireMaterial = Resources.Load<Material>("Materials/M_TrapFireAdditive");
#if UNITY_EDITOR
        if (_cachedSoftFireMaterial == null)
            _cachedSoftFireMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Materials/M_TrapFireAdditive.mat");
#endif
        if (_cachedSoftFireMaterial == null)
        {
            Material baseParticleMat = GetSoftSmokeMaterial();
            if (baseParticleMat != null && baseParticleMat.shader != null)
            {
                _cachedSoftFireMaterial = new Material(baseParticleMat);
                _cachedSoftFireMaterial.name = "M_RuntimeTrapFireAdditive";
                _cachedSoftFireMaterial.SetFloat("_Surface", 1f);
                _cachedSoftFireMaterial.SetFloat("_Blend", 2f);
                _cachedSoftFireMaterial.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                _cachedSoftFireMaterial.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
                _cachedSoftFireMaterial.SetFloat("_ZWrite", 0f);
                _cachedSoftFireMaterial.SetFloat("_AlphaClip", 0f);
                _cachedSoftFireMaterial.DisableKeyword("_ALPHATEST_ON");
                _cachedSoftFireMaterial.renderQueue = 3000;
            }
        }
        return _cachedSoftFireMaterial != null ? _cachedSoftFireMaterial : GetSoftSmokeMaterial();
    }

    private Material GetSoftSmokeMaterial()
    {
        if (_cachedSoftSmokeMaterial != null) return _cachedSoftSmokeMaterial;
        _cachedSoftSmokeMaterial = Resources.Load<Material>("Materials/MT_FootDustParticle");
#if UNITY_EDITOR
        if (_cachedSoftSmokeMaterial == null)
            _cachedSoftSmokeMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/0_Common/1_LocalBundles/Materials/MT_FootDustParticle.mat");
#endif
        return _cachedSoftSmokeMaterial;
    }

    private void Update()
    {
        float cycle = idleSeconds + warningSeconds + fireSeconds;
        if (cycle <= 0.01f) return;

        float t = (Time.time + timeOffset) % cycle;
        E_FirePhase phase = t < idleSeconds ? E_FirePhase.Idle : (t < idleSeconds + warningSeconds ? E_FirePhase.Warning : E_FirePhase.Fire);
        float progress = phase == E_FirePhase.Idle ? 0f
            : phase == E_FirePhase.Warning ? (t - idleSeconds) / Mathf.Max(0.01f, warningSeconds)
            : (t - idleSeconds - warningSeconds) / Mathf.Max(0.01f, fireSeconds);

        bool isVisible = _vent == null || _vent.isVisible;
        if (phase != _phase || (phase != E_FirePhase.Idle && isVisible))
            ApplyPhase(phase, progress);
        _phase = phase;

        if (_phase == E_FirePhase.Fire && _currentFlameGrow > 0.1f)
        {
            CheckDirectPlayerContact();
        }
    }

    private void ApplyPhase(E_FirePhase phase, float progress)
    {
        switch (phase)
        {
            case E_FirePhase.Idle:
            {
                _currentFlameGrow = 0f;
                _currentFlameHeight = 0f;

                if (_vent != null)
                {
                    _vent.enabled = true;
                    Paint(_vent, new Color(0.18f, 0.07f, 0.04f, 1f), new Color(0.10f, 0.02f, 0.01f, 1f));
                }
                for (int i = 0; i < _nozzleRingRenderers.Count; i++)
                {
                    Paint(_nozzleRingRenderers[i], new Color(0.22f, 0.09f, 0.05f, 1f), new Color(0.12f, 0.03f, 0.01f, 1f));
                }

                StopAllParticles();
                if (_fireLight != null) _fireLight.intensity = 0f;
                break;
            }

            case E_FirePhase.Warning:
            {
                _currentFlameGrow = 0f;
                _currentFlameHeight = 0f;

                float pulse = 0.5f + 0.5f * Mathf.Sin(progress * Mathf.PI * 8f);
                Color warnCol = Color.Lerp(new Color(0.88f, 0.22f, 0.05f), new Color(1f, 0.68f, 0.15f), pulse);
                Color warnEmis = new Color(2.2f, 0.55f, 0.08f, 1f) * (0.7f + pulse * 0.9f);

                if (_vent != null)
                {
                    _vent.enabled = true;
                    Paint(_vent, warnCol, warnEmis);
                }
                for (int i = 0; i < _nozzleRingRenderers.Count; i++)
                {
                    Paint(_nozzleRingRenderers[i], warnCol, warnEmis);
                }

                StopFireParticles();
                if (_warningSmokeParticles != null && !_warningSmokeParticles.isPlaying)
                    _warningSmokeParticles.Play();

                if (_fireLight != null)
                {
                    _fireLight.color = new Color(1.0f, 0.38f, 0.08f);
                    _fireLight.intensity = 0.8f + 1.0f * pulse;
                }
                break;
            }

            default: // E_FirePhase.Fire
            {
                Color fireCol = new Color(1f, 0.68f, 0.22f, 1f);
                Color fireEmis = new Color(2.6f, 0.95f, 0.16f, 1f);

                if (_vent != null)
                {
                    _vent.enabled = true;
                    Paint(_vent, fireCol, fireEmis);
                }
                for (int i = 0; i < _nozzleRingRenderers.Count; i++)
                {
                    Paint(_nozzleRingRenderers[i], new Color(1f, 0.88f, 0.42f, 1f), new Color(3.4f, 1.55f, 0.28f, 1f));
                }

                float grow = Mathf.Clamp01(progress * 7f) * (1f - Mathf.Clamp01((progress - 0.88f) / 0.12f));
                _currentFlameGrow = grow;
                _currentFlameHeight = flameHeight * grow;

                PlayFireParticles();

                if (_fireLight != null)
                {
                    float flicker = Mathf.PerlinNoise(Time.time * 24f, transform.position.x * 2.5f);
                    _fireLight.color = new Color(1.0f, 0.62f, 0.18f);
                    _fireLight.intensity = (2.4f + 1.5f * flicker) * grow;
                }
                break;
            }
        }
    }

    private void PlayFireParticles()
    {
        foreach (var ps in _fireParticleSystems)
        {
            if (ps != null && !ps.isPlaying) ps.Play();
        }
        if (_emberParticles != null && !_emberParticles.isPlaying) _emberParticles.Play();
        if (_warningSmokeParticles != null && !_warningSmokeParticles.isPlaying) _warningSmokeParticles.Play();
    }

    private void StopFireParticles()
    {
        foreach (var ps in _fireParticleSystems)
        {
            if (ps != null && ps.isPlaying) ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }
        if (_emberParticles != null && _emberParticles.isPlaying) _emberParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
    }

    private void StopAllParticles()
    {
        StopFireParticles();
        if (_warningSmokeParticles != null && _warningSmokeParticles.isPlaying)
            _warningSmokeParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
    }

    private void CheckDirectPlayerContact()
    {
        if (_cachedPlayer == null || !_cachedPlayer.gameObject.activeInHierarchy)
            _cachedPlayer = HPlatformerPlayer.I != null ? HPlatformerPlayer.I : FindObjectOfType<HPlatformerPlayer>();

        if (_cachedPlayer == null || !_cachedPlayer.gameObject.activeInHierarchy)
            return;

        float topY = size.y * 0.5f;
        Vector3 footWorld = _cachedPlayer.GetFootPosition();
        Vector3 footLocal = transform.InverseTransformPoint(footWorld);

        bool withinFoot = Mathf.Abs(footLocal.x) <= size.x * 0.52f && Mathf.Abs(footLocal.z) <= size.z * 0.52f;
        if (!withinFoot)
        {
            Vector3 centerLocal = transform.InverseTransformPoint(_cachedPlayer.transform.position);
            withinFoot = Mathf.Abs(centerLocal.x) <= size.x * 0.52f && Mathf.Abs(centerLocal.z) <= size.z * 0.52f;
        }

        if (withinFoot)
        {
            float flameTopLocal = topY + flameHeight * _currentFlameGrow;
            if (footLocal.y >= topY - 0.45f && footLocal.y <= flameTopLocal)
            {
                TriggerBurnDeath(_cachedPlayer);
            }
        }
    }

    private void OnTriggerStay(Collider other)
    {
        if (_phase != E_FirePhase.Fire || _currentFlameGrow < 0.1f)
            return;

        if (TryGetPlayer(other, out var player))
        {
            float scaleY = Mathf.Abs(transform.lossyScale.y);
            float topY = size.y * 0.5f * scaleY;
            float flameTopWorldY = transform.position.y + topY + flameHeight * scaleY * _currentFlameGrow;
            if (player.GetFootPosition().y <= flameTopWorldY)
            {
                TriggerBurnDeath(player);
            }
        }
    }

    private void TriggerBurnDeath(HPlatformerPlayer player)
    {
        KillPlayer(player, "불길에 휩싸였습니다", HPlatformerPlayer.EDeathCause.Fire, transform.position);
    }

    public override void ResetObject()
    {
        _phase = E_FirePhase.Idle;
        _currentFlameGrow = 0f;
        _currentFlameHeight = 0f;
        StopAllParticles();
        if (_fireLight != null) _fireLight.intensity = 0f;
        if (_vent != null) ApplyPhase(E_FirePhase.Idle, 0f);
    }
}

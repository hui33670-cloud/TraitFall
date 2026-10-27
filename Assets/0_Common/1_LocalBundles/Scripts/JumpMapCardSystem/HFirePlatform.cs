using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 불 뿜는 발판 (화염 트랩).
/// 일정 주기로 [대기(Idle) → 경고(Warning, 발판이 붉게 달아오르고 연기와 스파크 발생) → 분출(Fire, 거대한 화염 폭발 및 닿으면 즉사)]를 반복합니다.
/// - 테두리 안착 꼼수를 원천 차단하여 분출 중 발판 영역(모서리/테두리 포함)에 닿으면 100% 즉사합니다.
/// - 사실적이고 박진감 넘치는 3D 파티클 화염, 비산하는 불티(Ember), 경고 연기, 동적 포인트 라이트가 적용됩니다.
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
    [Tooltip("화염 파티클 머티리얼 (미지정 시 Fire_Mat 또는 Flame.mat 자동 로드)")]
    public Material flameMaterial;
    [Tooltip("불꽃 프리팹 (지정 시 이 프리팹을 활용하여 더욱 풍성한 화염 연출)")]
    public GameObject fireVfxPrefab;

    [Header("[모델]")]
    [Tooltip("불 발판 모델(block-fire_trap.fbx). 비워두면 코드로 만든 기본 발판을 사용")]
    public GameObject slabModel;

    [Header("[주기(초)]")]
    public float idleSeconds = 2.2f;
    public float warningSeconds = 1.2f;
    public float fireSeconds = 1.2f;
    [Tooltip("여러 개를 놓을 때 서로 타이밍이 어긋나도록 주는 시간 오프셋")]
    public float timeOffset = 0f;

    private Renderer _vent;
    private Light _fireLight;
    private List<ParticleSystem> _fireParticleSystems = new List<ParticleSystem>();
    private ParticleSystem _emberParticles;
    private ParticleSystem _warningSmokeParticles;

    private E_FirePhase _phase = E_FirePhase.Idle;
    private E_FirePhase _prevPhase = E_FirePhase.Idle;
    private bool _useModel;
    private float _currentFlameGrow = 0f;
    private float _currentFlameHeight = 0f;
    private static HPlatformerPlayer _cachedPlayer;

    private void Awake()
    {
        _useModel = TryBuildModelSlab();
        if (!_useModel)
        {
            var slab = CreatePart(PrimitiveType.Cube, "FireSlab", transform, Vector3.zero, size, false);
            Paint(slab, new Color(0.17f, 0.14f, 0.14f, 1f), Color.black);
        }

        float topY = size.y * 0.5f;

        // 1. 발판 통풍구 발광 메쉬 생성 (대기 중에는 어두운 철판, 예고/분출 시 백열 상태로 달아오름)
        _vent = CreatePart(PrimitiveType.Cube, "Vent", transform, new Vector3(0f, topY + 0.03f, 0f), new Vector3(size.x * 0.88f, 0.06f, size.z * 0.88f), _useModel);

        // 2. 동적 포인트 라이트 생성 (주변 던전 바닥 및 플레이어에게 화염 반사광 투영)
        var lightObj = new GameObject("FireLight");
        lightObj.transform.SetParent(transform, false);
        lightObj.transform.localPosition = new Vector3(0f, topY + 0.8f, 0f);
        _fireLight = lightObj.AddComponent<Light>();
        _fireLight.type = LightType.Point;
        _fireLight.range = 6.0f;
        _fireLight.color = new Color(1.0f, 0.55f, 0.15f);
        _fireLight.intensity = 0f;
        _fireLight.shadows = LightShadows.None;

        // 3. 화염 VFX 및 파티클 시스템 셋업
        SetupFireEffects(topY);

        // 4. 발판 상단 전체를 빈틈없이 커버하는 감지 트리거 (테두리 꼼수 원천 차단)
        var trigger = gameObject.AddComponent<BoxCollider>();
        trigger.isTrigger = true;
        float trigWidth = size.x * 1.04f;
        float trigDepth = size.z * 1.04f;
        float trigHeight = flameHeight + 0.5f;
        trigger.size = new Vector3(trigWidth, trigHeight, trigDepth);
        trigger.center = new Vector3(0f, topY + trigHeight * 0.5f, 0f);

        ApplyPhase(E_FirePhase.Idle, 0f);
    }

    /// <summary>화염, 불티(Embers), 경고 연기 파티클을 발판 크기에 맞춰 구성합니다.</summary>
    private void SetupFireEffects(float topY)
    {
        _fireParticleSystems.Clear();

        // 1) 외부 프리팹(fireVfxPrefab)이 할당되어 있는 경우: 통풍구를 따라 고르게 3개 배치
        if (fireVfxPrefab != null)
        {
            int emitterCount = 3;
            for (int i = 0; i < emitterCount; i++)
            {
                float t = emitterCount > 1 ? (float)i / (emitterCount - 1) : 0.5f;
                float x = Mathf.Lerp(-size.x * 0.28f, size.x * 0.28f, t);
                var vfxInst = Instantiate(fireVfxPrefab, transform);
                vfxInst.name = $"FireVfx_{i}";
                vfxInst.transform.localPosition = new Vector3(x, topY + 0.05f, 0f);
                vfxInst.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
                vfxInst.transform.localScale = new Vector3(1.15f, 1.25f, 1.15f);

                foreach (var ps in vfxInst.GetComponentsInChildren<ParticleSystem>(true))
                {
                    _fireParticleSystems.Add(ps);
                }
            }
        }
        else
        {
            // 2) 프리팹이 없을 경우: 절차적 박스 화염 파티클 시스템 자동 생성
            var mainFireGo = new GameObject("ProceduralFlames");
            mainFireGo.transform.SetParent(transform, false);
            mainFireGo.transform.localPosition = new Vector3(0f, topY + 0.05f, 0f);
            mainFireGo.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);

            var ps = mainFireGo.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.duration = 1.0f;
            main.loop = true;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 0.85f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(3.2f, 5.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.8f, 1.4f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.85f, 0.3f, 1f), new Color(1f, 0.35f, 0.05f, 1f));

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(size.x * 0.82f, size.z * 0.78f, 0.1f);

            var emission = ps.emission;
            emission.rateOverTime = 38f;

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            AnimationCurve sizeCurve = new AnimationCurve();
            sizeCurve.AddKey(0f, 0.55f);
            sizeCurve.AddKey(0.25f, 1.15f);
            sizeCurve.AddKey(0.85f, 0.45f);
            sizeCurve.AddKey(1.0f, 0.1f);
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, sizeCurve);

            var colOverLife = ps.colorOverLifetime;
            colOverLife.enabled = true;
            Gradient grad = new Gradient();
            grad.SetKeys(
                new GradientColorKey[] {
                    new GradientColorKey(new Color(1f, 0.95f, 0.6f), 0.0f),
                    new GradientColorKey(new Color(1f, 0.55f, 0.1f), 0.35f),
                    new GradientColorKey(new Color(0.9f, 0.15f, 0.03f), 0.75f),
                    new GradientColorKey(new Color(0.2f, 0.18f, 0.18f), 1.0f)
                },
                new GradientAlphaKey[] {
                    new GradientAlphaKey(0.2f, 0.0f),
                    new GradientAlphaKey(0.9f, 0.15f),
                    new GradientAlphaKey(0.8f, 0.6f),
                    new GradientAlphaKey(0.0f, 1.0f)
                }
            );
            colOverLife.color = grad;

            var rend = mainFireGo.GetComponent<ParticleSystemRenderer>();
            rend.material = GetFlameMaterial();
            _fireParticleSystems.Add(ps);
        }

        // 3) 허공으로 튀어오르는 불티(Embers / Sparks) 파티클
        var emberGo = new GameObject("FireEmbers");
        emberGo.transform.SetParent(transform, false);
        emberGo.transform.localPosition = new Vector3(0f, topY + 0.05f, 0f);
        emberGo.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);

        _emberParticles = emberGo.AddComponent<ParticleSystem>();
        var eMain = _emberParticles.main;
        eMain.duration = 1.0f;
        eMain.loop = true;
        eMain.playOnAwake = false;
        eMain.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.6f);
        eMain.startSpeed = new ParticleSystem.MinMaxCurve(4.5f, 7.5f);
        eMain.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.18f);
        eMain.startColor = new ParticleSystem.MinMaxGradient(new Color(2.5f, 1.8f, 0.5f, 1f), new Color(2.5f, 0.9f, 0.1f, 1f));

        var eShape = _emberParticles.shape;
        eShape.shapeType = ParticleSystemShapeType.Box;
        eShape.scale = new Vector3(size.x * 0.85f, size.z * 0.8f, 0.1f);

        var eEmission = _emberParticles.emission;
        eEmission.rateOverTime = 22f;

        var eRend = emberGo.GetComponent<ParticleSystemRenderer>();
        eRend.material = GetFlameMaterial();

        // 4) 예고 구간용 피어오르는 연기/열기 파티클
        var smokeGo = new GameObject("WarningSmoke");
        smokeGo.transform.SetParent(transform, false);
        smokeGo.transform.localPosition = new Vector3(0f, topY + 0.05f, 0f);
        smokeGo.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);

        _warningSmokeParticles = smokeGo.AddComponent<ParticleSystem>();
        var sMain = _warningSmokeParticles.main;
        sMain.duration = 1.0f;
        sMain.loop = true;
        sMain.playOnAwake = false;
        sMain.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.5f);
        sMain.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 1.8f);
        sMain.startSize = new ParticleSystem.MinMaxCurve(0.35f, 0.75f);
        sMain.startColor = new Color(0.25f, 0.22f, 0.22f, 0.35f);

        var sShape = _warningSmokeParticles.shape;
        sShape.shapeType = ParticleSystemShapeType.Box;
        sShape.scale = new Vector3(size.x * 0.8f, size.z * 0.75f, 0.1f);

        var sEmission = _warningSmokeParticles.emission;
        sEmission.rateOverTime = 12f;

        var sRend = smokeGo.GetComponent<ParticleSystemRenderer>();
        sRend.material = GetFlameMaterial();
    }

    private Material GetFlameMaterial()
    {
        if (flameMaterial != null) return flameMaterial;
        return beamMaterial != null ? beamMaterial : solidMaterial;
    }

    /// <summary>FBX 모델 메시를 발판 크기(size)에 맞춰 늘려 붙입니다. 모델이 없으면 false.</summary>
    private bool TryBuildModelSlab()
    {
        if (slabModel == null) return false;

        MeshFilter source = null;
        foreach (var mf in slabModel.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.sharedMesh != null) { source = mf; break; }
        }
        if (source == null) return false;

        Bounds b = source.sharedMesh.bounds;
        var go = new GameObject("FireSlab");
        go.transform.SetParent(transform, false);
        Vector3 scale = new Vector3(size.x / b.size.x, size.y / b.size.y, size.z / b.size.z);
        go.transform.localScale = scale;
        go.transform.localPosition = new Vector3(-b.center.x * scale.x, size.y * 0.5f - b.max.y * scale.y, -b.center.z * scale.z);

        go.AddComponent<MeshFilter>().sharedMesh = source.sharedMesh;
        var rend = go.AddComponent<MeshRenderer>();
        var srcRend = source.GetComponent<MeshRenderer>();
        if (srcRend != null) rend.sharedMaterials = srcRend.sharedMaterials;
        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return true;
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

        if (phase != _phase || phase != E_FirePhase.Idle)
            ApplyPhase(phase, progress);
        _phase = phase;

        // [핵심] 분출 단계 시 테두리/모서리 포함 발판 위에 안착하거나 닿은 플레이어 즉시 판정
        if (_phase == E_FirePhase.Fire && _currentFlameGrow > 0.1f)
        {
            CheckDirectPlayerContact();
        }
    }

    private void ApplyPhase(E_FirePhase phase, float progress)
    {
        bool enteredNewPhase = (phase != _prevPhase);
        _prevPhase = phase;

        switch (phase)
        {
            case E_FirePhase.Idle:
            {
                _currentFlameGrow = 0f;
                _currentFlameHeight = 0f;

                // 통풍구 냉각 상태
                if (_useModel) _vent.enabled = false;
                else Paint(_vent, new Color(0.2f, 0.17f, 0.17f, 1f), Color.black);

                // 파티클 정지
                StopAllParticles();

                // 조명 OFF
                if (_fireLight != null) _fireLight.intensity = 0f;
                break;
            }

            case E_FirePhase.Warning:
            {
                _currentFlameGrow = 0f;
                _currentFlameHeight = 0f;

                // 예고 진입 사운드 (지글거리는 예고 큐)
                if (enteredNewPhase && HSoundMng.I != null)
                {
                    HSoundMng.I.Play(SoundClipNames.LandMineTouch);
                }

                // 붉게 달아오르는 펄스 연출
                float pulse = 0.5f + 0.5f * Mathf.Sin(progress * Mathf.PI * 8f);
                _vent.enabled = true;
                Paint(_vent, Color.Lerp(new Color(0.85f, 0.22f, 0.05f), new Color(1f, 0.65f, 0.12f), pulse),
                             new Color(1.8f, 0.45f, 0.06f, 1f) * (0.6f + pulse * 0.8f));

                // 메인 화염은 끄고, 예고 연기만 방출
                StopFireParticles();
                if (_warningSmokeParticles != null && !_warningSmokeParticles.isPlaying)
                    _warningSmokeParticles.Play();

                // 조명 은은한 붉은 펄스
                if (_fireLight != null)
                {
                    _fireLight.color = new Color(1.0f, 0.35f, 0.08f);
                    _fireLight.intensity = (0.6f + 0.8f * pulse);
                }
                break;
            }

            default: // E_FirePhase.Fire
            {
                // 분출 진입 사운드 (화염 폭발)
                if (enteredNewPhase && HSoundMng.I != null)
                {
                    HSoundMng.I.Play("etfx_shoot_fireball");
                }

                // 통풍구 백열 상태
                _vent.enabled = true;
                Paint(_vent, new Color(1f, 0.85f, 0.45f, 1f), new Color(3.5f, 1.8f, 0.35f, 1f));

                // 화염 성장 곡선 (초반 급격 분출 후 일정 유지, 말기에 소멸)
                float grow = Mathf.Clamp01(progress * 7f) * (1f - Mathf.Clamp01((progress - 0.88f) / 0.12f));
                _currentFlameGrow = grow;
                _currentFlameHeight = flameHeight * grow;

                // 메인 화염 및 불티 파티클 재생
                PlayFireParticles();

                // 조명 격렬한 화염 깜빡임 (Perlin 노이즈 기반 생동감)
                if (_fireLight != null)
                {
                    float flicker = Mathf.PerlinNoise(Time.time * 24f, transform.position.x * 2.5f);
                    _fireLight.color = new Color(1.0f, 0.62f, 0.18f);
                    _fireLight.intensity = (2.2f + 1.4f * flicker) * grow;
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

    /// <summary>
    /// 발판 영역 직접 검사.
    /// CharacterController가 정적 콜라이더 위에 안착할 때 물리 트리거를 놓치는 문제를 해결하며,
    /// 테두리/모서리 안착 꼼수를 100% 감지하여 즉사시킵니다.
    /// </summary>
    private void CheckDirectPlayerContact()
    {
        if (_cachedPlayer == null || !_cachedPlayer.gameObject.activeInHierarchy)
            _cachedPlayer = HPlatformerPlayer.I != null ? HPlatformerPlayer.I : FindObjectOfType<HPlatformerPlayer>();

        if (_cachedPlayer == null || !_cachedPlayer.gameObject.activeInHierarchy)
            return;

        float topY = size.y * 0.5f;
        Vector3 footWorld = _cachedPlayer.GetFootPosition();
        Vector3 footLocal = transform.InverseTransformPoint(footWorld);

        // 발판 수평 영역 (테두리와 모서리 마진 0.52f 포함하여 완벽 밀착 감지)
        bool withinFoot = Mathf.Abs(footLocal.x) <= size.x * 0.52f && Mathf.Abs(footLocal.z) <= size.z * 0.52f;
        if (!withinFoot)
        {
            Vector3 centerLocal = transform.InverseTransformPoint(_cachedPlayer.transform.position);
            withinFoot = Mathf.Abs(centerLocal.x) <= size.x * 0.52f && Mathf.Abs(centerLocal.z) <= size.z * 0.52f;
        }

        if (withinFoot)
        {
            float flameTopLocal = topY + flameHeight * _currentFlameGrow;
            // 플레이어 발이 발판 표면 위부터 화염 꼭대기 사이에 위치하면 즉사 (뛰어넘지 못하고 닿은 상태)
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
            float topY = size.y * 0.5f;
            float flameTopWorldY = transform.position.y + topY + flameHeight * _currentFlameGrow;
            // 플레이어 발이 화염 꼭대기 이하에 닿아있으면 즉시 사망 (단, 불꽃 위로 높이 뛰어넘은 경우는 통과)
            if (player.GetFootPosition().y <= flameTopWorldY)
            {
                TriggerBurnDeath(player);
            }
        }
    }

    private void TriggerBurnDeath(HPlatformerPlayer player)
    {
        if (HSoundMng.I != null)
        {
            HSoundMng.I.Play("etfx_explosion_lava");
        }
        KillPlayer(player, "불길에 휩싸였습니다");
    }

    public override void ResetObject()
    {
        _phase = E_FirePhase.Idle;
        _prevPhase = E_FirePhase.Idle;
        _currentFlameGrow = 0f;
        _currentFlameHeight = 0f;
        StopAllParticles();
        if (_fireLight != null) _fireLight.intensity = 0f;
        if (_vent != null) ApplyPhase(E_FirePhase.Idle, 0f);
    }
}

using UnityEngine;

/// <summary>
/// 제2챕터(고대숲) 전용 독포자 간헐천 함정.
/// [Idle -> Warning(>=0.65s 보라빛 맥동 예고) -> Erupt(독포자 기둥 분출)] 주기로 작동하며,
/// Erupt 구간에서만 치명상 판정이 활성화됩니다. 'PurifyWind' 카드로 정화 가능합니다.
/// </summary>
public class HForestSporeVent : HStageObject, IForestPurifiable
{
    private enum E_SporePhase
    {
        Idle,
        Warning,
        Erupt
    }

    [Header("[독포자 간헐천 설정]")]
    public float idleSeconds = 1.9f;
    public float warningSeconds = 0.78f;
    public float eruptSeconds = 1.25f;
    public float timeOffset = 0f;
    public float hazardRadius = 0.95f;
    public float plumeHeight = 2.4f;

    private E_SporePhase _phase = E_SporePhase.Idle;
    private bool _isPurified;
    private Transform _visualRoot;
    private Renderer _capRenderer;
    private Renderer _plumeRenderer;
    private ParticleSystem _sporeParticles;
    private SphereCollider _killTrigger;
    private MaterialPropertyBlock _propBlock;

    private PuzzleInteractableObject _ridePlatform;
    private Collider _rideCollider;
    private bool _hasRidePlatform;
    private Vector3 _localOffset;
    private Vector3 _initialPlatScale = Vector3.one;
    private float _surfaceOffset = 0.02f;
    private Vector3 _startPos;
    private bool _hasStartPos;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    private static readonly Color CalmCapColor = new Color(0.36f, 0.31f, 0.48f, 1f);
    private static readonly Color WarnCapColor = new Color(0.68f, 0.34f, 0.72f, 1f);
    private static readonly Color EruptCapColor = new Color(0.78f, 0.24f, 0.74f, 1f);
    private static readonly Color PurifiedCapColor = new Color(0.38f, 0.66f, 0.56f, 1f);

    public bool IsPurified => _isPurified;

    private void Awake()
    {
        EnsureStartPos();
        EnsureBaseMaterials();
        _propBlock = new MaterialPropertyBlock();
        BuildVisuals();
        EnsureTrigger();
        TryBindRidePlatform();
        ApplyPhase(E_SporePhase.Idle, 0f);
    }

    private void Start()
    {
        if (!_hasRidePlatform) TryBindRidePlatform();
    }

    private void EnsureStartPos()
    {
        if (_hasStartPos) return;
        _startPos = transform.position;
        _hasStartPos = true;
    }

    private void BuildVisuals()
    {
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            var ch = transform.GetChild(i).gameObject;
            if (Application.isPlaying) Destroy(ch);
            else DestroyImmediate(ch);
        }

        _visualRoot = new GameObject("Visual").transform;
        _visualRoot.SetParent(transform, false);

        Material stoneMat = Resources.Load<Material>("Materials/Forest/Palette/M_Forest_StoneDark") ?? solidMaterial;
        Material barkMat = Resources.Load<Material>("Materials/Forest/Palette/M_Forest_BarkWarm") ?? stoneMat;

        // 이끼 낀 화구 돌 테두리
        var rim = CreatePart(PrimitiveType.Cylinder, "VentRim", _visualRoot, new Vector3(0f, 0.12f, 0f), new Vector3(1.45f, 0.12f, 1.45f), false);
        if (stoneMat != null) rim.sharedMaterial = stoneMat;

        // 중심 버섯 대와 분화구 갓
        var stem = CreatePart(PrimitiveType.Cylinder, "SporeStem", _visualRoot, new Vector3(0f, 0.30f, 0f), new Vector3(0.56f, 0.26f, 0.56f), false);
        if (barkMat != null) stem.sharedMaterial = barkMat;

        _capRenderer = CreatePart(PrimitiveType.Sphere, "SporeCap", _visualRoot, new Vector3(0f, 0.52f, 0f), new Vector3(1.18f, 0.42f, 1.18f), false);
        if (solidMaterial != null) _capRenderer.sharedMaterial = solidMaterial;

        // 분출 시 올라오는 반투명 독포자 기둥
        _plumeRenderer = CreatePart(PrimitiveType.Cylinder, "SporePlume", _visualRoot, new Vector3(0f, plumeHeight * 0.5f, 0f), new Vector3(hazardRadius * 1.4f, plumeHeight * 0.5f, hazardRadius * 1.4f), false);
        var glowMat = HVfxManager.GetGlowMaterial() ?? beamMaterial;
        if (glowMat != null) _plumeRenderer.sharedMaterial = glowMat;
        _plumeRenderer.enabled = false;

        // 포자 파티클
        var psGo = new GameObject("SporeParticles");
        psGo.transform.SetParent(_visualRoot, false);
        psGo.transform.localPosition = new Vector3(0f, 0.55f, 0f);
        _sporeParticles = psGo.AddComponent<ParticleSystem>();
        var main = _sporeParticles.main;
        main.loop = true;
        main.startLifetime = 0.85f;
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.8f, 3.2f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.38f);
        main.startColor = new Color(0.76f, 0.40f, 0.84f, 0.72f);
        var shape = _sporeParticles.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 16f;
        shape.radius = 0.38f;
        var emission = _sporeParticles.emission;
        emission.rateOverTime = 0f;
        var psr = psGo.GetComponent<ParticleSystemRenderer>();
        if (psr != null && HVfxManager.GetGlowMaterial() != null)
        {
            psr.sharedMaterial = HVfxManager.GetGlowMaterial();
            psr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }

    private void EnsureTrigger()
    {
        var existing = GetComponent<SphereCollider>();
        _killTrigger = existing != null ? existing : gameObject.AddComponent<SphereCollider>();
        _killTrigger.isTrigger = true;
        _killTrigger.radius = hazardRadius;
        _killTrigger.center = new Vector3(0f, 0.85f, 0f);
        _killTrigger.enabled = false;
    }

    private void TryBindRidePlatform()
    {
        if (_hasRidePlatform) return;
        Physics.SyncTransforms();
        if (Physics.Raycast(_startPos + Vector3.up * 1.2f, Vector3.down, out RaycastHit hit, 3.5f, Physics.AllLayers, QueryTriggerInteraction.Ignore))
        {
            var plat = hit.collider.GetComponent<PuzzleInteractableObject>() ?? hit.collider.GetComponentInParent<PuzzleInteractableObject>();
            if (plat != null)
            {
                _ridePlatform = plat;
                _rideCollider = plat.GetComponent<Collider>() ?? hit.collider;
                _localOffset = _startPos - plat.transform.position;
                _initialPlatScale = plat.transform.lossyScale;
                _surfaceOffset = Mathf.Max(0f, _startPos.y - hit.point.y);
                _hasRidePlatform = true;
            }
        }
    }

    private void LateUpdate()
    {
        if (_hasRidePlatform && _ridePlatform != null)
        {
            Vector3 curScale = _ridePlatform.transform.lossyScale;
            Vector3 scaleRatio = new Vector3(
                Mathf.Abs(_initialPlatScale.x) > 0.001f ? curScale.x / _initialPlatScale.x : 1f,
                1f,
                Mathf.Abs(_initialPlatScale.z) > 0.001f ? curScale.z / _initialPlatScale.z : 1f);
            Vector3 pos = _ridePlatform.transform.position + Vector3.Scale(_localOffset, scaleRatio);
            float topY = _rideCollider != null ? _rideCollider.bounds.max.y : _ridePlatform.transform.position.y + curScale.y * 0.5f;
            pos.y = topY + _surfaceOffset;
            transform.position = pos;
        }
    }

    private void Update()
    {
        if (_isPurified) return;

        float warn = Mathf.Max(0.65f, warningSeconds);
        float cycle = Mathf.Max(0.5f, idleSeconds) + warn + Mathf.Max(0.4f, eruptSeconds);
        float t = Mathf.Repeat(Time.time + timeOffset, cycle);

        if (t < idleSeconds)
        {
            ApplyPhase(E_SporePhase.Idle, t / Mathf.Max(0.1f, idleSeconds));
        }
        else if (t < idleSeconds + warn)
        {
            ApplyPhase(E_SporePhase.Warning, (t - idleSeconds) / warn);
        }
        else
        {
            ApplyPhase(E_SporePhase.Erupt, (t - idleSeconds - warn) / Mathf.Max(0.1f, eruptSeconds));
        }
    }

    private void ApplyPhase(E_SporePhase phase, float normalized)
    {
        _phase = phase;
        if (_killTrigger != null)
            _killTrigger.enabled = (phase == E_SporePhase.Erupt) && !_isPurified;

        Color capCol = CalmCapColor;
        Color emissive = Color.black;
        float capPulse = 1f;

        if (_isPurified)
        {
            capCol = PurifiedCapColor;
            emissive = PurifiedCapColor * 0.35f;
        }
        else if (phase == E_SporePhase.Warning)
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(normalized * Mathf.PI * 6f);
            capCol = Color.Lerp(CalmCapColor, WarnCapColor, 0.5f + 0.5f * pulse);
            emissive = WarnCapColor * (0.4f + 0.6f * pulse);
            capPulse = 1f + 0.12f * pulse;
        }
        else if (phase == E_SporePhase.Erupt)
        {
            capCol = EruptCapColor;
            emissive = EruptCapColor * 0.85f;
            capPulse = 1.16f;
        }

        if (_capRenderer != null)
        {
            _capRenderer.transform.localScale = new Vector3(1.18f * capPulse, 0.42f, 1.18f * capPulse);
            _capRenderer.GetPropertyBlock(_propBlock);
            _propBlock.SetColor(BaseColorId, capCol);
            _propBlock.SetColor(ColorId, capCol);
            _propBlock.SetColor(EmissionColorId, emissive);
            _capRenderer.SetPropertyBlock(_propBlock);
        }

        if (_plumeRenderer != null)
        {
            bool showPlume = !_isPurified && phase == E_SporePhase.Erupt;
            _plumeRenderer.enabled = showPlume;
            if (showPlume)
            {
                _plumeRenderer.GetPropertyBlock(_propBlock);
                _propBlock.SetColor(BaseColorId, new Color(0.70f, 0.36f, 0.82f, 0.42f));
                _propBlock.SetColor(ColorId, new Color(0.70f, 0.36f, 0.82f, 0.42f));
                _propBlock.SetColor(EmissionColorId, new Color(0.60f, 0.25f, 0.72f, 1f));
                _plumeRenderer.SetPropertyBlock(_propBlock);
            }
        }

        if (_sporeParticles != null)
        {
            var emission = _sporeParticles.emission;
            var main = _sporeParticles.main;
            if (_isPurified)
            {
                emission.rateOverTime = 4f;
                main.startSpeed = 0.45f;
                main.startColor = new Color(0.65f, 0.94f, 0.80f, 0.55f);
            }
            else if (phase == E_SporePhase.Warning)
            {
                emission.rateOverTime = 12f;
                main.startSpeed = 1.1f;
                main.startColor = new Color(0.76f, 0.46f, 0.86f, 0.60f);
            }
            else if (phase == E_SporePhase.Erupt)
            {
                emission.rateOverTime = 36f;
                main.startSpeed = 3.2f;
                main.startColor = new Color(0.78f, 0.34f, 0.82f, 0.78f);
            }
            else
            {
                emission.rateOverTime = 2f;
                main.startSpeed = 0.5f;
            }
        }
    }

    private void OnTriggerStay(Collider other)
    {
        if (_isPurified || _phase != E_SporePhase.Erupt) return;
        if (TryGetPlayer(other, out var player))
        {
            KillPlayer(player, "독포자 연기에 중독되었습니다", HPlatformerPlayer.EDeathCause.Spike, transform.position);
        }
    }

    public bool TryPurify(Vector3 sourcePos)
    {
        if (_isPurified) return false;
        _isPurified = true;
        ApplyPhase(E_SporePhase.Idle, 0f);
        return true;
    }

    public void RestoreFromPurify()
    {
        if (!_isPurified) return;
        _isPurified = false;
        ApplyPhase(E_SporePhase.Idle, 0f);
    }

    public override void ResetObject()
    {
        base.ResetObject();
        _isPurified = false;
        EnsureStartPos();
        if (!_hasRidePlatform)
            transform.position = _startPos;
        ApplyPhase(E_SporePhase.Idle, 0f);
    }
}

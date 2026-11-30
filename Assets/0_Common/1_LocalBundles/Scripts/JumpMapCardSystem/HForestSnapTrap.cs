using UnityEngine;

/// <summary>
/// 제2챕터(고대숲) 전용 식충식물·가시덤불 덫.
/// 플레이어 접근 시 0.70초 경고 떨림 후 턱을 강하게 닫아 뭅니다. 'PurifyWind' 카드로 순화할 수 있습니다.
/// </summary>
public class HForestSnapTrap : HStageObject, IForestPurifiable
{
    private enum E_SnapState
    {
        Open,
        Warning,
        Snapped,
        Cooldown
    }

    [Header("[식충식물 덫 설정]")]
    public float detectRadius = 2.25f;
    public float warningSeconds = 0.72f;
    public float snapHoldSeconds = 0.55f;
    public float cooldownSeconds = 1.15f;

    private E_SnapState _state = E_SnapState.Open;
    private float _stateTimer;
    private bool _isPurified;

    private Transform _leftJawPivot;
    private Transform _rightJawPivot;
    private Renderer _lureRenderer;
    private SphereCollider _biteTrigger;
    private MaterialPropertyBlock _propBlock;

    private PuzzleInteractableObject _ridePlatform;
    private Collider _rideCollider;
    private bool _hasRidePlatform;
    private Vector3 _localOffset;
    private Vector3 _initialPlatScale = Vector3.one;
    private float _surfaceOffset = 0.02f;
    private Vector3 _startPos;
    private bool _hasStartPos;
    private HPlatformerPlayer _cachedPlayer;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    public bool IsPurified => _isPurified;

    private void Awake()
    {
        EnsureStartPos();
        EnsureBaseMaterials();
        _propBlock = new MaterialPropertyBlock();
        BuildVisuals();
        EnsureTrigger();
        TryBindRidePlatform();
        SetJawAngle(58f);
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

        Material foliageMat = Resources.Load<Material>("Materials/Forest/Palette/M_Forest_FoliageDeep") ?? solidMaterial;
        Material trimMat = Resources.Load<Material>("Materials/Forest/Palette/M_Forest_FoliageBright") ?? foliageMat;
        Material toothMat = Resources.Load<Material>("Materials/Forest/Palette/M_Forest_Cream") ?? solidMaterial;

        var calyx = CreatePart(PrimitiveType.Cylinder, "CalyxBase", transform, new Vector3(0f, 0.06f, 0f), new Vector3(1.55f, 0.06f, 1.55f), false);
        if (foliageMat != null) calyx.sharedMaterial = foliageMat;

        _lureRenderer = CreatePart(PrimitiveType.Sphere, "LureOrb", transform, new Vector3(0f, 0.16f, 0f), new Vector3(0.32f, 0.22f, 0.32f), false);
        if (solidMaterial != null) _lureRenderer.sharedMaterial = solidMaterial;

        _leftJawPivot = new GameObject("LeftJawPivot").transform;
        _leftJawPivot.SetParent(transform, false);
        _leftJawPivot.localPosition = new Vector3(-0.08f, 0.12f, 0f);
        BuildJawHalf(_leftJawPivot, -1f, trimMat, toothMat);

        _rightJawPivot = new GameObject("RightJawPivot").transform;
        _rightJawPivot.SetParent(transform, false);
        _rightJawPivot.localPosition = new Vector3(0.08f, 0.12f, 0f);
        BuildJawHalf(_rightJawPivot, 1f, trimMat, toothMat);
    }

    private void BuildJawHalf(Transform pivot, float sideSign, Material jawMat, Material toothMat)
    {
        var leaf = CreatePart(PrimitiveType.Cube, "JawBlade", pivot, new Vector3(sideSign * 0.42f, 0.06f, 0f), new Vector3(0.84f, 0.10f, 1.18f), false);
        if (jawMat != null) leaf.sharedMaterial = jawMat;

        for (int i = -1; i <= 1; i++)
        {
            var thorn = CreatePart(PrimitiveType.Cylinder, $"Thorn_{i}", pivot, new Vector3(sideSign * 0.72f, 0.20f, i * 0.36f), new Vector3(0.09f, 0.14f, 0.09f), false);
            thorn.transform.localRotation = Quaternion.Euler(0f, 0f, sideSign * 22f);
            if (toothMat != null) thorn.sharedMaterial = toothMat;
        }
    }

    private void EnsureTrigger()
    {
        var existing = GetComponent<SphereCollider>();
        _biteTrigger = existing != null ? existing : gameObject.AddComponent<SphereCollider>();
        _biteTrigger.isTrigger = true;
        _biteTrigger.radius = 0.85f;
        _biteTrigger.center = new Vector3(0f, 0.45f, 0f);
        _biteTrigger.enabled = false;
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
        if (_isPurified)
        {
            SetJawAngle(8f);
            UpdateLureColor(new Color(0.45f, 0.80f, 0.65f, 1f), new Color(0.25f, 0.55f, 0.45f, 1f));
            return;
        }

        if (_cachedPlayer == null) _cachedPlayer = HPlatformerPlayer.I;

        switch (_state)
        {
            case E_SnapState.Open:
                SetJawAngle(58f + Mathf.Sin(Time.time * 2.2f) * 3f);
                UpdateLureColor(new Color(0.84f, 0.72f, 0.34f, 1f), new Color(0.35f, 0.28f, 0.08f, 1f));
                if (_cachedPlayer != null && !_cachedPlayer.IsDying)
                {
                    float d = Vector3.Distance(_cachedPlayer.transform.position, transform.position);
                    if (d <= detectRadius)
                    {
                        _state = E_SnapState.Warning;
                        _stateTimer = Mathf.Max(0.65f, warningSeconds);
                    }
                }
                break;

            case E_SnapState.Warning:
                _stateTimer -= Time.deltaTime;
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 24f);
                SetJawAngle(64f + pulse * 8f);
                UpdateLureColor(new Color(0.92f, 0.42f, 0.32f, 1f), new Color(0.85f, 0.25f, 0.15f, 1f) * (0.45f + 0.55f * pulse));
                if (_stateTimer <= 0f)
                {
                    _state = E_SnapState.Snapped;
                    _stateTimer = snapHoldSeconds;
                    if (_biteTrigger != null) _biteTrigger.enabled = true;
                    SetJawAngle(8f);
                }
                break;

            case E_SnapState.Snapped:
                _stateTimer -= Time.deltaTime;
                SetJawAngle(8f);
                UpdateLureColor(new Color(0.86f, 0.28f, 0.28f, 1f), new Color(0.65f, 0.12f, 0.12f, 1f));
                if (_stateTimer <= 0f)
                {
                    if (_biteTrigger != null) _biteTrigger.enabled = false;
                    _state = E_SnapState.Cooldown;
                    _stateTimer = cooldownSeconds;
                }
                break;

            case E_SnapState.Cooldown:
                _stateTimer -= Time.deltaTime;
                float t = 1f - Mathf.Clamp01(_stateTimer / Mathf.Max(0.1f, cooldownSeconds));
                SetJawAngle(Mathf.Lerp(8f, 58f, t));
                if (_stateTimer <= 0f)
                {
                    _state = E_SnapState.Open;
                }
                break;
        }
    }

    private void SetJawAngle(float openDeg)
    {
        if (_leftJawPivot != null) _leftJawPivot.localRotation = Quaternion.Euler(0f, 0f, -openDeg);
        if (_rightJawPivot != null) _rightJawPivot.localRotation = Quaternion.Euler(0f, 0f, openDeg);
    }

    private void UpdateLureColor(Color col, Color emission)
    {
        if (_lureRenderer == null) return;
        _lureRenderer.GetPropertyBlock(_propBlock);
        _propBlock.SetColor(BaseColorId, col);
        _propBlock.SetColor(ColorId, col);
        _propBlock.SetColor(EmissionColorId, emission);
        _lureRenderer.SetPropertyBlock(_propBlock);
    }

    private void OnTriggerStay(Collider other)
    {
        if (_isPurified || _state != E_SnapState.Snapped) return;
        if (TryGetPlayer(other, out var player))
        {
            KillPlayer(player, "식충식물 덫에 물렸습니다", HPlatformerPlayer.EDeathCause.Spike, transform.position);
        }
    }

    public bool TryPurify(Vector3 sourcePos)
    {
        if (_isPurified) return false;
        _isPurified = true;
        if (_biteTrigger != null) _biteTrigger.enabled = false;
        _state = E_SnapState.Open;
        SetJawAngle(8f);
        return true;
    }

    public void RestoreFromPurify()
    {
        if (!_isPurified) return;
        _isPurified = false;
        _state = E_SnapState.Open;
        SetJawAngle(58f);
    }

    public override void ResetObject()
    {
        base.ResetObject();
        _isPurified = false;
        _state = E_SnapState.Open;
        _stateTimer = 0f;
        if (_biteTrigger != null) _biteTrigger.enabled = false;
        SetJawAngle(58f);
        EnsureStartPos();
        if (!_hasRidePlatform)
            transform.position = _startPos;
    }
}

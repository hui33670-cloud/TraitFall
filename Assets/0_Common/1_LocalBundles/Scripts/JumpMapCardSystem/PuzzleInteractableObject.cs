using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using TMPro;

/// <summary>
/// 카드를 드래그 & 드롭하여 능력을 부여받는 퍼즐 오브젝트.
/// 1발판 1능력 엄수. 머리 위에 카메라를 정면으로 바라보는 3D 빌보드 가이드 마커를 표시하여
/// 어떤 발판에 능력을 넣을 수 있는지 한눈에 알 수 있도록 합니다.
/// </summary>
[RequireComponent(typeof(Collider))]
public class PuzzleInteractableObject : MonoBehaviour
{
    [Header("[기본 상태]")]
    public bool startWithTrait = false;
    public E_CardEffect defaultTrait = E_CardEffect.Jump;

    [Header("[세로축 엘리베이터 (Float)]")]
    public float floatHeight = 5.0f;
    public float floatSpeed = 2.5f;

    [Header("[점프 / 슈퍼 바운스 (Jump / SuperBounce)]")]
    public float playerBounceForce = 18.5f;
    public float playerSuperBounceForce = 23.5f;
    public float visualSquashAmount = 0.42f;

    [Header("[확장 다리 (Scale)]")]
    public Vector3 scaleMultiplier = new Vector3(2.6f, 1.0f, 2.6f);
    public float scaleSpeed = 4.0f;

    [Header("[회전 다리 (Rotate)]")]
    public float rotateSpeed = 40.0f;

    [Header("[부스터 (Conveyor)]")]
    public float conveyorSpeed = 12.0f;
    public Vector3 conveyorDirection = Vector3.forward;

    [Header("[워프 포탈 (Teleport)]")]
    [Tooltip("수동 지정 시 이 발판으로 1:1 순간이동 (미지정 시 골 방향 다음 발판으로 자동 스마트 탐색)")]
    public PuzzleInteractableObject targetTeleportPlatform;
    public Vector3 teleportOffset = new Vector3(5.0f, 1.5f, 5.0f);
    private float _teleportCooldown = 0f;
    private float _catapultCooldown = 0f;
    private float _bounceCooldown = 0f;

    // Phase 1 능동 조작 상태 (Jump 차지, SuperBounce 방향 슬링, Catapult 조준 발사, Teleport 그림자 치환)
    private static PuzzleInteractableObject _activeInteractivePlatform;
    private bool _isBounceCharging = false;
    private float _bounceChargeTimer = 0f;
    private Vector3 _slimeAimDir = Vector3.forward;
    private bool _isCatapultAiming = false;
    private float _catapultAimTimer = 0f;
    private bool _isShadowActive = false;
    private float _shadowTimer = 0f;
    private Vector3 _shadowPos;
    private Vector3 _shadowVel;
    private bool _shadowLanded = false;
    private GameObject _shadowCloneObj;

    public static bool TryHandleActiveTraitJumpInput(HPlatformerPlayer player)
    {
        var active = _activeInteractivePlatform;
        if (active == null || !active.isActiveAndEnabled || player == null)
            return false;

        switch (active._currentTrait)
        {
            case E_CardEffect.Teleport:
                if (active._isShadowActive)
                {
                    active.ExecuteShadowSwap(player);
                    return true;
                }
                break;

            case E_CardEffect.Catapult:
                if (active._isCatapultAiming && player.GetCurrentStandingPlatform() == active)
                {
                    active.FireAimedCatapult(player);
                    return true;
                }
                break;

            case E_CardEffect.SuperBounce:
                if (active._isBounceCharging && player.GetCurrentStandingPlatform() == active)
                {
                    active.FireSlimeSling(player);
                    return true;
                }
                break;

            case E_CardEffect.Jump:
                if (active._isBounceCharging && player.GetCurrentStandingPlatform() == active)
                {
                    active.FireJumpCharge(player, fromManualJump: true);
                    return true;
                }
                break;

            case E_CardEffect.Conveyor:
                if (player.GetCurrentStandingPlatform() == active && active.IsPlayerNearConveyorEnd(player))
                {
                    active.FireConveyorEndJump(player);
                    return true;
                }
                break;
        }
        return false;
    }

    [Header("[시각 피드백 색상]")]
    public Color normalColor = Color.white;
    public Color hoverValidColor = new Color(1.0f, 1.0f, 0.3f, 1.0f);
    public Color hoverDenyColor = new Color(1.0f, 0.25f, 0.25f, 1.0f);
    public Color jumpColor = new Color(0.2f, 0.85f, 0.35f, 1.0f);
    public Color scaleColor = new Color(1.0f, 0.6f, 0.15f, 1.0f);
    public Color floatColor = new Color(0.75f, 0.35f, 0.95f, 1.0f);
    public Color superBounceColor = new Color(1.0f, 0.85f, 0.1f, 1.0f);
    public Color rotateColor = new Color(0.95f, 0.45f, 0.15f, 1.0f);
    public Color conveyorColor = new Color(0.1f, 0.95f, 0.85f, 1.0f);
    public Color teleportColor = new Color(0.9f, 0.25f, 0.9f, 1.0f);
    public Color catapultColor = new Color(1.0f, 0.45f, 0.1f, 1.0f);
    public Color magnetColor = new Color(0.1f, 0.65f, 1.0f, 1.0f);
    public Color bridgeColor = new Color(0.35f, 1.0f, 0.6f, 1.0f);
    public Color updraftColor = new Color(0.7f, 0.95f, 1.0f, 1.0f);
    public Color safetyNetColor = new Color(1.0f, 0.92f, 0.15f, 1.0f);
    public Color slowColor = new Color(1.0f, 0.55f, 0.1f, 1.0f);
    public Color vineZipColor = new Color(0.32f, 0.72f, 0.38f, 1.0f);
    public Color sporeFloatColor = new Color(0.46f, 0.78f, 0.84f, 1.0f);
    public Color purifyWindColor = new Color(0.60f, 0.88f, 0.72f, 1.0f);
    public Color vineLadderColor = new Color(0.42f, 0.66f, 0.34f, 1.0f);
    public Color amberShieldColor = new Color(0.86f, 0.68f, 0.28f, 1.0f);
    [Header("[슬라임 특성 머티리얼]")]
    [Tooltip("슬라임(Jump) 특성 적용 시 전환될 머티리얼 (비어있으면 Assets/Jong/MT_Slime.mat 자동 로드)")]
    public Material slimeMaterial;
    private Material _originalMaterial;
    private MeshFilter _meshFilter;

    [Header("[신규 특성 설정]")]
    public float catapultForwardSpeed = 16.5f;
    public float catapultUpwardForce = 17.5f;
    private Vector3 _catapultLaunchDir = Vector3.forward;
    public float magnetRadius = 6.0f;
    public float magnetPullSpeed = 9.0f;
    public float updraftHeight = 7.0f;
    public float updraftSpeed = 8.0f;

    // 동적 생성 오브젝트 추적 (재시작 시 회수)
    private readonly List<GameObject> _spawnedBridgeBlocks = new List<GameObject>();
    private GameObject _spawnedSafetyNet = null;
    private GameObject _spawnedBeacon = null;
    private GameObject _spawnedMagnetRing = null;
    private GameObject _spawnedCatapultRig = null;
    private GameObject _spawnedVineZipRoot = null;
    private Transform _vineZipPulley = null;
    private GameObject _spawnedSporeCluster = null;
    private GameObject _spawnedPurifyRing = null;
    private GameObject _spawnedVineLadderRoot = null;
    private GameObject _spawnedAmberRig = null;
    private GameObject _spawnedUpdraftRig = null;
    private readonly List<IForestPurifiable> _purifiedHazards = new List<IForestPurifiable>();
    private float _purifyBoostCooldown = 0f;
    private float _amberStepCooldown = 0f;
    // 서 있는 동안 반복 발동하지 않도록 발판에 올라설 때 1회만 발동 (발판을 떠나면 해제)
    private bool _isForestStepLatched = false;
    private float _floatFuel = 4.0f;
    private float _floatIdleReturnTimer = 0f;
    private bool _isFloatPilotActive = false;
    private int _scaleExtensionCount = 0;
    private float _scaleExtendCooldown = 0f;
    private readonly List<GameObject> _spawnedScaleSlabs = new List<GameObject>();
    private Transform _catapultCradle = null;
    private readonly List<Transform> _catapultPistons = new List<Transform>();
    private readonly List<Renderer> _catapultChevronRenderers = new List<Renderer>();
    private static Material _sharedChevronMat = null;
    private Light _catapultPointLight = null;
    private float _playerDepartedCooldown = 0f;
    private bool _hasPlayerVisited = false;
    private float _lastMagnetSoundTime = -999f;
    private float _lastUpdraftSoundTime = -999f;
    private const float FieldSoundCooldown = 0.9f;
    // 부스터가 조준할 가장 가까운 이웃 발판 (매 프레임 위치만 갱신)
    private PuzzleInteractableObject _conveyorTargetPlatform;
    public PuzzleInteractableObject ConveyorTargetPlatform => _conveyorTargetPlatform;

    [Header("[상태]")]
    [SerializeField] private bool _hasTrait = false;
    [SerializeField] private E_CardEffect _currentTrait;
    [System.NonSerialized] private CardData _assignedCard;
    public bool HasTrait => _hasTrait;
    public E_CardEffect CurrentTrait => _currentTrait;
    public CardData AssignedCard
    {
        get => _hasTrait ? _assignedCard : null;
        private set => _assignedCard = value;
    }

    /// <summary>
    /// 발판이 현재 실시간으로 위치나 높이가 변하는 동적 무빙 발판인지 여부.
    /// 항상 스스로 움직이는 발판(HMovingBlock)은 이 프로퍼티를 override해서 항상 true를 반환합니다.
    /// </summary>
    public virtual bool IsMovingPlatform
    {
        get
        {
            if (!_hasTrait) return false;
            return _currentTrait == E_CardEffect.Float
                || _currentTrait == E_CardEffect.Rotate;
        }
    }

    /// <summary>
    /// 플레이어가 이 발판 위에 안전하게 서 있을 수 있는 상단 중심 위치 반환
    /// </summary>
    public Vector3 GetSafeStandingPosition()
    {
        Collider col = GetComponent<Collider>();
        if (col != null)
        {
            Bounds b = col.bounds;
            return new Vector3(b.center.x, b.max.y + 0.1f, b.center.z);
        }
        return transform.position + Vector3.up * (transform.localScale.y * 0.5f + 0.1f);
    }

    /// <summary>
    /// 출발지(fromPos)에서 이 발판을 향해 도약/발사할 때, 모바일에서도 안정적으로 안착하도록
    /// 발판 중심부(넓은 광장만 진입 방향 0.30m 이내 미세 보정)를 목표 좌표로 산출합니다.
    /// </summary>
    public Vector3 GetSafeEntryLandingPosition(Vector3 fromPos)
    {
        Vector3 center = GetSafeStandingPosition();
        Collider col = GetComponent<Collider>();
        if (col == null) return center;

        Bounds b = col.bounds;
        Vector3 toSource = fromPos - center;
        toSource.y = 0f;
        if (toSource.sqrMagnitude < 0.04f) return center;

        Vector3 dirToSource = toSource.normalized;
        float radius = Mathf.Abs(dirToSource.x) * b.extents.x + Mathf.Abs(dirToSource.z) * b.extents.z;
        // 일반 발판(반경 2m 내외)은 정중앙(offset=0)을 조준하고, 6m 이상 광장만 진입 방향으로 최대 0.30m 보정
        float centerBias = Mathf.Clamp(radius - 1.85f, 0f, 0.30f);
        Vector3 landingPos = center + dirToSource * centerBias;
        landingPos.y = b.max.y + 0.1f;
        return landingPos;
    }

    // 내부 원점 캐시
    private Vector3 _basePosition;
    private Vector3 _initialScale;
    private Quaternion _initialRotation;
    private Vector3 _targetScale;
    private Renderer _renderer;
    private MaterialPropertyBlock _propBlock;
    private bool _isHovered = false;
    private CardData _hoveredCard = null;

    // 자연스러운 물리 타이머
    private float _floatCycleTimer = 0f;
    private float _squashTimer = 0f;
    private bool _playerRiding = false;

    // 공용 스크린 오버레이 호버 배지 (배치 가능 / 배치 불가)
    private static PuzzleInteractableObject _activeHoveredPlatform;
    private static GameObject _sharedHoverCanvasObj;
    private static RectTransform _sharedHoverCanvasRect;
    private static RectTransform _sharedHoverBadgeRect;
    private static UnityEngine.UI.Image _sharedHoverBadgeBg;
    private static UnityEngine.UI.Image _sharedHoverBadgeIcon;
    private static TextMeshProUGUI _sharedHoverText;
    [System.NonSerialized] protected Collider _cachedCollider;
    private static Sprite _cachedHoverValidSpr;
    private static Sprite _cachedHoverDenySpr;
    private static Sprite _cachedHoverArrowSpr;
    private static Sprite _cachedHoverWarnSpr;

    public static readonly List<PuzzleInteractableObject> AllPlatforms = new List<PuzzleInteractableObject>();

    private static TMP_FontAsset _cachedGuideFont;
    private static Material _cachedDefaultBrickMat;
    private static int _stageCacheVersion = 1;
    private static int _sceneCacheVersion = -1;
    private static HStageMarker[] _cachedMarkers;
    private static HStageObject[] _cachedStageTraps;
    private static HLadder[] _cachedLadders;
    private static HJumpMapGoal[] _cachedGoals;
    private static bool _hasPrewarmedCardAssets = false;

    private Transform _cachedNextStone;
    private int _cachedNextStoneVersion = -1;

    /// <summary>
    /// 스테이지 전환/재배치 시 발판·마커·함정·사다리·골 정적 캐시를 무효화합니다.
    /// </summary>
    public static void InvalidateStageCaches()
    {
        _stageCacheVersion++;
        _sceneCacheVersion = -1;
        _cachedMarkers = null;
        _cachedStageTraps = null;
        _cachedLadders = null;
        _cachedGoals = null;
    }

    private static void EnsureSceneCaches()
    {
        if (_sceneCacheVersion == _stageCacheVersion &&
            _cachedMarkers != null &&
            _cachedStageTraps != null &&
            _cachedLadders != null &&
            _cachedGoals != null)
        {
            return;
        }

        _cachedMarkers = FindObjectsByType<HStageMarker>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        _cachedStageTraps = FindObjectsByType<HStageObject>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        _cachedLadders = FindObjectsByType<HLadder>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        _cachedGoals = FindObjectsByType<HJumpMapGoal>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        _sceneCacheVersion = _stageCacheVersion;
    }

    private static TMP_FontAsset LoadGuideFont()
    {
        if (_cachedGuideFont == null)
        {
            _cachedGuideFont = Resources.Load<TMP_FontAsset>("Fonts/Malgun_Clean_SDF");
            if (_cachedGuideFont == null)
                _cachedGuideFont = Resources.Load<TMP_FontAsset>("Fonts & Materials/Maplestory Bold SDF");
            if (_cachedGuideFont != null && _cachedGuideFont.atlasPopulationMode == AtlasPopulationMode.Dynamic)
            {
                _cachedGuideFont.TryAddCharacters(
                    "특성바운스슈퍼확장회전부스터워프포탈투석기자석부유다리상승기류안전망감속감염해제진입불가",
                    out _);
            }
        }
        return _cachedGuideFont;
    }

    private static Material LoadDefaultBrickMaterial()
    {
        if (_cachedDefaultBrickMat == null)
        {
            _cachedDefaultBrickMat = Resources.Load<Material>("Materials/M_DungeonBrickPlatform");
            if (_cachedDefaultBrickMat == null)
            {
#if UNITY_EDITOR
                _cachedDefaultBrickMat = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/0_Common/1_LocalBundles/Materials/M_DungeonBrickPlatform.mat");
                if (_cachedDefaultBrickMat == null)
                    _cachedDefaultBrickMat = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/0_Common/1_LocalBundles/Materials/MT_JumpPlatform.mat");
#endif
            }
        }
        return _cachedDefaultBrickMat;
    }

    /// <summary>
    /// 4_GameScene 진입 시 카드 호버/설치에 필요한 폰트, 머티리얼, VFX, 사운드 및 셰이더 PSO를 사전 예열합니다.
    /// </summary>
    public static void PrewarmCardAssets(Camera cam)
    {
        EnsureSceneCaches();
        LoadGuideFont();
        LoadDefaultBrickMaterial();
        HVfxManager.EnsureResources();

        foreach (E_CardEffect effect in System.Enum.GetValues(typeof(E_CardEffect)))
        {
            GetPassiveMaterial(effect);
        }

        if (HSoundMng.I != null)
        {
            HSoundMng.I.FindClip(SoundClipNames.CardPick);
            HSoundMng.I.FindClip(SoundClipNames.CardPlace);
            HSoundMng.I.FindClip(SoundClipNames.CardDeny);
            HSoundMng.I.FindClip(SoundClipNames.CardRecall);
            HSoundMng.I.FindClip(SoundClipNames.PlatformStep);
            HSoundMng.I.FindClip(SoundClipNames.PlatformBounce);
            HSoundMng.I.FindClip(SoundClipNames.PlatformSuperBounce);
            HSoundMng.I.FindClip(SoundClipNames.PlatformTeleport);
            HSoundMng.I.FindClip(SoundClipNames.CatapultLaunch);
            HSoundMng.I.FindClip(SoundClipNames.SafetyNetBounce);
            HSoundMng.I.FindClip(SoundClipNames.PlatformSink);
            HSoundMng.I.FindClip("Platform_Trampoline");
            HSoundMng.I.FindClip("Vo_Guide_Card0");
            HSoundMng.I.FindClip("Vo_Guide_Card1");
            HSoundMng.I.FindClip("Vo_Guide_Card2");
        }

        if (_hasPrewarmedCardAssets) return;
        _hasPrewarmedCardAssets = true;

        if (cam == null) cam = Camera.main;
        if (cam == null) return;

        // URP 씬 라이트/섀도우 키워드 조합 PSO를 첫 카드 드롭이 아닌 씬 로딩 직후 컴파일하도록 초소형 더미를 몇 프레임 렌더
        Material[] warmupMats =
        {
            GetPassiveMaterial(E_CardEffect.Jump),
            GetPassiveMaterial(E_CardEffect.SuperBounce)
        };
        Vector3 pos = cam.transform.position + cam.transform.forward * (cam.nearClipPlane + 0.35f);
        for (int i = 0; i < warmupMats.Length; i++)
        {
            if (warmupMats[i] == null) continue;
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = $"_ShaderWarmup_{i}";
            go.layer = 2; // Ignore Raycast
            var col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            go.transform.position = pos + cam.transform.right * ((i - 0.5f) * 0.002f);
            go.transform.rotation = cam.transform.rotation;
            go.transform.localScale = Vector3.one * 0.001f;
            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sharedMaterial = warmupMats[i];
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }
            Destroy(go, 0.15f);
        }
    }

    protected virtual void OnEnable()
    {
        if (!AllPlatforms.Contains(this))
            AllPlatforms.Add(this);
    }

    protected virtual void OnDisable()
    {
        AllPlatforms.Remove(this);
        if (_isHovered)
        {
            _isHovered = false;
            _hoveredCard = null;
        }
        if (_activeHoveredPlatform == this)
        {
            HideSharedHoverBadge();
        }
    }

    private void Awake()
    {
        InitializePlatformBase();
    }

    /// <summary>
    /// 파생 클래스(HMovingBlock / HSinkingBlock)가 Unity Awake를 가려도
    /// _basePosition 등 기본 초기화가 누락되지 않도록 별도 진입점을 둡니다.
    /// </summary>
    protected void InitializePlatformBase()
    {
        EnsureComponentsCached();
    }

    /// <summary>
    /// 코스 리모델링(PuzzleCourseSetup) 등으로 발판의 기준 위치·크기·회전이 바뀐 직후 내부 원점 캐시를 현재 트랜스폼으로 동기화합니다.
    /// </summary>
    public void SyncBaseTransformToCurrent()
    {
        _basePosition = transform.position;
        _initialScale = transform.localScale;
        _initialRotation = transform.rotation;
        _targetScale = _initialScale;
    }

    private void EnsureComponentsCached()
    {
        if (_initialScale == Vector3.zero)
        {
            _basePosition = transform.position;
            _initialScale = transform.localScale;
            _initialRotation = transform.rotation;
            _targetScale = _initialScale;
        }

        if (_renderer == null) _renderer = GetComponentInChildren<Renderer>();
        if (_meshFilter == null) _meshFilter = GetComponentInChildren<MeshFilter>();
        if (_propBlock == null) _propBlock = new MaterialPropertyBlock();


        if (_renderer != null && _renderer.sharedMaterial != null)
        {
            if (_originalMaterial == null)
            {
                _originalMaterial = _renderer.sharedMaterial;
                if (_renderer.sharedMaterial.HasProperty("_BaseColor"))
                    normalColor = _renderer.sharedMaterial.GetColor("_BaseColor");
                else if (_renderer.sharedMaterial.HasProperty("_Color"))
                    normalColor = _renderer.sharedMaterial.color;
            }
        }

        if (_originalMaterial == null || (_originalMaterial != null && (_originalMaterial.name == "Lit" || _originalMaterial.name == "MT_StageMarker")))
        {
            Material defaultBrick = LoadDefaultBrickMaterial();
            if (defaultBrick != null)
            {
                _originalMaterial = defaultBrick;
                if (_renderer != null) _renderer.sharedMaterial = defaultBrick;
                normalColor = Color.white;
            }
        }

#if UNITY_EDITOR
        if (slimeMaterial == null)
        {
            slimeMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(SlimeMaterialPath);
        }
#endif
    }

    private void Update()
    {
        UpdatePlatformBase();
    }

    /// <summary>파생 클래스 Update에서 호출해 특성 동작/가이드 마커를 유지합니다.</summary>
    protected void UpdatePlatformBase()
    {
        if (_teleportCooldown > 0f)
            _teleportCooldown -= Time.deltaTime;
        if (_catapultCooldown > 0f)
            _catapultCooldown -= Time.deltaTime;
        if (_bounceCooldown > 0f)
            _bounceCooldown -= Time.deltaTime;
        if (_scaleExtendCooldown > 0f)
            _scaleExtendCooldown -= Time.deltaTime;

        UpdateActiveTraitBehavior();
    }

    private void Start()
    {
        if (startWithTrait)
            ApplyTrait(defaultTrait, null);
        else
            SetColor(normalColor);

        UpdateGuideMarkerText();
    }

    private void LateUpdate()
    {
        if (_activeHoveredPlatform == this && _isHovered)
        {
            UpdateSharedHoverBadgePosition();
        }
    }

    private static void EnsureHoverBadgeSpritesLoaded()
    {
        if (_cachedHoverValidSpr == null)
            _cachedHoverValidSpr = Resources.Load<Sprite>("UI/Tutorial/Tut_WorldHover_Valid") ?? Resources.Load<Sprite>("UI/Tutorial/Tut_TargetBadge_Bg");
        if (_cachedHoverDenySpr == null)
            _cachedHoverDenySpr = Resources.Load<Sprite>("UI/Tutorial/Tut_WorldHover_Deny") ?? Resources.Load<Sprite>("UI/Tutorial/Tut_Toast_Warning");
        if (_cachedHoverArrowSpr == null)
            _cachedHoverArrowSpr = Resources.Load<Sprite>("UI/Tutorial/Tut_PointerArrow");
        if (_cachedHoverWarnSpr == null)
            _cachedHoverWarnSpr = Resources.Load<Sprite>("UI/Tutorial/Tut_Icon_Warning");
    }

    private static void EnsureSharedHoverBadge()
    {
        if (_sharedHoverCanvasObj != null && _sharedHoverBadgeRect != null) return;

        EnsureHoverBadgeSpritesLoaded();

        _sharedHoverCanvasObj = new GameObject("HoverGuideOverlayCanvas", typeof(RectTransform), typeof(Canvas), typeof(UnityEngine.UI.CanvasScaler));
        var canvas = _sharedHoverCanvasObj.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 62;

        var scaler = _sharedHoverCanvasObj.GetComponent<UnityEngine.UI.CanvasScaler>();
        scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        _sharedHoverCanvasRect = _sharedHoverCanvasObj.GetComponent<RectTransform>();

        var badgeObj = new GameObject("HoverStatusBadge", typeof(RectTransform), typeof(UnityEngine.UI.Image));
        badgeObj.transform.SetParent(_sharedHoverCanvasObj.transform, false);
        _sharedHoverBadgeRect = badgeObj.GetComponent<RectTransform>();
        _sharedHoverBadgeRect.anchorMin = new Vector2(0.5f, 0.5f);
        _sharedHoverBadgeRect.anchorMax = new Vector2(0.5f, 0.5f);
        _sharedHoverBadgeRect.pivot = new Vector2(0.5f, 0.5f);
        _sharedHoverBadgeRect.sizeDelta = new Vector2(194f, 40f);

        _sharedHoverBadgeBg = badgeObj.GetComponent<UnityEngine.UI.Image>();
        _sharedHoverBadgeBg.type = UnityEngine.UI.Image.Type.Sliced;
        _sharedHoverBadgeBg.pixelsPerUnitMultiplier = 2.0f;
        _sharedHoverBadgeBg.raycastTarget = false;

        var iconObj = new GameObject("Icon", typeof(RectTransform), typeof(UnityEngine.UI.Image));
        iconObj.transform.SetParent(badgeObj.transform, false);
        var ir = iconObj.GetComponent<RectTransform>();
        ir.anchorMin = new Vector2(0f, 0.5f);
        ir.anchorMax = new Vector2(0f, 0.5f);
        ir.pivot = new Vector2(0f, 0.5f);
        ir.anchoredPosition = new Vector2(14f, 0f);
        ir.sizeDelta = new Vector2(22f, 22f);
        _sharedHoverBadgeIcon = iconObj.GetComponent<UnityEngine.UI.Image>();
        _sharedHoverBadgeIcon.preserveAspect = true;
        _sharedHoverBadgeIcon.raycastTarget = false;

        var txtObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        txtObj.transform.SetParent(badgeObj.transform, false);
        var tr = txtObj.GetComponent<RectTransform>();
        tr.anchorMin = Vector2.zero;
        tr.anchorMax = Vector2.one;
        tr.offsetMin = new Vector2(40f, 4f);
        tr.offsetMax = new Vector2(-14f, -4f);

        _sharedHoverText = txtObj.GetComponent<TextMeshProUGUI>();
        _sharedHoverText.alignment = TextAlignmentOptions.Center;
        _sharedHoverText.enableAutoSizing = true;
        _sharedHoverText.fontSizeMin = 13f;
        _sharedHoverText.fontSizeMax = 17f;
        _sharedHoverText.raycastTarget = false;

        var font = LoadGuideFont();
        if (font != null) _sharedHoverText.font = font;

        _sharedHoverBadgeRect.gameObject.SetActive(false);
    }

    private static void HideSharedHoverBadge()
    {
        _activeHoveredPlatform = null;
        if (_sharedHoverBadgeRect != null)
            _sharedHoverBadgeRect.gameObject.SetActive(false);
    }

    private void UpdateSharedHoverBadgePosition()
    {
        if (_sharedHoverBadgeRect == null || _sharedHoverCanvasRect == null) return;

        Camera cam = Camera.main;
        if (cam == null && HQuarterViewCamera.I != null)
            cam = HQuarterViewCamera.I.GetComponent<Camera>();
        if (cam == null) return;

        if (_cachedCollider == null)
            _cachedCollider = GetComponent<Collider>();

        Vector3 topCenter = _cachedCollider != null
            ? new Vector3(_cachedCollider.bounds.center.x, _cachedCollider.bounds.max.y, _cachedCollider.bounds.center.z)
            : transform.position + Vector3.up * (transform.lossyScale.y * 0.5f);

        bool isPlayerOnThis = HPlatformerPlayer.I != null && HPlatformerPlayer.I.GetCurrentStandingPlatform() == this;
        float heightOffset = isPlayerOnThis ? 2.25f : 1.45f;
        Vector3 worldAnchor = topCenter + Vector3.up * heightOffset;
        Vector3 screenPt = cam.WorldToScreenPoint(worldAnchor);

        if (screenPt.z < 0.05f)
        {
            _sharedHoverBadgeRect.gameObject.SetActive(false);
            return;
        }

        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_sharedHoverCanvasRect, new Vector2(screenPt.x, screenPt.y), null, out Vector2 localPos))
            return;

        Vector2 canvasSize = _sharedHoverCanvasRect.rect.size;
        float halfW = Mathf.Max(100f, canvasSize.x * 0.5f - 115f);
        float halfH = Mathf.Max(80f, canvasSize.y * 0.5f - 45f);
        localPos.x = Mathf.Clamp(localPos.x, -halfW, halfW);
        localPos.y = Mathf.Clamp(localPos.y, -halfH, halfH);

        float bob = Mathf.Sin(Time.unscaledTime * 6.5f) * 5f;
        _sharedHoverBadgeRect.gameObject.SetActive(true);
        _sharedHoverBadgeRect.anchoredPosition = localPos + new Vector2(0f, bob);
    }

    private void UpdateGuideMarkerText(bool canAccept = true, bool isMoving = false)
    {
        if (_isHovered)
        {
            EnsureSharedHoverBadge();
            _activeHoveredPlatform = this;
            if (_sharedHoverBadgeRect == null || _sharedHoverText == null) return;

            if (!canAccept)
            {
                if (_sharedHoverBadgeBg != null && _cachedHoverDenySpr != null)
                {
                    _sharedHoverBadgeBg.sprite = _cachedHoverDenySpr;
                    _sharedHoverBadgeBg.type = UnityEngine.UI.Image.Type.Sliced;
                    _sharedHoverBadgeBg.pixelsPerUnitMultiplier = 2.0f;
                    _sharedHoverBadgeBg.color = Color.white;
                }
                if (_sharedHoverBadgeIcon != null)
                {
                    _sharedHoverBadgeIcon.gameObject.SetActive(_cachedHoverWarnSpr != null);
                    _sharedHoverBadgeIcon.sprite = _cachedHoverWarnSpr;
                    _sharedHoverBadgeIcon.rectTransform.localRotation = Quaternion.identity;
                    _sharedHoverBadgeIcon.color = Color.white;
                }
                _sharedHoverText.text = "<b><color=#FCA5A5>배치 불가</color></b>";
            }
            else
            {
                if (_sharedHoverBadgeBg != null && _cachedHoverValidSpr != null)
                {
                    _sharedHoverBadgeBg.sprite = _cachedHoverValidSpr;
                    _sharedHoverBadgeBg.type = UnityEngine.UI.Image.Type.Sliced;
                    _sharedHoverBadgeBg.pixelsPerUnitMultiplier = 2.0f;
                    _sharedHoverBadgeBg.color = Color.white;
                }
                if (_sharedHoverBadgeIcon != null)
                {
                    _sharedHoverBadgeIcon.gameObject.SetActive(_cachedHoverArrowSpr != null);
                    _sharedHoverBadgeIcon.sprite = _cachedHoverArrowSpr;
                    _sharedHoverBadgeIcon.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -90f);
                    _sharedHoverBadgeIcon.color = Color.white;
                }
                _sharedHoverText.text = "<b><color=#FDE68A>배치 가능</color></b>";
            }

            UpdateSharedHoverBadgePosition();
        }
        else if (_activeHoveredPlatform == this)
        {
            HideSharedHoverBadge();
        }
    }

    private string GetTraitName(E_CardEffect trait)
    {
        switch (trait)
        {
            case E_CardEffect.Jump: return "점프 특성";
            case E_CardEffect.Scale: return "확장 특성";
            case E_CardEffect.Float: return "부유 특성";
            case E_CardEffect.SuperBounce: return "슈퍼 바운스";
            case E_CardEffect.Rotate: return "회전 특성";
            case E_CardEffect.Conveyor: return "부스터 특성";
            case E_CardEffect.Teleport: return "워프 포탈";
            case E_CardEffect.Catapult: return "대각 발사대";
            case E_CardEffect.Magnet: return "마그넷 필드";
            case E_CardEffect.Bridge: return "도미노 브릿지";
            case E_CardEffect.Updraft: return "상승 기류";
            case E_CardEffect.SafetyNet: return "세이프티 네트";
            case E_CardEffect.SlowMovingBlock: return "감속 특성";
            case E_CardEffect.VineZip: return "덩굴 매달리기";
            case E_CardEffect.SporeFloat: return "포자 계단";
            case E_CardEffect.PurifyWind: return "정화 순풍";
            case E_CardEffect.VineLadder: return "덩굴 사다리";
            case E_CardEffect.AmberShield: return "호박 돌진방패";
            default: return "특성";
        }
    }

    // 런타임 GC Allocation 방지용 정적 버퍼 (최적화 수칙 준수)
    private static readonly Collider[] _overlapBuffer = new Collider[8];

    private void UpdateActiveTraitBehavior()
    {
        if (!_hasTrait) return;

        bool wasRiding = _playerRiding;
        var ridingPlayer = GetRidingPlayer();
        _playerRiding = (ridingPlayer != null);

        if (!wasRiding && _playerRiding && ridingPlayer != null)
        {
            TriggerTraitInteraction(ridingPlayer);
        }

        switch (_currentTrait)
        {
            case E_CardEffect.Float:
            {
                float effectiveFloatHeight = floatHeight;
                if (FindNextCourseTarget(out Vector3 nextFloatTarget, out _))
                {
                    float deltaY = nextFloatTarget.y - _basePosition.y;
                    if (deltaY > 1.0f)
                        effectiveFloatHeight = Mathf.Max(floatHeight, deltaY + 0.6f);
                }

                float dt = Time.deltaTime;
                if (ridingPlayer != null && ridingPlayer.IsGrounded)
                {
                    if (!_isFloatPilotActive)
                    {
                        _isFloatPilotActive = true;
                        _floatIdleReturnTimer = 0f;
                        ridingPlayer.TriggerFloatingBonusText("<color=#D8B4FE>이동키로 유령 발판 직접 조종!</color>");
                    }
                    _floatIdleReturnTimer = 0f;

                    Vector3 prevPos = transform.position;
                    Vector3 nextPos = prevPos;
                    if (_floatFuel > 0f)
                    {
                        _floatFuel = Mathf.Max(0f, _floatFuel - dt);
                        Vector3 moveDir = ridingPlayer.GetInputMoveDirection();
                        if (moveDir.sqrMagnitude > 0.04f)
                        {
                            Vector3 horizStep = moveDir.normalized * (5.8f * dt);
                            Vector3 flatOffset = new Vector3((nextPos.x + horizStep.x) - _basePosition.x, 0f, (nextPos.z + horizStep.z) - _basePosition.z);
                            flatOffset = Vector3.ClampMagnitude(flatOffset, 11.5f);
                            nextPos.x = _basePosition.x + flatOffset.x;
                            nextPos.z = _basePosition.z + flatOffset.z;
                        }
                        float targetY = _basePosition.y + effectiveFloatHeight;
                        nextPos.y = Mathf.MoveTowards(nextPos.y, targetY, 2.8f * dt);
                    }
                    else
                    {
                        // 연료 소진 시 천천히 하강하며 깜빡임
                        nextPos.y = Mathf.MoveTowards(nextPos.y, _basePosition.y, 2.2f * dt);
                    }

                    transform.position = nextPos;
                    Vector3 delta = nextPos - prevPos;
                    if (Mathf.Abs(delta.x) > 0.0001f || Mathf.Abs(delta.z) > 0.0001f)
                    {
                        ridingPlayer.ApplyExternalMotion(new Vector3(delta.x, 0f, delta.z));
                    }
                    Collider floatCol = GetComponent<Collider>();
                    float topY = floatCol != null ? floatCol.bounds.max.y : nextPos.y;
                    ridingPlayer.StickFeetToSurface(topY);
                }
                else
                {
                    _isFloatPilotActive = false;
                    _floatIdleReturnTimer += dt;
                    if (_floatIdleReturnTimer >= 1.5f)
                    {
                        transform.position = Vector3.MoveTowards(transform.position, _basePosition, 4.5f * dt);
                        if ((transform.position - _basePosition).sqrMagnitude < 0.01f)
                        {
                            transform.position = _basePosition;
                            _floatFuel = 4.0f;
                        }
                    }
                }
                break;
            }

            case E_CardEffect.Jump:
            case E_CardEffect.SuperBounce:
                if (ridingPlayer != null && _bounceCooldown <= 0f)
                {
                    if (!_isBounceCharging)
                    {
                        _isBounceCharging = true;
                        _bounceChargeTimer = 0f;
                        _activeInteractivePlatform = this;
                        Vector3 fwd = ridingPlayer.GetInputMoveDirection();
                        _slimeAimDir = fwd.sqrMagnitude > 0.01f ? fwd.normalized : GetCourseForwardDirection();
                    }
                    _bounceChargeTimer += Time.deltaTime;

                    float maxCharge = (_currentTrait == E_CardEffect.SuperBounce) ? 0.45f : 0.35f;
                    float chargeT = Mathf.Clamp01(_bounceChargeTimer / maxCharge);
                    float compressY = Mathf.Lerp(1.0f, 0.54f, chargeT);
                    float expandXZ = Mathf.Lerp(1.0f, 1.24f, chargeT);
                    transform.localScale = new Vector3(_initialScale.x * expandXZ, _initialScale.y * compressY, _initialScale.z * expandXZ);

                    if (_currentTrait == E_CardEffect.SuperBounce)
                    {
                        Vector3 inputDir = ridingPlayer.GetInputMoveDirection();
                        if (inputDir.sqrMagnitude > 0.04f)
                            _slimeAimDir = Vector3.Slerp(_slimeAimDir, inputDir.normalized, Time.deltaTime * 10f);
                        Vector3 tiltAxis = Vector3.Cross(Vector3.up, _slimeAimDir);
                        if (tiltAxis.sqrMagnitude > 0.001f)
                            transform.rotation = _initialRotation * Quaternion.AngleAxis(10f * chargeT, tiltAxis.normalized);
                    }

                    if (_bounceChargeTimer >= maxCharge)
                    {
                        if (_currentTrait == E_CardEffect.SuperBounce)
                            FireSlimeSling(ridingPlayer);
                        else
                            FireJumpCharge(ridingPlayer, fromManualJump: false);
                    }
                }
                else
                {
                    if (_isBounceCharging)
                    {
                        _isBounceCharging = false;
                        _bounceChargeTimer = 0f;
                        transform.rotation = _initialRotation;
                    }
                    if (_squashTimer > 0f)
                    {
                        _squashTimer -= Time.deltaTime * 4.5f;
                        float squash = Mathf.Sin(_squashTimer * Mathf.PI) * visualSquashAmount;
                        transform.localScale = new Vector3(
                            _initialScale.x * (1f + squash * 0.55f),
                            _initialScale.y * Mathf.Max(0.15f, 1f - squash),
                            _initialScale.z * (1f + squash * 0.55f)
                        );
                    }
                    else
                    {
                        float breathXZ = 1f + Mathf.Sin(Time.time * 3.2f) * 0.035f;
                        float breathY = 1f - Mathf.Sin(Time.time * 3.2f) * 0.025f;
                        transform.localScale = new Vector3(_initialScale.x * breathXZ, _initialScale.y * breathY, _initialScale.z * breathXZ);
                    }
                }
                break;

            case E_CardEffect.Scale:
            case E_CardEffect.Rotate:
                transform.localScale = Vector3.Lerp(transform.localScale, _targetScale, Time.deltaTime * scaleSpeed);

                if (_currentTrait == E_CardEffect.Rotate)
                {
                    float angle = rotateSpeed * Time.deltaTime;
                    transform.Rotate(Vector3.up, angle, Space.World);
                    if (ridingPlayer != null)
                    {
                        // CharacterController와 물리/좌표를 안전하게 동기화하기 위해 이동 변위 벡터(deltaMove)를 계산하여 전달
                        Vector3 playerPos = ridingPlayer.transform.position;
                        Vector3 offset = playerPos - transform.position;
                        Quaternion rot = Quaternion.AngleAxis(angle, Vector3.up);
                        Vector3 newPos = transform.position + rot * offset;
                        Vector3 deltaMove = newPos - playerPos;
                        ridingPlayer.ApplyExternalMotion(deltaMove);
                    }
                }
                break;

            case E_CardEffect.Conveyor:
                // 추진력은 HPlatformerPlayer.HandleMovement에서 standing platform 기준으로 합산 적용.
                // CharacterController.Move를 이중 호출하면 접지/탑승 감지가 끊겨 부스터가 먹통이 됨.
                // 끝단 점프 입력 라우팅을 위해 탑승 중에는 활성 발판으로 등록.
                if (ridingPlayer != null)
                    _activeInteractivePlatform = this;
                break;

            case E_CardEffect.Teleport:
                if (_isShadowActive)
                {
                    UpdateShadowCloneFlight(Time.deltaTime);
                }
                else if (ridingPlayer != null && _teleportCooldown <= 0f)
                {
                    TriggerTraitInteraction(ridingPlayer);
                }
                break;

            case E_CardEffect.Catapult:
                if (ridingPlayer != null && _catapultCooldown <= 0f)
                {
                    if (!_isCatapultAiming)
                    {
                        _isCatapultAiming = true;
                        _catapultAimTimer = 0f;
                        _activeInteractivePlatform = this;
                        ridingPlayer.TriggerFloatingBonusText("<color=#FDBA74>좌우로 조준 후 [점프]로 발사!</color>");
                    }
                    _catapultAimTimer += Time.deltaTime;
                    Vector3 aimInput = ridingPlayer.GetInputMoveDirection();
                    Vector3 curFwd = _catapultLaunchDir.sqrMagnitude > 0.01f ? _catapultLaunchDir.normalized : GetCourseForwardDirection();
                    Vector3 curRight = Vector3.Cross(Vector3.up, curFwd).normalized;
                    float sideInput = aimInput.sqrMagnitude > 0.04f ? Vector3.Dot(aimInput.normalized, curRight) : 0f;
                    if (Mathf.Abs(sideInput) > 0.08f)
                    {
                        _catapultLaunchDir = (Quaternion.AngleAxis(sideInput * 95f * Time.deltaTime, Vector3.up) * curFwd).normalized;
                        if (_spawnedCatapultRig != null)
                        {
                            _spawnedCatapultRig.transform.rotation = Quaternion.LookRotation(_catapultLaunchDir, Vector3.up);
                        }
                    }
                }
                else if (_isCatapultAiming)
                {
                    _isCatapultAiming = false;
                }
                UpdateCatapultVisual(Time.deltaTime);
                break;

            case E_CardEffect.Magnet:
                UpdateMagnetBehavior();
                UpdateMagnetVisual();
                break;

            case E_CardEffect.Updraft:
                UpdateUpdraftBehavior();
                UpdateUpdraftVisual();
                break;

            case E_CardEffect.VineZip:
                // 점프해 상단 덩굴을 잡을 때만 매달리기 대기 -> 재점프 시 전방 스윙 도약 (바닥 접촉 시 자동 발사 안 함)
                break;

            case E_CardEffect.SporeFloat:
                break;

            case E_CardEffect.AmberShield:
                if (_amberStepCooldown > 0f) _amberStepCooldown -= Time.deltaTime;
                if (ridingPlayer == null) _isForestStepLatched = false;
                else TriggerTraitInteraction(ridingPlayer);
                break;

            case E_CardEffect.PurifyWind:
                if (_purifyBoostCooldown > 0f) _purifyBoostCooldown -= Time.deltaTime;
                if (ridingPlayer == null) _isForestStepLatched = false;
                else TriggerTraitInteraction(ridingPlayer);
                break;
        }
    }

    /// <summary>
    /// <summary>
    /// 발판 위에 실제로 탑승(접지) 중인 플레이어 탐색 (Zero GC Allocation: OverlapBoxNonAlloc 활용)
    /// 허공에 떠 있거나 발판 옆 벽면에 매달린 경우를 엄격히 배제하고, 발판 상단 표면에 발이 닿은 상태만 탑승으로 인정합니다.
    /// </summary>
    protected HPlatformerPlayer GetRidingPlayer()
    {
        Collider col = GetComponent<Collider>();
        if (col == null) return null;

        // 1. 단일 플레이어(HPlatformerPlayer.I) 빠른 직접 판정 (접지 레이캐스트 및 표면 좌표 검사)
        var singletonPlayer = HPlatformerPlayer.I;
        if (singletonPlayer != null && singletonPlayer.gameObject.activeInHierarchy)
        {
            if (singletonPlayer.Velocity.y <= 0.5f && !singletonPlayer.IsJumping)
            {
                if (singletonPlayer.GetCurrentStandingPlatform() == this)
                {
                    return singletonPlayer;
                }

                Bounds sb = col.bounds;
                Vector3 sFoot = singletonPlayer.GetFootPosition();
                if (sFoot.y >= sb.max.y - 0.25f && sFoot.y <= sb.max.y + 0.30f &&
                    sFoot.x >= sb.min.x - 0.45f && sFoot.x <= sb.max.x + 0.45f &&
                    sFoot.z >= sb.min.z - 0.45f && sFoot.z <= sb.max.z + 0.45f)
                {
                    return singletonPlayer;
                }
            }
            return null;
        }

        // 2. 물리 오버랩 버퍼 폴백 검사 (멀티 충돌체 및 예외 케이스)
        Bounds b = col.bounds;
        Vector3 checkCenter = new Vector3(b.center.x, b.max.y + 0.12f, b.center.z);
        Vector3 checkHalfExtents = new Vector3(Mathf.Max(0.1f, b.extents.x + 0.2f), 0.18f, Mathf.Max(0.1f, b.extents.z + 0.2f));

        int hitCount = Physics.OverlapBoxNonAlloc(checkCenter, checkHalfExtents, _overlapBuffer, Quaternion.identity);
        for (int i = 0; i < hitCount; i++)
        {
            var hit = _overlapBuffer[i];
            if (hit == null) continue;
            var player = hit.GetComponent<HPlatformerPlayer>();
            if (player == null) player = hit.GetComponentInParent<HPlatformerPlayer>();
            if (player != null)
            {
                // 공중에서 위로 날아오르고 있는 중이면 탑승 중이 아님
                if (player.Velocity.y > 0.5f || player.IsJumping) continue;

                Vector3 footPos = player.GetFootPosition();
                if (footPos.y >= b.max.y - 0.25f && footPos.y <= b.max.y + 0.30f)
                {
                    Vector3 pPos = player.transform.position;
                    if (pPos.x >= b.min.x - 0.45f && pPos.x <= b.max.x + 0.45f &&
                        pPos.z >= b.min.z - 0.45f && pPos.z <= b.max.z + 0.45f)
                    {
                        return player;
                    }
                }
            }
        }
        return null;
    }

    /// <summary>
    /// 이 카드를 지금 이 발판에 적용할 수 있는지 여부.
    /// 이미 능력이 있거나(1발판 1능력), 카드 종류가 이 발판과 맞지 않으면(예: 감속 카드를 무빙 블록이 아닌
    /// 곳에) false — 드래그 중 카드 가운데 금지 표시(UICardInventoryHUD)와 실제 적용(ApplyCardTrait)이
    /// 항상 같은 기준으로 판단하도록 공용으로 씁니다.
    /// </summary>
    public virtual bool CanAcceptCard(CardData card)
    {
        if (card == null) return false;
        if (IsAbilityRestricted) return false;
        if (_hasTrait || AssignedCard != null) return false;
        // 감속 카드는 항상 움직이는 블록(HMovingBlock) 전용
        if (card.effectType == E_CardEffect.SlowMovingBlock && !(this is HMovingBlock)) return false;
        // 무빙 블록에는 감속 카드만 허용 (다른 특성은 Update 충돌로 발판이 원점/이상 위치로 사라질 수 있음)
        if (this is HMovingBlock && card.effectType != E_CardEffect.SlowMovingBlock) return false;
        return true;
    }

    // 능력 제한 여부 캐시 (-1: 미계산, 0: 아니오, 1: 예)
    private int _restrictionState = -1;
    private string _restrictionReason;

    /// <summary>시작/끝/체크포인트 지점이거나 사다리 이용 구역 발판인지. 이런 발판에는 능력(카드)을 부여할 수 없습니다.</summary>
    public bool IsAbilityRestricted
    {
        get
        {
            if (_restrictionState < 0)
            {
                _restrictionReason = FindRestrictionReason();
                _restrictionState = _restrictionReason != null ? 1 : 0;
            }
            return _restrictionState == 1;
        }
    }

    /// <summary>제한 사유 문구 (예: "스테이지의 시작/끝 지점"). 제한이 없으면 null.</summary>
    public string RestrictionReason
    {
        get
        {
            if (!IsAbilityRestricted) return null;
            return _restrictionReason;
        }
    }

    private string FindRestrictionReason()
    {
        var col = GetComponent<Collider>();
        if (col == null) return null;

        Bounds b = col.bounds;

        EnsureSceneCaches();
        foreach (var marker in _cachedMarkers)
        {
            if (marker == null || !marker.gameObject.activeInHierarchy) continue;
            if (IsOnTop(marker.transform.position, b, 0.5f))
                return marker.markerType == E_StageMarkerType.Checkpoint ? "체크포인트 지점" : "스테이지의 시작/끝 지점";
        }

        // 사다리(HLadder) 및 사다리가 설치된 기둥(HPillar) 주변 — 사다리가 있는 곳에는 블록(능력) 설치 불가
        foreach (var ladder in _cachedLadders)
        {
            if (ladder == null || !ladder.gameObject.activeInHierarchy) continue;
            if (ladder == null) continue;

            // 1. 발판 본인이 사다리이거나 사다리의 자식/부모인 경우
            if (gameObject == ladder.gameObject || transform.IsChildOf(ladder.transform) || ladder.transform.IsChildOf(transform))
                return "사다리가 설치된 구역";

            // 2. 사다리가 부착된 기둥(HPillar)인 경우 (기둥 본체 또는 상단 Cap 등)
            var pillar = HPillar.FindNearest(ladder.transform.position, ladder.pillarSnapRadius);
            if (pillar != null)
            {
                if (gameObject == pillar.gameObject || transform.IsChildOf(pillar.transform))
                    return "사다리가 설치된 기둥";

                Bounds topBounds = pillar.GetTopBounds();
                if (b.Intersects(topBounds))
                    return "사다리가 설치된 기둥";
            }

            // 3. 사다리 중심으로부터 발판 콜라이더 외곽까지의 수평 거리가 1.5m 이내이면서 사다리 수직 높이 구간에 걸치는 발판 (사다리 진입/탑승 간섭 방지)
            Vector3 ladderPos = ladder.transform.position;
            Vector3 closestPt = b.ClosestPoint(new Vector3(ladderPos.x, b.center.y, ladderPos.z));
            Vector2 flatDiff = new Vector2(closestPt.x - ladderPos.x, closestPt.z - ladderPos.z);
            if (flatDiff.magnitude <= 1.5f)
            {
                float ladderBottom = ladder.BottomFootY - 1.2f;
                float ladderTop = ladder.TopFootY + 0.8f;
                if (b.max.y >= ladderBottom && b.min.y <= ladderTop)
                {
                    return "사다리 이용 구역";
                }
            }
        }

        return null;
    }

    private static bool IsOnTop(Vector3 p, Bounds b, float yTolerance)
    {
        bool isOnTop = Mathf.Abs(p.y - b.max.y) <= yTolerance;
        bool isInside = p.x >= b.min.x && p.x <= b.max.x && p.z >= b.min.z && p.z <= b.max.z;
        return isOnTop && isInside;
    }

    public void OnCardHoverEnter(CardData card)
    {
        if (_isHovered && _hoveredCard == card) return;
        _hoveredCard = card;
        _isHovered = true;

        bool canAccept = CanAcceptCard(card) && HStage1InteractiveTutorial.IsTargetAllowedByTutorial(this, card);
        bool isMoving = this is HMovingBlock || gameObject.name.IndexOf("moving", System.StringComparison.OrdinalIgnoreCase) >= 0;

        if (canAccept)
        {
            SetColor(hoverValidColor);
            UpdateGuideMarkerText(canAccept: true, isMoving: isMoving);
        }
        else
        {
            SetColor(hoverDenyColor);
            UpdateGuideMarkerText(canAccept: false, isMoving: isMoving);
        }
    }

    public void OnCardHoverExit()
    {
        if (!_isHovered) return;
        _isHovered = false;
        _hoveredCard = null;

        if (_hasTrait)
        {
            ApplyTraitVisual(_currentTrait);
        }
        else
        {
            if (_originalMaterial != null && _renderer != null)
            {
                _renderer.sharedMaterial = _originalMaterial;
            }
            if (_renderer != null)
            {
                _renderer.SetPropertyBlock(null);
            }
        }

        UpdateGuideMarkerText();
    }

    public bool ApplyCardTrait(CardData card)
    {
        if (card == null) return false;

        if (!CanAcceptCard(card))
        {
            if (IsAbilityRestricted)
                Debug.LogWarning($"<color=orange>[적용 불가]</color> '{gameObject.name}'은(는) {RestrictionReason}라 특성을 부여할 수 없습니다.");
            else if (this is HSinkingBlock)
                Debug.LogWarning($"<color=orange>[적용 불가]</color> '{gameObject.name}'은(는) 밟으면 가라앉는 블록이라 특성을 부여할 수 없습니다.");
            else if (card.effectType == E_CardEffect.SlowMovingBlock && !(this is HMovingBlock))
                Debug.LogWarning($"<color=orange>[적용 불가]</color> '{gameObject.name}'은(는) 이동 블록이 아니라 감속 카드를 사용할 수 없습니다.");
            else if (this is HMovingBlock && card.effectType != E_CardEffect.SlowMovingBlock)
                Debug.LogWarning($"<color=orange>[적용 불가]</color> '{gameObject.name}' 이동 블록에는 감속 카드만 적용할 수 있습니다.");
            else
                Debug.LogWarning($"<color=orange>[중복 적용 불가]</color> '{gameObject.name}' 발판은 이미 능력을 보유하고 있어 새 카드를 적용할 수 없습니다.");
            return false;
        }

        ApplyTrait(card.effectType, card);
        _isHovered = false;
        _hoveredCard = null;
        UpdateGuideMarkerText();

        return true;
    }

    public void ApplyTrait(E_CardEffect trait, CardData card)
    {
        EnsureComponentsCached();
        _hasTrait = true;
        _currentTrait = trait;
        AssignedCard = card;

        switch (trait)
        {
            case E_CardEffect.Scale:
                _targetScale = CalculateSafeScaleLimit(_initialScale, new Vector3(1.35f, 1.0f, 1.35f), 0.10f);
                _scaleExtensionCount = 0;
                _scaleExtendCooldown = 0f;
                break;

            case E_CardEffect.Rotate:
                _targetScale = CalculateSafeScaleLimit(_initialScale, new Vector3(2.4f, 1.0f, 0.9f), 0.10f);
                break;

            case E_CardEffect.Float:
                _floatCycleTimer = 0f;
                _floatFuel = 4.0f;
                _floatIdleReturnTimer = 0f;
                _isFloatPilotActive = false;
                break;

            case E_CardEffect.Jump:
            case E_CardEffect.SuperBounce:
                _squashTimer = 1.0f;
                break;

            case E_CardEffect.Conveyor:
                AlignConveyorDirectionTowardsNextPlatform();
                break;

            case E_CardEffect.SlowMovingBlock:
                (this as HMovingBlock)?.ApplySlowdown();
                break;

            case E_CardEffect.Catapult:
                _squashTimer = 0f;
                AlignCatapultDirectionTowardsNextPlatform();
                SpawnCatapultVisuals();
                break;

            case E_CardEffect.Bridge:
                SpawnBridgeSteppingStones();
                break;

            case E_CardEffect.Updraft:
                SpawnUpdraftVisuals();
                break;

            case E_CardEffect.SafetyNet:
                SpawnSafetyNet();
                break;

            case E_CardEffect.Magnet:
                _playerDepartedCooldown = 0f;
                _hasPlayerVisited = false;
                CreateMagnetRingVisual();
                break;

            case E_CardEffect.VineZip:
                SpawnVineZipVisuals();
                break;

            case E_CardEffect.SporeFloat:
                SpawnSporeFloatVisuals();
                break;

            case E_CardEffect.PurifyWind:
                _purifyBoostCooldown = 0f;
                _isForestStepLatched = false;
                PurifyNearbyHazards(playVfx: true);
                SpawnPurifyWindVisuals();
                break;

            case E_CardEffect.VineLadder:
                SpawnVineLadderVisuals();
                break;

            case E_CardEffect.AmberShield:
                _amberStepCooldown = 0f;
                _isForestStepLatched = false;
                SpawnAmberShieldVisuals();
                break;
        }

        // 슬라임(Jump) 패시브만 MT_Slime 머티리얼 적용, 나머지는 원본 머티리얼로 초기화 (카드 배치 시 이펙트 생성 안 함)
        ApplyTraitVisual(trait);

        UpdateGuideMarkerText();
    }

    /// <summary>
    /// 특성이 부여된 발판 상단에 지속적인 3D 스타/기류 파티클 오라(_spawnedBeacon)를 생성하여
    /// 어떤 특성이 활성화되어 있는지 한눈에 직관적으로 보여줍니다.
    /// </summary>
    private void CreateTraitAmbientVfx(E_CardEffect trait)
    {
        if (_spawnedBeacon != null)
        {
            Destroy(_spawnedBeacon);
            _spawnedBeacon = null;
        }

        HVfxManager.EnsureResources();
        Collider col = GetComponent<Collider>();
        Bounds b = col != null ? col.bounds : new Bounds(transform.position, transform.localScale);

        var auraGo = new GameObject($"TraitAmbientVfx_{trait}");
        auraGo.transform.SetParent(transform, true);
        auraGo.transform.position = new Vector3(b.center.x, b.max.y + 0.08f, b.center.z);
        auraGo.transform.rotation = Quaternion.identity;

        var ps = auraGo.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        Color primary = HVfxManager.GetTraitVfxColor(trait);
        Color secondary = Color.Lerp(primary, Color.white, 0.45f);

        var main = ps.main;
        main.loop = true;
        main.playOnAwake = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startColor = new ParticleSystem.MinMaxGradient(primary, secondary);

        var emission = ps.emission;
        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(Mathf.Max(0.8f, b.size.x * 0.82f), 0.1f, Mathf.Max(0.8f, b.size.z * 0.82f));

        if (trait == E_CardEffect.Updraft)
        {
            // 상승 기류: 실제 공중 바람 기둥 높이만큼 시원하게 솟구치는 기류 입자
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.35f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(updraftSpeed * 0.65f, updraftSpeed * 0.95f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.34f);
            main.gravityModifier = -0.15f;
            main.maxParticles = 60;
            emission.rateOverTime = 22f;
        }
        else if (trait == E_CardEffect.Conveyor)
        {
            // 부스터: 추진 방향으로 빠르게 흐르는 스피드 스파크
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.60f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 0.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.16f, 0.28f);
            main.gravityModifier = -0.05f;
            main.maxParticles = 40;
            emission.rateOverTime = 16f;
        }
        else
        {
            // 일반 특성(점프, 슈퍼바운스, 워프, 투석기 등): 발판 위에서 은은하게 피어오르는 마력 스타 입자
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.65f, 1.15f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.35f, 1.05f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.15f, 0.30f);
            main.gravityModifier = -0.12f;
            main.maxParticles = 36;
            emission.rateOverTime = 11f;
        }

        var sizeOverLife = ps.sizeOverLifetime;
        sizeOverLife.enabled = true;
        sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 0f),
            new Keyframe(0.25f, 1f),
            new Keyframe(1f, 0f)));

        var psr = auraGo.GetComponent<ParticleSystemRenderer>();
        if (psr != null)
        {
            psr.sharedMaterial = HVfxManager.GetStarMaterial();
            psr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            psr.receiveShadows = false;
        }

        ps.Play();
        _spawnedBeacon = auraGo;
    }

    public virtual CardData RemoveTrait()
    {
        EnsureComponentsCached();
        if (!_hasTrait && AssignedCard == null) return null;

        CardData prev = AssignedCard;
        _hasTrait = false;
        _currentTrait = default;
        AssignedCard = null;

        ClearSpawnedObjects();

        if (_initialScale.sqrMagnitude > 0.001f)
        {
            transform.position = _basePosition;
            transform.localScale = _initialScale;
            transform.rotation = _initialRotation;
            _targetScale = _initialScale;
        }
        _floatCycleTimer = 0f;
        _squashTimer = 0f;
        _playerRiding = false;
        _teleportCooldown = 0f;
        _bounceCooldown = 0f;
        _purifyBoostCooldown = 0f;
        _amberStepCooldown = 0f;
        _isBounceCharging = false;
        _bounceChargeTimer = 0f;
        _isCatapultAiming = false;
        _catapultAimTimer = 0f;
        ClearShadowClone();
        if (_activeInteractivePlatform == this)
            _activeInteractivePlatform = null;
        _isHovered = false;
        _hoveredCard = null;
        _conveyorTargetPlatform = null;

        (this as HMovingBlock)?.ResetSlowdown();

        if (_originalMaterial != null && _renderer != null)
        {
            _renderer.sharedMaterial = _originalMaterial;
        }
        if (_renderer != null)
        {
            _renderer.SetPropertyBlock(null);
        }
        UpdateGuideMarkerText();
        return prev;
    }

    /// <summary>
    /// CharacterController와의 충돌 처리 (플레이어가 발판에 닿거나 딛었을 때)
    /// </summary>
    public void OnPlayerControllerHit(HPlatformerPlayer player, Vector3 contactNormal)
    {
        if (!_hasTrait || player == null) return;

        // 점프대/바운스 발판의 경우 이미 위로 튕겨서 빠르게 상승 중일 때는 재충돌 무시 (상승 중 중복 트리거 방지)
        if ((_currentTrait == E_CardEffect.Jump || _currentTrait == E_CardEffect.SuperBounce) && player.Velocity.y > 0.5f)
        {
            return;
        }

        // 발판 윗면을 위에서 아래로 딛고 있는지 검증 (법선 벡터 0.45 이상)
        if (contactNormal.y > 0.45f || Vector3.Dot(contactNormal, Vector3.up) > 0.45f)
        {
            TriggerTraitInteraction(player);
        }
    }

    /// <summary>
    /// 특성별 플레이어 인터랙션 발동 로직 (점프, 슈퍼바운스, 워프 등)
    /// (부스터(Conveyor)는 UpdateActiveTraitBehavior에서 프레임당 단 1회 안전하게 추진되므로 중복 가속 방지를 위해 제외)
    /// </summary>
    public void TriggerTraitInteraction(HPlatformerPlayer player)
    {
        if (!_hasTrait || player == null) return;

        // [정밀 발 착지 검증] 플레이어의 실제 발바닥이 발판 상단 표면에 닿았을 때만 발동 (허공 조기 실행/비비기 원천 차단)
        Collider col = GetComponent<Collider>();
        if (col != null)
        {
            float topY = col.bounds.max.y;
            float footY = player.GetFootPosition().y;
            // 발바닥이 발판 윗면보다 0.08m 이상 높이 떠 있다면 아직 공중이므로 실행 대기
            // 또한 발바닥이 윗면보다 너무 아래(-0.20m)에 있으면 측면 충돌이므로 실행 배제
            if (footY > topY + 0.08f || footY < topY - 0.20f)
            {
                return;
            }
        }

        Vector3 footPos = player.GetFootPosition();
        float g = Mathf.Abs(player.gravity);
        if (g < 1.0f) g = 22.0f;

        switch (_currentTrait)
        {
            case E_CardEffect.SuperBounce:
            case E_CardEffect.Jump:
            {
                if (_bounceCooldown <= 0f && !_isBounceCharging)
                {
                    _isBounceCharging = true;
                    _bounceChargeTimer = 0f;
                    _activeInteractivePlatform = this;
                    Vector3 fwd = player.GetInputMoveDirection();
                    _slimeAimDir = fwd.sqrMagnitude > 0.01f ? fwd.normalized : GetCourseForwardDirection();
                    if (_currentTrait == E_CardEffect.Jump)
                        player.TriggerFloatingBonusText("<color=#6EE7B7>눌리는 타이밍에 맞춰 [점프]!</color>");
                    else
                        player.TriggerFloatingBonusText("<color=#FCD34D>방향 조준 후 [점프] 슬링!</color>");
                }
                break;
            }

            case E_CardEffect.Teleport:
                if (_teleportCooldown <= 0f && !_isShadowActive)
                {
                    StartShadowCloneThrow(player);
                }
                break;

            case E_CardEffect.Catapult:
                if (_catapultCooldown <= 0f && !_isCatapultAiming)
                {
                    _isCatapultAiming = true;
                    _catapultAimTimer = 0f;
                    _activeInteractivePlatform = this;
                    player.TriggerFloatingBonusText("<color=#FDBA74>좌우로 조준 후 [점프]로 발사!</color>");
                }
                break;

            case E_CardEffect.Scale:
                if (_scaleExtendCooldown <= 0f && _scaleExtensionCount < 2)
                {
                    _scaleExtendCooldown = 0.55f;
                    SpawnNextScaleSlab(player);
                }
                break;

            case E_CardEffect.VineZip:
                // 점프해 상단 덩굴(HForestVineGrip)을 잡았을 때만 매달리기 -> 재점프 도약이 발동됨
                break;

            case E_CardEffect.SporeFloat:
                // 포자 계단(HSporeStepMushroom) 버섯 발판들이 발판 위·공중 경로에 생성되어 플레이어가 직접 밟고 오름
                break;

            case E_CardEffect.AmberShield:
                if (!_isForestStepLatched && _amberStepCooldown <= 0f)
                {
                    _isForestStepLatched = true;
                    _amberStepCooldown = 0.90f;
                    player.ActivateAmberShield(10.0f);
                    player.ClearSmartLandingTarget();
                    player.GrantAmberCharge(10.0f);
                    PurifyNearbyHazards(playVfx: true, maxRangeOverride: 5.5f);
                    HVfxManager.PlayCardInstallVfx(footPos + Vector3.up * 0.35f, E_CardEffect.AmberShield);
                    if (HSoundMng.HasClip(SoundClipNames.CatapultLaunch))
                        HSoundMng.PlayEffect(SoundClipNames.CatapultLaunch);
                    player.TriggerFloatingBonusText("<color=#FBBF24>호박 수호막! 공중 [점프]로 돌진</color>");
                }
                break;

            case E_CardEffect.PurifyWind:
                if (!_isForestStepLatched && _purifyBoostCooldown <= 0f)
                {
                    _isForestStepLatched = true;
                    _purifyBoostCooldown = 0.90f;
                    player.ClearSmartLandingTarget();
                    PurifyNearbyHazards(playVfx: true, maxRangeOverride: 15.0f);
                    player.ActivatePurifyWindBuff(6.5f);
                    player.GrantAirDash(6.5f, this);
                    HVfxManager.PlayCardInstallVfx(footPos + Vector3.up * 0.25f, E_CardEffect.PurifyWind);
                    if (HSoundMng.HasClip(SoundClipNames.PlayerJump))
                        HSoundMng.PlayEffect(SoundClipNames.PlayerJump);
                    player.TriggerFloatingBonusText("<color=#86EFAC>정화 완료! 공중 [점프]로 에어 대시</color>");
                }
                break;

            default:
                // [중요] Scale, Rotate, Bridge, SafetyNet, SlowMovingBlock, Conveyor, Magnet, Float, Updraft 등
                // 즉각적인 도약 인터랙션이 없는 특성은 밟아도 이펙트를 띄우지 않음 (능력 미작동 시 이펙트 발생 버그 원천 해결)
                break;
        }
    }

    /// <summary>
    /// 현재 발판과 동일한 스테이지(코스)에 속한 모든 유효 퍼즐 발판들을 필터링하여 반환합니다.
    /// (다른 스테이지 발판이 섞여 엉뚱한 방향으로 발사/워프/부스터 이동되는 현상 원천 방지)
    /// </summary>
    public List<PuzzleInteractableObject> GetSameStagePlatforms()
    {
        var result = new List<PuzzleInteractableObject>();
        Vector3 currentPos = transform.position;
        var all = AllPlatforms;

        foreach (var plat in all)
        {
            if (plat == null || plat == this) continue;

            // 1. 같은 부모 아래에 있는 발판이면 즉시 인정
            if (transform.parent != null && plat.transform.parent != null && transform.parent == plat.transform.parent)
            {
                result.Add(plat);
                continue;
            }

            // 2. 스테이지 간 X 간격(70m) 기준, X 거리 25m 이내인 동일 코스 발판만 인정
            if (Mathf.Abs(plat.transform.position.x - currentPos.x) <= 25.0f)
            {
                result.Add(plat);
            }
        }
        return result;
    }

    /// <summary>
    /// 현재 발판이 속한 스테이지의 디딤돌 계층 구조(Hierarchy Sibling Order) 및 코스 정의를 기반으로
    /// 코스 진행 순서상 바로 다음 디딤돌(Transform)을 100% 정밀하게 산출합니다.
    /// U턴(-Z 방향 헤어핀), 90도 회전, 지그재그 구간에서도 오차 없이 완벽한 다음 발판을 반환합니다.
    /// </summary>
    public Transform ResolveNextCourseSteppingStone()
    {
        if (_cachedNextStoneVersion == _stageCacheVersion &&
            (_cachedNextStone == null || _cachedNextStone.gameObject.activeInHierarchy))
        {
            return _cachedNextStone;
        }

        _cachedNextStone = ResolveNextCourseSteppingStoneInternal();
        _cachedNextStoneVersion = _stageCacheVersion;
        return _cachedNextStone;
    }

    private Transform ResolveNextCourseSteppingStoneInternal()
    {
        Vector3 currentPos = transform.position;

        // 1. 스테이지 번호 판별 (부모 계층 우선 -> 활성 스테이지 -> X좌표 폴백)
        int stageNum = 0;
        bool isLegacyEnvStage1 = false;
        Transform cursor = transform.parent;
        while (cursor != null)
        {
            string pName = cursor.name;
            if (string.Equals(pName, "[CustomPuzzlePlatforms]", System.StringComparison.OrdinalIgnoreCase) ||
                string.Equals(pName, "Environment", System.StringComparison.OrdinalIgnoreCase))
            {
                stageNum = 1;
                isLegacyEnvStage1 = true;
                break;
            }
            if (pName.StartsWith("[Stage_") && pName.EndsWith("_Platforms]"))
            {
                int firstUnder = pName.IndexOf('_');
                int secondUnder = pName.IndexOf('_', firstUnder + 1);
                if (firstUnder >= 0 && secondUnder > firstUnder + 1 &&
                    int.TryParse(pName.Substring(firstUnder + 1, secondUnder - firstUnder - 1), out int parsedStage))
                {
                    stageNum = parsedStage;
                    break;
                }
            }
            cursor = cursor.parent;
        }
        if (stageNum <= 0)
        {
            if (GameScene.I != null && GameScene.I.currentStageNumber > 0)
            {
                int localStage = HChapterContext.ToLocalStageNumber(GameScene.I.currentStageNumber);
                stageNum = GameScene.I.CurrentChapter == 2 ? localStage : ((localStage - 1) % 6) + 1;
                if (stageNum == 1 && GameObject.Find("[Stage_1_Platforms]") == null && GameObject.Find("Plat_0_Start") != null)
                    isLegacyEnvStage1 = true;
            }
            else
            {
                float x = currentPos.x;
                if (x > 320f) stageNum = 6;
                else if (x > 250f) stageNum = 5;
                else if (x > 180f) stageNum = 4;
                else if (x > 110f) stageNum = 3;
                else if (x > 45f) stageNum = 2;
                else
                {
                    stageNum = 1;
                    isLegacyEnvStage1 = GameObject.Find("[Stage_1_Platforms]") == null && GameObject.Find("Plat_0_Start") != null;
                }
            }
        }

        List<Transform> stones = new List<Transform>();
        Transform goal = null;

        if (stageNum == 1 && isLegacyEnvStage1)
        {
            string[] s1Names = new string[] {
                "Plat_0_Start", "Plat_1_Basic", "Plat_2_Turn",
                "Plat_3_LongJump_Gap", "Plat_4_HighWall",
                "S1_Hub", "S1_Step_A1", "S1_A1_Fire", "S1_Step_A2", "S1_A2_Ice", "S1_A3", "S1_A3b",
                "S1_A4", "S1_Pillar", "S1_A5"
            };
            for (int i = 0; i < s1Names.Length; i++)
            {
                GameObject go = GameObject.Find(s1Names[i]);
                if (go != null && go.activeInHierarchy && !stones.Contains(go.transform))
                    stones.Add(go.transform);
            }
            GameObject g = GameObject.Find("Plat_5_Goal");
            if (g != null) goal = g.transform;
        }
        else
        {
            GameObject root = GameObject.Find($"[Stage_{stageNum}_Platforms]");
            if (root != null)
            {
                for (int i = 0; i < root.transform.childCount; i++)
                {
                    Transform ch = root.transform.GetChild(i);
                    if (!ch.gameObject.activeInHierarchy) continue;
                    string chName = ch.name;
                    if (chName.Contains("DynamicPuzzleBlocks") || chName.Contains("Decorations"))
                        continue;
                    if (chName.Contains("Goal"))
                    {
                        if (!chName.Contains("Marker") && ch.GetComponent<HStageMarker>() == null)
                            goal = ch;
                        continue;
                    }

                    bool hasPlatformComp = ch.GetComponent<PuzzleInteractableObject>() != null
                        || ch.GetComponent<HPillar>() != null
                        || ch.GetComponent<HFirePlatform>() != null
                        || ch.GetComponent<HIcePlatform>() != null;
                    if (!hasPlatformComp)
                    {
                        if (ch.GetComponent<HStageObject>() != null || ch.GetComponent<HStageMarker>() != null)
                            continue;
                        if (chName.Contains("SpikeFloor") || chName.Contains("Mob") || chName.Contains("Spikes") ||
                            chName.Contains("Spike_") || chName.Contains("_Spike") ||
                            chName.Contains("_Snap_") || chName.Contains("SnapTrap") ||
                            chName.Contains("_Spore_") || chName.Contains("SporeVent") ||
                            chName.Contains("_Wind_") || chName.Contains("WindGust") ||
                            chName.Contains("Marker") || chName.Contains("Ladder") ||
                            chName.Contains("Sawblade") || chName.Contains("_Saw_") ||
                            chName.Contains("Traphome"))
                            continue;
                    }
                    stones.Add(ch);
                }
            }
        }

        if (goal == null)
        {
            Vector3 goalPos = ResolveNearestGoalPosition();
            int hitCount = Physics.OverlapSphereNonAlloc(goalPos, 2.5f, _sharedOverlapBuffer);
            for (int i = 0; i < hitCount; i++)
            {
                var hitCol = _sharedOverlapBuffer[i];
                if (hitCol == null || hitCol.name.Contains("Marker") || hitCol.GetComponent<HStageMarker>() != null) continue;
                if (hitCol.name.Contains("Goal") || hitCol.GetComponent<HJumpMapGoal>() != null)
                {
                    goal = hitCol.GetComponent<PuzzleInteractableObject>() != null
                        ? hitCol.transform
                        : (hitCol.transform.parent != null && hitCol.transform.parent.name.Contains("Goal") ? hitCol.transform.parent : hitCol.transform);
                    break;
                }
            }
        }

        // 2. 현재 발판 위치를 stones 목록에서 검색 (자식 콜라이더일 경우 부모도 확인)
        int idx = stones.IndexOf(transform);
        if (idx < 0 && transform.parent != null)
        {
            idx = stones.IndexOf(transform.parent);
        }

        if (idx >= 0)
        {
            if (idx + 1 < stones.Count)
                return stones[idx + 1];
            return goal;
        }

        // 3. 목록에 없는 동적 발판(예: PF_MovingBlock 등)인 경우:
        // 코스 구간(stones[i] -> nextCandidate) 중 현재 위치보다 진행 방향 앞쪽에 위치한 가장 가까운 다음 발판을 선택하여 역주행 원천 차단
        Transform bestForwardTarget = null;
        float bestForwardScore = float.MaxValue;

        for (int i = 0; i < stones.Count; i++)
        {
            Transform nextCandidate = (i + 1 < stones.Count) ? stones[i + 1] : goal;
            if (nextCandidate == null || nextCandidate == transform) continue;

            Vector3 segDir = nextCandidate.position - stones[i].position;
            segDir.y = 0f;
            Vector3 toNext = nextCandidate.position - currentPos;
            toNext.y = 0f;

            if (toNext.sqrMagnitude < 0.25f) continue;

            // 구간 진행 방향과 현재 발판->다음 후보 방향의 내적이 양수(전방)인 후보만 인정
            if (segDir.sqrMagnitude > 0.01f && Vector3.Dot(segDir.normalized, toNext.normalized) < 0.1f)
                continue;

            float distToStone = Vector3.Distance(currentPos, stones[i].position);
            if (distToStone < bestForwardScore)
            {
                bestForwardScore = distToStone;
                bestForwardTarget = nextCandidate;
            }
        }

        if (bestForwardTarget != null)
            return bestForwardTarget;

        return goal;
    }

    /// <summary>
    /// 현재 발판에서 코스 진행 순서에 따른 "바로 다음 발판" 또는 "최종 골 지점"을 정밀 탐색합니다.
    /// 계층 구조([Stage_X_Platforms])의 형제 순서 및 Stage 1 시퀀스를 기반으로
    /// U턴(-Z 헤어핀 구간), 급커브, 횡이동에 관계없이 100% 완벽한 진행 방향을 보장합니다.
    /// </summary>
    public bool FindNextCourseTarget(out Vector3 targetPos, out PuzzleInteractableObject nextPlatform)
    {
        targetPos = Vector3.zero;
        nextPlatform = null;

        Transform nextTargetTr = ResolveNextCourseSteppingStone();
        if (nextTargetTr != null)
        {
            nextPlatform = nextTargetTr.GetComponent<PuzzleInteractableObject>();
            if (nextPlatform == null)
            {
                var pillar = nextTargetTr.GetComponent<HPillar>();
                nextPlatform = pillar != null ? pillar.AbilityPad : nextTargetTr.GetComponentInChildren<PuzzleInteractableObject>();
            }
            if (nextPlatform != null)
            {
                targetPos = nextPlatform.GetSafeStandingPosition();
            }
            else
            {
                var pillar = nextTargetTr.GetComponent<HPillar>();
                if (pillar != null)
                {
                    Bounds pb = pillar.GetTopBounds();
                    targetPos = new Vector3(pb.center.x, pb.max.y + 0.1f, pb.center.z);
                }
                else
                {
                    Collider col = nextTargetTr.GetComponent<Collider>();
                    if (col != null)
                    {
                        targetPos = new Vector3(col.bounds.center.x, col.bounds.max.y + 0.15f, col.bounds.center.z);
                    }
                    else
                    {
                        targetPos = nextTargetTr.position + Vector3.up * 0.5f;
                    }
                }
            }
            return true;
        }

        // 폴백: 골 지점
        targetPos = ResolveNearestGoalPosition();
        return false;
    }

    private void SpawnNextScaleSlab(HPlatformerPlayer player)
    {
        if (player == null || _scaleExtensionCount >= 2) return;
        _scaleExtensionCount++;

        Vector3 inputDir = player.GetInputMoveDirection();
        Vector3 dir = inputDir.sqrMagnitude > 0.05f ? inputDir.normalized : GetCourseForwardDirection();
        Collider col = GetComponent<Collider>();
        Bounds b = col != null ? col.bounds : new Bounds(transform.position, transform.localScale);

        float halfSpan = Mathf.Abs(dir.x) * b.extents.x + Mathf.Abs(dir.z) * b.extents.z;
        float slabLen = 3.0f;
        float advance = halfSpan + slabLen * 0.5f + (_scaleExtensionCount - 1) * (slabLen + 0.15f);
        Vector3 slabPos = new Vector3(b.center.x, b.max.y - 0.18f, b.center.z) + dir * advance;

        GameObject slab = GameObject.CreatePrimitive(PrimitiveType.Cube);
        slab.name = $"ScaleSlab_{_scaleExtensionCount}_{gameObject.name}";
        slab.transform.position = slabPos;
        slab.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
        slab.transform.localScale = new Vector3(Mathf.Clamp(Mathf.Min(b.size.x, b.size.z), 1.8f, 3.0f), 0.36f, slabLen);
        if (transform.parent != null)
            slab.transform.SetParent(transform.parent, true);

        var rend = slab.GetComponent<Renderer>();
        if (rend != null)
        {
            Material mat = GetTraitMaterial(E_CardEffect.Scale);
            if (mat != null) rend.sharedMaterial = mat;
        }
        _spawnedScaleSlabs.Add(slab);

        PurifyNearbyHazards(playVfx: true);
        if (HQuarterViewCamera.I != null)
            HQuarterViewCamera.I.TriggerShake(0.14f, 0.15f);
        HSoundMng.PlayEffect(SoundClipNames.BridgeSlam);
        HVfxManager.SpawnParticleBurst(slabPos + Vector3.up * 0.2f, scaleColor, Color.white, count: 14, speedMin: 1.5f, speedMax: 4.0f, sizeMin: 0.18f, sizeMax: 0.35f, gravity: 0.4f, useStar: false);
        player.TriggerFloatingBonusText($"<color=#FDBA74>지각 융기! ({_scaleExtensionCount}/2)</color>");
    }

    private void FireJumpCharge(HPlatformerPlayer player, bool fromManualJump)
    {
        if (player == null) return;
        _isBounceCharging = false;
        _bounceCooldown = 0.50f;
        _squashTimer = 1.0f;
        transform.rotation = _initialRotation;

        bool isJustTiming = fromManualJump && _bounceChargeTimer >= 0.14f;
        float baseForce = Mathf.Max(playerBounceForce, 18.5f);
        float finalForce = isJustTiming ? baseForce * 1.22f : (fromManualJump ? baseForce * 1.05f : baseForce);

        if (HSoundMng.HasClip("Platform_Bounce"))
            HSoundMng.PlayEffect("Platform_Bounce");
        if (HQuarterViewCamera.I != null)
        {
            HQuarterViewCamera.I.TriggerFovPunch(isJustTiming ? 4.4f : 3.0f);
            HQuarterViewCamera.I.TriggerShake(isJustTiming ? 0.13f : 0.09f, 0.12f);
        }
        HVfxManager.PlayBounceVfx(player.GetFootPosition(), isSuper: isJustTiming);
        if (isJustTiming)
            player.TriggerFloatingBonusText("<color=#6EE7B7>저스트 바운스!</color>");

        player.ClearSmartLandingTarget();
        player.LaunchUpward(finalForce);
    }

    private void FireSlimeSling(HPlatformerPlayer player)
    {
        if (player == null) return;
        _isBounceCharging = false;
        _bounceCooldown = 0.55f;
        _squashTimer = 1.0f;
        transform.rotation = _initialRotation;

        Vector3 dir = _slimeAimDir.sqrMagnitude > 0.01f ? _slimeAimDir.normalized : GetCourseForwardDirection();
        float upForce = Mathf.Max(playerSuperBounceForce, 21.5f);

        if (HSoundMng.HasClip("Platform_SuperBounce"))
            HSoundMng.PlayEffect("Platform_SuperBounce");
        if (HQuarterViewCamera.I != null)
        {
            HQuarterViewCamera.I.TriggerFovPunch(4.5f);
            HQuarterViewCamera.I.TriggerShake(0.15f, 0.16f);
        }
        HVfxManager.PlayBounceVfx(player.GetFootPosition(), isSuper: true);
        player.ClearSmartLandingTarget();
        player.LaunchSlimeSling(dir, 9.5f, upForce);
        player.TriggerFloatingBonusText("<color=#FCD34D>슬라임 슬링! 공중 [점프]로 급강하</color>");
    }

    private void FireAimedCatapult(HPlatformerPlayer player)
    {
        if (player == null) return;
        _isCatapultAiming = false;
        _catapultCooldown = 0.85f;
        _squashTimer = 1.0f;

        Vector3 launchDir = _catapultLaunchDir.sqrMagnitude > 0.01f
            ? _catapultLaunchDir.normalized
            : GetCourseForwardDirection();
        float aimT = Mathf.PingPong(_catapultAimTimer * 1.15f, 1.0f);
        float speed = Mathf.Lerp(17.5f, 9.5f, aimT);
        float upForce = Mathf.Lerp(13.5f, 22.8f, aimT);

        if (HQuarterViewCamera.I != null)
        {
            HQuarterViewCamera.I.TriggerFovPunch(5.5f);
            HQuarterViewCamera.I.TriggerShake(0.18f, 0.20f);
        }
        HSoundMng.PlayEffect(SoundClipNames.CatapultLaunch);
        HVfxManager.PlayCatapultLaunchVfx(player.transform.position, launchDir, player);
        player.ClearSmartLandingTarget();
        player.LaunchInDirection(launchDir, speed, upForce, 0.12f);
    }

    private void StartShadowCloneThrow(HPlatformerPlayer player)
    {
        ClearShadowClone();
        _isShadowActive = true;
        _shadowTimer = 0f;
        _shadowLanded = false;
        _activeInteractivePlatform = this;

        Vector3 inputDir = player.GetInputMoveDirection();
        Vector3 dir = inputDir.sqrMagnitude > 0.05f ? inputDir.normalized : GetCourseForwardDirection();
        _shadowPos = player.transform.position + Vector3.up * 0.65f;
        _shadowVel = dir * 13.5f + Vector3.up * 7.5f;

        var orb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        orb.name = "ShadowCloneOrb";
        var col = orb.GetComponent<Collider>();
        if (col != null) Destroy(col);
        orb.transform.position = _shadowPos;
        orb.transform.localScale = Vector3.one * 0.75f;
        var rend = orb.GetComponent<Renderer>();
        if (rend != null)
        {
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            Color shadowCol = new Color(0.65f, 0.22f, 0.95f, 1.0f);
            mat.color = shadowCol;
            if (mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", shadowCol * 2.4f);
            }
            rend.sharedMaterial = mat;
        }
        _shadowCloneObj = orb;

        if (HSoundMng.HasClip("Platform_Teleport"))
            HSoundMng.PlayEffect("Platform_Teleport");
        player.TriggerFloatingBonusText("<color=#D8B4FE>원하는 타이밍에 [점프]로 그림자와 치환!</color>");
    }

    private void UpdateShadowCloneFlight(float dt)
    {
        if (!_isShadowActive) return;
        _shadowTimer += dt;
        var player = HPlatformerPlayer.I;
        if (_shadowTimer >= 1.65f || player == null || player.IsDying)
        {
            ClearShadowClone();
            _teleportCooldown = 0.6f;
            return;
        }

        if (!_shadowLanded)
        {
            Vector3 steer = player.GetInputMoveDirection();
            if (steer.sqrMagnitude > 0.04f)
            {
                Vector3 horiz = new Vector3(_shadowVel.x, 0f, _shadowVel.z);
                float spd = Mathf.Max(horiz.magnitude, 10.0f);
                Vector3 targetHoriz = steer.normalized * spd;
                horiz = Vector3.Lerp(horiz, targetHoriz, dt * 4.5f);
                _shadowVel.x = horiz.x;
                _shadowVel.z = horiz.z;
            }

            _shadowVel.y -= 18.0f * dt;
            Vector3 nextPos = _shadowPos + _shadowVel * dt;

            if (_shadowVel.y <= 0f && Physics.Linecast(_shadowPos, nextPos + Vector3.down * 0.25f, out RaycastHit hit, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.normal.y >= 0.55f && hit.collider != null && !hit.collider.CompareTag("Player"))
                {
                    _shadowPos = hit.point + Vector3.up * 0.12f;
                    _shadowVel = Vector3.zero;
                    _shadowLanded = true;
                }
                else
                {
                    _shadowPos = nextPos;
                }
            }
            else
            {
                _shadowPos = nextPos;
            }
        }

        if (_shadowCloneObj != null)
        {
            _shadowCloneObj.transform.position = _shadowPos;
            float pulse = 0.72f + Mathf.Sin(Time.time * 12f) * 0.12f;
            _shadowCloneObj.transform.localScale = Vector3.one * pulse;
        }
    }

    private void ExecuteShadowSwap(HPlatformerPlayer player)
    {
        if (player == null || !_isShadowActive) return;
        Vector3 fromPos = player.transform.position;
        Vector3 dest = _shadowLanded ? _shadowPos : (_shadowPos + Vector3.up * 0.1f);

        if (HSoundMng.HasClip("Platform_Teleport"))
            HSoundMng.PlayEffect("Platform_Teleport");
        if (HQuarterViewCamera.I != null)
        {
            HQuarterViewCamera.I.TriggerFovPunch(4.0f);
            HQuarterViewCamera.I.TriggerShake(0.12f, 0.14f);
        }
        HVfxManager.PlayTeleportVfx(fromPos, dest);
        player.TeleportTo(dest, preserveAirGrace: !_shadowLanded);
        ClearShadowClone();
        _teleportCooldown = 1.2f;
    }

    private void ClearShadowClone()
    {
        _isShadowActive = false;
        _shadowLanded = false;
        _shadowTimer = 0f;
        if (_shadowCloneObj != null)
        {
            Destroy(_shadowCloneObj);
            _shadowCloneObj = null;
        }
    }

    /// <summary>
    /// 포탈 텔레포트 시 동일 스테이지의 바로 다음 발판 또는 골 제단으로 안전하게 순간이동 좌표를 산출합니다.
    /// </summary>
    public Vector3 GetSmartTeleportDestination(HPlatformerPlayer player)
    {
        // 1. 인스펙터에서 특정 타겟 발판이 1:1 수동 지정되어 있는 경우 최우선 사용
        if (targetTeleportPlatform != null)
        {
            return GetTeleportLandingPosition(targetTeleportPlatform, transform.position) + Vector3.up * 0.15f;
        }

        // 2. 동일 스테이지 내에서 다음 발판 또는 골 지점을 정밀 탐색
        if (FindNextCourseTarget(out Vector3 targetPos, out PuzzleInteractableObject nextPlat))
        {
            if (nextPlat != null)
            {
                Debug.Log($"<color=magenta>[스마트 워프]</color> '{gameObject.name}' -> 바로 다음 발판 '{nextPlat.name}'으로 안전하게 워프합니다.");
                return GetTeleportLandingPosition(nextPlat, transform.position) + Vector3.up * 0.15f;
            }

            // 골 지점인 경우
            Debug.Log($"<color=magenta>[스마트 워프]</color> '{gameObject.name}' -> 스테이지 골 지점으로 안전하게 워프합니다.");
            return targetPos + Vector3.up * 0.15f;
        }

        // 3. 폴백: 현재 위치에서 전방 오프셋 지점의 바닥 검사
        Vector3 candidatePos = transform.position + transform.forward * 4.5f + Vector3.up * 1.0f;
        if (Physics.Raycast(candidatePos + Vector3.up * 2.5f, Vector3.down, out RaycastHit hit, 6.0f, Physics.AllLayers, QueryTriggerInteraction.Ignore))
        {
            return hit.point + Vector3.up * 0.15f;
        }

        // 4. 안전 귀환
        return player != null ? player.spawnPosition + Vector3.up * 0.2f : transform.position;
    }

    /// <summary>
    /// 워프 착지는 다음 발판 가운데가 아니라, 출발 발판 쪽 가장자리에서 한 걸음 안쪽이다.
    /// 가운데에 가시가 깔린 발판(S2_B4 등)에 떨어져 즉사하지 않게 한다.
    /// </summary>
    private Vector3 GetTeleportLandingPosition(PuzzleInteractableObject platform, Vector3 fromPosition)
    {
        Vector3 standing = platform.GetSafeStandingPosition();
        Collider col = platform.GetComponent<Collider>();
        if (col == null) return standing;

        Bounds bounds = col.bounds;
        Vector3 towardSource = fromPosition - standing;
        towardSource.y = 0f;
        if (towardSource.sqrMagnitude < 0.04f)
            towardSource = -GetCourseForwardDirection();

        Vector3 dir = towardSource.normalized;
        float halfExtent = Mathf.Abs(dir.x) * bounds.extents.x + Mathf.Abs(dir.z) * bounds.extents.z;
        const float edgeInset = 1.25f;
        float travel = Mathf.Max(0f, halfExtent - edgeInset);

        Vector3 landed = standing + dir * travel;
        landed.y = standing.y;
        return landed;
    }

    /// <summary>
    /// 투석기 카드가 배치될 때, 다음 전방 발판 또는 골을 향해 발사 방향을 정밀하게 정렬합니다.
    /// </summary>
    public void AlignCatapultDirectionTowardsNextPlatform()
    {
        Vector3 currentPos = transform.position;
        if (FindNextCourseTarget(out Vector3 targetPos, out _))
        {
            Vector3 dir = targetPos - currentPos;
            dir.y = 0f;
            _catapultLaunchDir = dir.sqrMagnitude > 0.01f ? dir.normalized : Vector3.forward;
        }
        else
        {
            _catapultLaunchDir = GetCourseForwardDirection();
        }
    }

    /// <summary>
    /// 현재 발판에서 다음 유효 전방 발판 또는 골 지점을 향하는 수평 단위 방향 벡터를 계산합니다.
    /// </summary>
    public Vector3 GetCourseForwardDirection()
    {
        Vector3 currentPos = transform.position;
        if (FindNextCourseTarget(out Vector3 targetPos, out _))
        {
            Vector3 dir = targetPos - currentPos;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.01f)
                return dir.normalized;
        }

        Vector3 goalPos = ResolveNearestGoalPosition();
        Vector3 fallbackDir = goalPos - currentPos;
        fallbackDir.y = 0f;
        return fallbackDir.sqrMagnitude > 0.01f ? fallbackDir.normalized : Vector3.forward;
    }

    /// <summary>
    /// 현재 발판이 속한 스테이지의 유효한 골 위치(HJumpMapGoal)를 정확하게 반환합니다.
    /// (다른 스테이지 골 또는 하드코딩된 과거 골 좌표로 튀는 현상 완전 방지)
    /// </summary>
    private Vector3 ResolveNearestGoalPosition()
    {
        Vector3 currentPos = transform.position;
        EnsureSceneCaches();
        var goals = _cachedGoals;

        // 스테이지들은 X축으로 나란히 떨어져 배치되므로, 이 발판과 X좌표가 가장 가까운 골이 같은 스테이지의 골.
        // (스테이지가 길어져도 이웃 스테이지의 골로 잘못 매칭되지 않도록 거리 대신 X 편차를 우선 비교)
        HJumpMapGoal bestGoal = null;
        float bestDx = float.MaxValue;
        float bestDist = float.MaxValue;

        foreach (var goal in goals)
        {
            if (goal == null || !goal.gameObject.activeInHierarchy) continue;
            float dx = Mathf.Abs(goal.transform.position.x - currentPos.x);
            float dist = Vector3.Distance(currentPos, goal.transform.position);

            bool isCloserStage = dx < bestDx - 1.0f;
            bool isSameStageButNearer = Mathf.Abs(dx - bestDx) <= 1.0f && dist < bestDist;
            if (isCloserStage || isSameStageButNearer)
            {
                bestDx = Mathf.Min(dx, bestDx);
                bestDist = dist;
                bestGoal = goal;
            }
        }

        if (bestGoal != null)
        {
            return bestGoal.transform.position;
        }

        // 3. 폴백: 활성 스테이지의 Goal 이름 검색 (예: Stage_2_Plat_Goal ~ Stage_6_Plat_Goal, Plat_5_Goal)
        for (int n = 2; n <= 6; n++)
        {
            var stageGoal = GameObject.Find($"Stage_{n}_Plat_Goal");
            if (stageGoal != null && stageGoal.activeInHierarchy && Mathf.Abs(stageGoal.transform.position.x - currentPos.x) <= 25.0f)
                return stageGoal.transform.position;
        }

        var legacy = GameObject.Find("Plat_5_Goal");
        if (legacy != null && legacy.activeInHierarchy && Mathf.Abs(legacy.transform.position.x - currentPos.x) <= 25.0f)
            return legacy.transform.position;

        return currentPos + Vector3.forward * 15f;
    }

    /// <summary>
    /// 부스터 카드가 배치될 때, 다음 전방 발판 또는 골을 향해 추진 방향을 정밀하게 정렬합니다.
    /// (이전 발판으로 역주행하거나 엉뚱한 방향으로 밀리는 버그 원천 해결)
    /// </summary>
    public void AlignConveyorDirectionTowardsNextPlatform()
    {
        Vector3 currentPos = transform.position;

        if (FindNextCourseTarget(out Vector3 targetPos, out _conveyorTargetPlatform))
        {
            Vector3 dir = targetPos - currentPos;
            dir.y = 0f;
            conveyorDirection = dir.sqrMagnitude > 0.01f ? dir.normalized : Vector3.forward;
        }
        else
        {
            conveyorDirection = GetCourseForwardDirection();
        }

        string targetName = _conveyorTargetPlatform != null ? _conveyorTargetPlatform.name : "Goal";
        Debug.Log($"<color=cyan>[부스터 방향 자동 정렬]</color> '{gameObject.name}' → '{targetName}' / dir={conveyorDirection}");

        if (_renderer != null && _hasTrait && _currentTrait == E_CardEffect.Conveyor)
        {
            Vector3 worldDir = conveyorDirection.sqrMagnitude > 0.01f ? conveyorDirection.normalized : GetCourseForwardDirection();
            if (_propBlock == null) _propBlock = new MaterialPropertyBlock();
            _propBlock.Clear();
            _propBlock.SetVector("_ConveyorDir", new Vector4(worldDir.x, 0f, worldDir.z, 0f));
            _renderer.SetPropertyBlock(_propBlock);
        }
    }

    private const float ConveyorEndJumpWindow = 2.2f;

    /// <summary>부스터 진행 방향 기준 발판 끝단까지 남은 거리가 ConveyorEndJumpWindow 이내인지 검사합니다.</summary>
    private bool IsPlayerNearConveyorEnd(HPlatformerPlayer player)
    {
        Collider col = GetComponent<Collider>();
        if (col == null) return false;

        Vector3 dir = conveyorDirection;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.01f) return false;
        dir.Normalize();

        // shortcut: AABB 기준 반길이라 45도 회전된 발판에서는 끝단이 약간 어긋남, 회전 발판에 쓰게 되면 OBB로 교체
        Bounds b = col.bounds;
        float halfLen = Mathf.Abs(dir.x) * b.extents.x + Mathf.Abs(dir.z) * b.extents.z;
        float remain = halfLen - Vector3.Dot(player.GetFootPosition() - b.center, dir);
        return remain <= ConveyorEndJumpWindow;
    }

    /// <summary>레일 끝단에서 [점프]: 레일 속도를 이어받아 크게 도약합니다.</summary>
    private void FireConveyorEndJump(HPlatformerPlayer player)
    {
        Vector3 dir = conveyorDirection;
        dir.y = 0f;
        player.ClearSmartLandingTarget();
        player.LaunchDirectional(dir, Mathf.Max(conveyorSpeed, 14.5f) * 1.05f, player.GetJumpLaunchSpeed(1.35f), 0.5f);
        HVfxManager.PlayCardInstallVfx(player.GetFootPosition() + Vector3.up * 0.3f, E_CardEffect.Conveyor);
        if (HSoundMng.HasClip(SoundClipNames.PlayerJump))
            HSoundMng.PlayEffect(SoundClipNames.PlayerJump);
        player.TriggerFloatingBonusText("<color=#5EEAD4>끝단 점프!</color>");
    }

    /// <summary>
    /// 부스터(Conveyor) 발판이 플레이어에게 매 프레임 가해야 할 월드 수평 속도(m/s).
    /// </summary>
    public Vector3 GetConveyorWorldVelocity() => GetConveyorWorldVelocity(transform.position);

    /// <summary>발판에 고정된 정방향 부스터 수평 속도를 반환합니다(플레이어 위치에 따른 매 프레임 자동 조준 없음).</summary>
    public Vector3 GetConveyorWorldVelocity(Vector3 playerFootPos)
    {
        if (!_hasTrait || _currentTrait != E_CardEffect.Conveyor)
            return Vector3.zero;

        if (conveyorDirection.sqrMagnitude < 0.01f)
            AlignConveyorDirectionTowardsNextPlatform();

        Vector3 dir = conveyorDirection;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.01f)
            dir = GetCourseForwardDirection();

        float targetSpeed = Mathf.Max(conveyorSpeed, 14.5f);
        return dir.normalized * targetSpeed;
    }

    /// <summary>
    /// 도미노 브릿지: 현재 발판과 다음 발판(또는 골) 사이의 공중 구역에 디딤돌 징검다리를 가설합니다.
    /// 발판 모서리(Edge) 사이의 순수 공중 간격을 정확히 산출하여, 발판에 끼이거나 겹치지 않고
    /// 안전한 공중 여유 공간을 둔 채 균등하게 배치됩니다.
    /// </summary>
    private void SpawnBridgeSteppingStones()
    {
        ClearSpawnedObjects();

        Vector3 startPos = GetSafeStandingPosition();
        if (!FindNextCourseTarget(out Vector3 targetPos, out var nextPlatform))
        {
            targetPos = ResolveNearestGoalPosition();
        }

        // 수평 이동 방향 및 거리 산출
        Vector3 flatOffset = new Vector3(targetPos.x - startPos.x, 0f, targetPos.z - startPos.z);
        float flatDist = flatOffset.magnitude;
        Vector3 unitDir = flatDist > 0.05f ? flatOffset.normalized : GetCourseForwardDirection();

        // 두 발판의 물리 트랜스폼을 동기화한 뒤 실제 바깥 경계면(Edge) 좌표 정확 산출
        Physics.SyncTransforms();
        Collider srcCol = GetComponent<Collider>();
        Collider dstCol = nextPlatform != null ? nextPlatform.GetComponent<Collider>() : null;

        Vector3 startEdge = srcCol != null ? srcCol.ClosestPoint(startPos + unitDir * 60f) : (startPos + unitDir * 1.5f);
        Vector3 targetEdge = dstCol != null ? dstCol.ClosestPoint(targetPos - unitDir * 60f) : (targetPos - unitDir * 1.5f);

        // 두 발판 외곽선 사이의 실제 간격 (수평 Gap + 수직 높이차)
        float gapDist = Vector3.Distance(new Vector3(startEdge.x, 0f, startEdge.z), new Vector3(targetEdge.x, 0f, targetEdge.z));
        float vertGap = Mathf.Abs(targetEdge.y - startEdge.y);
        if (gapDist < 0.6f && vertGap < 1.5f)
        {
            Debug.LogWarning($"<color=orange>[도미노 브릿지]</color> 발판 사이 간격({gapDist:F2}m)이 너무 좁아 디딤돌 생성을 건너뜁니다.");
            return;
        }

        // 수평 간격과 높이차를 모두 반영해 오르막 절벽에서도 밟고 올라갈 수 있는 계단 개수 산출
        int countByDist = gapDist >= 4.5f ? 3 : (gapDist >= 2.0f ? 2 : 1);
        int countByHeight = vertGap > 1.8f ? Mathf.CeilToInt(vertGap / 1.9f) : 1;
        int stepCount = Mathf.Clamp(Mathf.Max(countByDist, countByHeight), 1, 5);
        float spacing = gapDist / (stepCount + 1);

        // 발판 모서리에 끼이거나 파묻히지 않도록 블록 크기(가로/세로)를 공중 간격에 맞춰 동적 조절
        float stepWidth = Mathf.Clamp(Mathf.Max(spacing * 0.72f, 0.95f), 0.85f, 1.45f);
        float stepLength = Mathf.Clamp(spacing * 0.65f, 0.70f, 1.30f);
        Vector3 blockSize = new Vector3(stepWidth, 0.35f, stepLength);

        // 점프 경로 방향으로 디딤돌 회전 정렬
        Quaternion blockRot = Quaternion.LookRotation(unitDir, Vector3.up);

        // 대지 정령의 전용 머티리얼 적용 (절차적 암석/이끼 셰이더)
        Material bridgeMat = GetTraitMaterial(E_CardEffect.Bridge);
        if (bridgeMat == null && _renderer != null) bridgeMat = _renderer.sharedMaterial;

        HDominoBridgeFallingBlock prevBlock = null;
        for (int i = 1; i <= stepCount; i++)
        {
            float t = (float)i / (stepCount + 1);
            Vector3 stepPos = Vector3.Lerp(startEdge, targetEdge, t);
            // 발판 표면 높이와 부드럽게 이어지는 아치형 궤적 (중앙이 약간 솟아오름)
            stepPos.y = Mathf.Lerp(startEdge.y, targetEdge.y, t) + Mathf.Sin(t * Mathf.PI) * 0.22f;

            GameObject stepCube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            stepCube.name = $"DominoBridge_Step_{i}_{gameObject.name}";
            stepCube.transform.rotation = blockRot;

            var fallingBlock = stepCube.AddComponent<HDominoBridgeFallingBlock>();
            fallingBlock.LaunchDrop(stepPos, blockSize, (i - 1) * 0.12f, bridgeMat, bridgeColor, waitForWaveTrigger: i > 1);
            if (prevBlock != null)
            {
                prevBlock.SetNextWaveBlock(fallingBlock, unitDir);
            }
            prevBlock = fallingBlock;

            _spawnedBridgeBlocks.Add(stepCube);
        }
        Debug.Log($"<color=lime>[도미노 브릿지]</color> '{gameObject.name}'에서 전방({targetPos})으로 디딤돌 {stepCount}개 가설 완료 (간격: {gapDist:F2}m, 블록크기: {stepWidth:F2}m)");
    }

    /// <summary>
    /// 세이프티 네트: 발판 아래에 거대한 추락 방지 안전망을 설치합니다.
    /// </summary>
    private void SpawnSafetyNet()
    {
        ClearSpawnedObjects();

        Collider col = GetComponent<Collider>();
        Bounds b = col != null ? col.bounds : new Bounds(transform.position, transform.localScale);

        GameObject netObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
        netObj.name = $"SafetyNet_{gameObject.name}";
        netObj.transform.position = new Vector3(b.center.x, b.min.y - 0.9f, b.center.z);
        netObj.transform.localScale = new Vector3(b.size.x * 2.8f, 0.2f, b.size.z * 2.8f);

        var netCol = netObj.GetComponent<BoxCollider>();
        if (netCol != null) netCol.isTrigger = true;

        var rend = netObj.GetComponent<Renderer>();
        if (rend != null)
        {
            Material netMat = GetTraitMaterial(E_CardEffect.SafetyNet);
            if (netMat != null)
            {
                rend.sharedMaterial = netMat;
                rend.SetPropertyBlock(null);
            }
            else
            {
                Material fallbackMat = _originalMaterial ?? Resources.Load<Material>("Materials/M_DungeonBrickPlatform");
                if (fallbackMat != null) rend.sharedMaterial = fallbackMat;
                var pb = PuzzleInteractableObject.SharedPropBlock;
                pb.Clear();
                pb.SetColor("_Color", safetyNetColor);
                pb.SetColor("_BaseColor", safetyNetColor);
                rend.SetPropertyBlock(pb);
            }
        }

        var bounce = netObj.AddComponent<HSafetyNetBounce>();
        bounce.bounceForce = 16.5f;
        bounce.ownerPlatform = this;

        _spawnedSafetyNet = netObj;
        Debug.Log($"<color=yellow>[세이프티 네트]</color> '{gameObject.name}' 하단에 추락 방지망이 설치되었습니다.");
    }



    /// <summary>
    /// 마그넷 필드: 발판을 향해 도약하거나 근처에서 체공 중인 플레이어를 발판 중심(X, Z)으로 안전하게 유도 착지시킵니다.
    /// - 수직 하향 내리찍기 방지: 플레이어가 발판보다 높은 곳에 있을 때 아래로 잡아당기지 않고 수평(X,Z)으로만 중심에 유도.
    /// - 턱걸이 구제: 플레이어가 발판 높이보다 살짝 아래에 걸쳤을 때만 상향(+Y) 부양력을 주어 기적의 세이브 연출.
    /// - 탈출 방해 방지: 플레이어가 발판에서 멀어지려는 방향으로 이동/도약 중이면 자력을 무효화하여 보행 및 전진 보장.
    /// </summary>
    private void UpdateMagnetBehavior()
    {
        var player = HPlatformerPlayer.I != null ? HPlatformerPlayer.I : FindFirstObjectByType<HPlatformerPlayer>();
        if (player == null) return;

        // 1. 플레이어가 이미 이 발판 위에 서 있거나 탑승 중이면 자력 완전 비활성화 (보행 및 도약 100% 보장)
        bool isRiding = (GetRidingPlayer() == player);
        if (isRiding)
        {
            _hasPlayerVisited = true;
            _playerDepartedCooldown = 1.2f; // 발판에서 이탈 후 1.2초간 뒤로 당김 방지
            return;
        }

        // 2. 발판을 이미 밟고 다음 발판으로 도약한 직후라면 이탈 쿨다운 동안 자력 면제
        if (_playerDepartedCooldown > 0f)
        {
            _playerDepartedCooldown -= Time.deltaTime;
            return;
        }

        Collider col = GetComponent<Collider>();
        Bounds b = col != null ? col.bounds : new Bounds(transform.position, transform.localScale);
        Vector3 targetPos = GetSafeStandingPosition();
        Vector3 pPos = player.transform.position;

        // 고도 검사: 발판보다 너무 아래(-2.0m)이거나 너무 위(+4.0m)면 자력 범위 밖
        if (pPos.y < b.min.y - 2.0f || pPos.y > b.max.y + 4.0f)
        {
            return;
        }

        // 수평 거리 계산 (X, Z 평면)
        Vector3 horizDiff = new Vector3(targetPos.x - pPos.x, 0f, targetPos.z - pPos.z);
        float horizDist = horizDiff.magnitude;

        // 3D 전체 거리
        float totalDist = Vector3.Distance(targetPos, pPos);

        if (totalDist <= magnetRadius)
        {
            // 탈출 감지: 플레이어의 수평 속도가 자석 중심에서 멀어지는 방향이고 속도가 유의미하면 자력 면제
            Vector3 horizVel = new Vector3(player.Velocity.x, 0f, player.Velocity.z);
            if (horizVel.sqrMagnitude > 1.0f && horizDist > 0.4f)
            {
                if (Vector3.Dot(horizVel.normalized, horizDiff.normalized) < -0.3f)
                {
                    // 플레이어가 자석 반대 방향으로 점프/이동 중이므로 뒤로 당기지 않고 통과시킴!
                    return;
                }
            }

            // 거리에 따른 흡착 강도 곡선 (0.0 ~ 1.0)
            float normalizedDist = Mathf.Clamp01(totalDist / magnetRadius);
            float pullCurve = Mathf.Pow(1.0f - normalizedDist, 1.5f);
            float currentPullSpeed = Mathf.Lerp(2.2f, magnetPullSpeed, pullCurve);

            Vector3 pullMotion = Vector3.zero;

            // 1) 수평(X, Z) 유도: 중심에 다가갈수록 부드럽게 감쇠하여 흔들림 방지
            if (horizDist > 0.12f)
            {
                Vector3 horizDir = horizDiff / horizDist;
                float horizDamp = Mathf.Clamp01(horizDist / 0.5f);
                pullMotion += horizDir * (currentPullSpeed * horizDamp * Time.deltaTime);
            }

            // 2) 수직(Y) 거동 분리:
            // - 플레이어가 발판보다 높은 곳에 있을 때: 아래로 절대 당기지 않음! (내리찍힘 방지) 낙하 속도만 부드럽게 완충
            if (pPos.y >= b.max.y)
            {
                player.DampenFallVelocity(0.92f);
            }
            // - 플레이어가 발판 높이보다 살짝 아래에 걸쳤을 때: 발판 위로 살짝 리프팅하여 안착 구제!
            else if (pPos.y >= b.min.y - 1.2f)
            {
                float liftSpeed = 4.2f * pullCurve;
                pullMotion += Vector3.up * (liftSpeed * Time.deltaTime);
                player.DampenFallVelocity(0.4f);
            }

            if (pullMotion.sqrMagnitude > 0.0001f)
            {
                player.ApplyExternalMotion(pullMotion);
                if (Time.unscaledTime - _lastMagnetSoundTime >= FieldSoundCooldown)
                {
                    _lastMagnetSoundTime = Time.unscaledTime;
                    HSoundMng.PlayEffect(SoundClipNames.MagnetPull);
                }
            }

            // 흡착 중 발판 미세 진동 펄스 피드백
            float magnetPulse = 1.0f + Mathf.Sin(Time.time * 14.0f) * 0.035f;
            transform.localScale = new Vector3(_initialScale.x * magnetPulse, _initialScale.y, _initialScale.z * magnetPulse);
        }
    }

    /// <summary>
    /// 상승 기류(Updraft): 공중에 부드러운 바람 기둥을 형성하여,
    /// 플레이어가 자연스럽게 붕 떠올라 정점에서 기분 좋게 둥실둥실 체공(Hovering)하도록 구현합니다.
    /// (정점에서 갑자기 뚝 떨어지거나 딱 멈추는 불쾌한 현상 완전 제거)
    /// </summary>
    private void UpdateUpdraftBehavior()
    {
        var player = HPlatformerPlayer.I != null ? HPlatformerPlayer.I : FindFirstObjectByType<HPlatformerPlayer>();
        if (player == null) return;

        Collider col = GetComponent<Collider>();
        Bounds b = col != null ? col.bounds : new Bounds(transform.position, transform.localScale);
        Vector3 pPos = player.transform.position;

        // 수평 반경 검사 (발판 크기 기준 1.4배 영역)
        float horizDistX = Mathf.Abs(pPos.x - b.center.x);
        float horizDistZ = Mathf.Abs(pPos.z - b.center.z);
        bool inColumn = (horizDistX <= b.extents.x * 1.4f && horizDistZ <= b.extents.z * 1.4f);

        // 다음 발판 높이에 맞춰 기류 높이를 자동으로 스마트 확장
        float effectiveUpdraftHeight = updraftHeight;
        if (FindNextCourseTarget(out Vector3 nextTargetPos, out _))
        {
            float deltaY = nextTargetPos.y - b.max.y;
            if (deltaY > 1.0f)
            {
                effectiveUpdraftHeight = Mathf.Max(updraftHeight, deltaY + 1.2f);
            }
        }

        float apexY = b.max.y + effectiveUpdraftHeight;
        float bottomY = b.max.y - 0.3f;

        if (inColumn && pPos.y >= bottomY && pPos.y <= apexY + 1.5f)
        {
            if (Time.unscaledTime - _lastUpdraftSoundTime >= FieldSoundCooldown)
            {
                _lastUpdraftSoundTime = Time.unscaledTime;
                HSoundMng.PlayEffect(SoundClipNames.UpdraftWind);
            }

            if (player.IsUpdraftJumpSuppressed) return;

            float heightRatio = Mathf.Clamp01((pPos.y - b.max.y) / effectiveUpdraftHeight);
            player.NotifyUpdraftGliding(heightRatio >= 0.55f);
            player.ActivateUpdraftWindGlideBuff(1.65f);

            if (heightRatio < 0.70f)
            {
                // [1단계: 상승 가속 구간] 아래쪽에서는 경쾌하고 시원하게 솟구침
                float climbSpeed = Mathf.Lerp(updraftSpeed * 1.25f, updraftSpeed * 0.75f, heightRatio / 0.70f);
                player.ApplyExternalMotion(Vector3.up * (climbSpeed * Time.deltaTime));
                player.DampenFallVelocity(0.25f);
            }
            else
            {
                // [2단계: 정점 체공 & 부유 구간]
                // 딱 멈추는 불쾌한 단절을 없애고, 정점 부근에서 바람을 타고 둥실둥실(Bobbing) 부유!
                float windBob = Mathf.Sin(Time.time * 4.0f) * 0.45f;
                float targetHoverY = apexY + windBob;
                float hoverDelta = targetHoverY - pPos.y;

                // 정점 높이로 부드럽게 감속 수렴 (활공 점프로 상승 중일 때는 아래로 끌어내리지 않음)
                float hoverPush = Mathf.Clamp(hoverDelta * 3.5f, -2.0f, 3.5f);
                if (hoverPush < 0f && player.Velocity.y > 0.15f)
                {
                    hoverPush = 0f;
                }
                player.ApplyExternalMotion(Vector3.up * (hoverPush * Time.deltaTime));

                // 공중 체공 중 낙하 가속도 거의 무력화 (구름 위 글라이딩 체감)
                player.DampenFallVelocity(0.05f);
            }
        }
    }

    /// <summary>
    /// 마그넷 필드 시각화: 불투명 깡통 실린더 글리치를 제거하고, 발판 자체의 신비로운 전자기 펄스로 표현합니다.
    /// </summary>
    private void CreateMagnetRingVisual()
    {
        if (_spawnedMagnetRing != null)
        {
            Destroy(_spawnedMagnetRing);
            _spawnedMagnetRing = null;
        }
    }

    private void UpdateMagnetVisual()
    {
        if (!_hasTrait || _currentTrait != E_CardEffect.Magnet) return;

        var player = HPlatformerPlayer.I != null ? HPlatformerPlayer.I : FindFirstObjectByType<HPlatformerPlayer>();
        bool isAttracting = false;
        if (player != null && GetRidingPlayer() == null && _playerDepartedCooldown <= 0f)
        {
            float d = Vector3.Distance(GetSafeStandingPosition(), player.transform.position);
            if (d <= magnetRadius) isAttracting = true;
        }

        // 평상시에는 은은한 자력 호흡(펄스), 플레이어가 흡착 범위에 들어오면 빠르고 눈부신 전자기 반응!
        float pulseSpeed = isAttracting ? 14.0f : 3.5f;
        float wave = 0.5f + 0.5f * Mathf.Sin(Time.time * pulseSpeed);
        Color glowColor = Color.Lerp(new Color(0.08f, 0.18f, 0.40f), new Color(0.25f, 0.65f, 1.0f), wave * (isAttracting ? 0.85f : 0.4f));
        if (_renderer != null)
        {
            if (_propBlock == null) _propBlock = new MaterialPropertyBlock();
            _renderer.GetPropertyBlock(_propBlock);
            _propBlock.SetColor("_EmissionColor", glowColor);
            _renderer.SetPropertyBlock(_propBlock);
        }
    }

    private void SpawnUpdraftVisuals()
    {
        if (_spawnedUpdraftRig != null) Destroy(_spawnedUpdraftRig);

        Collider col = GetComponent<Collider>();
        Bounds b = col != null ? col.bounds : new Bounds(transform.position, transform.localScale);
        float effectiveH = updraftHeight;
        if (FindNextCourseTarget(out Vector3 nextTargetPos, out _))
        {
            float deltaY = nextTargetPos.y - b.max.y;
            if (deltaY > 1.0f)
                effectiveH = Mathf.Max(updraftHeight, deltaY + 1.2f);
        }

        var rig = new GameObject($"UpdraftRig_{gameObject.name}");
        rig.transform.position = new Vector3(b.center.x, b.max.y, b.center.z);
        rig.transform.SetParent(transform, true);
        _spawnedUpdraftRig = rig;

        Material windMat = GetTraitMaterial(E_CardEffect.Updraft) ?? HVfxManager.GetGlowMaterial();
        float ringDiam = Mathf.Clamp(Mathf.Min(b.size.x, b.size.z) * 0.92f, 1.5f, 3.4f);
        const int ringCount = 4;
        for (int i = 0; i < ringCount; i++)
        {
            float baseH = ((i + 0.5f) / ringCount) * effectiveH;
            var ring = CreateStaticRigPart(
                PrimitiveType.Cylinder,
                $"UpdraftWindRing_{i}",
                rig.transform,
                rig.transform.position + Vector3.up * baseH,
                Quaternion.identity,
                new Vector3(ringDiam, 0.05f, ringDiam),
                windMat);
            if (ring != null)
            {
                var r = ring.GetComponent<Renderer>();
                if (r != null)
                {
                    var pb = SharedPropBlock;
                    pb.Clear();
                    Color windCol = new Color(0.55f, 0.92f, 1.0f, 0.48f);
                    pb.SetColor("_Color", windCol);
                    pb.SetColor("_BaseColor", windCol);
                    pb.SetColor("_EmissionColor", windCol * 0.7f);
                    r.SetPropertyBlock(pb);
                }
            }
        }

        // 협곡 활공 경로에 공중 통과용 바람 가속 고리 2개 배치
        if (FindNextCourseTarget(out Vector3 nextTarget, out _))
        {
            Vector3 startTop = new Vector3(b.center.x, b.max.y + effectiveH * 0.85f, b.center.z);
            Vector3 endTop = new Vector3(nextTarget.x, Mathf.Max(nextTarget.y + 2.2f, startTop.y - 1.5f), nextTarget.z);
            Vector3 flatCourse = new Vector3(endTop.x - startTop.x, 0f, endTop.z - startTop.z);
            if (flatCourse.magnitude >= 3.2f)
            {
                Vector3 ringForward = flatCourse.normalized;
                Quaternion ringRot = Quaternion.LookRotation(ringForward, Vector3.up);
                for (int rIdx = 0; rIdx < 2; rIdx++)
                {
                    float rt = (rIdx == 0) ? 0.36f : 0.70f;
                    Vector3 ringPos = Vector3.Lerp(startTop, endTop, rt);
                    var boostRing = new GameObject($"UpdraftBoostRing_{rIdx}");
                    boostRing.transform.SetParent(rig.transform, false);
                    boostRing.transform.position = ringPos;
                    boostRing.transform.rotation = ringRot;

                    var trig = boostRing.AddComponent<SphereCollider>();
                    trig.isTrigger = true;
                    trig.radius = 2.0f;

                    var ringVisual = CreateStaticRigPart(
                        PrimitiveType.Cylinder,
                        "BoostRingVisual",
                        boostRing.transform,
                        ringPos,
                        ringRot * Quaternion.Euler(90f, 0f, 0f),
                        new Vector3(2.4f, 0.08f, 2.4f),
                        windMat);
                    if (ringVisual != null)
                    {
                        var rr = ringVisual.GetComponent<Renderer>();
                        if (rr != null)
                        {
                            var pb = SharedPropBlock;
                            pb.Clear();
                            Color boostCol = new Color(0.45f, 1.0f, 0.92f, 0.78f);
                            pb.SetColor("_Color", boostCol);
                            pb.SetColor("_BaseColor", boostCol);
                            pb.SetColor("_EmissionColor", boostCol * 1.8f);
                            rr.SetPropertyBlock(pb);
                        }
                    }

                    var comp = boostRing.AddComponent<HUpdraftWindRing>();
                    comp.Initialize(ringForward);
                }
            }
        }
    }

    private void UpdateUpdraftVisual()
    {
        if (!_hasTrait || _currentTrait != E_CardEffect.Updraft) return;

        // 발판 자체의 청록빛 바람 호흡 펄스 연출
        float wave = 0.5f + 0.5f * Mathf.Sin(Time.time * 4.0f);
        Color glowColor = Color.Lerp(new Color(0.06f, 0.22f, 0.28f), new Color(0.2f, 0.7f, 0.85f), wave * 0.4f);
        if (_renderer != null)
        {
            if (_propBlock == null) _propBlock = new MaterialPropertyBlock();
            _renderer.GetPropertyBlock(_propBlock);
            _propBlock.SetColor("_EmissionColor", glowColor);
            _renderer.SetPropertyBlock(_propBlock);
        }

        if (_spawnedUpdraftRig != null)
        {
            Collider col = GetComponent<Collider>();
            float spanH = updraftHeight;
            if (col != null && FindNextCourseTarget(out Vector3 nextTargetPos, out _))
            {
                float dy = nextTargetPos.y - col.bounds.max.y;
                if (dy > 1.0f) spanH = Mathf.Max(updraftHeight, dy + 1.2f);
            }

            int childCount = _spawnedUpdraftRig.transform.childCount;
            for (int i = 0; i < childCount; i++)
            {
                var ch = _spawnedUpdraftRig.transform.GetChild(i);
                float phase = ((Time.time * 0.65f) + (float)i / Mathf.Max(1, childCount)) % 1.0f;
                Vector3 lp = ch.localPosition;
                float parentYScale = Mathf.Max(0.1f, Mathf.Abs(transform.lossyScale.y));
                lp.y = (phase * spanH) / parentYScale;
                ch.localPosition = lp;
                ch.Rotate(Vector3.up, (110f + i * 25f) * Time.deltaTime, Space.Self);
            }
        }
    }

    /// <summary>
    /// 투석기 3D 발사대 시각화: 오우거의 육중한 공성 스프링 기어와 비스듬한 도약 룬 궤적을 연출합니다.
    /// </summary>
    private void SpawnCatapultVisuals()
    {
        ClearCatapultVisuals();

        Collider col = GetComponent<Collider>();
        Bounds b = col != null ? col.bounds : new Bounds(transform.position, transform.localScale);
        Vector3 topCenter = new Vector3(b.center.x, b.max.y, b.center.z);

        _spawnedCatapultRig = new GameObject($"CatapultRig_{gameObject.name}");
        _spawnedCatapultRig.transform.SetParent(transform, true);
        _spawnedCatapultRig.transform.position = topCenter;

        Vector3 launchDir = _catapultLaunchDir.sqrMagnitude > 0.01f ? _catapultLaunchDir.normalized : GetCourseForwardDirection();
        Quaternion launchRot = Quaternion.LookRotation(launchDir, Vector3.up);
        _spawnedCatapultRig.transform.rotation = launchRot;

        float padW = Mathf.Clamp(b.size.x * 0.82f, 1.6f, 3.8f);
        float padL = Mathf.Clamp(b.size.z * 0.82f, 1.6f, 3.8f);

        Material metalMat = GetTraitMaterial(E_CardEffect.Catapult);
        if (metalMat == null) metalMat = _originalMaterial;

        // 1. 하단 견고한 강철/석재 프레임 베이스 (BaseFrame)
        var baseObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
        baseObj.name = "Catapult_BaseFrame";
        baseObj.transform.SetParent(_spawnedCatapultRig.transform, false);
        baseObj.transform.localPosition = new Vector3(0f, 0.035f, 0f);
        baseObj.transform.localScale = new Vector3(padW, 0.07f, padL);
        StripCollider(baseObj);
        if (metalMat != null) baseObj.GetComponent<Renderer>().sharedMaterial = metalMat;

        // 2. 4각 코너 강화 리벳 브래킷
        float cornX = padW * 0.46f;
        float cornZ = padL * 0.46f;
        for (int cx = -1; cx <= 1; cx += 2)
        {
            for (int cz = -1; cz <= 1; cz += 2)
            {
                var bracket = GameObject.CreatePrimitive(PrimitiveType.Cube);
                bracket.name = $"Bracket_{cx}_{cz}";
                bracket.transform.SetParent(_spawnedCatapultRig.transform, false);
                bracket.transform.localPosition = new Vector3(cx * cornX, 0.08f, cz * cornZ);
                bracket.transform.localScale = new Vector3(0.28f, 0.16f, 0.28f);
                StripCollider(bracket);
                var bRend = bracket.GetComponent<Renderer>();
                if (bRend != null)
                {
                    if (metalMat != null) bRend.sharedMaterial = metalMat;
                    var pb = SharedPropBlock;
                    pb.Clear();
                    pb.SetColor("_Color", new Color(0.25f, 0.22f, 0.2f, 1f));
                    pb.SetColor("_BaseColor", new Color(0.25f, 0.22f, 0.2f, 1f));
                    bRend.SetPropertyBlock(pb);
                }
            }
        }

        // 3. 4개의 고탄성 헤비 피스톤 스프링 실린더
        _catapultPistons.Clear();
        float pX = padW * 0.36f;
        float pZ = padL * 0.36f;
        for (int cx = -1; cx <= 1; cx += 2)
        {
            for (int cz = -1; cz <= 1; cz += 2)
            {
                var piston = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                piston.name = $"Piston_{cx}_{cz}";
                piston.transform.SetParent(_spawnedCatapultRig.transform, false);
                piston.transform.localPosition = new Vector3(cx * pX, 0.10f, cz * pZ);
                piston.transform.localScale = new Vector3(0.22f, 0.08f, 0.22f);
                StripCollider(piston);
                var pRend = piston.GetComponent<Renderer>();
                if (pRend != null)
                {
                    if (metalMat != null) pRend.sharedMaterial = metalMat;
                    var pb = SharedPropBlock;
                    pb.Clear();
                    pb.SetColor("_Color", new Color(0.85f, 0.55f, 0.18f, 1f));
                    pb.SetColor("_BaseColor", new Color(0.85f, 0.55f, 0.18f, 1f));
                    pRend.SetPropertyBlock(pb);
                }
                _catapultPistons.Add(piston.transform);
            }
        }

        // 4. 스프링 도약 크래들 발판 (LaunchCradle) - 플레이어가 밟고 도약하는 황금빛 상단 플레이트
        var cradleObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cradleObj.name = "Catapult_LaunchCradle";
        cradleObj.transform.SetParent(_spawnedCatapultRig.transform, false);
        cradleObj.transform.localPosition = new Vector3(0f, 0.18f, 0f);
        cradleObj.transform.localScale = new Vector3(padW * 0.90f, 0.08f, padL * 0.90f);
        StripCollider(cradleObj);
        _catapultCradle = cradleObj.transform;
        if (metalMat != null) cradleObj.GetComponent<Renderer>().sharedMaterial = metalMat;

        // 5. 발사 방향 3중 발광 셰브론 룬 화살표 (Chevron Arrows)
        EnsureChevronMaterial();
        _catapultChevronRenderers.Clear();
        float arrowSpacing = Mathf.Min(padL * 0.22f, 0.65f);
        float wingLen = Mathf.Min(padW * 0.20f, 0.45f);

        for (int step = -1; step <= 1; step++)
        {
            float zOffset = step * arrowSpacing;
            var chevronGo = new GameObject($"Chevron_{step + 1}");
            chevronGo.transform.SetParent(_catapultCradle, false);
            chevronGo.transform.localPosition = new Vector3(0f, 0.045f, zOffset);

            // 좌측 날개
            var wingL = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wingL.name = "WingL";
            wingL.transform.SetParent(chevronGo.transform, false);
            wingL.transform.localPosition = new Vector3(-wingLen * 0.35f, 0f, -wingLen * 0.20f);
            wingL.transform.localRotation = Quaternion.Euler(0f, 35f, 0f);
            wingL.transform.localScale = new Vector3(0.08f, 0.02f, wingLen);
            StripCollider(wingL);
            var rL = wingL.GetComponent<Renderer>();
            if (rL != null) { rL.sharedMaterial = _sharedChevronMat; _catapultChevronRenderers.Add(rL); }

            // 우측 날개
            var wingR = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wingR.name = "WingR";
            wingR.transform.SetParent(chevronGo.transform, false);
            wingR.transform.localPosition = new Vector3(wingLen * 0.35f, 0f, -wingLen * 0.20f);
            wingR.transform.localRotation = Quaternion.Euler(0f, -35f, 0f);
            wingR.transform.localScale = new Vector3(0.08f, 0.02f, wingLen);
            StripCollider(wingR);
            var rR = wingR.GetComponent<Renderer>();
            if (rR != null) { rR.sharedMaterial = _sharedChevronMat; _catapultChevronRenderers.Add(rR); }
        }

        // 6. 중앙 에너지 코어 원반
        var coreObj = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        coreObj.name = "Catapult_CoreRune";
        coreObj.transform.SetParent(_catapultCradle, false);
        coreObj.transform.localPosition = new Vector3(0f, 0.042f, 0f);
        coreObj.transform.localScale = new Vector3(Mathf.Min(padW * 0.38f, 0.9f), 0.015f, Mathf.Min(padL * 0.38f, 0.9f));
        StripCollider(coreObj);
        var coreRend = coreObj.GetComponent<Renderer>();
        if (coreRend != null && _sharedChevronMat != null)
        {
            coreRend.sharedMaterial = _sharedChevronMat;
            _catapultChevronRenderers.Add(coreRend);
        }

        // 7. 따뜻하고 웅장한 호박색 에너지 조명
        var lightObj = new GameObject("Catapult_Light");
        lightObj.transform.SetParent(_catapultCradle, false);
        lightObj.transform.localPosition = new Vector3(0f, 0.45f, 0f);
        _catapultPointLight = lightObj.AddComponent<Light>();
        _catapultPointLight.type = LightType.Point;
        _catapultPointLight.color = new Color(1.0f, 0.58f, 0.12f);
        _catapultPointLight.range = 4.5f;
        _catapultPointLight.intensity = 1.35f;
        _catapultPointLight.shadows = LightShadows.None;
    }

    private void UpdateCatapultVisual(float dt)
    {
        if (_spawnedCatapultRig == null) return;

        // 1. 발사 방향 화살표 순차 펄스 점등 연출 (런웨이 유도등 효과)
        if (_catapultChevronRenderers.Count > 0)
        {
            float waveTime = Time.time * 4.5f;
            var pb = SharedPropBlock;
            for (int i = 0; i < _catapultChevronRenderers.Count; i++)
            {
                var r = _catapultChevronRenderers[i];
                if (r == null) continue;
                float pulse = 0.55f + 0.45f * Mathf.Sin(waveTime - (i / 2) * 1.2f);
                Color c = new Color(1.0f * pulse, 0.62f * pulse, 0.12f * pulse, 1.0f);
                pb.Clear();
                pb.SetColor("_Color", c);
                pb.SetColor("_BaseColor", c);
                pb.SetColor("_EmissionColor", c * 1.8f);
                r.SetPropertyBlock(pb);
            }
        }

        // 2. 스프링 크래들 상하 물리 반동 & 조준 스윙 애니메이션
        if (_catapultCradle != null)
        {
            float targetCradleY = 0.18f;
            float aimTiltDeg = 0f;
            if (_isCatapultAiming)
            {
                float aimT = Mathf.PingPong(_catapultAimTimer * 1.15f, 1.0f);
                targetCradleY = Mathf.Lerp(0.08f, 0.34f, aimT);
                aimTiltDeg = Mathf.Lerp(-16f, 22f, aimT);
            }
            else if (_squashTimer > 0f)
            {
                _squashTimer -= dt * 3.5f;
                float p = Mathf.Clamp01(_squashTimer);
                // 감쇠 조화 진동(Spring Recoil)으로 발사 순간 폭발적으로 튀어올랐다 안착
                float spring = Mathf.Sin((1f - p) * Mathf.PI * 3.2f) * Mathf.Exp(-(1f - p) * 3.0f);
                targetCradleY = 0.18f + spring * 0.35f;

                if (_catapultPointLight != null)
                {
                    _catapultPointLight.intensity = 1.35f + Mathf.Max(0f, spring) * 2.2f;
                }
            }
            else
            {
                // 유휴 상태에서 살짝 기분 좋게 숨쉬는(Hover Breathing) 모션
                targetCradleY = 0.18f + Mathf.Sin(Time.time * 2.8f) * 0.012f;
                if (_catapultPointLight != null)
                {
                    _catapultPointLight.intensity = 1.35f + Mathf.Sin(Time.time * 2.8f) * 0.25f;
                }
            }

            _catapultCradle.localPosition = new Vector3(0f, targetCradleY, 0f);
            _catapultCradle.localRotation = Quaternion.Euler(aimTiltDeg, 0f, 0f);

            // 4개 피스톤 실린더도 크래들 높이에 맞춰 정밀하게 압축/신장
            float pistonH = Mathf.Max(0.03f, targetCradleY * 0.45f);
            float pistonY = targetCradleY * 0.5f;
            for (int i = 0; i < _catapultPistons.Count; i++)
            {
                if (_catapultPistons[i] != null)
                {
                    _catapultPistons[i].localPosition = new Vector3(_catapultPistons[i].localPosition.x, pistonY, _catapultPistons[i].localPosition.z);
                    _catapultPistons[i].localScale = new Vector3(0.22f, pistonH, 0.22f);
                }
            }
        }
    }

    private void ClearCatapultVisuals()
    {
        if (_spawnedCatapultRig != null)
        {
            if (Application.isPlaying) Destroy(_spawnedCatapultRig);
            else DestroyImmediate(_spawnedCatapultRig);
            _spawnedCatapultRig = null;
            _catapultCradle = null;
            _catapultPistons.Clear();
            _catapultChevronRenderers.Clear();
            _catapultPointLight = null;
        }
    }

    private static void StripCollider(GameObject go)
    {
        if (go == null) return;
        var col = go.GetComponent<Collider>();
        if (col != null)
        {
            if (Application.isPlaying) Destroy(col);
            else DestroyImmediate(col);
        }
    }

    private static void EnsureChevronMaterial()
    {
        if (_sharedChevronMat != null) return;
        Shader s = Shader.Find("Universal Render Pipeline/Unlit")
            ?? Shader.Find("Universal Render Pipeline/Lit")
            ?? Shader.Find("Sprites/Default");
        if (s != null)
        {
            _sharedChevronMat = new Material(s);
            _sharedChevronMat.name = "M_CatapultChevron_Glow";
            _sharedChevronMat.color = new Color(1.0f, 0.65f, 0.15f, 1.0f);
        }
        else
        {
            var brick = Resources.Load<Material>("Materials/M_DungeonBrickPlatform");
            _sharedChevronMat = brick != null ? new Material(brick) : new Material(Shader.Find("UI/Default"));
        }
    }

    private void ClearSpawnedObjects()
    {
        ClearCatapultVisuals();

        for (int i = 0; i < _spawnedBridgeBlocks.Count; i++)
        {
            if (_spawnedBridgeBlocks[i] != null)
            {
                Destroy(_spawnedBridgeBlocks[i]);
            }
        }
        _spawnedBridgeBlocks.Clear();

        if (_spawnedSafetyNet != null)
        {
            Destroy(_spawnedSafetyNet);
            _spawnedSafetyNet = null;
        }

        if (_spawnedBeacon != null)
        {
            Destroy(_spawnedBeacon);
            _spawnedBeacon = null;
        }

        if (_spawnedMagnetRing != null)
        {
            Destroy(_spawnedMagnetRing);
            _spawnedMagnetRing = null;
        }

        if (_spawnedVineZipRoot != null)
        {
            Destroy(_spawnedVineZipRoot);
            _spawnedVineZipRoot = null;
            _vineZipPulley = null;
        }

        if (_spawnedSporeCluster != null)
        {
            Destroy(_spawnedSporeCluster);
            _spawnedSporeCluster = null;
        }

        if (_spawnedPurifyRing != null)
        {
            Destroy(_spawnedPurifyRing);
            _spawnedPurifyRing = null;
        }

        if (_spawnedVineLadderRoot != null)
        {
            Destroy(_spawnedVineLadderRoot);
            _spawnedVineLadderRoot = null;
        }

        if (_spawnedAmberRig != null)
        {
            Destroy(_spawnedAmberRig);
            _spawnedAmberRig = null;
        }

        if (_spawnedUpdraftRig != null)
        {
            Destroy(_spawnedUpdraftRig);
            _spawnedUpdraftRig = null;
        }

        for (int i = 0; i < _spawnedScaleSlabs.Count; i++)
        {
            if (_spawnedScaleSlabs[i] != null)
                Destroy(_spawnedScaleSlabs[i]);
        }
        _spawnedScaleSlabs.Clear();

        for (int i = 0; i < _purifiedHazards.Count; i++)
        {
            if (_purifiedHazards[i] != null)
                _purifiedHazards[i].RestoreFromPurify();
        }
        _purifiedHazards.Clear();

        _playerDepartedCooldown = 0f;
        _hasPlayerVisited = false;
    }

    private void SpawnVineZipVisuals()
    {
        if (_spawnedVineZipRoot != null) Destroy(_spawnedVineZipRoot);

        Physics.SyncTransforms();
        Vector3 startBase = GetSafeStandingPosition();
        PuzzleInteractableObject nextPlat = null;
        Vector3 destBase = startBase + GetCourseForwardDirection() * 10.5f;
        if (FindNextCourseTarget(out Vector3 foundTargetPos, out nextPlat))
        {
            destBase = nextPlat != null ? GetTeleportLandingPosition(nextPlat, transform.position) : foundTargetPos;
        }

        Vector3 flatDir = new Vector3(destBase.x - startBase.x, 0f, destBase.z - startBase.z);
        Vector3 dir = flatDir.sqrMagnitude > 0.01f ? flatDir.normalized : GetCourseForwardDirection();
        Vector3 right = Vector3.Cross(Vector3.up, dir).normalized;
        if (right.sqrMagnitude < 0.01f) right = Vector3.right;

        // 두 발판 외곽선 사이의 실제 허공(블럭과 블럭 사이) 좌표 산출
        Collider srcCol = GetComponent<Collider>();
        Collider dstCol = nextPlat != null ? nextPlat.GetComponent<Collider>() : null;
        Bounds sb = srcCol != null ? srcCol.bounds : new Bounds(transform.position, transform.localScale);
        float startHalfSpan = Mathf.Abs(dir.x) * sb.extents.x + Mathf.Abs(dir.z) * sb.extents.z;

        Vector3 startEdge = (srcCol is BoxCollider || srcCol is SphereCollider || srcCol is CapsuleCollider)
            ? srcCol.ClosestPoint(startBase + dir * 60f)
            : (startBase + dir * startHalfSpan);
        startEdge.y = startBase.y;

        Vector3 targetEdge;
        if (dstCol != null && (dstCol is BoxCollider || dstCol is SphereCollider || dstCol is CapsuleCollider))
        {
            targetEdge = dstCol.ClosestPoint(destBase - dir * 60f);
        }
        else if (dstCol != null)
        {
            Bounds db = dstCol.bounds;
            float dstHalfSpan = Mathf.Abs(dir.x) * db.extents.x + Mathf.Abs(dir.z) * db.extents.z;
            targetEdge = destBase - dir * dstHalfSpan;
        }
        else
        {
            targetEdge = destBase - dir * 1.5f;
        }
        targetEdge.y = destBase.y;

        Vector3 edgeDelta = targetEdge - startEdge;
        edgeDelta.y = 0f;
        float signedGap = Vector3.Dot(edgeDelta, dir);
        float gapDist = Mathf.Max(0f, signedGap);
        float heightDelta = destBase.y - startBase.y;
        float climbLift = Mathf.Max(0f, heightDelta);

        // 평지·내리막은 블럭 사이 중앙(+2.65m 한도), 높은 발판 앞에서는 절벽 벽면과 최소 0.90m 간격을 확보해 오르는 중 벽 파고듦 방지
        float hangAdvance;
        if (climbLift > 0.35f && gapDist <= 5.5f)
        {
            hangAdvance = gapDist >= 1.75f
                ? Mathf.Clamp(gapDist * 0.45f, 0.78f, gapDist - 0.90f)
                : (signedGap - 0.90f);
        }
        else
        {
            hangAdvance = gapDist <= 5.5f ? Mathf.Max(1.10f, gapDist * 0.5f) : 2.65f;
        }
        Vector3 gapPos = startEdge + dir * hangAdvance;
        Vector3 toTargetEdge = targetEdge - gapPos;
        toTargetEdge.y = 0f;
        float targetEdgeClearDist = Mathf.Max(0.45f, Vector3.Dot(toTargetEdge, dir));

        // 잡기 시작 높이(+3.30m ~ +3.80m)는 출발 블럭에서 점프로 쉽게 잡히도록 유지하고, 목표 발판이 높으면 상단(+3.15m 손 위치 = 발 +0.29m)까지 감아 올림
        float heightBonus = climbLift > 0.25f
            ? Mathf.Clamp(climbLift * 0.12f, 0f, 0.35f)
            : Mathf.Clamp(heightDelta * 0.28f, -0.15f, 0.35f);
        float gripRestY = startBase.y + 3.45f + heightBonus;
        float climbTargetGripY = climbLift > 0.25f
            ? Mathf.Max(gripRestY, destBase.y + 3.15f)
            : gripRestY;
        float hookY = Mathf.Max(gripRestY + 6.20f, climbTargetGripY + 4.30f);
        Vector3 gripRestPos = new Vector3(gapPos.x, gripRestY, gapPos.z);
        Vector3 topHook = new Vector3(gapPos.x, hookY, gapPos.z);

        var root = new GameObject($"VineHangRig_{gameObject.name}");
        if (transform.parent != null)
            root.transform.SetParent(transform.parent, true);
        _spawnedVineZipRoot = root;

        Material vineMat = Resources.Load<Material>("Materials/Forest/Palette/M_Forest_FoliageBright") ?? GetTraitMaterial(E_CardEffect.VineZip);
        Material leafMat = Resources.Load<Material>("Materials/Forest/Palette/M_Forest_GrassLush") ?? vineMat;
        Material flowerRedMat = Resources.Load<Material>("Materials/Forest/Palette/M_Forest_FlowerRed") ?? leafMat;
        Material flowerYellowMat = Resources.Load<Material>("Materials/Forest/Palette/M_Forest_FlowerYellow") ?? flowerRedMat;

        // 지지대 없이 블럭과 블럭 사이 상공에서 붉은 꽃이 섞인 선명한 덩굴 줄기만 아래로 내려오도록 구성
        Vector3 initialGripPos = topHook + Vector3.down * 0.55f;
        var ropeGo = CreateStaticRigPart(PrimitiveType.Cylinder, "HangingVineRope", root.transform, (topHook + initialGripPos) * 0.5f, Quaternion.identity, new Vector3(0.22f, 0.275f, 0.22f), vineMat);

        int flowerCount = Mathf.Clamp(Mathf.RoundToInt((topHook.y - gripRestPos.y) / 1.55f), 4, 8);
        var vineFlowerNodes = new Transform[flowerCount];
        for (int i = 0; i < vineFlowerNodes.Length; i++)
        {
            vineFlowerNodes[i] = CreateVineFlowerCluster($"VineFlower_{i}", root.transform, initialGripPos, i * 95f, flowerRedMat, flowerYellowMat, leafMat);
        }

        var gripGo = CreateStaticRigPart(PrimitiveType.Sphere, "VineGripNode", root.transform, initialGripPos, Quaternion.LookRotation(dir, Vector3.up), new Vector3(0.76f, 0.44f, 0.76f), leafMat);
        if (gripGo != null)
        {
            // 손잡이 매듭 주위에도 빨강 꽃잎·노랑 꽃술을 둘러 시인성을 높임
            for (int p = 0; p < 4; p++)
            {
                float ang = p * 90f * Mathf.Deg2Rad;
                Vector3 petalOffset = new Vector3(Mathf.Cos(ang) * 0.34f, 0.02f, Mathf.Sin(ang) * 0.34f);
                CreateStaticRigPart(PrimitiveType.Sphere, $"GripFlowerPetal_{p}", gripGo.transform, gripGo.transform.position + petalOffset, Quaternion.identity, new Vector3(0.26f, 0.16f, 0.26f), flowerRedMat);
            }
            CreateStaticRigPart(PrimitiveType.Sphere, "GripFlowerCore", gripGo.transform, gripGo.transform.position + Vector3.down * 0.18f, Quaternion.identity, new Vector3(0.24f, 0.18f, 0.24f), flowerYellowMat);
        }

        _vineZipPulley = gripGo != null ? gripGo.transform : null;
        if (gripGo != null)
        {
            var trig = gripGo.AddComponent<SphereCollider>();
            trig.isTrigger = true;
            trig.radius = 2.15f; // 0.76 스케일 보정: 월드 약 1.63m 포착 반경
            var grip = gripGo.AddComponent<HForestVineGrip>();
            grip.Configure(
                startBase,
                startHalfSpan,
                topHook,
                gripRestPos,
                destBase + Vector3.up * 0.15f,
                nextPlat,
                ropeGo != null ? ropeGo.transform : null,
                vineFlowerNodes,
                climbTargetGripY,
                targetEdgeClearDist,
                destBase.y);
        }
    }

    private static Transform CreateVineFlowerCluster(string clusterName, Transform parent, Vector3 worldPos, float yawDeg, Material petalMat, Material coreMat, Material leafMat)
    {
        var cluster = new GameObject(clusterName);
        cluster.transform.SetParent(parent, false);
        cluster.transform.position = worldPos;
        cluster.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);

        CreateStaticRigPart(PrimitiveType.Cube, "LeafL", cluster.transform, worldPos + cluster.transform.TransformDirection(new Vector3(-0.18f, 0.02f, 0f)), cluster.transform.rotation * Quaternion.Euler(0f, 0f, 18f), new Vector3(0.26f, 0.06f, 0.16f), leafMat);
        CreateStaticRigPart(PrimitiveType.Cube, "LeafR", cluster.transform, worldPos + cluster.transform.TransformDirection(new Vector3(0.18f, -0.02f, 0f)), cluster.transform.rotation * Quaternion.Euler(0f, 0f, -18f), new Vector3(0.26f, 0.06f, 0.16f), leafMat);

        for (int p = 0; p < 4; p++)
        {
            float ang = p * 90f * Mathf.Deg2Rad;
            Vector3 localOff = new Vector3(Mathf.Cos(ang) * 0.12f, 0f, 0.16f + Mathf.Sin(ang) * 0.12f);
            CreateStaticRigPart(PrimitiveType.Sphere, $"Petal_{p}", cluster.transform, worldPos + cluster.transform.TransformDirection(localOff), Quaternion.identity, new Vector3(0.18f, 0.14f, 0.18f), petalMat);
        }
        CreateStaticRigPart(PrimitiveType.Sphere, "FlowerCore", cluster.transform, worldPos + cluster.transform.TransformDirection(new Vector3(0f, 0f, 0.20f)), Quaternion.identity, new Vector3(0.12f, 0.12f, 0.12f), coreMat);
        return cluster.transform;
    }

    private void SpawnVineLadderVisuals()
    {
        if (_spawnedVineLadderRoot != null) Destroy(_spawnedVineLadderRoot);

        Vector3 startBase = GetSafeStandingPosition();
        PuzzleInteractableObject nextPlat = null;
        Vector3 targetPos = startBase + Vector3.up * 5.0f + GetCourseForwardDirection() * 4.5f;
        if (FindNextCourseTarget(out Vector3 foundPos, out nextPlat))
        {
            targetPos = nextPlat != null ? GetTeleportLandingPosition(nextPlat, transform.position) : foundPos;
        }

        Vector3 flatDir = targetPos - startBase;
        flatDir.y = 0f;
        Vector3 forward = flatDir.sqrMagnitude > 0.01f ? flatDir.normalized : GetCourseForwardDirection();
        float horizDist = flatDir.magnitude;

        Collider col = GetComponent<Collider>();
        Bounds b = col != null ? col.bounds : new Bounds(transform.position, transform.localScale);
        float edgeAdvance = Mathf.Max(0.85f, Mathf.Abs(forward.x) * b.extents.x + Mathf.Abs(forward.z) * b.extents.z - 0.15f);
        Vector3 postBase = startBase + forward * edgeAdvance;

        float rise = Mathf.Max(2.8f, targetPos.y - startBase.y + 0.15f);
        float topY = startBase.y + rise;

        var root = new GameObject($"VineLadderRig_{gameObject.name}");
        if (transform.parent != null)
            root.transform.SetParent(transform.parent, true);
        _spawnedVineLadderRoot = root;

        Material barkMat = Resources.Load<Material>("Materials/Forest/Palette/M_Forest_BarkWarm") ?? GetTraitMaterial(E_CardEffect.VineLadder);
        Material leafMat = Resources.Load<Material>("Materials/Forest/Palette/M_Forest_MossPlatform") ?? GetTraitMaterial(E_CardEffect.VineLadder);

        // 등반 가능한 수직 나무 기둥(몸통 콜라이더 포함)
        var pillarGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
        pillarGo.name = "VineLadderTrunk";
        pillarGo.transform.SetParent(root.transform, false);
        pillarGo.transform.position = postBase + Vector3.up * (rise * 0.5f);
        pillarGo.transform.rotation = Quaternion.LookRotation(forward, Vector3.up);
        pillarGo.transform.localScale = new Vector3(2.2f, rise, 2.2f);
        var pMr = pillarGo.GetComponent<Renderer>();
        if (pMr != null && barkMat != null) pMr.sharedMaterial = barkMat;

        // 기둥 옆면에 숲 스타일 HLadder 부착 후 런타임 치수·비주얼 즉시 재구성
        var ladderGo = new GameObject("SproutedVineLadder");
        ladderGo.transform.SetParent(root.transform, false);
        ladderGo.transform.position = postBase - forward * 1.12f;
        ladderGo.transform.rotation = Quaternion.LookRotation(-forward, Vector3.up);
        var ladder = ladderGo.AddComponent<HLadder>();
        ladder.RebuildRuntime(rise, 1.05f, 0f, true);

        // 기둥 윗면과 다음 절벽을 잇는 수관 가지 다리
        float bridgeSpan = Mathf.Max(1.6f, horizDist - edgeAdvance + 0.35f);
        Vector3 bridgeMid = postBase + forward * (bridgeSpan * 0.5f);
        bridgeMid.y = topY - 0.18f;
        var bridgeGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
        bridgeGo.name = "CanopyTopBranch";
        bridgeGo.transform.SetParent(root.transform, false);
        bridgeGo.transform.position = bridgeMid;
        bridgeGo.transform.rotation = Quaternion.LookRotation(forward, Vector3.up);
        bridgeGo.transform.localScale = new Vector3(2.1f, 0.36f, bridgeSpan);
        var bMr = bridgeGo.GetComponent<Renderer>();
        if (bMr != null && leafMat != null) bMr.sharedMaterial = leafMat;
    }

    private void SpawnAmberShieldVisuals()
    {
        if (_spawnedAmberRig != null) Destroy(_spawnedAmberRig);

        Collider col = GetComponent<Collider>();
        Bounds b = col != null ? col.bounds : new Bounds(transform.position, transform.localScale);
        var rig = new GameObject($"AmberShieldRig_{gameObject.name}");
        rig.transform.position = new Vector3(b.center.x, b.max.y, b.center.z);
        rig.transform.SetParent(transform, true);
        _spawnedAmberRig = rig;

        Vector3 dir = GetCourseForwardDirection();
        Quaternion faceRot = Quaternion.LookRotation(dir, Vector3.up);
        Material amberMat = GetTraitMaterial(E_CardEffect.AmberShield);

        // 전방을 가리키는 황금 호박 돌진 문장(V자 수정 방패)
        Vector3 right = Vector3.Cross(Vector3.up, dir).normalized;
        CreateStaticRigPart(PrimitiveType.Cube, "AmberChevronL", rig.transform, rig.transform.position - right * 0.42f + Vector3.up * 0.18f, faceRot * Quaternion.Euler(0f, 32f, 0f), new Vector3(0.22f, 0.26f, 0.82f), amberMat);
        CreateStaticRigPart(PrimitiveType.Cube, "AmberChevronR", rig.transform, rig.transform.position + right * 0.42f + Vector3.up * 0.18f, faceRot * Quaternion.Euler(0f, -32f, 0f), new Vector3(0.22f, 0.26f, 0.82f), amberMat);
        CreateStaticRigPart(PrimitiveType.Cube, "AmberCoreCrystal", rig.transform, rig.transform.position + dir * 0.35f + Vector3.up * 0.42f, faceRot * Quaternion.Euler(45f, 0f, 45f), new Vector3(0.32f, 0.32f, 0.32f), amberMat);
    }

    private void SpawnSporeFloatVisuals()
    {
        if (_spawnedSporeCluster != null) Destroy(_spawnedSporeCluster);

        Physics.SyncTransforms();
        Collider col = GetComponent<Collider>();
        Bounds b = col != null ? col.bounds : new Bounds(transform.position, transform.localScale);
        Vector3 startBase = GetSafeStandingPosition();

        PuzzleInteractableObject nextPlat = null;
        Vector3 targetBase = startBase + GetCourseForwardDirection() * 6.0f + Vector3.up * 5.0f;
        if (FindNextCourseTarget(out Vector3 foundTargetPos, out nextPlat))
        {
            targetBase = nextPlat != null ? nextPlat.GetSafeStandingPosition() : foundTargetPos;
        }

        Vector3 flatOffset = new Vector3(targetBase.x - startBase.x, 0f, targetBase.z - startBase.z);
        Vector3 unitDir = flatOffset.sqrMagnitude > 0.05f ? flatOffset.normalized : GetCourseForwardDirection();
        Vector3 right = Vector3.Cross(Vector3.up, unitDir).normalized;
        if (right.sqrMagnitude < 0.01f) right = Vector3.right;

        Collider dstCol = nextPlat != null ? nextPlat.GetComponent<Collider>() : null;
        Vector3 startEdge = col != null ? col.ClosestPoint(startBase + unitDir * 60f) : (startBase + unitDir * 1.5f);
        startEdge.y = startBase.y;
        Vector3 targetEdge = dstCol != null ? dstCol.ClosestPoint(targetBase - unitDir * 60f) : (targetBase - unitDir * 1.5f);
        targetEdge.y = targetBase.y;

        float gapDist = Vector2.Distance(new Vector2(startEdge.x, startEdge.z), new Vector2(targetEdge.x, targetEdge.z));
        float vertDiff = targetEdge.y - startEdge.y;

        // 부모 스케일 영향을 받지 않도록 독립 루트 생성 후 _spawnedSporeCluster로 회수 관리
        var cluster = new GameObject($"SporeCluster_{gameObject.name}");
        cluster.transform.position = new Vector3(b.center.x, b.max.y, b.center.z);
        if (transform.parent != null)
            cluster.transform.SetParent(transform.parent, true);
        _spawnedSporeCluster = cluster;

        Material capMat = GetTraitMaterial(E_CardEffect.SporeFloat);
        Material stemMat = Resources.Load<Material>("Materials/Forest/Palette/M_Forest_Cream") ?? capMat;

        // 출발 발판 위 작은 장식 포자 무리 (콜라이더 없음)
        float rx = Mathf.Max(0.45f, b.extents.x * 0.68f);
        float rz = Mathf.Max(0.45f, b.extents.z * 0.68f);
        CreateStaticRigPart(PrimitiveType.Sphere, "OriginSporeDecoL", cluster.transform, startBase + new Vector3(-rx, 0.08f, -rz * 0.5f), Quaternion.identity, new Vector3(0.42f, 0.22f, 0.42f), capMat);
        CreateStaticRigPart(PrimitiveType.Sphere, "OriginSporeDecoR", cluster.transform, startBase + new Vector3(rx, 0.08f, -rz * 0.5f), Quaternion.identity, new Vector3(0.36f, 0.18f, 0.36f), capMat);

        // 릴레이 포자 버섯: 1번 버섯만 먼저 피어나고, 밟을 때마다 다음 버섯(마지막은 목표 발판)으로 포물선 도약시키며 다음 버섯을 피워 올림
        bool useSteepZigzag = gapDist < 4.5f && vertDiff > 1.8f;
        // 간격이 좁은데 버섯을 3개 깔면 1m 간격 제자리 뛰기가 되므로 약 3m마다 1개만 배치
        int stepCount = useSteepZigzag ? 3 : Mathf.Clamp(Mathf.RoundToInt(gapDist / 3.2f), 1, 3);
        float[] steepLateralOffsets = { 1.55f, -1.55f, 1.05f };
        var plannedPositions = new Vector3[stepCount];

        for (int i = 1; i <= stepCount; i++)
        {
            float t = (float)i / (stepCount + 1);
            Vector3 stepPos = Vector3.Lerp(startEdge, targetEdge, t);

            if (useSteepZigzag)
            {
                stepPos += right * steepLateralOffsets[i - 1];
                stepPos.y = startEdge.y + vertDiff * (0.27f * i);
            }
            else
            {
                stepPos.y = Mathf.Lerp(startEdge.y, targetEdge.y, t) + Mathf.Sin(t * Mathf.PI) * 0.35f;
            }
            plannedPositions[i - 1] = stepPos;
        }

        Vector3 firstStepSize = useSteepZigzag
            ? new Vector3(1.85f, 0.36f, 1.85f)
            : new Vector3(Mathf.Clamp(gapDist * 0.24f, 1.35f, 1.95f), 0.36f, Mathf.Clamp(gapDist * 0.24f, 1.35f, 1.95f));

        SpawnSporeRelayStep(cluster.transform, plannedPositions, 0, firstStepSize, unitDir, capMat, stemMat, delay: 0f, finalLanding: targetBase);
    }

    public static HSporeStepMushroom SpawnSporeRelayStep(
        Transform clusterParent,
        Vector3[] plannedPositions,
        int stepIndex,
        Vector3 stepSize,
        Vector3 unitDir,
        Material capMat,
        Material stemMat,
        float delay,
        Vector3 finalLanding)
    {
        if (clusterParent == null || plannedPositions == null || stepIndex < 0 || stepIndex >= plannedPositions.Length)
            return null;

        Vector3 stepPos = plannedPositions[stepIndex];
        var stepRoot = new GameObject($"SporeStepMushroom_{stepIndex + 1}");
        stepRoot.transform.SetParent(clusterParent, false);
        stepRoot.transform.position = stepPos;
        stepRoot.transform.rotation = Quaternion.LookRotation(unitDir, Vector3.up);

        var box = stepRoot.AddComponent<BoxCollider>();
        box.size = stepSize;
        box.center = Vector3.zero;

        var capGo = CreateStaticRigPart(PrimitiveType.Sphere, "MushroomCap", stepRoot.transform, stepPos + Vector3.up * 0.02f, Quaternion.identity, new Vector3(stepSize.x * 1.06f, 0.44f, stepSize.z * 1.06f), capMat);
        CreateStaticRigPart(PrimitiveType.Cylinder, "MushroomStem", stepRoot.transform, stepPos + Vector3.down * 0.42f, Quaternion.identity, new Vector3(stepSize.x * 0.34f, 0.36f, stepSize.z * 0.34f), stemMat);

        var mushroomComp = stepRoot.AddComponent<HSporeStepMushroom>();
        mushroomComp.InitializeRelay(
            capGo != null ? capGo.transform : stepRoot.transform,
            delay,
            clusterParent,
            plannedPositions,
            stepIndex,
            stepSize,
            unitDir,
            capMat,
            stemMat,
            finalLanding);
        return mushroomComp;
    }

    private void SpawnPurifyWindVisuals()
    {
        if (_spawnedPurifyRing != null) Destroy(_spawnedPurifyRing);

        Collider col = GetComponent<Collider>();
        Bounds b = col != null ? col.bounds : new Bounds(transform.position, transform.localScale);
        var rig = new GameObject($"PurifyWindRig_{gameObject.name}");
        rig.transform.position = new Vector3(b.center.x, b.max.y + 0.08f, b.center.z);
        rig.transform.SetParent(transform, true);
        _spawnedPurifyRing = rig;

        Material auraMat = GetTraitMaterial(E_CardEffect.PurifyWind);
        CreateStaticRigPart(PrimitiveType.Cylinder, "PurifyPadSeal", rig.transform, rig.transform.position, Quaternion.identity, new Vector3(Mathf.Min(b.size.x, b.size.z) * 0.62f, 0.03f, Mathf.Min(b.size.x, b.size.z) * 0.62f), auraMat);
    }

    private static GameObject CreateStaticRigPart(PrimitiveType type, string partName, Transform parent, Vector3 worldPos, Quaternion worldRot, Vector3 worldScale, Material mat)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = partName;
        var c = go.GetComponent<Collider>();
        if (c != null)
        {
            c.enabled = false;
            if (Application.isPlaying) Destroy(c);
            else DestroyImmediate(c);
        }
        go.transform.SetParent(parent, false);
        go.transform.SetPositionAndRotation(worldPos, worldRot);
        go.transform.localScale = Vector3.one;
        if (parent != null)
        {
            Vector3 ps = parent.lossyScale;
            go.transform.localScale = new Vector3(
                Mathf.Abs(ps.x) > 0.001f ? worldScale.x / ps.x : worldScale.x,
                Mathf.Abs(ps.y) > 0.001f ? worldScale.y / ps.y : worldScale.y,
                Mathf.Abs(ps.z) > 0.001f ? worldScale.z / ps.z : worldScale.z);
        }
        else
        {
            go.transform.localScale = worldScale;
        }
        var mr = go.GetComponent<Renderer>();
        if (mr != null && mat != null)
        {
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        return go;
    }

    /// <summary>플레이어 위치 주변 함정을 정화합니다 (에어 대시용). 정화된 함정은 이 발판의 특성이 해제될 때 복구됩니다.</summary>
    public void PurifyHazardsAround(Vector3 center, float radius)
    {
        var stageObjects = FindObjectsByType<HStageObject>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        for (int i = 0; i < stageObjects.Length; i++)
        {
            if (stageObjects[i] is IForestPurifiable purifiable && !purifiable.IsPurified)
            {
                Vector3 pos = stageObjects[i].transform.position;
                float horizDist = Vector2.Distance(new Vector2(pos.x, pos.z), new Vector2(center.x, center.z));
                if (horizDist <= radius && Mathf.Abs(pos.y - center.y) <= 6f && purifiable.TryPurify(center))
                {
                    if (!_purifiedHazards.Contains(purifiable))
                        _purifiedHazards.Add(purifiable);
                    HVfxManager.PlayCardInstallVfx(pos + Vector3.up * 0.4f, E_CardEffect.PurifyWind);
                }
            }
        }
    }

    private void PurifyNearbyHazards(bool playVfx, float maxRangeOverride = -1f)
    {
        Collider col = GetComponent<Collider>();
        Bounds b = col != null ? col.bounds : new Bounds(transform.position, transform.localScale);
        float extraRange = maxRangeOverride > 0f ? maxRangeOverride : 14.5f;
        float maxRadius = Mathf.Max(b.extents.x, b.extents.z) + extraRange;

        int newlyPurified = 0;
        var stageObjects = FindObjectsByType<HStageObject>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        for (int i = 0; i < stageObjects.Length; i++)
        {
            if (stageObjects[i] is IForestPurifiable purifiable && !purifiable.IsPurified)
            {
                Vector3 pos = stageObjects[i].transform.position;
                float horizDist = Vector2.Distance(new Vector2(pos.x, pos.z), new Vector2(b.center.x, b.center.z));
                float vertDist = Mathf.Abs(pos.y - b.max.y);
                if (horizDist <= maxRadius && vertDist <= 7.5f)
                {
                    if (purifiable.TryPurify(b.center))
                    {
                        if (!_purifiedHazards.Contains(purifiable))
                            _purifiedHazards.Add(purifiable);
                        newlyPurified++;
                        if (playVfx)
                            HVfxManager.PlayCardInstallVfx(pos + Vector3.up * 0.4f, E_CardEffect.PurifyWind);
                    }
                }
            }
        }

        if (playVfx && newlyPurified > 0)
        {
            HVfxManager.PlayCardInstallVfx(new Vector3(b.center.x, b.max.y + 0.1f, b.center.z), E_CardEffect.PurifyWind);
        }
    }

    private void OnDestroy()
    {
        AllPlatforms.Remove(this);
        ClearSpawnedObjects();
        if (_activeHoveredPlatform == this)
        {
            HideSharedHoverBadge();
        }
    }

    private void OnCollisionEnter(Collision collision)
    {
        HandlePlayerContact(collision.gameObject, collision.contacts.Length > 0 ? collision.contacts[0].normal : Vector3.up);
    }

    private void OnTriggerEnter(Collider other)
    {
        HandlePlayerContact(other.gameObject, Vector3.up);
    }

    private void HandlePlayerContact(GameObject targetObj, Vector3 contactNormal)
    {
        if (!_hasTrait) return;

        if (contactNormal.y > 0.45f || Vector3.Dot(contactNormal, Vector3.up) > 0.45f)
        {
            var player = targetObj.GetComponent<HPlatformerPlayer>();
            if (player == null) player = targetObj.GetComponentInParent<HPlatformerPlayer>();

            if (player != null)
            {
                TriggerTraitInteraction(player);
            }
        }
    }

    private const string SlimeMaterialPath = "Assets/Jong/MT_Slime.mat";
    private static readonly Dictionary<E_CardEffect, Material> _passiveMaterialCache = new Dictionary<E_CardEffect, Material>();
    private static readonly Collider[] _sharedOverlapBuffer = new Collider[32];
    private static MaterialPropertyBlock _sharedPropBlock;
    public static MaterialPropertyBlock SharedPropBlock => _sharedPropBlock ?? (_sharedPropBlock = new MaterialPropertyBlock());

    public static void ClearMaterialCache()
    {
        _passiveMaterialCache.Clear();
    }

    public static Material GetPassiveMaterial(E_CardEffect effect)
    {
        if (_passiveMaterialCache.TryGetValue(effect, out var cachedMat) && cachedMat != null)
        {
            return cachedMat;
        }

#if UNITY_EDITOR
        if (effect == E_CardEffect.Jump)
        {
            Material origSlime = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(SlimeMaterialPath);
            if (origSlime != null)
            {
                _passiveMaterialCache[effect] = origSlime;
                return origSlime;
            }
        }
#endif

        string matName = effect switch
        {
            E_CardEffect.Jump => "M_Passive_Slime",
            E_CardEffect.SuperBounce => "M_Passive_KingSlime",
            E_CardEffect.Scale => "M_Passive_RockGolem",
            E_CardEffect.Rotate => "M_Passive_GearDemon",
            E_CardEffect.Conveyor => "M_Passive_Goblin",
            E_CardEffect.Teleport => "M_Passive_ShadowFiend",
            E_CardEffect.Catapult => "M_Passive_Ogre",
            E_CardEffect.Float => "M_Passive_Ghost",
            E_CardEffect.SlowMovingBlock => "M_Passive_ToxicSpider",
            E_CardEffect.Bridge => "M_Passive_EarthElemental",
            E_CardEffect.Magnet => "M_Passive_BlackHole",
            E_CardEffect.Updraft => "M_Passive_Harpy",
            E_CardEffect.SafetyNet => "M_Passive_GuardianSpider",
            E_CardEffect.VineZip => "M_Passive_VineZip",
            E_CardEffect.SporeFloat => "M_Passive_SporeFloat",
            E_CardEffect.PurifyWind => "M_Passive_PurifyWind",
            E_CardEffect.VineLadder => "M_Passive_VineLadder",
            E_CardEffect.AmberShield => "M_Passive_AmberShield",
            _ => null
        };

        if (string.IsNullOrEmpty(matName)) return null;

        Material loadedMat = Resources.Load<Material>("Materials/PassivePlatforms/" + matName);
#if UNITY_EDITOR
        if (loadedMat == null)
        {
            loadedMat = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>($"Assets/Resources/Materials/PassivePlatforms/{matName}.mat");
        }
        if (loadedMat == null)
        {
            loadedMat = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>($"Assets/0_Common/1_LocalBundles/Materials/PassivePlatforms/{matName}.mat");
        }
#endif
        if (loadedMat != null)
        {
            _passiveMaterialCache[effect] = loadedMat;
        }
        return loadedMat;
    }

    private Material GetTraitMaterial(E_CardEffect trait)
    {
        if (trait == E_CardEffect.Jump && slimeMaterial != null)
        {
            return slimeMaterial;
        }
        return GetPassiveMaterial(trait);
    }

    public void RefreshRendererCache(Renderer targetRenderer = null)
    {
        _renderer = targetRenderer != null ? targetRenderer : GetComponentInChildren<Renderer>();
        if (_renderer != null && _renderer.sharedMaterial != null)
        {
            _originalMaterial = _renderer.sharedMaterial;
        }
    }

    /// <summary>
    /// 패시브 시각 상태 적용: 각 몬스터의 절차적(Procedural) 전용 머티리얼을 적용하고 프로퍼티 블록을 초기화합니다.
    /// </summary>
    private void ApplyTraitVisual(E_CardEffect trait)
    {
        if (_renderer == null) _renderer = GetComponentInChildren<Renderer>();
        if (_renderer == null) return;

        Material traitMat = GetTraitMaterial(trait);
        if (traitMat != null)
        {
            _renderer.sharedMaterial = traitMat;
            _renderer.SetPropertyBlock(null);
            if (trait == E_CardEffect.Conveyor)
            {
                Vector3 worldDir = conveyorDirection.sqrMagnitude > 0.01f ? conveyorDirection.normalized : GetCourseForwardDirection();
                if (_propBlock == null) _propBlock = new MaterialPropertyBlock();
                _propBlock.Clear();
                _propBlock.SetVector("_ConveyorDir", new Vector4(worldDir.x, 0f, worldDir.z, 0f));
                _renderer.SetPropertyBlock(_propBlock);
            }
            return;
        }

        if (_originalMaterial != null) _renderer.sharedMaterial = _originalMaterial;
        _renderer.SetPropertyBlock(null);
        SetColor(GetTraitColor(trait));
    }

    private Color GetTraitColor(E_CardEffect trait)
    {
        switch (trait)
        {
            case E_CardEffect.Jump: return jumpColor;
            case E_CardEffect.Scale: return scaleColor;
            case E_CardEffect.Float: return floatColor;
            case E_CardEffect.SuperBounce: return superBounceColor;
            case E_CardEffect.Rotate: return rotateColor;
            case E_CardEffect.Conveyor: return conveyorColor;
            case E_CardEffect.Teleport: return teleportColor;
            case E_CardEffect.Catapult: return catapultColor;
            case E_CardEffect.Magnet: return magnetColor;
            case E_CardEffect.Bridge: return bridgeColor;
            case E_CardEffect.Updraft: return updraftColor;
            case E_CardEffect.SafetyNet: return safetyNetColor;
            case E_CardEffect.SlowMovingBlock: return slowColor;
            case E_CardEffect.VineZip: return vineZipColor;
            case E_CardEffect.SporeFloat: return sporeFloatColor;
            case E_CardEffect.PurifyWind: return purifyWindColor;
            case E_CardEffect.VineLadder: return vineLadderColor;
            case E_CardEffect.AmberShield: return amberShieldColor;
            default: return normalColor;
        }
    }

    public void SetColor(Color color)
    {
        if (_renderer == null) _renderer = GetComponentInChildren<Renderer>();
        if (_renderer == null) return;
        // 특성이 없고 호버 중이 아닐 때는 프로퍼티 블록을 비워 던전 석재 원본 머티리얼 색상을 100% 유지 (이유 없이 다른 색 블록 방지)
        if (!_isHovered && !_hasTrait)
        {
            _renderer.SetPropertyBlock(null);
            return;
        }
        // 슬라임 머티리얼 적용 상태에서는 슬라임 쉐이더의 고유 색상(Color Ramp)을 온전히 보존
        if (!_isHovered && _renderer.sharedMaterial != null && _renderer.sharedMaterial.shader != null && _renderer.sharedMaterial.shader.name.Contains("Procedural"))
        {
            return;
        }
        if (_propBlock == null) _propBlock = new MaterialPropertyBlock();
        _renderer.GetPropertyBlock(_propBlock);
        Color tintColor = color;
        if (_isHovered && _renderer.sharedMaterial != null && _renderer.sharedMaterial.shader != null &&
            (_renderer.sharedMaterial.shader.name.IndexOf("ToonWorldTexture", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
             _renderer.sharedMaterial.shader.name.IndexOf("ToonTextured", System.StringComparison.OrdinalIgnoreCase) >= 0))
        {
            // ToonWorldTexture/ToonTextured 위에서도 호버 강조가 선명하도록 밝기를 보정
            tintColor = new Color(color.r * 1.55f, color.g * 1.55f, color.b * 1.55f, color.a);
        }
        _propBlock.SetColor("_Color", color);
        _propBlock.SetColor("_BaseColor", color);
        _propBlock.SetColor("_Tint", tintColor);
        _renderer.SetPropertyBlock(_propBlock);
    }

    /// <summary>
    /// 에디터 또는 런타임에서 발판의 고유 기본 색상(normalColor)으로 시각 상태를 복원합니다.
    /// </summary>
    public void ResetPlatformVisual()
    {
        if (_hasTrait)
        {
            ApplyTraitVisual(_currentTrait);
        }
        else
        {
            if (_originalMaterial != null && _renderer != null)
            {
                _renderer.sharedMaterial = _originalMaterial;
            }
            if (_renderer != null)
            {
                _renderer.SetPropertyBlock(null);
            }
        }
    }

    /// <summary>
    /// [블럭 겹침 방지 및 닿기 직전 확장 알고리즘]
    /// 확장(Scale) 시 주변의 다른 발판, 기둥, 벽, 골 등 어떤 장애물과도 절대 겹치지 않고
    /// 장애물에 닿기 직전(안전 여유 간격 safetyMargin, 기본 0.10m)까지만 정확히 확장되도록 스케일을 제한합니다.
    /// </summary>
    private Vector3 CalculateSafeScaleLimit(Vector3 baseScale, Vector3 multiplier, float safetyMargin = 0.10f)
    {
        EnsureComponentsCached();
        Collider myCol = GetComponent<Collider>();
        Vector3 colSize = myCol is BoxCollider boxCol ? boxCol.size : Vector3.one;
        float safeColX = Mathf.Max(0.0001f, colSize.x);
        float safeColZ = Mathf.Max(0.0001f, colSize.z);
        Vector3 center = myCol != null ? myCol.bounds.center : transform.position;

        float desiredMaxHalfX = (baseScale.x * safeColX * multiplier.x) * 0.5f;
        float desiredMaxHalfZ = (baseScale.z * safeColZ * multiplier.z) * 0.5f;
        float maxHalfX = desiredMaxHalfX;
        float maxHalfZ = desiredMaxHalfZ;
        float halfY = (baseScale.y * colSize.y * multiplier.y) * 0.5f;

        // 씬 내 모든 장애물 콜라이더 순회
        var allCols = Object.FindObjectsByType<Collider>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        for (int i = 0; i < allCols.Length; i++)
        {
            var c = allCols[i];
            if (c == null || c.isTrigger || !c.enabled) continue;
            if (c == myCol || c.transform.IsChildOf(transform)) continue;
            if (c.GetComponentInParent<HPlatformerPlayer>() != null) continue;
            if (c.GetComponentInParent<HPatrolMob>() != null) continue;

            Bounds b = c.bounds;
            // 이동 발판인 경우 왕복 이동 궤적 전체를 장애물 영역으로 합산 고려
            var mover = c.GetComponent<HMovingBlock>();
            if (mover != null && mover.moveOffset != Vector3.zero)
            {
                b.Encapsulate(new Bounds(b.center + mover.moveOffset, b.size));
            }

            // 높이(Y축) 영역이 겹치지 않는 오브젝트는 수평 확장을 제한하지 않음
            if (b.max.y < center.y - halfY - 0.05f || b.min.y > center.y + halfY + 0.05f)
                continue;

            // X축 범위가 겹칠 수 있는 위치에 있는 장애물 -> Z축 확장 한계 제한
            float minX = center.x - maxHalfX;
            float maxX = center.x + maxHalfX;
            if (b.max.x > minX && b.min.x < maxX)
            {
                if (b.min.z > center.z)
                {
                    float dist = b.min.z - center.z;
                    float allowedHalf = Mathf.Max(baseScale.z * safeColZ * 0.5f, dist - safetyMargin);
                    maxHalfZ = Mathf.Min(maxHalfZ, allowedHalf);
                }
                else if (b.max.z < center.z)
                {
                    float dist = center.z - b.max.z;
                    float allowedHalf = Mathf.Max(baseScale.z * safeColZ * 0.5f, dist - safetyMargin);
                    maxHalfZ = Mathf.Min(maxHalfZ, allowedHalf);
                }
            }

            // Z축 범위가 겹칠 수 있는 위치에 있는 장애물 -> X축 확장 한계 제한
            float minZ = center.z - maxHalfZ;
            float maxZ = center.z + maxHalfZ;
            if (b.max.z > minZ && b.min.z < maxZ)
            {
                if (b.min.x > center.x)
                {
                    float dist = b.min.x - center.x;
                    float allowedHalf = Mathf.Max(baseScale.x * safeColX * 0.5f, dist - safetyMargin);
                    maxHalfX = Mathf.Min(maxHalfX, allowedHalf);
                }
                else if (b.max.x < center.x)
                {
                    float dist = center.x - b.max.x;
                    float allowedHalf = Mathf.Max(baseScale.x * safeColX * 0.5f, dist - safetyMargin);
                    maxHalfX = Mathf.Min(maxHalfX, allowedHalf);
                }
            }
        }

        Vector3 candidateScale = new Vector3((maxHalfX * 2f) / safeColX, baseScale.y, (maxHalfZ * 2f) / safeColZ);
        return RefineScaleWithPhysics(center, candidateScale, baseScale, colSize, safetyMargin);
    }

    private bool IsBoxOverlappingObstacle(Collider myCol, Vector3 center, Vector3 scale, Vector3 colSize, float margin)
    {
        Vector3 halfExtents = new Vector3(
            (scale.x * colSize.x * 0.5f) + margin * 0.5f,
            scale.y * colSize.y * 0.5f,
            (scale.z * colSize.z * 0.5f) + margin * 0.5f);
        int hitCount = Physics.OverlapBoxNonAlloc(center, halfExtents, _sharedOverlapBuffer, transform.rotation, Physics.AllLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < hitCount; i++)
        {
            var h = _sharedOverlapBuffer[i];
            if (h == null || h == myCol || h.transform.IsChildOf(transform) || h.isTrigger) continue;
            if (h.GetComponentInParent<HPlatformerPlayer>() != null) continue;
            if (h.GetComponentInParent<HPatrolMob>() != null) continue;
            return true;
        }
        return false;
    }

    private Vector3 RefineScaleWithPhysics(Vector3 center, Vector3 candidateScale, Vector3 baseScale, Vector3 colSize, float margin)
    {
        Collider myCol = GetComponent<Collider>();
        float safeColX = Mathf.Max(0.0001f, colSize.x);
        float safeColZ = Mathf.Max(0.0001f, colSize.z);
        // X축과 Z축을 독립적으로 좁혀서 한쪽 옆/뒤 발판이 가까워도 여유 있는 다른 축은 최대한 확장되도록 보장
        for (int iterations = 0; iterations < 20; iterations++)
        {
            if (!IsBoxOverlappingObstacle(myCol, center, candidateScale, colSize, margin))
                break;

            Vector3 shrunkX = candidateScale;
            shrunkX.x = Mathf.Max(baseScale.x, candidateScale.x - (0.12f / safeColX));
            Vector3 shrunkZ = candidateScale;
            shrunkZ.z = Mathf.Max(baseScale.z, candidateScale.z - (0.12f / safeColZ));

            bool xClear = !IsBoxOverlappingObstacle(myCol, center, shrunkX, colSize, margin);
            bool zClear = !IsBoxOverlappingObstacle(myCol, center, shrunkZ, colSize, margin);
            if (xClear && (!zClear || candidateScale.x >= candidateScale.z))
                candidateScale = shrunkX;
            else if (zClear)
                candidateScale = shrunkZ;
            else
            {
                candidateScale.x = shrunkX.x;
                candidateScale.z = shrunkZ.z;
            }
        }

        return candidateScale;
    }
}

/// <summary>
/// 세이프티 네트에 플레이어가 접촉했을 때 위로 튕겨 올려 1회 구제하고 스스로 소멸하는 트리거
/// </summary>
public class HSafetyNetBounce : MonoBehaviour
{
    public float bounceForce = 16.5f;
    [HideInInspector] public PuzzleInteractableObject ownerPlatform;
    private bool _isConsumed = false;

    private void OnTriggerEnter(Collider other)
    {
        CheckBounce(other.gameObject);
    }

    private void OnCollisionEnter(Collision collision)
    {
        CheckBounce(collision.gameObject);
    }

    private void CheckBounce(GameObject obj)
    {
        if (_isConsumed) return;

        var player = obj.GetComponent<HPlatformerPlayer>();
        if (player == null) player = obj.GetComponentInParent<HPlatformerPlayer>();
        if (player != null)
        {
            _isConsumed = true;

            // 위로 튕기면서, 발판 중심 상단 방향으로 부드럽게 복귀 유도 속도 부여
            Vector3 pushToCenter = Vector3.zero;
            if (ownerPlatform != null)
            {
                Vector3 centerPos = ownerPlatform.GetSafeStandingPosition();
                Vector3 horizOffset = centerPos - player.transform.position;
                horizOffset.y = 0f;
                if (horizOffset.sqrMagnitude > 0.01f)
                {
                    pushToCenter = horizOffset.normalized * Mathf.Min(horizOffset.magnitude * 2.5f, 6.0f);
                }
            }

            HSoundMng.PlayEffect(SoundClipNames.SafetyNetBounce);
            if (pushToCenter.sqrMagnitude > 0.01f)
            {
                player.LaunchInDirection(pushToCenter.normalized, pushToCenter.magnitude, bounceForce);
            }
            else
            {
                player.LaunchUpward(bounceForce);
            }

            Debug.Log("<color=yellow>[세이프티 네트 1회 구제!]</color> 낙하 중이던 플레이어를 튕겨 올려 발판 위로 안전하게 복귀시킵니다!");

            if (ownerPlatform != null)
            {
                ownerPlatform.RemoveTrait();
            }
            else
            {
                Destroy(gameObject);
            }
        }
    }
}

/// <summary>
/// 도미노 브릿지 디딤돌: 하늘 높은 곳에서 가속 낙하하여 목표 지점에 '쿵!' 하고 묵직하게 고정되는 연출을 담당합니다.
/// </summary>
public class HDominoBridgeFallingBlock : MonoBehaviour
{
    private Vector3 _targetPosition;
    private Vector3 _targetScale;
    private float _delayTimer;
    private bool _isLanded = false;
    private bool _isWaitingForWave = false;
    private bool _waveTriggered = false;
    private bool _isSinking = false;
    private float _sinkWaitTimer = 0f;
    private float _respawnTimer = 0f;
    private float _fallVelocity = 0f;
    private const float GRAVITY = 85f;
    private Collider _collider;
    private Renderer _renderer;
    private HDominoBridgeFallingBlock _nextWaveBlock;
    private Vector3 _baseStepDir = Vector3.forward;

    public void LaunchDrop(Vector3 targetPos, Vector3 targetScale, float delay, Material mat, Color color, bool waitForWaveTrigger = false)
    {
        _targetPosition = targetPos;
        _targetScale = targetScale;
        _delayTimer = waitForWaveTrigger ? 0f : delay;
        _isWaitingForWave = waitForWaveTrigger;
        _waveTriggered = false;
        _isSinking = false;
        _sinkWaitTimer = 0f;
        _respawnTimer = 0f;

        _collider = GetComponent<Collider>();
        if (_collider != null) _collider.enabled = false; // 낙하 중에는 플레이어 충돌 방해 방지

        // 하늘 14m 상공에서 대기
        transform.position = targetPos + Vector3.up * 14.0f;
        transform.localScale = targetScale;

        _renderer = GetComponent<Renderer>();
        if (_renderer != null)
        {
            if (mat != null)
            {
                _renderer.sharedMaterial = mat;
                _renderer.SetPropertyBlock(null);
            }
            else
            {
                Material fallbackMat = Resources.Load<Material>("Materials/M_DungeonBrickPlatform");
                if (fallbackMat != null) _renderer.sharedMaterial = fallbackMat;
                var pb = PuzzleInteractableObject.SharedPropBlock;
                pb.Clear();
                pb.SetColor("_Color", color);
                pb.SetColor("_BaseColor", color);
                _renderer.SetPropertyBlock(pb);
            }
            if (waitForWaveTrigger)
                _renderer.enabled = false;
        }
    }

    public void SetNextWaveBlock(HDominoBridgeFallingBlock nextBlock, Vector3 baseStepDir)
    {
        _nextWaveBlock = nextBlock;
        _baseStepDir = baseStepDir.sqrMagnitude > 0.01f ? baseStepDir.normalized : Vector3.forward;
    }

    public void TriggerWaveDrop(Vector3 steerOffset)
    {
        if (!_isWaitingForWave) return;
        _isWaitingForWave = false;
        _isLanded = false;
        _fallVelocity = 0f;
        _targetPosition += steerOffset;
        transform.position = _targetPosition + Vector3.up * 8.5f;
        if (_renderer != null) _renderer.enabled = true;
    }

    private void Update()
    {
        if (_isWaitingForWave) return;

        if (_isSinking)
        {
            transform.position -= Vector3.up * (9.0f * Time.deltaTime);
            _respawnTimer += Time.deltaTime;
            if (_respawnTimer >= 1.8f)
            {
                _isSinking = false;
                _isLanded = false;
                _waveTriggered = false;
                _sinkWaitTimer = 0f;
                _fallVelocity = 0f;
                transform.position = _targetPosition + Vector3.up * 8.5f;
                if (_renderer != null) _renderer.enabled = true;
            }
            return;
        }

        if (_isLanded)
        {
            var player = HPlatformerPlayer.I;
            if (!_waveTriggered && player != null && player.IsGrounded && _collider != null)
            {
                Vector3 foot = player.GetFootPosition();
                Bounds b = _collider.bounds;
                bool onThis = foot.y >= b.max.y - 0.25f && foot.y <= b.max.y + 0.35f &&
                    foot.x >= b.min.x - 0.35f && foot.x <= b.max.x + 0.35f &&
                    foot.z >= b.min.z - 0.35f && foot.z <= b.max.z + 0.35f;
                if (onThis)
                {
                    _waveTriggered = true;
                    _sinkWaitTimer = 1.45f;
                    if (_nextWaveBlock != null)
                    {
                        Vector3 inputDir = player.GetInputMoveDirection();
                        Vector3 lateral = Vector3.zero;
                        if (inputDir.sqrMagnitude > 0.05f)
                        {
                            Vector3 right = Vector3.Cross(Vector3.up, _baseStepDir).normalized;
                            lateral = right * (Vector3.Dot(inputDir.normalized, right) * 0.75f);
                        }
                        _nextWaveBlock.TriggerWaveDrop(lateral);
                    }
                }
            }

            if (_waveTriggered && _nextWaveBlock != null)
            {
                _sinkWaitTimer -= Time.deltaTime;
                if (_sinkWaitTimer <= 0.45f)
                {
                    float shake = Mathf.Sin(Time.time * 42f) * 0.05f;
                    transform.position = _targetPosition + new Vector3(shake, 0f, 0f);
                }
                if (_sinkWaitTimer <= 0f)
                {
                    _isSinking = true;
                    _respawnTimer = 0f;
                    if (_collider != null) _collider.enabled = false;
                }
            }
            return;
        }

        if (_delayTimer > 0f)
        {
            _delayTimer -= Time.deltaTime;
            return;
        }

        _fallVelocity += GRAVITY * Time.deltaTime;
        Vector3 newPos = transform.position - Vector3.up * (_fallVelocity * Time.deltaTime);

        if (newPos.y <= _targetPosition.y)
        {
            // 목표 지점 착지 및 완전 고정
            transform.position = _targetPosition;
            _isLanded = true;
            if (_collider != null) _collider.enabled = true;
            StartCoroutine(CoLandImpact());
        }
        else
        {
            transform.position = newPos;
        }
    }

    private System.Collections.IEnumerator CoLandImpact()
    {
        // 착지 시 타격감 강화: 착지 먼지 이펙트 및 효과음 재생
        HVfxManager.SpawnParticleBurst(transform.position, new Color(0.85f, 0.78f, 0.55f), Color.white, count: 12, speedMin: 1.2f, speedMax: 3.2f, sizeMin: 0.18f, sizeMax: 0.35f, gravity: 0.4f, useStar: false);
        HSoundMng.PlayEffect(SoundClipNames.BridgeSlam);

        // 쿵! 묵직한 착지 스쿼시 연출
        float elapsed = 0f;
        float duration = 0.16f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / duration;
            float squash = Mathf.Sin(t * Mathf.PI);
            transform.localScale = new Vector3(
                _targetScale.x * (1f + squash * 0.18f),
                _targetScale.y * (1f - squash * 0.35f),
                _targetScale.z * (1f + squash * 0.18f)
            );
            yield return null;
        }
        transform.localScale = _targetScale;
    }
}

/// <summary>
/// 요정의 덩굴 매달리기(VineZip) 손잡이 트리거 컴포넌트.
/// 블럭과 블럭 사이 상단 가지에 감겨 있다가 플레이어 접근/탑승 시 줄 내려오는 모션을 재생한 뒤 잡을 수 있는 상태로 전환됩니다.
/// 공중에서 손잡이에 닿으면 매달린 채 방향키 입력에 따라 진자 운동하며 스윙하고, 재차 점프 키를 누르면 모인 반동으로 전방 도약합니다.
/// </summary>
public class HForestVineGrip : MonoBehaviour
{
    private enum E_VineDropState
    {
        PreviewDrop,
        PreviewHold,
        CoilingUp,
        CoiledWait,
        Dropping,
        Ready
    }

    private static readonly List<HForestVineGrip> _activeGrips = new List<HForestVineGrip>();

    public static bool IsGrabbableVineNear(Vector3 grabOrigin, float maxDistance = 3.1f)
    {
        float sqMax = maxDistance * maxDistance;
        for (int i = _activeGrips.Count - 1; i >= 0; i--)
        {
            var g = _activeGrips[i];
            if (g == null)
            {
                _activeGrips.RemoveAt(i);
                continue;
            }
            if (!g.isActiveAndEnabled || !g._isGrabbable) continue;
            if ((g.transform.position - grabOrigin).sqrMagnitude <= sqMax)
                return true;
        }
        return false;
    }

    private Vector3 _sourcePlatformCenter;
    private float _sourceHalfSpan;
    private Vector3 _topHookPos;
    private Vector3 _restGripPos;
    private Vector3 _coiledGripPos;
    private Vector3 _targetLandingPos;
    private PuzzleInteractableObject _targetPlatform;
    private Transform _ropeTransform;
    private Transform[] _flowerNodes;
    private Vector3 _baseNodeScale = new Vector3(0.76f, 0.44f, 0.76f);
    private float _swayPhase;

    // 진자 운동 물리 상태 (호의 중심: _topHookPos, +각도: 전방 _baseSwingForwardDir 방향)
    private Vector3 _baseSwingForwardDir = Vector3.forward;
    private float _ropeLength = 6.2f;
    private float _baseRopeLength = 6.2f;
    private float _climbTargetRopeLength = 6.2f;
    private float _targetTopY = 0f;
    private float _targetEdgeClearDist = 4.0f;
    private Vector3 _coilStartPos;
    private float _swingAngle = 0f;
    private float _swingAngularVel = 0f;
    private float _swingYawAngle = 0f;
    private bool _isPlayerControllingSwing = false;

    private E_VineDropState _state = E_VineDropState.PreviewDrop;
    private float _stateTimer = 0f;
    private bool _isGrabbable = false;

    private const float PreviewDropDuration = 0.45f;
    private const float PreviewHoldDuration = 1.05f;
    private const float CoilDuration = 0.35f;
    private const float ApproachDropDuration = 0.40f;

    private const float MaxSwingAngleRad = 46f * Mathf.Deg2Rad;
    private const float MaxSwingYawRad = 30f * Mathf.Deg2Rad;
    private const float PendulumGravity = 22.0f;
    private const float EffectivePendulumLen = 3.8f;
    private const float PlayerPumpAccel = 5.0f;
    private const float MaxSwingAngularSpeed = 2.35f;
    private const float PlayerHandHeightOffset = 2.86f;
    private const float VineClimbHoistSpeed = 4.2f;
    private const float VineUnwindSpeed = 4.5f;
    private const float PlayerGravity = 22.0f;

    public Vector3 SwingForwardDir => Quaternion.AngleAxis(_swingYawAngle * Mathf.Rad2Deg, Vector3.up) * _baseSwingForwardDir;
    public float SwingAngleRad => _swingAngle;
    public float SwingAngularVelocity => _swingAngularVel;
    public bool HasClimbElevation => _climbTargetRopeLength < _baseRopeLength - 0.05f;
    public bool IsClimbingUpward => HasClimbElevation && _ropeLength > _climbTargetRopeLength + 0.05f;

    /// <summary>
    /// 현재 스윙의 순수 전방 반동 강도(0~1)를 반환합니다. 정지·역스윙이면 0에 가깝고, 앞으로 강하게 박차고 나갈 때 1에 가까워집니다.
    /// </summary>
    public float ReboundFactor
    {
        get
        {
            float fwdVelNorm = Mathf.Clamp01(_swingAngularVel / 3.2f);
            float fwdAngNorm = Mathf.Clamp01(Mathf.Sin(_swingAngle) / Mathf.Max(0.1f, Mathf.Sin(MaxSwingAngleRad)));
            return Mathf.Clamp01(fwdVelNorm * 0.72f + fwdAngNorm * 0.28f);
        }
    }

    public Vector3 GetCurrentRopeDownDirection()
    {
        return (Vector3.down * Mathf.Cos(_swingAngle) + SwingForwardDir * Mathf.Sin(_swingAngle)).normalized;
    }

    public Vector3 GetCurrentSwingTangent()
    {
        return (Vector3.up * Mathf.Sin(_swingAngle) + SwingForwardDir * Mathf.Cos(_swingAngle)).normalized;
    }

    private void OnEnable()
    {
        if (!_activeGrips.Contains(this)) _activeGrips.Add(this);
    }

    private void OnDisable()
    {
        _activeGrips.Remove(this);
        _isPlayerControllingSwing = false;
    }

    public void Configure(
        Vector3 sourcePlatformCenter,
        float sourceHalfSpan,
        Vector3 topHookPos,
        Vector3 restGripPos,
        Vector3 targetLandingPos,
        PuzzleInteractableObject targetPlatform,
        Transform ropeTransform,
        Transform[] flowerNodes = null,
        float climbTargetGripY = float.NaN,
        float targetEdgeClearDist = 4.0f,
        float targetTopY = float.NaN)
    {
        _sourcePlatformCenter = sourcePlatformCenter;
        _sourceHalfSpan = Mathf.Max(1.0f, sourceHalfSpan);
        _topHookPos = topHookPos;
        _restGripPos = restGripPos;
        _coiledGripPos = topHookPos + Vector3.down * 0.55f;
        _coilStartPos = _restGripPos;
        _targetLandingPos = targetLandingPos;
        _targetPlatform = targetPlatform;
        _ropeTransform = ropeTransform;
        _flowerNodes = flowerNodes;
        _baseNodeScale = transform.localScale;
        _swayPhase = Mathf.Abs(_restGripPos.x + _restGripPos.z);

        _ropeLength = Mathf.Max(2.2f, (_topHookPos - _restGripPos).magnitude);
        _baseRopeLength = _ropeLength;
        float resolvedClimbY = float.IsNaN(climbTargetGripY) ? _restGripPos.y : climbTargetGripY;
        _climbTargetRopeLength = Mathf.Clamp(_topHookPos.y - resolvedClimbY, 2.2f, _baseRopeLength);
        _targetTopY = float.IsNaN(targetTopY) ? (_targetLandingPos.y - 0.15f) : targetTopY;
        _targetEdgeClearDist = Mathf.Max(0.45f, targetEdgeClearDist);
        Vector3 toTarget = _targetLandingPos - _sourcePlatformCenter;
        toTarget.y = 0f;
        _baseSwingForwardDir = toTarget.sqrMagnitude > 0.01f ? toTarget.normalized : transform.forward;
        _swingAngle = 0f;
        _swingAngularVel = 0f;
        _swingYawAngle = 0f;
        _isPlayerControllingSwing = false;

        transform.position = _coiledGripPos;
        UpdateRopeGeometry(_coiledGripPos);

        var player = HPlatformerPlayer.I;
        if (IsPlayerNearActivationZone(player))
            StartDrop(ApproachDropDuration, playVfx: true);
        else
            StartPreview();
    }

    /// <summary>
    /// 플레이어가 덩굴을 잡는 순간 실제 진입 속도를 진자 각속도로 변환해 스윙을 시작합니다.
    /// </summary>
    public void BeginPlayerSwing(Vector3 playerHorizontalVelocity)
    {
        _isPlayerControllingSwing = true;
        _state = E_VineDropState.Ready;
        _isGrabbable = true;
        _swingYawAngle = 0f;

        float forwardSpeed = Vector3.Dot(playerHorizontalVelocity, _baseSwingForwardDir);
        float entryAngVel = Mathf.Clamp(forwardSpeed / EffectivePendulumLen, -1.8f, 2.0f);
        _swingAngularVel = Mathf.Clamp(_swingAngularVel * 0.35f + entryAngVel, -MaxSwingAngularSpeed, MaxSwingAngularSpeed);
    }

    /// <summary>
    /// 매달린 동안 앞뒤 반동(forwardPump)과 좌우 조향(sidePump)으로 가속 배율 없는 일정 진자 스윙 물리를 갱신합니다.
    /// </summary>
    public void StepPlayerSwing(float forwardPump, float sidePump, float dt)
    {
        if (dt <= 0f) return;

        if (HasClimbElevation && _ropeLength > _climbTargetRopeLength)
        {
            _ropeLength = Mathf.MoveTowards(_ropeLength, _climbTargetRopeLength, VineClimbHoistSpeed * dt);
        }

        if (Mathf.Abs(sidePump) > 0.05f)
        {
            _swingYawAngle = Mathf.Clamp(_swingYawAngle + sidePump * 1.15f * dt, -MaxSwingYawRad, MaxSwingYawRad);
        }
        else
        {
            _swingYawAngle = Mathf.MoveTowards(_swingYawAngle, 0f, 0.55f * dt);
        }

        float gravTorque = -(PendulumGravity / EffectivePendulumLen) * Mathf.Sin(_swingAngle);
        float pumpTorque = forwardPump * PlayerPumpAccel;

        float damping = Mathf.Abs(forwardPump) > 0.1f ? 0.36f : 0.52f;
        _swingAngularVel += (gravTorque + pumpTorque - _swingAngularVel * damping) * dt;
        _swingAngularVel = Mathf.Clamp(_swingAngularVel, -MaxSwingAngularSpeed, MaxSwingAngularSpeed);
        _swingAngle += _swingAngularVel * dt;

        // 높은 발판 절벽 아래를 오르는 동안에는 전방 스윙 각도를 벽 앞 여유 거리 내로 제한해 지형 관통 방지
        float maxForwardAngle = MaxSwingAngleRad;
        if (HasClimbElevation)
        {
            float estGripY = _topHookPos.y - _ropeLength * Mathf.Cos(_swingAngle);
            float estFootY = estGripY - PlayerHandHeightOffset;
            if (estFootY < _targetTopY + 0.20f)
            {
                float safeForwardHoriz = Mathf.Max(0.18f, _targetEdgeClearDist - 0.48f);
                float safeSin = Mathf.Clamp(safeForwardHoriz / Mathf.Max(0.5f, _ropeLength), 0f, 1f);
                float cliffClearAngle = Mathf.Min(MaxSwingAngleRad, Mathf.Asin(safeSin));
                float clearanceT = Mathf.Clamp01((estFootY - (_targetTopY - 0.35f)) / 0.55f);
                maxForwardAngle = Mathf.Lerp(cliffClearAngle, MaxSwingAngleRad, clearanceT);
            }
        }

        if (_swingAngle > maxForwardAngle)
        {
            _swingAngle = maxForwardAngle < MaxSwingAngleRad
                ? Mathf.MoveTowards(_swingAngle, maxForwardAngle, 6.5f * dt)
                : maxForwardAngle;
            if (_swingAngularVel > 0f) _swingAngularVel = 0f;
        }
        else if (_swingAngle < -MaxSwingAngleRad)
        {
            _swingAngle = -MaxSwingAngleRad;
            if (_swingAngularVel < 0f) _swingAngularVel = 0f;
        }

        ApplyReadySwingTransform(1.08f);
    }

    /// <summary>
    /// 덩굴을 놓는 순간 속도 증가 버프 없이 기본 이동 속도 한도(8.5m/s) 내의 순수 이탈 도약 속도를 산출합니다.
    /// </summary>
    public void ComputePendulumReleaseVelocity(
        Vector3 moveInputDir,
        out Vector3 horizontalVelocity,
        out float upwardVelocity,
        out bool isForwardSwing,
        out bool isStrongRebound)
    {
        Vector3 fwd = SwingForwardDir;
        Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
        const float releaseRadius = 3.1f;

        float tangentialSpeed = _swingAngularVel * releaseRadius;
        float pendulumHorizAlongFwd = tangentialSpeed * Mathf.Cos(_swingAngle);
        float pendulumVert = tangentialSpeed * Mathf.Sin(_swingAngle);

        moveInputDir.y = 0f;
        float inputFwd = moveInputDir.sqrMagnitude > 0.01f ? Vector3.Dot(moveInputDir.normalized, fwd) : 0f;
        float inputSide = moveInputDir.sqrMagnitude > 0.01f ? Vector3.Dot(moveInputDir.normalized, right) : 0f;

        float currentFootY = transform.position.y - PlayerHandHeightOffset;
        bool isClimbTopHop = HasClimbElevation && currentFootY >= _targetTopY - 0.45f && inputFwd > 0.20f && _swingAngularVel >= -0.35f;
        isForwardSwing = _swingAngularVel > 0.20f || isClimbTopHop;
        isStrongRebound = (_swingAngularVel >= 1.25f && _swingAngle >= -10f * Mathf.Deg2Rad && _swingAngle <= 40f * Mathf.Deg2Rad) || isClimbTopHop;

        float minForwardSpeed = isClimbTopHop && _swingAngularVel <= 0.20f ? 5.2f : 4.2f;
        float forwardSpeedAlongPlane = isForwardSwing
            ? Mathf.Clamp(pendulumHorizAlongFwd + Mathf.Max(0f, inputFwd) * 1.4f, minForwardSpeed, 8.5f)
            : Mathf.Clamp(pendulumHorizAlongFwd + inputFwd * 1.5f, -3.5f, 4.5f);
        float lateralSpeed = inputSide * 2.8f;

        horizontalVelocity = Vector3.ClampMagnitude(fwd * forwardSpeedAlongPlane + right * lateralSpeed, 8.5f);

        float swingProgress = isForwardSwing ? Mathf.Clamp01(Mathf.Max(_swingAngularVel, isClimbTopHop ? 1.4f : 0f) / 2.2f) : 0f;
        float baseJumpOff = isForwardSwing ? Mathf.Lerp(7.2f, 8.8f, swingProgress) : 5.4f;
        upwardVelocity = Mathf.Clamp(baseJumpOff + Mathf.Clamp(pendulumVert * 0.45f, -0.8f, 1.4f), 4.8f, 10.2f);

        // 목표 블럭 상단보다 약간 낮은 위치에서 전방 점프 시 수평 가속 없이 수직 도약 높이만 보정해 턱 걸림 방지
        float remainClimb = _targetTopY - currentFootY;
        if (isForwardSwing && HasClimbElevation && remainClimb > 0.05f && remainClimb <= 2.6f)
        {
            float neededUpVel = Mathf.Sqrt(2f * PlayerGravity * (remainClimb + 0.95f));
            upwardVelocity = Mathf.Max(upwardVelocity, Mathf.Clamp(neededUpVel, 7.2f, 12.6f));
        }
    }

    /// <summary>
    /// 플레이어가 점프해 덩굴에서 분리될 때 호출되며, 발 박차는 반작용으로 덩굴이 자연스럽게 여진합니다.
    /// </summary>
    public void EndPlayerSwing(bool addRecoilOnJump)
    {
        _isPlayerControllingSwing = false;
        if (addRecoilOnJump)
        {
            _swingAngularVel = Mathf.Clamp(_swingAngularVel - 1.15f, -3.2f, 2.5f);
        }
    }

    private void StartPreview()
    {
        _state = E_VineDropState.PreviewDrop;
        _stateTimer = 0f;
        _isGrabbable = false;
        _ropeLength = _baseRopeLength;
        _swingAngle = 0f;
        _swingAngularVel = 0f;
        HVfxManager.PlayCardInstallVfx(_topHookPos, E_CardEffect.VineZip);
    }

    private void StartDrop(float duration, bool playVfx)
    {
        _state = E_VineDropState.Dropping;
        _stateTimer = 0f;
        _isGrabbable = false;
        _ropeLength = _baseRopeLength;
        _swingAngle = 0f;
        _swingAngularVel = 0f;
        if (playVfx)
        {
            HVfxManager.PlayCardInstallVfx(_topHookPos, E_CardEffect.VineZip);
            if (HSoundMng.HasClip(SoundClipNames.PlayerClimb))
                HSoundMng.PlayEffect(SoundClipNames.PlayerClimb);
        }
    }

    private bool IsPlayerNearActivationZone(HPlatformerPlayer player)
    {
        if (player == null || !player.gameObject.activeInHierarchy || player.IsDying) return false;
        Vector3 pFoot = player.GetFootPosition();
        float distSourceH = Vector2.Distance(new Vector2(pFoot.x, pFoot.z), new Vector2(_sourcePlatformCenter.x, _sourcePlatformCenter.z));
        float distGapH = Vector2.Distance(new Vector2(pFoot.x, pFoot.z), new Vector2(_restGripPos.x, _restGripPos.z));
        bool inHeightBand = pFoot.y >= _sourcePlatformCenter.y - 2.0f && pFoot.y <= _topHookPos.y + 1.0f;
        return inHeightBand && (distSourceH <= _sourceHalfSpan + 2.8f || distGapH <= 4.2f);
    }

    private bool ShouldResetToCoiled(HPlatformerPlayer player)
    {
        if (player == null || !player.gameObject.activeInHierarchy || player.IsDying) return true;
        if (player.IsHoldingVineGrip(transform)) return false;
        Vector3 pFoot = player.GetFootPosition();
        float distSourceH = Vector2.Distance(new Vector2(pFoot.x, pFoot.z), new Vector2(_sourcePlatformCenter.x, _sourcePlatformCenter.z));
        return distSourceH > _sourceHalfSpan + 5.5f;
    }

    private void TryGrabPlayer(HPlatformerPlayer player)
    {
        if (!_isGrabbable || player == null || !player.CanGrabVine || player.IsGrounded) return;
        if (player.GetFootPosition().y < transform.position.y - 3.10f || player.Velocity.y < -12.0f) return;

        float chestDist = Vector3.Distance(player.transform.position + Vector3.up * 1.15f, transform.position);
        float handDist = Vector3.Distance(player.transform.position + Vector3.up * 1.55f, transform.position);
        if (Mathf.Min(chestDist, handDist) <= 1.75f)
        {
            player.EnterVineHang(transform, _targetLandingPos, _targetPlatform);
        }
    }

    private void ApplyReadySwingTransform(float nodeScaleMult)
    {
        Vector3 ropeDown = GetCurrentRopeDownDirection();
        Vector3 gripPos = _topHookPos + ropeDown * _ropeLength;
        transform.position = gripPos;
        transform.localScale = _baseNodeScale * nodeScaleMult;

        Vector3 forwardTilt = GetCurrentSwingTangent();
        Quaternion baseAlign = Quaternion.LookRotation(forwardTilt, -ropeDown);
        float gentleRoll = Mathf.Sin(Time.time * 2.4f + _swayPhase) * 4f;
        transform.rotation = baseAlign * Quaternion.Euler(0f, 0f, gentleRoll);
        UpdateRopeGeometry(gripPos);
    }

    private void Update()
    {
        var player = HPlatformerPlayer.I;
        float dt = Time.deltaTime;
        _stateTimer += dt;
        Vector3 targetPos = _restGripPos;
        float nodeScaleMult = 1f;
        bool handledByReadySwing = false;

        switch (_state)
        {
            case E_VineDropState.PreviewDrop:
            {
                float t = Mathf.Clamp01(_stateTimer / PreviewDropDuration);
                targetPos = Vector3.Lerp(_coiledGripPos, _restGripPos, t);
                nodeScaleMult = Mathf.Lerp(0.60f, 1.0f, t);
                _isGrabbable = (t >= 0.60f);

                if (IsPlayerNearActivationZone(player))
                {
                    if (t >= 1f) _state = E_VineDropState.Ready;
                }
                else if (t >= 1f)
                {
                    _state = E_VineDropState.PreviewHold;
                    _stateTimer = 0f;
                    _isGrabbable = true;
                }
                break;
            }
            case E_VineDropState.PreviewHold:
            {
                targetPos = _restGripPos;
                if (IsPlayerNearActivationZone(player))
                {
                    _state = E_VineDropState.Ready;
                    _stateTimer = 0f;
                    _isGrabbable = true;
                }
                else if (_stateTimer >= PreviewHoldDuration)
                {
                    _coilStartPos = transform.position;
                    _state = E_VineDropState.CoilingUp;
                    _stateTimer = 0f;
                    _isGrabbable = false;
                }
                break;
            }
            case E_VineDropState.CoilingUp:
            {
                float t = Mathf.Clamp01(_stateTimer / CoilDuration);
                targetPos = Vector3.Lerp(_coilStartPos, _coiledGripPos, t);
                nodeScaleMult = Mathf.Lerp(1.0f, 0.58f, t);
                _isGrabbable = false;
                _swingAngle = Mathf.Lerp(_swingAngle, 0f, dt * 8f);
                _swingAngularVel = 0f;
                if (IsPlayerNearActivationZone(player))
                {
                    StartDrop(ApproachDropDuration, playVfx: true);
                }
                else if (t >= 1f)
                {
                    _state = E_VineDropState.CoiledWait;
                    _stateTimer = 0f;
                }
                break;
            }
            case E_VineDropState.CoiledWait:
            {
                float pulse = 0.58f + Mathf.Sin(Time.time * 3.2f) * 0.05f;
                targetPos = _coiledGripPos + Vector3.up * (Mathf.Sin(Time.time * 2.4f) * 0.05f);
                nodeScaleMult = pulse;
                _isGrabbable = false;
                if (IsPlayerNearActivationZone(player))
                {
                    StartDrop(ApproachDropDuration, playVfx: true);
                }
                break;
            }
            case E_VineDropState.Dropping:
            {
                float t = Mathf.Clamp01(_stateTimer / ApproachDropDuration);
                targetPos = Vector3.Lerp(_coiledGripPos, _restGripPos, t);
                nodeScaleMult = Mathf.Lerp(0.62f, 1.0f, t);
                if (!_isGrabbable && t >= 0.50f)
                {
                    _isGrabbable = true;
                    HVfxManager.PlayCardInstallVfx(_restGripPos, E_CardEffect.VineZip);
                }
                if (t >= 1f)
                {
                    _state = E_VineDropState.Ready;
                    _stateTimer = 0f;
                    _isGrabbable = true;
                    _swingAngle = 0.06f;
                    _swingAngularVel = 0.25f;
                }
                break;
            }
            case E_VineDropState.Ready:
            {
                _isGrabbable = true;
                handledByReadySwing = true;
                bool isGrabbed = player != null && player.IsHoldingVineGrip(transform);

                if (isGrabbed)
                {
                    // 매달린 동안의 진자 물리는 HPlatformerPlayer.UpdateVineHanging -> StepPlayerSwing 이 전담
                    if (!_isPlayerControllingSwing)
                    {
                        StepPlayerSwing(0f, 0f, dt);
                    }
                }
                else
                {
                    _isPlayerControllingSwing = false;
                    // 분리·낙하 후에는 가속 없이 일정 속도로 기본 매달림 길이로 복귀하며 산들바람 진자 운동 유지
                    if (_ropeLength < _baseRopeLength - 0.01f)
                    {
                        _ropeLength = Mathf.MoveTowards(_ropeLength, _baseRopeLength, VineUnwindSpeed * dt);
                    }
                    float gravTorque = -(PendulumGravity / EffectivePendulumLen) * Mathf.Sin(_swingAngle);
                    float breezeTorque = Mathf.Sin(Time.time * 1.95f + _swayPhase) * 0.42f;
                    _swingAngularVel += (gravTorque + breezeTorque - _swingAngularVel * 0.72f) * dt;
                    _swingAngle = Mathf.Clamp(_swingAngle + _swingAngularVel * dt, -MaxSwingAngleRad, MaxSwingAngleRad);
                    float idlePulse = 1.0f + Mathf.Sin(Time.time * 4.2f) * 0.06f;
                    ApplyReadySwingTransform(idlePulse);
                }

                if (ShouldResetToCoiled(player))
                {
                    _isPlayerControllingSwing = false;
                    _coilStartPos = transform.position;
                    _state = E_VineDropState.CoilingUp;
                    _stateTimer = 0f;
                    _isGrabbable = false;
                }
                break;
            }
        }

        if (!handledByReadySwing)
        {
            transform.position = targetPos;
            transform.localScale = _baseNodeScale * nodeScaleMult;
            float bob = Mathf.Sin(Time.time * 2.2f + _swayPhase) * 0.04f;
            transform.localRotation = Quaternion.Euler(0f, Time.time * (_isGrabbable ? 54f : 18f), bob * 35f);
            UpdateRopeGeometry(targetPos);
        }

        TryGrabPlayer(player);
    }

    private void UpdateRopeGeometry(Vector3 currentGripPos)
    {
        if (_ropeTransform == null) return;
        Vector3 span = _topHookPos - currentGripPos;
        float len = Mathf.Max(0.18f, span.magnitude);
        _ropeTransform.position = (_topHookPos + currentGripPos) * 0.5f;
        Quaternion ropeAlign = span.sqrMagnitude > 0.0001f ? Quaternion.FromToRotation(Vector3.up, span) : Quaternion.identity;
        _ropeTransform.rotation = ropeAlign;
        _ropeTransform.localScale = new Vector3(0.22f, len * 0.5f, 0.22f);

        if (_flowerNodes != null)
        {
            for (int i = 0; i < _flowerNodes.Length; i++)
            {
                var fn = _flowerNodes[i];
                if (fn == null) continue;
                float t = (i + 1f) / (_flowerNodes.Length + 0.35f);
                Vector3 spinePos = Vector3.Lerp(_topHookPos, currentGripPos, t);
                fn.position = spinePos;
                fn.rotation = ropeAlign * Quaternion.Euler(0f, i * 95f, 0f);
                fn.localScale = Vector3.one * Mathf.Clamp01((len - 0.35f) / 1.4f);
            }
        }
    }

    private void OnTriggerStay(Collider other)
    {
        if (!_isGrabbable) return;
        var player = other.GetComponent<HPlatformerPlayer>() ?? other.GetComponentInParent<HPlatformerPlayer>();
        TryGrabPlayer(player);
    }
}

/// <summary>
/// 빛버섯의 포자 계단(SporeFloat) 카드가 공중에 피워 올리는 개별 버섯 발판.
/// 순차적으로 피어나며 플레이어가 밟을 때 탄성 있는 갓 스쿼시 연출을 보여줍니다.
/// </summary>
public class HSporeStepMushroom : MonoBehaviour
{
    private Transform _capTransform;
    private Collider _stepCollider;
    private Vector3 _baseCapScale = Vector3.one;
    private float _delayTimer;
    private float _bloomElapsed;
    private bool _wasPlayerOnCap;
    private float _squashTimer;
    private float _bounceCooldown;

    private Transform _clusterParent;
    private Vector3[] _plannedPositions;
    private int _stepIndex;
    private Vector3 _stepSize;
    private Vector3 _unitDir;
    private Material _capMat;
    private Material _stemMat;
    private bool _hasSpawnedNext;
    private Vector3 _finalLanding;

    private const float BloomDuration = 0.24f;

    public void Initialize(Transform capTransform, float delay)
    {
        _capTransform = capTransform;
        _stepCollider = GetComponent<Collider>();
        _delayTimer = Mathf.Max(0f, delay);
        if (_capTransform != null)
            _baseCapScale = _capTransform.localScale;
        transform.localScale = Vector3.zero;
    }

    public void InitializeRelay(
        Transform capTransform,
        float delay,
        Transform clusterParent,
        Vector3[] plannedPositions,
        int stepIndex,
        Vector3 stepSize,
        Vector3 unitDir,
        Material capMat,
        Material stemMat,
        Vector3 finalLanding)
    {
        Initialize(capTransform, delay);
        _finalLanding = finalLanding;
        _clusterParent = clusterParent;
        _plannedPositions = plannedPositions;
        _stepIndex = stepIndex;
        _stepSize = stepSize;
        _unitDir = unitDir;
        _capMat = capMat;
        _stemMat = stemMat;
        _hasSpawnedNext = false;
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (_bounceCooldown > 0f)
            _bounceCooldown -= dt;

        if (_delayTimer > 0f)
        {
            _delayTimer -= dt;
            return;
        }

        if (_bloomElapsed < BloomDuration)
        {
            _bloomElapsed = Mathf.Min(BloomDuration, _bloomElapsed + dt);
            float t = _bloomElapsed / BloomDuration;
            transform.localScale = Vector3.one * Mathf.Lerp(0.05f, 1f, t);
            return;
        }

        if (_capTransform == null) return;

        var player = HPlatformerPlayer.I;
        bool isPlayerOnCap = false;
        if (player != null && player.IsGrounded && _stepCollider != null)
        {
            Vector3 foot = player.GetFootPosition();
            Bounds b = _stepCollider.bounds;
            isPlayerOnCap = foot.y >= b.max.y - 0.25f && foot.y <= b.max.y + 0.30f &&
                foot.x >= b.min.x - 0.3f && foot.x <= b.max.x + 0.3f &&
                foot.z >= b.min.z - 0.3f && foot.z <= b.max.z + 0.3f;
        }

        if (isPlayerOnCap && !_wasPlayerOnCap && _bounceCooldown <= 0f)
        {
            _bounceCooldown = 0.45f;
            _squashTimer = 0.24f;
            HVfxManager.PlayCardInstallVfx(transform.position + Vector3.up * 0.15f, E_CardEffect.SporeFloat);
            if (HSoundMng.HasClip("Platform_Bounce"))
                HSoundMng.PlayEffect("Platform_Bounce");

            // 다음 릴레이 버섯을 피워 올리고, 그 버섯(마지막이면 목표 발판) 위로 포물선 도약
            if (player != null)
            {
                player.ClearSmartLandingTarget();
                bool hasNextStep = _plannedPositions != null && _stepIndex + 1 < _plannedPositions.Length;

                if (!_hasSpawnedNext && hasNextStep && _clusterParent != null)
                {
                    _hasSpawnedNext = true;
                    Vector3 inputDir = player.GetInputMoveDirection();
                    if (inputDir.sqrMagnitude > 0.05f)
                    {
                        Vector3 right = Vector3.Cross(Vector3.up, _unitDir).normalized;
                        float lateral = Vector3.Dot(inputDir.normalized, right) * 1.15f;
                        _plannedPositions[_stepIndex + 1] += right * lateral;
                    }
                    PuzzleInteractableObject.SpawnSporeRelayStep(
                        _clusterParent, _plannedPositions, _stepIndex + 1, _stepSize, _unitDir, _capMat, _stemMat, delay: 0.08f, finalLanding: _finalLanding);
                }

                Vector3 landing = hasNextStep
                    ? _plannedPositions[_stepIndex + 1] + Vector3.up * (_stepSize.y * 0.5f)
                    : _finalLanding;
                LaunchPlayerToward(player, landing);
            }
        }
        _wasPlayerOnCap = isPlayerOnCap;

        if (_squashTimer > 0f)
        {
            _squashTimer = Mathf.Max(0f, _squashTimer - dt);
            float p = _squashTimer / 0.22f;
            float sq = Mathf.Sin(p * Mathf.PI) * 0.28f;
            _capTransform.localScale = new Vector3(
                _baseCapScale.x * (1f + sq * 0.45f),
                _baseCapScale.y * Mathf.Max(0.45f, 1f - sq),
                _baseCapScale.z * (1f + sq * 0.45f));
        }
        else
        {
            float idle = 1f + Mathf.Sin(Time.time * 3.2f) * 0.03f;
            _capTransform.localScale = new Vector3(_baseCapScale.x * idle, _baseCapScale.y, _baseCapScale.z * idle);
        }
    }

    /// <summary>발 위치에서 landing(발 착지 좌표)까지 정점이 1.3m 위인 포물선으로 도약시킵니다 (바운스 도약은 일반 중력만 적용됨).</summary>
    private static void LaunchPlayerToward(HPlatformerPlayer player, Vector3 landing)
    {
        Vector3 foot = player.GetFootPosition();
        float g = Mathf.Max(1f, Mathf.Abs(player.gravity));
        float dy = landing.y - foot.y;
        float apex = Mathf.Max(dy, 0f) + 1.3f;
        float upSpeed = Mathf.Sqrt(2f * g * apex);
        float flightTime = upSpeed / g + Mathf.Sqrt(2f * (apex - dy) / g);
        Vector3 flat = landing - foot;
        flat.y = 0f;
        player.LaunchDirectional(flat, flat.magnitude / flightTime, upSpeed, flightTime);
        player.SetSmartLandingTarget(null, landing);
    }
}


/// <summary>
/// 하피의 상승 기류(Updraft) 경로 상공에 배치되어 통과 시 고도 회복과 활공 추진을 부여하는 바람 고리입니다.
/// </summary>
public class HUpdraftWindRing : MonoBehaviour
{
    private Vector3 _forwardDir = Vector3.forward;
    private float _cooldown = 0f;

    public void Initialize(Vector3 forwardDir)
    {
        forwardDir.y = 0f;
        _forwardDir = forwardDir.sqrMagnitude > 0.01f ? forwardDir.normalized : Vector3.forward;
    }

    private void Update()
    {
        if (_cooldown > 0f)
            _cooldown -= Time.deltaTime;
        transform.Rotate(Vector3.forward, 65f * Time.deltaTime, Space.Self);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (_cooldown > 0f) return;
        var player = other.GetComponent<HPlatformerPlayer>() ?? other.GetComponentInParent<HPlatformerPlayer>();
        if (player == null || player.IsDying) return;

        _cooldown = 1.6f;
        player.BoostUpdraftRing(_forwardDir);
        HSoundMng.PlayEffect(SoundClipNames.UpdraftWind);
        HVfxManager.PlayCardInstallVfx(transform.position, E_CardEffect.Updraft);
    }
}

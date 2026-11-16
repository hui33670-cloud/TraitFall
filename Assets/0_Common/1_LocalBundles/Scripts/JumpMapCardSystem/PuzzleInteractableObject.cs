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
    public float playerBounceForce = 14.0f;
    public float playerSuperBounceForce = 24.0f;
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
    /// 출발지(fromPos)에서 이 발판을 향해 도약/발사할 때, 발판 뒤로 넘어가 낙하하는 것을 방지하기 위해
    /// 진입 모서리 안쪽(안전 착지 구역)의 최적 목표 좌표를 산출합니다.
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
        // 출발지 방향의 모서리 반경 계산
        float radius = Mathf.Abs(dirToSource.x) * b.extents.x + Mathf.Abs(dirToSource.z) * b.extents.z;
        // 모서리 끝에서 안쪽으로 0.85m 여유를 둔 안전 진입 착지점
        float safeOffset = Mathf.Max(0f, radius - 0.85f);
        Vector3 landingPos = center + dirToSource * safeOffset;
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

    // 3D 빌보드 가이드 마커
    private GameObject _guideMarkerObj;
    private TextMeshPro _guideTextMesh;
    private Vector3 _markerBaseLocalPos;

    public static readonly List<PuzzleInteractableObject> AllPlatforms = new List<PuzzleInteractableObject>();

    protected virtual void OnEnable()
    {
        if (!AllPlatforms.Contains(this))
            AllPlatforms.Add(this);
    }

    protected virtual void OnDisable()
    {
        AllPlatforms.Remove(this);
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
        CreateWorldGuideMarker();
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
            Material defaultBrick = Resources.Load<Material>("Materials/M_DungeonBrickPlatform");
            if (defaultBrick == null)
            {
#if UNITY_EDITOR
                defaultBrick = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/0_Common/1_LocalBundles/Materials/M_DungeonBrickPlatform.mat");
                if (defaultBrick == null)
                    defaultBrick = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/0_Common/1_LocalBundles/Materials/MT_JumpPlatform.mat");
#endif
            }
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
        // 화살표 마커가 켜져 있을 때만 카메라 정면을 바라보도록 빌보드 회전 및 크기/위치 연산
        if (_guideMarkerObj != null && _guideMarkerObj.activeSelf)
        {
            Camera cam = Camera.main;
            if (cam == null && HQuarterViewCamera.I != null)
                cam = HQuarterViewCamera.I.GetComponent<Camera>();

            if (cam != null)
            {
                _guideMarkerObj.transform.rotation = cam.transform.rotation;
            }

            // 부모의 불균일 스케일/회전에 의한 왜곡(shearing/skew)을 차단하기 위해 마커의 월드 스케일을 항상 균일하게 유지
            _guideMarkerObj.transform.localScale = Vector3.one;

            // 콜라이더 바운즈를 기준으로 회전/스케일에 구애받지 않고 항상 발판 상단 정중앙에 화살표 배치
            Collider col = GetComponent<Collider>();
            Vector3 topCenter;
            if (col != null)
            {
                Bounds b = col.bounds;
                topCenter = new Vector3(b.center.x, b.max.y, b.center.z);
            }
            else
            {
                topCenter = transform.position + Vector3.up * (transform.lossyScale.y * 0.5f);
            }

            // 발판 윗면 높이에 맞춰 쫀득하게 둥실둥실 움직여 대상 위치를 직관적으로 가리킴
            float hoverFloat = Mathf.Sin(Time.time * 7.0f) * 0.22f;
            _guideMarkerObj.transform.position = topCenter + Vector3.up * (1.15f + hoverFloat);
        }
    }

    /// <summary>
    /// 발판 상단에 카드를 올렸을 때만 위아래로 움직이며 대상을 표시하는 3D 화살표 인디케이터 생성
    /// (평상시에는 비활성화되어 플레이어의 시야를 일절 방해하지 않습니다)
    /// </summary>
    private void CreateWorldGuideMarker()
    {
        if (_guideMarkerObj != null) return;

        // 기존 자식 중 Label이 있다면 제거하고 통합 마커로 재생성
        var oldLabel = transform.Find("Label");
        if (oldLabel != null) Destroy(oldLabel.gameObject);

        _guideMarkerObj = new GameObject("WorldGuideMarker_" + gameObject.name);
        // 부모의 불균일 스케일 및 회전 왜곡을 차단하기 위해 월드 최상위 루트로 분리
        _guideMarkerObj.transform.SetParent(null, false);

        _guideTextMesh = _guideMarkerObj.AddComponent<TextMeshPro>();
        _guideTextMesh.alignment = TextAlignmentOptions.Center;
        _guideTextMesh.fontSize = 6.0f;
        _guideTextMesh.color = new Color(1.0f, 0.9f, 0.1f, 1.0f);

        var font = Resources.Load<TMP_FontAsset>("Fonts/Malgun_Clean_SDF");
        if (font == null) font = Resources.Load<TMP_FontAsset>("Fonts & Materials/Maplestory Bold SDF");
        if (font != null) _guideTextMesh.font = font;

        // [중요] 평상시에는 텍스트를 완전히 꺼두어 시야를 깨끗하게 보장!
        _guideMarkerObj.SetActive(false);
    }

    private void UpdateGuideMarkerText(bool canAccept = true, bool isMoving = false)
    {
        if (_guideMarkerObj == null)
        {
            CreateWorldGuideMarker();
        }
        if (_guideMarkerObj == null || _guideTextMesh == null) return;

        // 카드를 발판 위로 올렸을 때만(호버 중일 때만) 명확하게 하향 타겟 화살표 표시!
        if (_isHovered)
        {
            _guideMarkerObj.SetActive(true);
            if (!canAccept)
            {
                // 설치 불가 시 붉은색 화살표
                _guideTextMesh.text = "<color=#FF4444><b>[배치 불가]</b></color>";
                _guideTextMesh.fontSize = 4.2f;
            }
            else
            {
                // 유효 설치 대상: 밝은 골드 옐로우 하향 지시 화살표
                _guideTextMesh.text = "<color=#FFEE00><b>[배치 가능]</b></color>";
                _guideTextMesh.fontSize = 4.5f;
            }
        }
        else
        {
            // 호버가 벗어나면 화살표를 즉시 숨겨 평상시에는 화면을 깨끗하게 유지
            _guideMarkerObj.SetActive(false);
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
                // 상하 왕복 이동 엘리베이터: 다음 발판 높이에 맞춰 자동 상승 높이 스마트 보정
                float effectiveFloatHeight = floatHeight;
                if (FindNextCourseTarget(out Vector3 nextFloatTarget, out _))
                {
                    float deltaY = nextFloatTarget.y - _basePosition.y;
                    if (deltaY > 1.0f)
                    {
                        effectiveFloatHeight = Mathf.Max(floatHeight, deltaY + 0.8f);
                    }
                }

                float floatCycleTime = effectiveFloatHeight / Mathf.Max(floatSpeed, 0.5f);
                float totalFloatCycle = (floatCycleTime + 1.2f) * 2f; // 상단/하단 각 1.2초 정지 대기
                _floatCycleTimer = (_floatCycleTimer + Time.deltaTime) % totalFloatCycle;

                float floatProgress;
                if (_floatCycleTimer < floatCycleTime)
                {
                    floatProgress = Mathf.SmoothStep(0f, 1f, _floatCycleTimer / floatCycleTime);
                }
                else if (_floatCycleTimer < floatCycleTime + 1.2f)
                {
                    floatProgress = 1.0f;
                }
                else if (_floatCycleTimer < floatCycleTime * 2f + 1.2f)
                {
                    float returnTime = _floatCycleTimer - (floatCycleTime + 1.2f);
                    floatProgress = Mathf.SmoothStep(1f, 0f, returnTime / floatCycleTime);
                }
                else
                {
                    floatProgress = 0f;
                }

                Vector3 targetFloatPos = _basePosition + Vector3.up * (effectiveFloatHeight * floatProgress);
                transform.position = targetFloatPos;
                if (ridingPlayer != null && ridingPlayer.IsGrounded)
                {
                    Collider floatCol = GetComponent<Collider>();
                    float topY = floatCol != null ? floatCol.bounds.max.y : targetFloatPos.y;
                    // 상승 중 발판이 몸통을 파고들면 점프가 천장 충돌로 취소된다. 발바닥을 윗면에 붙인다.
                    ridingPlayer.StickFeetToSurface(topY);
                }
                break;

            case E_CardEffect.Jump:
            case E_CardEffect.SuperBounce:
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
                    // 볼륨 보존형 젤리 미세 호흡 (X/Z가 늘어날 때 Y는 살짝 낮아짐)
                    float breathXZ = 1f + Mathf.Sin(Time.time * 3.2f) * 0.035f;
                    float breathY = 1f - Mathf.Sin(Time.time * 3.2f) * 0.025f;
                    transform.localScale = new Vector3(_initialScale.x * breathXZ, _initialScale.y * breathY, _initialScale.z * breathXZ);
                }
                // 발판 위에 서 있는 플레이어에게 지속 바운스 제공
                if (ridingPlayer != null && _squashTimer <= 0.1f)
                {
                    TriggerTraitInteraction(ridingPlayer);
                }
                break;

            case E_CardEffect.Scale:
            case E_CardEffect.Rotate:
                Vector3 candidate = Vector3.Lerp(transform.localScale, _targetScale, Time.deltaTime * scaleSpeed);
                // 실시간으로 다른 발판/벽과 닿기 직전(0.06m)인지 감지 -> 닿기 직전에 확장 즉시 정지
                if (IsScaleNearObstacle(candidate, 0.06f))
                {
                    _targetScale = transform.localScale;
                }
                else
                {
                    transform.localScale = candidate;
                }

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
                break;

            case E_CardEffect.Teleport:
                if (ridingPlayer != null && _teleportCooldown <= 0f)
                {
                    TriggerTraitInteraction(ridingPlayer);
                }
                break;

            case E_CardEffect.Catapult:
                UpdateCatapultVisual(Time.deltaTime);
                if (ridingPlayer != null && _catapultCooldown <= 0f)
                {
                    TriggerTraitInteraction(ridingPlayer);
                }
                break;

            case E_CardEffect.Magnet:
                UpdateMagnetBehavior();
                UpdateMagnetVisual();
                break;

            case E_CardEffect.Updraft:
                UpdateUpdraftBehavior();
                UpdateUpdraftVisual();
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

    /// <summary>시작/끝/체크포인트 지점이거나 함정이 놓인 발판인지. 이런 발판에는 능력(카드)을 부여할 수 없습니다.</summary>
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

        foreach (var marker in FindObjectsByType<HStageMarker>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (IsOnTop(marker.transform.position, b, 0.5f))
                return marker.markerType == E_StageMarkerType.Checkpoint ? "체크포인트 지점" : "스테이지의 시작/끝 지점";
        }

        // 불 나오는 발판(HFirePlatform) 또는 가시 함정(HSpikeHazard)이 설치된 발판에는 카드 능력을 쓸 수 없음
        if (GetComponent<HFirePlatform>() != null || GetComponentInChildren<HFirePlatform>(true) != null || GetComponentInParent<HFirePlatform>() != null)
            return "화염 함정이 설치된 발판";

        if (GetComponent<HSpikeHazard>() != null || GetComponentInChildren<HSpikeHazard>(true) != null || GetComponentInParent<HSpikeHazard>() != null)
            return "함정이 설치된 발판";

        foreach (var trap in FindObjectsByType<HStageObject>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (trap == null || trap.gameObject == gameObject) continue;
            if (!(trap is HSpikeHazard) && !(trap is HFirePlatform)) continue;
            if (trap.name.Contains("SpikeFloor")) continue;
            if (IsOnTop(trap.transform.position, b, 1.0f)) return "함정이 설치된 발판";
        }
        // 사다리(HLadder) 및 사다리가 설치된 기둥(HPillar) 주변 — 사다리가 있는 곳에는 블록(능력) 설치 불가
        foreach (var ladder in FindObjectsByType<HLadder>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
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

        bool canAccept = CanAcceptCard(card);
        bool isMoving = this is HMovingBlock || gameObject.name.ToLower().Contains("moving");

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
                _targetScale = CalculateSafeScaleLimit(_initialScale, scaleMultiplier, 0.10f);
                break;

            case E_CardEffect.Rotate:
                _targetScale = CalculateSafeScaleLimit(_initialScale, new Vector3(2.4f, 1.0f, 0.9f), 0.10f);
                break;

            case E_CardEffect.Float:
                _floatCycleTimer = 0f;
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

            case E_CardEffect.SafetyNet:
                SpawnSafetyNet();
                break;

            case E_CardEffect.Magnet:
                _playerDepartedCooldown = 0f;
                _hasPlayerVisited = false;
                CreateMagnetRingVisual();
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
                if (_bounceCooldown > 0f)
                    break;
                _bounceCooldown = 0.5f;
                _squashTimer = 1.0f;

                bool isSuper = (_currentTrait == E_CardEffect.SuperBounce);

                if (isSuper)
                {
                    if (HSoundMng.HasClip("Platform_SuperBounce"))
                    {
                        HSoundMng.PlayEffect("Platform_SuperBounce");
                    }
                    if (HQuarterViewCamera.I != null)
                    {
                        HQuarterViewCamera.I.TriggerFovPunch(4.5f);
                        HQuarterViewCamera.I.TriggerShake(0.15f, 0.16f);
                    }
                    HVfxManager.PlayBounceVfx(footPos, isSuper: true);
                }
                else
                {
                    if (HSoundMng.HasClip("Platform_Bounce"))
                    {
                        HSoundMng.PlayEffect("Platform_Bounce");
                    }
                    if (HQuarterViewCamera.I != null)
                    {
                        HQuarterViewCamera.I.TriggerFovPunch(3.0f);
                        HQuarterViewCamera.I.TriggerShake(0.09f, 0.12f);
                    }
                    HVfxManager.PlayBounceVfx(footPos, isSuper: false);
                }

                // [스마트 도약력/추진력 자동 조절]: 다음 목표 발판의 안전 진입 영역에 맞춰 도약력과 수평 비행 속도를 계산!
                if (FindNextCourseTarget(out Vector3 nextTargetPos, out PuzzleInteractableObject nextPlat))
                {
                    // 발판 뒤로 넘어가지 않도록 진입 모서리 안쪽 안전 착지점 타겟팅
                    Vector3 targetLandingPos = nextPlat != null ? nextPlat.GetSafeEntryLandingPosition(footPos) : nextTargetPos;
                    float deltaY = targetLandingPos.y - footPos.y;
                    Vector3 toNextHoriz = new Vector3(targetLandingPos.x - footPos.x, 0f, targetLandingPos.z - footPos.z);
                    float horizDist = toNextHoriz.magnitude;

                    // 다음 발판에 안착하기 위한 이상적인 정점 높이 계산 (다음 발판 상단보다 최소 1.3m~1.6m 높게 체공)
                    float minBaseApex = isSuper ? 4.6f : 3.5f;
                    float desiredApex = Mathf.Max(minBaseApex, deltaY + (isSuper ? 1.6f : 1.3f));
                    desiredApex = Mathf.Clamp(desiredApex, minBaseApex, isSuper ? 9.0f : 6.5f);

                    float launchVy = Mathf.Sqrt(2f * g * desiredApex);

                    // 체공 시간(총 비행 시간): 상승 시간 + 정점에서 목표 발판 높이까지의 하강 시간
                    float tUp = launchVy / g;
                    float dropH = Mathf.Max(0.2f, desiredApex - deltaY);
                    float tDown = Mathf.Sqrt(2f * dropH / g);
                    float totalFlightTime = Mathf.Max(0.35f, tUp + tDown);

                    // 다음 블럭을 지나치지 않도록 적정 수평 속도로 상한 제한
                    float targetHorizSpeed = horizDist / totalFlightTime;
                    Vector3 horizLaunchVel = horizDist > 0.05f
                        ? (toNextHoriz.normalized * Mathf.Clamp(targetHorizSpeed, 2.0f, isSuper ? 10.5f : 8.0f))
                        : Vector3.zero;

                    player.SetSmartLandingTarget(nextPlat, targetLandingPos);
                    player.LaunchUpwardSmart(launchVy, horizLaunchVel);
                    Debug.Log($"<color={(isSuper ? "yellow" : "lime")}>[스마트 바운스]</color> '{gameObject.name}' -> 도약Vy={launchVy:F1}m/s, 수평={horizLaunchVel.magnitude:F1}m/s, 목표거리={horizDist:F1}m, 높이차={deltaY:F1}m");
                }
                else
                {
                    player.LaunchUpward(isSuper ? playerSuperBounceForce : playerBounceForce);
                }
                break;
            }

            case E_CardEffect.Teleport:
                if (_teleportCooldown <= 0f)
                {
                    _teleportCooldown = 1.5f;
                    Vector3 fromPos = player.transform.position;
                    Vector3 dest = GetSmartTeleportDestination(player);
                    if (HSoundMng.HasClip("Platform_Teleport"))
                    {
                        HSoundMng.PlayEffect("Platform_Teleport");
                    }
                    if (HQuarterViewCamera.I != null)
                    {
                        HQuarterViewCamera.I.TriggerFovPunch(4.0f);
                        HQuarterViewCamera.I.TriggerShake(0.12f, 0.14f);
                    }
                    HVfxManager.PlayTeleportVfx(fromPos, dest);
                    player.TeleportTo(dest);
                }
                break;

            case E_CardEffect.Catapult:
                if (_catapultCooldown <= 0f)
                {
                    _catapultCooldown = 0.85f;
                    _squashTimer = 1.0f;

                    Vector3 launchDir = GetCourseForwardDirection();
                    float targetDist = 8.0f;
                    float deltaY = 0f;
                    Vector3 targetLandingPos = transform.position + launchDir * targetDist;

                    if (FindNextCourseTarget(out Vector3 nextTargetPos, out PuzzleInteractableObject nextPlat))
                    {
                        targetLandingPos = nextPlat != null ? nextPlat.GetSafeEntryLandingPosition(transform.position) : nextTargetPos;
                        Vector3 toNext = targetLandingPos - transform.position;
                        deltaY = targetLandingPos.y - footPos.y;
                        toNext.y = 0f;
                        if (toNext.sqrMagnitude > 0.01f)
                        {
                            launchDir = toNext.normalized;
                            targetDist = toNext.magnitude;
                        }
                        player.SetSmartLandingTarget(nextPlat, targetLandingPos);
                    }

                    _catapultLaunchDir = launchDir;

                    // [오우거 투석기 스마트 탄도학]: 다음 발판 안전 진입 영역에 정밀 안착!
                    float apexH = Mathf.Max(deltaY + 2.0f, 3.6f);
                    float upForce = Mathf.Sqrt(2f * g * apexH);
                    float tUp = upForce / g;
                    float tDown = Mathf.Sqrt(2f * Mathf.Max(0.2f, apexH - deltaY) / g);
                    float totalFlightTime = Mathf.Max(0.4f, tUp + tDown);
                    // 투석기 발사 속도 상한을 13.5m/s로 안정화하여 발판 뒤로 날아가는 현상 완전 차단
                    float speed = Mathf.Clamp(targetDist / totalFlightTime, 5.0f, 13.5f);
                    upForce = Mathf.Clamp(upForce, 12.0f, 20.0f);

                    if (HQuarterViewCamera.I != null)
                    {
                        HQuarterViewCamera.I.TriggerFovPunch(5.5f);
                        HQuarterViewCamera.I.TriggerShake(0.18f, 0.20f);
                    }
                    HSoundMng.PlayEffect(SoundClipNames.CatapultLaunch);
                    HVfxManager.PlayCatapultLaunchVfx(player.transform.position, launchDir, player);
                    player.LaunchInDirection(launchDir, speed, upForce);
                    Debug.Log($"<color=orange>[오우거 투석기 스마트 발사]</color> '{gameObject.name}' -> {launchDir} 방향! 거리={targetDist:F1}m, 높이차={deltaY:F1}m, 속도={speed:F1}m/s, 상향력={upForce:F1}");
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
        var all = FindObjectsByType<PuzzleInteractableObject>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);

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
        Vector3 currentPos = transform.position;

        // 1. 스테이지 번호 판별 (부모 계층 우선 -> 활성 스테이지 -> X좌표 폴백)
        int stageNum = 0;
        Transform cursor = transform.parent;
        while (cursor != null)
        {
            string pName = cursor.name;
            if (string.Equals(pName, "[CustomPuzzlePlatforms]", System.StringComparison.OrdinalIgnoreCase) ||
                string.Equals(pName, "Environment", System.StringComparison.OrdinalIgnoreCase))
            {
                stageNum = 1;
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
                stageNum = ((GameScene.I.currentStageNumber - 1) % 6) + 1;
            }
            else
            {
                float x = currentPos.x;
                if (x > 320f) stageNum = 6;
                else if (x > 250f) stageNum = 5;
                else if (x > 180f) stageNum = 4;
                else if (x > 110f) stageNum = 3;
                else if (x > 45f) stageNum = 2;
                else stageNum = 1;
            }
        }

        List<Transform> stones = new List<Transform>();
        Transform goal = null;

        if (stageNum == 1)
        {
            string[] s1Names = new string[] {
                "Plat_0_Start", "Plat_1_Basic", "Plat_2_Turn",
                "Plat_3_LongJump_Gap", "Plat_4_HighWall",
                "S1_Hub", "S1_A1_Fire", "S1_A2_Ice", "S1_A3", "S1_A3b",
                "S1_A4", "S1_Pillar", "S1_A5"
            };
            for (int i = 0; i < s1Names.Length; i++)
            {
                GameObject go = GameObject.Find(s1Names[i]);
                if (go != null && go.activeInHierarchy) stones.Add(go.transform);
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
                    if (chName.Contains("SpikeFloor") || chName.Contains("Mob") || chName.Contains("Spikes") ||
                        chName.Contains("Marker") || chName.Contains("Ladder") || chName.Contains("DynamicPuzzleBlocks") ||
                        chName.Contains("Decorations") || chName.Contains("Sawblade") || chName.Contains("Traphome"))
                        continue;
                    if (chName.Contains("Goal")) { goal = ch; continue; }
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
                if (_sharedOverlapBuffer[i] != null && (_sharedOverlapBuffer[i].name.Contains("Goal") || _sharedOverlapBuffer[i].GetComponent<HJumpMapGoal>() != null))
                {
                    goal = _sharedOverlapBuffer[i].transform;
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
            if (nextPlatform != null)
            {
                targetPos = nextPlatform.GetSafeStandingPosition();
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
            return true;
        }

        // 폴백: 골 지점
        targetPos = ResolveNearestGoalPosition();
        return false;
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
        var goals = FindObjectsByType<HJumpMapGoal>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);

        // 스테이지들은 X축으로 나란히 떨어져 배치되므로, 이 발판과 X좌표가 가장 가까운 골이 같은 스테이지의 골.
        // (스테이지가 길어져도 이웃 스테이지의 골로 잘못 매칭되지 않도록 거리 대신 X 편차를 우선 비교)
        HJumpMapGoal bestGoal = null;
        float bestDx = float.MaxValue;
        float bestDist = float.MaxValue;

        foreach (var goal in goals)
        {
            if (goal == null) continue;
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

    /// <summary>
    /// 부스터(Conveyor) 발판이 플레이어에게 매 프레임 가해야 할 월드 수평 속도(m/s).
    /// </summary>
    public Vector3 GetConveyorWorldVelocity()
    {
        if (!_hasTrait || _currentTrait != E_CardEffect.Conveyor)
            return Vector3.zero;

        float targetSpeed = conveyorSpeed;

        if (_conveyorTargetPlatform == null)
        {
            FindNextCourseTarget(out _, out _conveyorTargetPlatform);
        }

        // 타겟 발판이 동적 이동 블록이거나 위치가 변했을 때를 위해 실시간 정렬
        if (_conveyorTargetPlatform != null)
        {
            Vector3 targetLandingPos = _conveyorTargetPlatform.GetSafeEntryLandingPosition(transform.position);
            Vector3 toTarget = targetLandingPos - transform.position;
            toTarget.y = 0f;
            float dist = toTarget.magnitude;
            if (dist > 0.01f)
            {
                conveyorDirection = toTarget.normalized;
                if (_propBlock != null && _renderer != null)
                {
                    _propBlock.SetVector("_ConveyorDir", new Vector4(conveyorDirection.x, 0f, conveyorDirection.z, 0f));
                    _renderer.SetPropertyBlock(_propBlock);
                }
                // 목표 거리 맞춤형 부스터 속도 스케일링 (다음 블럭을 넘어가지 않도록 6.5~12.0m/s로 안정화)
                targetSpeed = Mathf.Clamp(dist * 1.25f, 6.5f, 12.0f);
            }
        }
        else if (conveyorDirection.sqrMagnitude < 0.01f)
        {
            AlignConveyorDirectionTowardsNextPlatform();
        }

        Vector3 dir = conveyorDirection;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.01f)
            dir = GetCourseForwardDirection();

        return dir.normalized * Mathf.Max(targetSpeed, 0f);
    }

    /// <summary>
    /// 부스터(고블린의 돌진 가속) 발판에서 다음 목표 발판을 향해 완벽하게 안착하기 위한 스마트 도약 파라미터(수직력 Vy, 수평속도 Vh)를 산출합니다.
    /// 높이차(deltaY)와 거리(horizDist)를 고려한 정밀 탄도학 계산으로, 다음 발판 앞벽에 부딪히거나 허공으로 추락하지 않고 상단에 여유 있게 도달합니다.
    /// </summary>
    public bool GetConveyorLeapParameters(Vector3 footPos, float gravity, out float launchVy, out Vector3 horizVelocity, out PuzzleInteractableObject targetPlat, out Vector3 targetLandingPos)
    {
        launchVy = 12.0f;
        horizVelocity = Vector3.forward * 8.5f;
        targetPlat = null;
        targetLandingPos = Vector3.zero;

        if (!_hasTrait || _currentTrait != E_CardEffect.Conveyor)
            return false;

        float g = Mathf.Abs(gravity);
        if (g < 1.0f) g = 22.0f;

        if (_conveyorTargetPlatform == null)
        {
            FindNextCourseTarget(out _, out _conveyorTargetPlatform);
        }

        targetPlat = _conveyorTargetPlatform;
        if (targetPlat == null)
        {
            if (!FindNextCourseTarget(out Vector3 fallbackTarget, out targetPlat))
            {
                targetLandingPos = ResolveNearestGoalPosition();
            }
            else
            {
                targetLandingPos = fallbackTarget;
            }
        }
        else
        {
            targetLandingPos = targetPlat.GetSafeEntryLandingPosition(footPos);
        }

        Vector3 toTarget = targetLandingPos - footPos;
        float deltaY = toTarget.y;
        Vector3 toTargetHoriz = new Vector3(toTarget.x, 0f, toTarget.z);
        float horizDist = toTargetHoriz.magnitude;

        // 다음 발판 상단 표면보다 최소 1.6m 높게 정점을 형성하도록 apex 높이 계산 (앞벽 충돌 원천 방지)
        float apexH = Mathf.Max(deltaY + 1.6f, 3.8f);
        launchVy = Mathf.Sqrt(2f * g * apexH);

        float tUp = launchVy / g;
        float dropH = Mathf.Max(0.2f, apexH - deltaY);
        float tDown = Mathf.Sqrt(2f * dropH / g);
        float totalFlightTime = Mathf.Max(0.35f, tUp + tDown);

        float targetHorizSpeed = Mathf.Clamp(horizDist / totalFlightTime, 7.5f, 13.5f);
        horizVelocity = horizDist > 0.05f ? (toTargetHoriz.normalized * targetHorizSpeed) : (GetCourseForwardDirection() * 8.5f);

        return true;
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

        // 두 발판 외곽선 사이의 순수 공중 간격 (Gap)
        float gapDist = Vector3.Distance(new Vector3(startEdge.x, 0f, startEdge.z), new Vector3(targetEdge.x, 0f, targetEdge.z));
        if (gapDist < 0.6f)
        {
            Debug.LogWarning($"<color=orange>[도미노 브릿지]</color> 발판 사이 간격({gapDist:F2}m)이 너무 좁아 디딤돌 생성을 건너뜁니다.");
            return;
        }

        // 간격 길이에 따라 최적의 디딤돌 개수 결정 (징검다리 균등 간격 배치)
        int stepCount = gapDist >= 4.5f ? 3 : (gapDist >= 2.0f ? 2 : 1);
        float spacing = gapDist / (stepCount + 1);

        // 발판 모서리에 끼이거나 파묻히지 않도록 블록 크기(가로/세로)를 공중 간격에 맞춰 동적 조절 (최소 0.25m 공중 여유 공간 보장)
        float stepWidth = Mathf.Clamp(spacing * 0.65f, 0.75f, 1.4f);
        float stepLength = Mathf.Clamp(spacing * 0.65f, 0.75f, 1.3f);
        Vector3 blockSize = new Vector3(stepWidth, 0.35f, stepLength);

        // 점프 경로 방향으로 디딤돌 회전 정렬
        Quaternion blockRot = Quaternion.LookRotation(unitDir, Vector3.up);

        // 대지 정령의 전용 머티리얼 적용 (절차적 암석/이끼 셰이더)
        Material bridgeMat = GetTraitMaterial(E_CardEffect.Bridge);
        if (bridgeMat == null && _renderer != null) bridgeMat = _renderer.sharedMaterial;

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
            fallingBlock.LaunchDrop(stepPos, blockSize, (i - 1) * 0.12f, bridgeMat, bridgeColor);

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
        var player = FindObjectOfType<HPlatformerPlayer>();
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
        var player = FindObjectOfType<HPlatformerPlayer>();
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
            float heightRatio = Mathf.Clamp01((pPos.y - b.max.y) / effectiveUpdraftHeight);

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

                // 정점 높이로 부드럽게 감속 수렴
                float hoverPush = Mathf.Clamp(hoverDelta * 3.5f, -2.0f, 3.5f);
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

        var player = FindObjectOfType<HPlatformerPlayer>();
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

        // 2. 스프링 크래들 상하 물리 반동 애니메이션
        if (_catapultCradle != null)
        {
            float targetCradleY = 0.18f;
            if (_squashTimer > 0f)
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

        _playerDepartedCooldown = 0f;
        _hasPlayerVisited = false;
    }

    private void OnDestroy()
    {
        AllPlatforms.Remove(this);
        ClearSpawnedObjects();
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
    private static readonly Collider[] _sharedOverlapBuffer = new Collider[16];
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
        _propBlock.SetColor("_Color", color);
        _propBlock.SetColor("_BaseColor", color);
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
        Vector3 center = myCol != null ? myCol.bounds.center : transform.position;

        float desiredMaxHalfX = (baseScale.x * multiplier.x) * 0.5f;
        float desiredMaxHalfZ = (baseScale.z * multiplier.z) * 0.5f;
        float maxHalfX = desiredMaxHalfX;
        float maxHalfZ = desiredMaxHalfZ;
        float halfY = (baseScale.y * multiplier.y) * 0.5f;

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
                    float allowedHalf = Mathf.Max(baseScale.z * 0.5f, dist - safetyMargin);
                    maxHalfZ = Mathf.Min(maxHalfZ, allowedHalf);
                }
                else if (b.max.z < center.z)
                {
                    float dist = center.z - b.max.z;
                    float allowedHalf = Mathf.Max(baseScale.z * 0.5f, dist - safetyMargin);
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
                    float allowedHalf = Mathf.Max(baseScale.x * 0.5f, dist - safetyMargin);
                    maxHalfX = Mathf.Min(maxHalfX, allowedHalf);
                }
                else if (b.max.x < center.x)
                {
                    float dist = center.x - b.max.x;
                    float allowedHalf = Mathf.Max(baseScale.x * 0.5f, dist - safetyMargin);
                    maxHalfX = Mathf.Min(maxHalfX, allowedHalf);
                }
            }
        }

        Vector3 candidateScale = new Vector3(maxHalfX * 2f, baseScale.y, maxHalfZ * 2f);
        return RefineScaleWithPhysics(center, candidateScale, baseScale, safetyMargin);
    }

    private Vector3 RefineScaleWithPhysics(Vector3 center, Vector3 candidateScale, Vector3 baseScale, float margin)
    {
        Collider myCol = GetComponent<Collider>();
        int iterations = 0;
        while (iterations < 15)
        {
            Vector3 halfExtents = new Vector3((candidateScale.x * 0.5f) + margin * 0.5f, candidateScale.y * 0.5f, (candidateScale.z * 0.5f) + margin * 0.5f);
            var hits = Physics.OverlapBox(center, halfExtents, transform.rotation, Physics.AllLayers, QueryTriggerInteraction.Ignore);
            bool hasBlocked = false;
            for (int i = 0; i < hits.Length; i++)
            {
                var h = hits[i];
                if (h == myCol || h.transform.IsChildOf(transform) || h.isTrigger) continue;
                if (h.GetComponentInParent<HPlatformerPlayer>() != null) continue;
                if (h.GetComponentInParent<HPatrolMob>() != null) continue;

                hasBlocked = true;
                break;
            }

            if (!hasBlocked) break;

            candidateScale.x = Mathf.Max(baseScale.x, candidateScale.x - 0.08f);
            candidateScale.z = Mathf.Max(baseScale.z, candidateScale.z - 0.08f);
            iterations++;
        }

        return candidateScale;
    }

    private bool IsScaleNearObstacle(Vector3 candidateScale, float margin)
    {
        Collider myCol = GetComponent<Collider>();
        Vector3 center = myCol != null ? myCol.bounds.center : transform.position;
        Vector3 halfExtents = new Vector3((candidateScale.x * 0.5f) + margin, candidateScale.y * 0.5f, (candidateScale.z * 0.5f) + margin);

        var hits = Physics.OverlapBox(center, halfExtents, transform.rotation, Physics.AllLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < hits.Length; i++)
        {
            var h = hits[i];
            if (h == myCol || h.transform.IsChildOf(transform) || h.isTrigger) continue;
            if (h.GetComponentInParent<HPlatformerPlayer>() != null) continue;
            if (h.GetComponentInParent<HPatrolMob>() != null) continue;

            return true;
        }
        return false;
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
    private float _fallVelocity = 0f;
    private const float GRAVITY = 85f;
    private Collider _collider;

    public void LaunchDrop(Vector3 targetPos, Vector3 targetScale, float delay, Material mat, Color color)
    {
        _targetPosition = targetPos;
        _targetScale = targetScale;
        _delayTimer = delay;

        _collider = GetComponent<Collider>();
        if (_collider != null) _collider.enabled = false; // 낙하 중에는 플레이어 충돌 방해 방지

        // 하늘 14m 상공에서 대기
        transform.position = targetPos + Vector3.up * 14.0f;
        transform.localScale = targetScale;

        var rend = GetComponent<Renderer>();
        if (rend != null)
        {
            if (mat != null)
            {
                rend.sharedMaterial = mat;
                rend.SetPropertyBlock(null);
            }
            else
            {
                Material fallbackMat = Resources.Load<Material>("Materials/M_DungeonBrickPlatform");
                if (fallbackMat != null) rend.sharedMaterial = fallbackMat;
                var pb = PuzzleInteractableObject.SharedPropBlock;
                pb.Clear();
                pb.SetColor("_Color", color);
                pb.SetColor("_BaseColor", color);
                rend.SetPropertyBlock(pb);
            }
        }
    }

    private void Update()
    {
        if (_isLanded) return;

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


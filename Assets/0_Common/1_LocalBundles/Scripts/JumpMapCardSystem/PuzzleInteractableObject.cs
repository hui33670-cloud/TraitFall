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
    private float _playerDepartedCooldown = 0f;
    private bool _hasPlayerVisited = false;
    // 부스터가 조준할 가장 가까운 이웃 발판 (매 프레임 위치만 갱신)
    private PuzzleInteractableObject _conveyorTargetPlatform;

    [Header("[상태]")]
    [SerializeField] private bool _hasTrait = false;
    [SerializeField] private E_CardEffect _currentTrait;
    public bool HasTrait => _hasTrait;
    public E_CardEffect CurrentTrait => _currentTrait;
    public CardData AssignedCard { get; private set; }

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

    // 내부 원점 캐시
    private Vector3 _basePosition;
    private Vector3 _initialScale;
    private Quaternion _initialRotation;
    private Vector3 _targetScale;
    private Renderer _renderer;
    private MaterialPropertyBlock _propBlock;
    private bool _isHovered = false;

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
        UpdateGuideMarkerAnimation();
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
        // 화살표 마커가 켜져 있을 때만 카메라 정면을 바라보도록 빌보드 회전 연산 (최적화)
        if (_guideMarkerObj != null && _guideMarkerObj.activeSelf)
        {
            Camera cam = Camera.main;
            if (cam == null && HQuarterViewCamera.I != null)
                cam = HQuarterViewCamera.I.GetComponent<Camera>();

            if (cam != null)
            {
                _guideMarkerObj.transform.rotation = cam.transform.rotation;
            }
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

        _guideMarkerObj = new GameObject("WorldGuideMarker");
        _guideMarkerObj.transform.SetParent(transform, false);

        // 발판 높이에 맞춰 발판 윗면 위 2.0m 상공에 띄워 마우스 커서 및 드래그 UI에 가려지지 않도록 보장
        float yOffset = Mathf.Max(2.0f, 1.4f + (1.0f / Mathf.Max(transform.localScale.y, 0.1f)));
        _markerBaseLocalPos = new Vector3(0f, yOffset, 0f);
        _guideMarkerObj.transform.localPosition = _markerBaseLocalPos;

        _guideTextMesh = _guideMarkerObj.AddComponent<TextMeshPro>();
        _guideTextMesh.alignment = TextAlignmentOptions.Center;
        _guideTextMesh.fontSize = 5.8f;
        _guideTextMesh.color = new Color(1.0f, 0.9f, 0.1f, 1.0f);

        var font = Resources.Load<TMP_FontAsset>("Fonts/Malgun_Clean_SDF");
        if (font == null) font = Resources.Load<TMP_FontAsset>("Fonts & Materials/Maplestory Bold SDF");
        if (font != null) _guideTextMesh.font = font;

        // [중요] 평상시에는 텍스트를 완전히 꺼두어 시야를 깨끗하게 보장!
        _guideMarkerObj.SetActive(false);
    }

    private void UpdateGuideMarkerAnimation()
    {
        // 비활성화 상태에서는 연산 생략
        if (_guideMarkerObj == null || !_guideMarkerObj.activeSelf) return;

        // 위아래로 쫀득하게 둥실둥실 움직여 대상 위치를 직관적으로 가리키는 부유 연출
        float hoverFloat = Mathf.Sin(Time.time * 6.0f) * 0.28f;
        _guideMarkerObj.transform.localPosition = _markerBaseLocalPos + Vector3.up * hoverFloat;
    }

    private void UpdateGuideMarkerText(bool canAccept = true, bool isMoving = false)
    {
        if (_guideMarkerObj == null || _guideTextMesh == null) return;

        if (_isHovered)
        {
            if (!canAccept)
            {
                // 움직이는 블럭에서만 붉은색 설치 불가 표시 허용, 스폰 및 일반 블럭에는 일절 표시하지 않음
                if (isMoving)
                {
                    _guideMarkerObj.SetActive(true);
                    _guideTextMesh.text = "<color=#FF3333>▼</color>";
                    _guideTextMesh.fontSize = 5.0f;
                }
                else
                {
                    _guideMarkerObj.SetActive(false);
                }
            }
            else
            {
                // 카드를 넣을 수 있는 유효 발판: 밝은 골드 옐로우 화살표로 대상 위치 가리킴
                _guideMarkerObj.SetActive(true);
                _guideTextMesh.text = "<color=#FFEE00>▼</color>";
                _guideTextMesh.fontSize = 5.6f;
            }
        }
        else
        {
            // 호버가 벗어나면 화살표를 즉시 숨겨 깨끗한 화면 유지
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

        var ridingPlayer = GetRidingPlayer();
        _playerRiding = (ridingPlayer != null);

        switch (_currentTrait)
        {
            case E_CardEffect.Float:
                // 상하 왕복 이동 엘리베이터 (시각적으로 즉시 확인 가능하며 탑승자 안전 이송)
                float floatCycleTime = floatHeight / Mathf.Max(floatSpeed, 0.5f);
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

                Vector3 targetFloatPos = _basePosition + Vector3.up * (floatHeight * floatProgress);
                transform.position = targetFloatPos;
                if (ridingPlayer != null)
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
                break;

            case E_CardEffect.Teleport:
                if (ridingPlayer != null && _teleportCooldown <= 0f)
                {
                    TriggerTraitInteraction(ridingPlayer);
                }
                break;

            case E_CardEffect.Catapult:
                if (ridingPlayer != null && _catapultCooldown <= 0f)
                {
                    TriggerTraitInteraction(ridingPlayer);
                }
                break;

            case E_CardEffect.Catapult:
                if (_squashTimer > 0f)
                {
                    _squashTimer -= Time.deltaTime * 3.6f;
                    float p = Mathf.Clamp01(_squashTimer);
                    // 감쇠 조화 진동(Damped Harmonic Spring)으로 지렛대가 튕겨오르는 역동적 물리 반동 표현
                    float springRecoil = Mathf.Sin((1f - p) * Mathf.PI * 3.5f) * Mathf.Exp(-(1f - p) * 2.8f);
                    
                    float scaleY = Mathf.Max(0.2f, 1f + springRecoil * 0.45f);
                    float scaleXZ = Mathf.Max(0.5f, 1f - springRecoil * 0.20f);
                    transform.localScale = new Vector3(_initialScale.x * scaleXZ, _initialScale.y * scaleY, _initialScale.z * scaleXZ);

                    if (_catapultLaunchDir.sqrMagnitude > 0.01f)
                    {
                        Vector3 tiltAxis = Vector3.Cross(Vector3.up, _catapultLaunchDir);
                        float tiltAngle = springRecoil * -18f;
                        transform.localRotation = Quaternion.AngleAxis(tiltAngle, tiltAxis) * _initialRotation;
                    }
                }
                else
                {
                    transform.localScale = _initialScale;
                    transform.localRotation = _initialRotation;
                }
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
    /// 발판 위에 탑승 중인 플레이어 탐색 (Zero GC Allocation: OverlapBoxNonAlloc 활용)
    /// 부스터 추진이 끊기지 않도록 발판 표면 위 0.35m 영역을 월드 기준으로 안정적으로 감지합니다.
    /// </summary>
    protected HPlatformerPlayer GetRidingPlayer()
    {
        Collider col = GetComponent<Collider>();
        if (col == null) return null;

        Bounds b = col.bounds;
        // 발판 윗면(b.max.y) 위 0.35m 높이로 상자 구성 (월드 기준 축 정렬)
        Vector3 checkCenter = new Vector3(b.center.x, b.max.y + 0.35f, b.center.z);
        Vector3 checkHalfExtents = new Vector3(b.extents.x * 0.95f, 0.35f, b.extents.z * 0.95f);

        int hitCount = Physics.OverlapBoxNonAlloc(checkCenter, checkHalfExtents, _overlapBuffer, Quaternion.identity);
        for (int i = 0; i < hitCount; i++)
        {
            var hit = _overlapBuffer[i];
            if (hit == null) continue;
            var player = hit.GetComponent<HPlatformerPlayer>();
            if (player == null) player = hit.GetComponentInParent<HPlatformerPlayer>();
            if (player != null)
            {
                // 플레이어의 발바닥이 발판 상단 표면 근처(b.max.y + 0.6m 이내)에 있으면 탑승으로 인정
                if (player.GetFootPosition().y <= b.max.y + 0.6f)
                {
                    return player;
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

        foreach (var marker in FindObjectsByType<HStageMarker>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (IsOnTop(marker.transform.position, b, 0.5f))
                return marker.markerType == E_StageMarkerType.Checkpoint ? "체크포인트 지점" : "스테이지의 시작/끝 지점";
        }

        // 가시(바닥 가시 제외)·불·빙판이 놓인 발판 — 함정 위에는 능력을 쓸 수 없음
        foreach (var trap in FindObjectsByType<HStageObject>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (!(trap is HSpikeHazard || trap is HFirePlatform || trap is HIcePlatform)) continue;
            if (trap.gameObject == gameObject) continue;
            if (IsOnTop(trap.transform.position, b, 1.0f)) return "함정이 설치된 발판";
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
        if (_isHovered) return;
        _isHovered = true;

        bool canAccept = CanAcceptCard(card);
        bool isMoving = this is HMovingBlock || gameObject.name.ToLower().Contains("moving");

        if (canAccept)
        {
            SetColor(hoverValidColor);
            UpdateGuideMarkerText(canAccept: true, isMoving: isMoving);
        }
        else if (isMoving)
        {
            // 움직이는 블럭에서만 설치 불가(빨간색) 표시 허용
            SetColor(hoverDenyColor);
            UpdateGuideMarkerText(canAccept: false, isMoving: true);
        }
        else
        {
            // 움직이는 블럭이 아닌 스폰, 일반 블럭 등에는 설치 불가 표시를 일절 띄우지 않고 기존 색상 유지
            if (_guideMarkerObj != null) _guideMarkerObj.SetActive(false);
        }
    }

    public void OnCardHoverExit()
    {
        if (!_isHovered) return;
        _isHovered = false;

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
            SetColor(normalColor);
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
                _targetScale = new Vector3(_initialScale.x * scaleMultiplier.x, _initialScale.y * scaleMultiplier.y, _initialScale.z * scaleMultiplier.z);
                break;

            case E_CardEffect.Rotate:
                _targetScale = new Vector3(_initialScale.x * 2.4f, _initialScale.y, _initialScale.z * 0.9f);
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
                _squashTimer = 0.5f;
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

        // 슬라임(Jump) 패시브만 MT_Slime 머티리얼 적용, 나머지는 원본 머티리얼로 초기화
        ApplyTraitVisual(trait);

        UpdateGuideMarkerText();

        // 카드를 부여하는 순간 플레이어가 이미 발판 위에 있다면 즉시 특성 발동!
        var immediatePlayer = GetRidingPlayer();
        if (immediatePlayer != null)
        {
            TriggerTraitInteraction(immediatePlayer);
        }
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

        SetColor(normalColor);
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

        // [정밀 발 착지 검증] 플레이어의 실제 발바닥이 발판 상단 표면에 닿았을 때만 발동 (공중 조기 실행 원천 차단)
        Collider col = GetComponent<Collider>();
        if (col != null)
        {
            float topY = col.bounds.max.y;
            float footY = player.GetFootPosition().y;
            // 발바닥이 발판 윗면보다 0.25m 이상 높이 떠 있다면 아직 공중이므로 실행 대기
            if (footY > topY + 0.25f)
            {
                return;
            }
        }

        switch (_currentTrait)
        {
            case E_CardEffect.SuperBounce:
                if (_bounceCooldown > 0f)
                    break;
                _bounceCooldown = 0.5f;
                _squashTimer = 1.0f;
                player.LaunchUpward(playerSuperBounceForce);
                break;

            case E_CardEffect.Jump:
                if (_bounceCooldown > 0f)
                    break;
                _bounceCooldown = 0.5f;
                _squashTimer = 1.0f;
                player.LaunchUpward(playerBounceForce);
                break;

            case E_CardEffect.Teleport:
                if (_teleportCooldown <= 0f)
                {
                    _teleportCooldown = 1.5f;
                    Vector3 dest = GetSmartTeleportDestination(player);
                    player.TeleportTo(dest);
                }
                break;

            case E_CardEffect.Catapult:
                if (_catapultCooldown <= 0f)
                {
                    _catapultCooldown = 0.85f;
                    _squashTimer = 1.0f;

                    float targetDist = 9.0f;
                    Vector3 launchDir = GetCourseForwardDirection();
                    bool hasLaunchTarget = TryGetCheckpointLaunchPlatform(out PuzzleInteractableObject catapultTarget, out Vector3 catapultPos)
                        || TryGetNearestForwardPlatform(out catapultTarget, out catapultPos);
                    if (hasLaunchTarget)
                    {
                        Vector3 toNext = catapultPos - transform.position;
                        toNext.y = 0f;
                        if (toNext.sqrMagnitude > 0.01f)
                        {
                            launchDir = toNext.normalized;
                            targetDist = toNext.magnitude;
                        }
                    }
                    else if (FindNextCourseTarget(out Vector3 nextTargetPos, out _))
                    {
                        targetDist = Vector3.Distance(transform.position, nextTargetPos);
                    }

                    _catapultLaunchDir = launchDir;

                    // 오우거의 투석기: 진짜 공성 투석기로 '튕겨 나가는' 짜릿한 발사 감각!
                    // 기본 최소 수평 속도 16.0m/s 이상, 거리 비례 최대 23.5m/s까지 파워 발사
                    float speed = Mathf.Clamp(Mathf.Max(catapultForwardSpeed, targetDist * 1.45f), 16.0f, 23.5f);
                    float upForce = Mathf.Clamp(catapultUpwardForce + (targetDist > 8.0f ? (targetDist - 8.0f) * 0.45f : 0f), 16.0f, 22.0f);

                    player.LaunchInDirection(launchDir, speed, upForce);
                    Debug.Log($"<color=orange>[오우거 투석기 폭발 도약]</color> '{gameObject.name}' -> {launchDir} 방향 폭발 발사! (거리: {targetDist:F1}m, 속도: {speed:F1}m/s, 상향력: {upForce:F1})");
                }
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
    /// 현재 발판에서 코스 진행 방향(전방/골 방향)으로 이어지는 "바로 다음 발판" 또는 "최종 골 지점"을 정밀 탐색합니다.
    /// - 이전 발판(역주행 방향) 완벽 제외
    /// - 다른 스테이지 발판 완벽 제외
    /// - 골 방향으로 전진하는 가장 가까운 다음 발판을 타겟팅
    /// </summary>
    public bool FindNextCourseTarget(out Vector3 targetPos, out PuzzleInteractableObject nextPlatform)
    {
        targetPos = Vector3.zero;
        nextPlatform = null;

        Vector3 currentPos = transform.position;
        Vector3 goalPos = ResolveNearestGoalPosition();
        float currentDistToGoal = Vector3.Distance(currentPos, goalPos);

        var candidatePlatforms = GetSameStagePlatforms();

        PuzzleInteractableObject bestPlat = null;
        float minForwardDist = float.MaxValue;

        foreach (var plat in candidatePlatforms)
        {
            Vector3 platPos = plat.transform.position;
            float dist = Vector3.Distance(currentPos, platPos);

            // 너무 가깝거나(1.0m 이하: 겹침/자신), 너무 멀면(30m 초과: 다른 구간 건너뛰기) 제외
            if (dist < 1.0f || dist > 30.0f) continue;

            // 같은 Z선상 이하이면서 높이가 더 낮은 옆 갈래 발판(역행) 제외
            if (platPos.z <= currentPos.z + 0.5f && platPos.y < currentPos.y - 0.1f) continue;

            float platDistToGoal = Vector3.Distance(platPos, goalPos);

            // 골에 더 가까워지는 전진 방향 발판인지 검사
            bool isCloserToGoal = platDistToGoal < currentDistToGoal - 0.2f;
            // 코스 진행 방향(+Z 방향 전진 또는 인접 상승 구간)인지 검사
            bool isForwardZ = platPos.z >= currentPos.z - 0.3f || (isCloserToGoal && platPos.z >= currentPos.z - 1.5f && platPos.y >= currentPos.y + 0.2f);
            bool isImmediateAscendingStep = platPos.z >= currentPos.z + 1.5f && platPos.y >= currentPos.y - 0.1f && platPos.y <= currentPos.y + 4.5f && dist <= 10.0f;

            if ((isCloserToGoal && isForwardZ) || isImmediateAscendingStep)
            {
                if (dist < minForwardDist)
                {
                    minForwardDist = dist;
                    bestPlat = plat;
                }
            }
        }

        // 만약 골 지점이 다음 발판보다 더 가깝거나, 다음 발판이 없다면 골을 최종 타겟으로 설정
        float distToGoal = Vector3.Distance(currentPos, goalPos);
        if (bestPlat == null || (distToGoal < minForwardDist && distToGoal <= 22.0f))
        {
            targetPos = goalPos;
            nextPlatform = bestPlat;
            return true;
        }

        if (bestPlat != null)
        {
            nextPlatform = bestPlat;
            targetPos = bestPlat.GetSafeStandingPosition();
            return true;
        }

        // 폴백: 골 지점
        targetPos = goalPos;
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
    /// 같은 스테이지에서 옆·앞에 있는 체크포인트 표식의 발판. 직선 진행보다 우선해 발사대가 표식 쪽으로 가게 한다.
    /// 이미 지나쳐 거의 정뒤에 있는 표식은 대상이 아니다.
    /// </summary>
    private bool TryGetCheckpointLaunchPlatform(out PuzzleInteractableObject platform, out Vector3 targetPos)
    {
        platform = null;
        targetPos = Vector3.zero;

        Vector3 current = transform.position;
        HStageMarker bestMarker = null;
        float bestDist = float.MaxValue;

        HStageMarker[] markers = FindObjectsByType<HStageMarker>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        for (int i = 0; i < markers.Length; i++)
        {
            HStageMarker marker = markers[i];
            if (marker == null || marker.markerType != E_StageMarkerType.Checkpoint) continue;

            Vector3 markerPos = marker.transform.position;
            if (Mathf.Abs(markerPos.x - current.x) > 30f) continue;

            float dx = markerPos.x - current.x;
            float dz = markerPos.z - current.z;
            float dist = Mathf.Sqrt(dx * dx + dz * dz);
            if (dist < 2.5f || dist > 18f) continue;
            if (dz < -4f && Mathf.Abs(dx) < Mathf.Abs(dz) * 0.75f) continue;

            if (dist < bestDist)
            {
                bestDist = dist;
                bestMarker = marker;
            }
        }

        if (bestMarker == null) return false;

        Vector3 anchor = bestMarker.transform.position;
        PuzzleInteractableObject nearest = null;
        float nearestDist = float.MaxValue;
        var platforms = GetSameStagePlatforms();
        for (int i = 0; i < platforms.Count; i++)
        {
            PuzzleInteractableObject plat = platforms[i];
            if (plat == null || plat == this) continue;

            Vector3 delta = plat.transform.position - anchor;
            delta.y = 0f;
            float dist = delta.magnitude;
            if (dist < nearestDist && dist < 4f)
            {
                nearestDist = dist;
                nearest = plat;
            }
        }

        if (nearest == null) return false;
        platform = nearest;
        targetPos = nearest.GetSafeStandingPosition();
        return true;
    }

    /// <summary>
    /// 발사대가 노릴 다음 발판. 골까지 직선 거리가 더 짧아도, 진행 방향(Z가 뒤가 아닌)에서 가장 가까운 발판을 고른다.
    /// </summary>
    private bool TryGetNearestForwardPlatform(out PuzzleInteractableObject platform, out Vector3 targetPos)
    {
        platform = null;
        targetPos = Vector3.zero;

        Vector3 current = transform.position;
        float bestDist = float.MaxValue;

        var candidates = GetSameStagePlatforms();
        for (int i = 0; i < candidates.Count; i++)
        {
            PuzzleInteractableObject plat = candidates[i];
            if (plat == null) continue;

            Vector3 platPos = plat.transform.position;
            if (platPos.z < current.z - 0.4f) continue;

            float dx = platPos.x - current.x;
            float dz = platPos.z - current.z;
            float dist = Mathf.Sqrt(dx * dx + dz * dz);
            if (dist < 1.5f || dist > 20f) continue;

            if (dist < bestDist)
            {
                bestDist = dist;
                platform = plat;
                targetPos = plat.GetSafeStandingPosition();
            }
        }

        return platform != null;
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

        // 3. 폴백: 부모 오브젝트의 Goal 이름 검색 (예: Stage_2_Plat_Goal, Stage_3_Plat_Goal, Plat_5_Goal)
        var stage2Goal = GameObject.Find("Stage_2_Plat_Goal");
        if (stage2Goal != null && Mathf.Abs(stage2Goal.transform.position.x - currentPos.x) <= 25.0f)
            return stage2Goal.transform.position;

        var stage3Goal = GameObject.Find("Stage_3_Plat_Goal");
        if (stage3Goal != null && Mathf.Abs(stage3Goal.transform.position.x - currentPos.x) <= 25.0f)
            return stage3Goal.transform.position;

        var legacy = GameObject.Find("Plat_5_Goal");
        if (legacy != null && Mathf.Abs(legacy.transform.position.x - currentPos.x) <= 25.0f)
            return legacy.transform.position;

        return currentPos + Vector3.forward * 15f;
    }

    /// <summary>
    /// 부스터 카드가 배치될 때, 다음 전방 발판 또는 골을 향해 추진 방향을 정밀하게 정렬합니다.
    /// (이전 발판으로 역주행하거나 엉뚱한 방향으로 밀리는 버그 원천 해결)
    /// </summary>
    private void AlignConveyorDirectionTowardsNextPlatform()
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
            Vector3 localDir = transform.InverseTransformDirection(conveyorDirection);
            localDir.y = 0f;
            if (localDir.sqrMagnitude < 0.01f) localDir = Vector3.forward;
            else localDir.Normalize();

            if (_propBlock == null) _propBlock = new MaterialPropertyBlock();
            _propBlock.Clear();
            _propBlock.SetVector("_ConveyorDir", new Vector4(localDir.x, 0f, localDir.z, 0f));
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

        // 방향이 아직 설정되지 않았거나 기본값이면 정렬
        if (conveyorDirection.sqrMagnitude < 0.01f)
        {
            AlignConveyorDirectionTowardsNextPlatform();
        }

        Vector3 dir = conveyorDirection;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.01f)
            dir = GetCourseForwardDirection();

        return dir.normalized * Mathf.Max(conveyorSpeed, 0f);
    }

    /// <summary>
    /// 도미노 브릿지: 현재 발판과 다음 발판(또는 골) 사이에 3개의 소형 디딤돌 징검다리를 가설합니다.
    /// </summary>
    private void SpawnBridgeSteppingStones()
    {
        ClearSpawnedObjects();

        Vector3 startPos = GetSafeStandingPosition();
        if (!FindNextCourseTarget(out Vector3 targetPos, out _))
        {
            targetPos = ResolveNearestGoalPosition();
        }

        int stepCount = 3;

        for (int i = 1; i <= stepCount; i++)
        {
            float t = (float)i / (stepCount + 1);
            Vector3 stepPos = Vector3.Lerp(startPos, targetPos, t);
            stepPos.y += Mathf.Sin(t * Mathf.PI) * 0.35f;

            GameObject stepCube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            stepCube.name = $"DominoBridge_Step_{i}_{gameObject.name}";

            var fallingBlock = stepCube.AddComponent<HDominoBridgeFallingBlock>();
            fallingBlock.LaunchDrop(stepPos, new Vector3(1.8f, 0.4f, 1.8f), (i - 1) * 0.14f, bridgeColor);

            _spawnedBridgeBlocks.Add(stepCube);
        }
        Debug.Log($"<color=lime>[도미노 브릿지]</color> '{gameObject.name}'에서 전방({targetPos})으로 디딤돌 {stepCount}개가 안전하게 생성됩니다.");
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
            var pb = new MaterialPropertyBlock();
            pb.SetColor("_Color", safetyNetColor);
            pb.SetColor("_BaseColor", safetyNetColor);
            rend.SetPropertyBlock(pb);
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

        float apexY = b.max.y + updraftHeight;
        float bottomY = b.max.y - 0.3f;

        if (inColumn && pPos.y >= bottomY && pPos.y <= apexY + 1.5f)
        {
            float heightRatio = Mathf.Clamp01((pPos.y - b.max.y) / updraftHeight);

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

    private void ClearSpawnedObjects()
    {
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

    /// <summary>
    /// 패시브 시각 상태 적용: 각 몬스터의 절차적(Procedural) 전용 머티리얼을 적용하고 프로퍼티 블록을 초기화합니다.
    /// </summary>
    private void ApplyTraitVisual(E_CardEffect trait)
    {
        if (_renderer == null) return;

        Material traitMat = GetTraitMaterial(trait);
        if (traitMat != null)
        {
            _renderer.sharedMaterial = traitMat;
            _renderer.SetPropertyBlock(null);
            if (trait == E_CardEffect.Conveyor)
            {
                Vector3 worldDir = conveyorDirection.sqrMagnitude > 0.01f ? conveyorDirection.normalized : GetCourseForwardDirection();
                Vector3 localDir = transform.InverseTransformDirection(worldDir);
                localDir.y = 0f;
                if (localDir.sqrMagnitude < 0.01f) localDir = Vector3.forward;
                else localDir.Normalize();

                if (_propBlock == null) _propBlock = new MaterialPropertyBlock();
                _propBlock.Clear();
                _propBlock.SetVector("_ConveyorDir", new Vector4(localDir.x, 0f, localDir.z, 0f));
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
        if (_renderer == null) _renderer = GetComponent<Renderer>();
        if (_renderer == null) return;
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
            SetColor(normalColor);
        }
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

    public void LaunchDrop(Vector3 targetPos, Vector3 targetScale, float delay, Color color)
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
            var pb = new MaterialPropertyBlock();
            pb.SetColor("_Color", color);
            pb.SetColor("_BaseColor", color);
            rend.SetPropertyBlock(pb);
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


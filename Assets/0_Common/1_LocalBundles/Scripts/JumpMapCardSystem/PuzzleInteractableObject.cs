using System.Collections;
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

    [Header("[이동 특성 (Move)]")]
    public Vector3 moveOffset = new Vector3(5f, 0f, 0f);
    public float moveSpeed = 2.0f;
    public float movePauseDuration = 0.4f;

    [Header("[세로축 엘리베이터 (Float)]")]
    public float floatHeight = 5.0f;
    public float floatSpeed = 2.5f;

    [Header("[점프 / 슈퍼 바운스 (Jump / SuperBounce)]")]
    public float playerBounceForce = 14.0f;
    public float playerSuperBounceForce = 24.0f;
    public float visualSquashAmount = 0.35f;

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

    [Header("[시각 피드백 색상]")]
    public Color normalColor = Color.white;
    public Color hoverValidColor = new Color(1.0f, 1.0f, 0.3f, 1.0f);
    public Color hoverDenyColor = new Color(1.0f, 0.25f, 0.25f, 1.0f);
    public Color jumpColor = new Color(0.2f, 0.85f, 0.35f, 1.0f);
    public Color moveColor = new Color(0.25f, 0.65f, 1.0f, 1.0f);
    public Color scaleColor = new Color(1.0f, 0.6f, 0.15f, 1.0f);
    public Color floatColor = new Color(0.75f, 0.35f, 0.95f, 1.0f);
    public Color superBounceColor = new Color(1.0f, 0.85f, 0.1f, 1.0f);
    public Color rotateColor = new Color(0.95f, 0.45f, 0.15f, 1.0f);
    public Color conveyorColor = new Color(0.1f, 0.95f, 0.85f, 1.0f);
    public Color teleportColor = new Color(0.9f, 0.25f, 0.9f, 1.0f);

    [Header("[상태]")]
    [SerializeField] private bool _hasTrait = false;
    [SerializeField] private E_CardEffect _currentTrait;
    public bool HasTrait => _hasTrait;
    public E_CardEffect CurrentTrait => _currentTrait;
    public CardData AssignedCard { get; private set; }

    /// <summary>
    /// 발판이 현재 실시간으로 위치나 높이가 변하는 동적 무빙 발판인지 여부
    /// </summary>
    public bool IsMovingPlatform
    {
        get
        {
            if (!_hasTrait) return false;
            return _currentTrait == E_CardEffect.Move 
                || _currentTrait == E_CardEffect.Float 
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
    private float _moveCycleTimer = 0f;
    private float _floatCycleTimer = 0f;
    private float _squashTimer = 0f;
    private bool _playerRiding = false;

    // 3D 빌보드 가이드 마커
    private GameObject _guideMarkerObj;
    private TextMeshPro _guideTextMesh;
    private Vector3 _markerBaseLocalPos;

    private void Awake()
    {
        _basePosition = transform.position;
        _initialScale = transform.localScale;
        _initialRotation = transform.rotation;
        _targetScale = _initialScale;

        _renderer = GetComponentInChildren<Renderer>();
        _propBlock = new MaterialPropertyBlock();

        if (_renderer != null && _renderer.sharedMaterial != null)
        {
            if (_renderer.sharedMaterial.HasProperty("_Color"))
                normalColor = _renderer.sharedMaterial.color;
        }

        if (conveyorDirection == Vector3.forward)
        {
            conveyorDirection = new Vector3(1f, 0f, 1f).normalized;
        }

        CreateWorldGuideMarker();
    }

    private void Start()
    {
        if (startWithTrait)
            ApplyTrait(defaultTrait, null);
        else
            SetColor(normalColor);

        UpdateGuideMarkerText();
    }

    private void Update()
    {
        if (_teleportCooldown > 0f)
            _teleportCooldown -= Time.deltaTime;

        UpdateActiveTraitBehavior();
        UpdateGuideMarkerAnimation();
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

        var font = Resources.Load<TMP_FontAsset>("Fonts & Materials/Maplestory Bold SDF");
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

    private void UpdateGuideMarkerText()
    {
        if (_guideMarkerObj == null || _guideTextMesh == null) return;

        if (_isHovered)
        {
            _guideMarkerObj.SetActive(true);

            if (_hasTrait)
            {
                // 이미 능력이 부여된 경우 붉은색 화살표로 불가 표시
                _guideTextMesh.text = "<color=#FF3333>▼</color>";
                _guideTextMesh.fontSize = 5.0f;
            }
            else
            {
                // 카드를 넣을 수 있는 대상 발판: 밝은 골드 옐로우 화살표로 대상 위치 가리킴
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
            case E_CardEffect.Move: return "이동 특성";
            case E_CardEffect.Scale: return "확장 특성";
            case E_CardEffect.Float: return "부유 특성";
            case E_CardEffect.SuperBounce: return "슈퍼 바운스";
            case E_CardEffect.Rotate: return "회전 특성";
            case E_CardEffect.Conveyor: return "부스터 특성";
            case E_CardEffect.Teleport: return "워프 포탈";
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
            case E_CardEffect.Move:
                float oneWayTime = 1.0f / Mathf.Max(moveSpeed, 0.1f);
                float totalCycle = (oneWayTime + movePauseDuration) * 2f;
                _moveCycleTimer = (_moveCycleTimer + Time.deltaTime) % totalCycle;

                float progress;
                if (_moveCycleTimer < oneWayTime)
                {
                    progress = Mathf.SmoothStep(0f, 1f, _moveCycleTimer / oneWayTime);
                }
                else if (_moveCycleTimer < oneWayTime + movePauseDuration)
                {
                    progress = 1.0f;
                }
                else if (_moveCycleTimer < oneWayTime * 2f + movePauseDuration)
                {
                    float returnTime = _moveCycleTimer - (oneWayTime + movePauseDuration);
                    progress = Mathf.SmoothStep(1f, 0f, returnTime / oneWayTime);
                }
                else
                {
                    progress = 0f;
                }

                Vector3 targetMovePos = _basePosition + (new Vector3(moveOffset.x, moveOffset.y, moveOffset.z) * progress);
                Vector3 moveDelta = targetMovePos - transform.position;
                transform.position = targetMovePos;
                if (ridingPlayer != null) ridingPlayer.ApplyExternalMotion(moveDelta);
                break;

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
                Vector3 floatDelta = targetFloatPos - transform.position;
                transform.position = targetFloatPos;
                if (ridingPlayer != null) ridingPlayer.ApplyExternalMotion(floatDelta);
                break;

            case E_CardEffect.Jump:
            case E_CardEffect.SuperBounce:
                if (_squashTimer > 0f)
                {
                    _squashTimer -= Time.deltaTime * 5f;
                    float squash = Mathf.Sin(_squashTimer * Mathf.PI) * visualSquashAmount;
                    transform.localScale = new Vector3(_initialScale.x * (1f + squash * 0.5f), _initialScale.y * (1f - squash), _initialScale.z * (1f + squash * 0.5f));
                }
                else
                {
                    float breath = 1f + Mathf.Sin(Time.time * 4f) * 0.04f;
                    transform.localScale = new Vector3(_initialScale.x * breath, _initialScale.y, _initialScale.z * breath);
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
                        ridingPlayer.transform.RotateAround(transform.position, Vector3.up, angle);
                    }
                }
                break;

            case E_CardEffect.Conveyor:
                if (ridingPlayer != null)
                {
                    ridingPlayer.ApplyExternalMotion(conveyorDirection * (conveyorSpeed * Time.deltaTime));
                }
                break;

            case E_CardEffect.Teleport:
                if (ridingPlayer != null && _teleportCooldown <= 0f)
                {
                    TriggerTraitInteraction(ridingPlayer);
                }
                break;
        }
    }

    /// <summary>
    /// 발판 위에 탑승 중인 플레이어 탐색 (Zero GC Allocation: OverlapBoxNonAlloc 활용)
    /// 부스터 추진이 끊기지 않도록 발판 표면 위 0.35m 영역을 월드 기준으로 안정적으로 감지합니다.
    /// </summary>
    private HPlatformerPlayer GetRidingPlayer()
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

    public void OnCardHoverEnter(CardData card)
    {
        if (_isHovered) return;
        _isHovered = true;

        if (_hasTrait)
            SetColor(hoverDenyColor);
        else
            SetColor(hoverValidColor);

        UpdateGuideMarkerText();
    }

    public void OnCardHoverExit()
    {
        if (!_isHovered) return;
        _isHovered = false;

        if (_hasTrait)
            SetColor(GetTraitColor(_currentTrait));
        else
            SetColor(normalColor);

        UpdateGuideMarkerText();
    }

    public bool ApplyCardTrait(CardData card)
    {
        if (card == null) return false;

        if (_hasTrait || AssignedCard != null)
        {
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

            case E_CardEffect.Move:
                _moveCycleTimer = 0f;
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
        }

        SetColor(GetTraitColor(trait));
        UpdateGuideMarkerText();

        // 카드를 부여하는 순간 플레이어가 이미 발판 위에 있다면 즉시 특성 발동!
        var immediatePlayer = GetRidingPlayer();
        if (immediatePlayer != null)
        {
            TriggerTraitInteraction(immediatePlayer);
        }
    }

    public CardData RemoveTrait()
    {
        if (!_hasTrait && AssignedCard == null) return null;

        CardData prev = AssignedCard;
        _hasTrait = false;
        _currentTrait = default;
        AssignedCard = null;

        transform.position = _basePosition;
        transform.localScale = _initialScale;
        transform.rotation = _initialRotation;
        _targetScale = _initialScale;
        _moveCycleTimer = 0f;
        _floatCycleTimer = 0f;
        _squashTimer = 0f;
        _playerRiding = false;
        _teleportCooldown = 0f;
        _isHovered = false;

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
                _squashTimer = 1.0f;
                player.LaunchUpward(playerSuperBounceForce);
                break;

            case E_CardEffect.Jump:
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
        }
    }

    /// <summary>
    /// 포탈 텔레포트 시 엉뚱한 먼 곳이 아니라 "현재 발판에서 가장 가까운 바로 다음 발판"으로
    /// 플레이어의 직관에 맞추어 정확하고 안전하게 순간이동 좌표를 산출합니다.
    /// </summary>
    public Vector3 GetSmartTeleportDestination(HPlatformerPlayer player)
    {
        // 1. 인스펙터에서 특정 타겟 발판이 1:1 수동 지정되어 있는 경우 최우선 사용
        if (targetTeleportPlatform != null)
        {
            return targetTeleportPlatform.GetSafeStandingPosition() + Vector3.up * 0.15f;
        }

        // 2. 씬 내 골(Goal) 지점 좌표 탐색
        Vector3 goalPos = new Vector3(29f, 8.5f, 29f); // 기본 골 지점 추정값
        var goalObj = GameObject.Find("Plat_5_Goal");
        if (goalObj != null)
        {
            goalPos = goalObj.transform.position;
        }

        Vector3 currentPos = transform.position;
        float currentDistToGoal = Vector3.Distance(currentPos, goalPos);

        var allPlatforms = FindObjectsByType<PuzzleInteractableObject>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);

        // 3. 골(Goal) 방향으로 전진하는 발판들 중 "현재 발판에서 거리가 가장 가까운(최소 거리) 바로 다음 발판" 탐색
        PuzzleInteractableObject nextPlatform = null;
        float minForwardDist = float.MaxValue;

        foreach (var plat in allPlatforms)
        {
            if (plat == this) continue;

            Vector3 platPos = plat.transform.position;
            float distFromCurrent = Vector3.Distance(currentPos, platPos);

            // 바로 다음 발판 후보: 1.5m ~ 18m 사이의 가까운 발판
            if (distFromCurrent < 1.5f || distFromCurrent > 18.0f) continue;

            float platDistToGoal = Vector3.Distance(platPos, goalPos);

            // 현재 발판보다 골 지점에 더 가까워지는(전진하는) 발판인지 검사
            bool isForward = platDistToGoal < currentDistToGoal - 0.2f;

            if (isForward && distFromCurrent < minForwardDist)
            {
                minForwardDist = distFromCurrent;
                nextPlatform = plat;
            }
        }

        // 3-1. 최종 골 제단(Plat_5_Goal)도 전방 도착지 후보로 함께 비교
        if (goalObj != null)
        {
            float goalDistFromCurrent = Vector3.Distance(currentPos, goalPos);
            if (goalDistFromCurrent >= 1.5f && goalDistFromCurrent <= 18.0f && goalDistFromCurrent < minForwardDist)
            {
                Collider goalCol = goalObj.GetComponent<Collider>();
                Vector3 goalLanding = goalCol != null
                    ? new Vector3(goalCol.bounds.center.x, goalCol.bounds.max.y + 0.15f, goalCol.bounds.center.z)
                    : goalPos + Vector3.up * 0.15f;
                Debug.Log($"<color=magenta>[스마트 워프]</color> '{gameObject.name}' -> 바로 다음 골 제단 '{goalObj.name}' (거리: {goalDistFromCurrent:F1}m)으로 안전하게 워프합니다.");
                return goalLanding;
            }
        }

        // 4. 만약 골 방향 전진 판정으로 못 찾았다면, 역주행이 아닌 범위에서 현재 위치와 가장 가까운 발판 선택
        if (nextPlatform == null)
        {
            float minFallbackDist = float.MaxValue;
            foreach (var plat in allPlatforms)
            {
                if (plat == this) continue;

                Vector3 platPos = plat.transform.position;
                float distFromCurrent = Vector3.Distance(currentPos, platPos);

                if (distFromCurrent >= 1.5f && distFromCurrent <= 15.0f && distFromCurrent < minFallbackDist)
                {
                    minFallbackDist = distFromCurrent;
                    nextPlatform = plat;
                }
            }
        }

        if (nextPlatform != null)
        {
            Debug.Log($"<color=magenta>[스마트 워프]</color> '{gameObject.name}' -> 바로 다음 발판 '{nextPlatform.name}' (거리: {Vector3.Distance(currentPos, nextPlatform.transform.position):F1}m)으로 안전하게 워프합니다.");
            return nextPlatform.GetSafeStandingPosition() + Vector3.up * 0.15f;
        }

        // 5. 주변에 다른 발판이 전혀 없는 경우: 기본 오프셋 지점 검사
        Vector3 candidatePos = transform.position + teleportOffset;
        if (Physics.Raycast(candidatePos + Vector3.up * 2.5f, Vector3.down, out RaycastHit hit, 6.0f, Physics.AllLayers, QueryTriggerInteraction.Ignore))
        {
            return hit.point + Vector3.up * 0.15f;
        }

        // 6. [안전 구조] 아무 발판도 없을 때: 플레이어 스폰 위치로 안전 귀환
        return player != null ? player.spawnPosition + Vector3.up * 0.2f : candidatePos;
    }

    /// <summary>
    /// 부스터 카드가 배치될 때, 다음 전방 발판 또는 골 지점을 향하도록 추진 방향을 스마트 정렬합니다.
    /// </summary>
    private void AlignConveyorDirectionTowardsNextPlatform()
    {
        Vector3 goalPos = new Vector3(29f, 8.5f, 29f);
        var goalObj = GameObject.Find("Plat_5_Goal");
        if (goalObj != null) goalPos = goalObj.transform.position;

        Vector3 currentPos = transform.position;
        float currentDistToGoal = Vector3.Distance(currentPos, goalPos);

        var allPlatforms = FindObjectsByType<PuzzleInteractableObject>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        PuzzleInteractableObject nextPlat = null;
        float minForwardDist = float.MaxValue;

        foreach (var plat in allPlatforms)
        {
            if (plat == this) continue;
            Vector3 platPos = plat.transform.position;
            float dist = Vector3.Distance(currentPos, platPos);
            if (dist < 1.5f || dist > 20.0f) continue;

            float platDistToGoal = Vector3.Distance(platPos, goalPos);
            if (platDistToGoal < currentDistToGoal - 0.2f && dist < minForwardDist)
            {
                minForwardDist = dist;
                nextPlat = plat;
            }
        }

        Vector3 targetPos = nextPlat != null ? nextPlat.transform.position : goalPos;
        Vector3 dir = targetPos - currentPos;
        dir.y = 0f;
        if (dir.sqrMagnitude > 0.01f)
        {
            conveyorDirection = dir.normalized;
            Debug.Log($"<color=cyan>[부스터 방향 자동 정렬]</color> '{gameObject.name}'의 추진 방향이 {(nextPlat != null ? nextPlat.name : "Goal")} 방향({conveyorDirection})으로 설정되었습니다.");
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

    private Color GetTraitColor(E_CardEffect trait)
    {
        switch (trait)
        {
            case E_CardEffect.Jump: return jumpColor;
            case E_CardEffect.Move: return moveColor;
            case E_CardEffect.Scale: return scaleColor;
            case E_CardEffect.Float: return floatColor;
            case E_CardEffect.SuperBounce: return superBounceColor;
            case E_CardEffect.Rotate: return rotateColor;
            case E_CardEffect.Conveyor: return conveyorColor;
            case E_CardEffect.Teleport: return teleportColor;
            default: return normalColor;
        }
    }

    private void SetColor(Color color)
    {
        if (_renderer == null) return;
        if (_propBlock == null) _propBlock = new MaterialPropertyBlock();
        _renderer.GetPropertyBlock(_propBlock);
        _propBlock.SetColor("_Color", color);
        _propBlock.SetColor("_BaseColor", color);
        _renderer.SetPropertyBlock(_propBlock);
    }
}

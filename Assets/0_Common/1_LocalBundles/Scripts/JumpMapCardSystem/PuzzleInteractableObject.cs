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
        // 3D 마커가 항상 카메라 정면을 바라보도록 빌보드 회전 처리
        if (_guideMarkerObj != null)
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
    /// 발판 상단에 항상 카메라를 바라보는 3D 가이드 마커 텍스트 생성
    /// </summary>
    private void CreateWorldGuideMarker()
    {
        if (_guideMarkerObj != null) return;

        // 기존 자식 중 Label이 있다면 제거하고 통합 마커로 재생성
        var oldLabel = transform.Find("Label");
        if (oldLabel != null) Destroy(oldLabel.gameObject);

        _guideMarkerObj = new GameObject("WorldGuideMarker");
        _guideMarkerObj.transform.SetParent(transform, false);

        // 발판 높이에 맞춰 발판 윗면 위 1.0m에 띄움
        float yOffset = Mathf.Max(0.8f, 0.5f + (1.0f / Mathf.Max(transform.localScale.y, 0.1f)));
        _markerBaseLocalPos = new Vector3(0f, yOffset, 0f);
        _guideMarkerObj.transform.localPosition = _markerBaseLocalPos;

        _guideTextMesh = _guideMarkerObj.AddComponent<TextMeshPro>();
        _guideTextMesh.alignment = TextAlignmentOptions.Center;
        _guideTextMesh.fontSize = 3.6f;
        _guideTextMesh.color = Color.yellow;

        var font = Resources.Load<TMP_FontAsset>("Fonts & Materials/Maplestory Bold SDF");
        if (font != null) _guideTextMesh.font = font;

        UpdateGuideMarkerText();
    }

    private void UpdateGuideMarkerAnimation()
    {
        if (_guideMarkerObj == null) return;

        // 위아래로 둥실둥실 부유하는 시각 효과
        float hoverFloat = Mathf.Sin(Time.time * 3.5f) * 0.12f;
        _guideMarkerObj.transform.localPosition = _markerBaseLocalPos + Vector3.up * hoverFloat;
    }

    private void UpdateGuideMarkerText()
    {
        if (_guideTextMesh == null) return;

        if (_isHovered)
        {
            if (_hasTrait)
            {
                _guideTextMesh.text = "<color=#FF3333>✕ 이미 능력 부여됨 ✕</color>";
                _guideTextMesh.fontSize = 3.8f;
            }
            else
            {
                _guideTextMesh.text = "<color=#FFFF00>★ 여기에 드롭하세요! ★</color>";
                _guideTextMesh.fontSize = 4.2f;
            }
        }
        else
        {
            if (_hasTrait)
            {
                string traitName = GetTraitName(_currentTrait);
                Color c = GetTraitColor(_currentTrait);
                string hex = ColorUtility.ToHtmlStringRGB(c);
                _guideTextMesh.text = $"<color=#{hex}>[적용됨: {traitName}]</color>";
                _guideTextMesh.fontSize = 3.4f;
            }
            else
            {
                _guideTextMesh.text = "<color=#FFEE55>▼ 카드 드롭 가능 ▼</color>";
                _guideTextMesh.fontSize = 3.6f;
            }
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
        }
    }

    /// <summary>
    /// 발판 위에 탑승 중인 플레이어 탐색 (Zero GC Allocation: OverlapBoxNonAlloc 활용)
    /// </summary>
    private HPlatformerPlayer GetRidingPlayer()
    {
        Collider col = GetComponent<Collider>();
        if (col == null) return null;

        Bounds b = col.bounds;
        Vector3 checkCenter = b.center + Vector3.up * (b.extents.y + 0.6f);
        Vector3 checkHalfExtents = new Vector3(b.extents.x * 0.95f, 0.6f, b.extents.z * 0.95f);

        int hitCount = Physics.OverlapBoxNonAlloc(checkCenter, checkHalfExtents, _overlapBuffer, transform.rotation);
        for (int i = 0; i < hitCount; i++)
        {
            var hit = _overlapBuffer[i];
            if (hit == null) continue;
            var player = hit.GetComponent<HPlatformerPlayer>();
            if (player == null) player = hit.GetComponentInParent<HPlatformerPlayer>();
            if (player != null) return player;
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

        if (_hasTrait)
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
        if (!_hasTrait) return null;

        CardData prev = AssignedCard;
        _hasTrait = false;
        AssignedCard = null;

        transform.position = _basePosition;
        transform.localScale = _initialScale;
        transform.rotation = _initialRotation;
        _targetScale = _initialScale;
        _moveCycleTimer = 0f;
        _floatCycleTimer = 0f;
        _squashTimer = 0f;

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

        // 발판 윗면을 딛고 있는지 검증
        if (contactNormal.y > 0.25f || Vector3.Dot(contactNormal, Vector3.up) > 0.25f)
        {
            TriggerTraitInteraction(player);
        }
    }

    /// <summary>
    /// 특성별 플레이어 인터랙션 발동 로직 (점프, 슈퍼바운스, 워프 등)
    /// </summary>
    public void TriggerTraitInteraction(HPlatformerPlayer player)
    {
        if (!_hasTrait || player == null) return;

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
                    Vector3 dest = transform.position + teleportOffset;
                    player.TeleportTo(dest);
                }
                break;

            case E_CardEffect.Conveyor:
                player.ApplyExternalMotion(conveyorDirection * (conveyorSpeed * Time.deltaTime));
                break;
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

        if (contactNormal.y > 0.2f || Vector3.Dot(contactNormal, Vector3.up) > 0.2f)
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

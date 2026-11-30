using UnityEngine;

/// <summary>
/// 카드 없이도 항상 스스로 왕복 이동하는 블록.
/// PuzzleInteractableObject를 상속해 카드 드래그 타겟팅/호버 피드백/탑승자 감지 등 기존 인프라를
/// 그대로 활용하되, 이동 자체는 카드 트레잇 시스템(E_CardEffect)과 완전히 분리된 독자적인 로직으로 처리합니다.
/// "감속" 카드(E_CardEffect.SlowMovingBlock)를 이 블록에 드래그해서 놓으면 ApplySlowdown()이 호출되어
/// 이동 속도가 느려집니다 — 이 카드는 HMovingBlock에만 적용 가능합니다(PuzzleInteractableObject.ApplyCardTrait 참고).
/// </summary>
public class HMovingBlock : PuzzleInteractableObject
{
    [Header("[항상 이동하는 블록]")]
    public Vector3 moveOffset = new Vector3(5f, 0f, 0f);
    public float moveSpeed = 2.0f;
    public float movePauseDuration = 0.4f;

    [Header("[감속 카드 효과]")]
    [Tooltip("감속 카드가 적용되면 moveSpeed에 곱해지는 배율")]
    [Range(0.05f, 1f)]
    public float slowSpeedMultiplier = 0.4f;

    private Vector3 _moveOrigin;
    private Vector3 _moveBasePosition;
    private float _moveCycleTimer = 0f;
    private bool _isSlowed = false;
    private HPlatformerPlayer _activeRider = null;
    private HPlatformerPlayer _cachedPlayer = null;

    /// <summary>이 블록은 카드 없이도 항상 움직이므로 무조건 true — 체크포인트/리스폰 안전 판정에 사용됩니다.</summary>
    public override bool IsMovingPlatform => true;

    private void Awake()
    {
        // 부모 Awake 가림으로 _basePosition이 (0,0,0)이 되어 특성 제거 시 발판이 원점으로 사라지던 문제 방지
        InitializePlatformBase();
        _cachedCollider = GetComponent<Collider>();
        _moveOrigin = transform.position;
        _moveBasePosition = _moveOrigin;

        // Kinematic Rigidbody를 등록하여 PhysX 엔진이 동적/키네마틱 오브젝트로 정확히 추적하도록 보장
        var rb = GetComponent<Rigidbody>();
        if (rb == null)
        {
            rb = gameObject.AddComponent<Rigidbody>();
        }
        rb.isKinematic = true;
        rb.useGravity = false;
    }

    private Collider GetCachedCollider()
    {
        if (_cachedCollider == null)
            _cachedCollider = GetComponent<Collider>();
        return _cachedCollider;
    }

    private HPlatformerPlayer ResolvePlayer()
    {
        if (HPlatformerPlayer.I != null)
            return HPlatformerPlayer.I;
        if (_cachedPlayer == null)
            _cachedPlayer = FindFirstObjectByType<HPlatformerPlayer>();
        return _cachedPlayer;
    }

    private HPlatformerPlayer DetectRider()
    {
        var player = ResolvePlayer();
        if (player == null || !player.gameObject.activeInHierarchy)
        {
            _activeRider = null;
            return null;
        }

        // 공중으로 점프 상승 중이면 탑승 해제
        if (player.IsJumping || player.Velocity.y > 0.5f)
        {
            _activeRider = null;
            return null;
        }

        Collider col = GetCachedCollider();
        if (col == null)
        {
            _activeRider = null;
            return null;
        }

        Bounds b = col.bounds;
        Vector3 footPos = player.GetFootPosition();

        // 1. 플레이어가 발 밑으로 쏜 레이캐스트가 이 발판에 닿아 있는지 확인 (가장 정확한 접지)
        if (player.GetCurrentStandingPlatform() == this)
        {
            _activeRider = player;
            return player;
        }

        // 2. 발판 표면 좌표 기준 정밀 탑승 판정 (발판 경계 + 캐릭터 캡슐 반경 여유 마진 0.45m)
        float horizontalMargin = 0.45f;
        bool inXZ = footPos.x >= b.min.x - horizontalMargin && footPos.x <= b.max.x + horizontalMargin &&
                   footPos.z >= b.min.z - horizontalMargin && footPos.z <= b.max.z + horizontalMargin;

        // 발판 상단 표면(b.max.y) 기준: 살짝 파묻힌 경우(-0.25m)부터 위로 뜬 경우(+0.30m)까지 접지 인정
        bool inY = footPos.y >= b.max.y - 0.25f && footPos.y <= b.max.y + 0.30f;

        if (inXZ && inY)
        {
            _activeRider = player;
            return player;
        }

        // 3. 직전 프레임까지 탑승 중이었던 경우 프레임 오차 방지 히스테리시스 (완충 범위)
        if (_activeRider == player)
        {
            bool bufferXZ = footPos.x >= b.min.x - 0.65f && footPos.x <= b.max.x + 0.65f &&
                            footPos.z >= b.min.z - 0.65f && footPos.z <= b.max.z + 0.65f;
            bool bufferY = footPos.y >= b.min.y && footPos.y <= b.max.y + 0.50f;

            if (bufferXZ && bufferY && player.Velocity.y <= 0.2f)
            {
                return player;
            }
        }

        _activeRider = null;
        return null;
    }

    private void Update()
    {
        float effectiveSpeed = _isSlowed ? moveSpeed * slowSpeedMultiplier : moveSpeed;

        float oneWayTime = 1.0f / Mathf.Max(effectiveSpeed, 0.1f);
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

        Vector3 targetPos = _moveBasePosition + moveOffset * progress;
        Vector3 delta = targetPos - transform.position;

        // 이동 전 탑승자 확인
        var rider = DetectRider();

        if (delta.sqrMagnitude > 1e-8f)
        {
            transform.position = targetPos;
            // autoSyncTransforms=false 환경에서 플레이어가 탑승/인접한 움직이는 블럭만 PhysX 충돌체 좌표를 즉각 동기화
            var player = rider ?? ResolvePlayer();
            if (rider != null || (player != null && (player.transform.position - targetPos).sqrMagnitude <= 196f))
            {
                Physics.SyncTransforms();
            }
        }

        if (rider != null)
        {
            // 발판 이동량만큼 플레이어를 정확히 이동
            rider.ApplyExternalMotion(delta);

            // 발판 상단 표면에 발바닥 밀착 동기화 (발판 파묻힘/허공 분리 방지)
            Collider col = GetCachedCollider();
            if (col != null)
            {
                rider.StickFeetToSurface(col.bounds.max.y);
            }
        }
    }

    /// <summary>감속 카드가 적용되면 호출되어 이동 속도를 늦춥니다.</summary>
    public void ApplySlowdown()
    {
        _isSlowed = true;
    }

    /// <summary>스테이지 재시작 등으로 발판 특성이 제거될 때(RemoveTrait) 감속 상태도 함께 초기화합니다.</summary>
    public void ResetSlowdown()
    {
        _isSlowed = false;
    }

    public override CardData RemoveTrait()
    {
        CardData prev = base.RemoveTrait();
        ResetMovement();
        return prev;
    }

    /// <summary>
    /// 재시작 시 왕복 출발점을 처음 배치 위치로 되돌립니다.
    /// 현재 위치를 새 출발점으로 잡으면 끝점에서 반대 방향으로 출발합니다.
    /// </summary>
    public void ResetMovement()
    {
        _isSlowed = false;
        _moveCycleTimer = 0f;
        _moveBasePosition = _moveOrigin;
        transform.position = _moveOrigin;
        _activeRider = null;
    }
}

using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 쿼터뷰 점프맵 전용 플레이어 컨트롤러.
/// CharacterController 기반으로 정밀한 지면 판정, 코요테 타임, 점프 버퍼링,
/// 카메라 뷰 기준 방향 변환, 카드 스킬 발동, 낙하 리스폰을 지원합니다.
/// </summary>
[RequireComponent(typeof(CharacterController))]
[RequireComponent(typeof(HPlayerInputs))]
public class HPlatformerPlayer : HRoot
{
    [Header("[이동 및 관성 파라미터]")]
    public float moveSpeed = 8.5f;
    public float rotationSpeed = 14.0f;
    [Tooltip("지상 가속도: 목표 속도에 도달하는 빠르기")]
    public float groundAcceleration = 32.0f;
    [Tooltip("지상 감속도(마찰력): 이동 키를 뗐을 때 관성으로 살짝 미끄러지며 멈추는 빠르기 (낮을수록 더 길게 밀림)")]
    public float groundDeceleration = 18.0f;
    [Tooltip("지상 역방향 제동 감속도: 이동 중 반대 방향 입력 시 브레이크를 잡는 감속력")]
    public float groundBrakeDeceleration = 46.0f;

    [Tooltip("공중 방향 제어 계수 (0~1)")]
    [Range(0f, 1f)] public float airControl = 0.85f;
    [Tooltip("공중 가속도: 점프 체공 중 방향 전환 및 조향 가속도")]
    public float airAcceleration = 16.0f;
    [Tooltip("공중 공기 저항(감속도): 점프 중 입력 중단 시 전방 도약 관성을 유지하는 정도 (낮을수록 점프 관성이 더 길게 지속됨)")]
    public float airDeceleration = 2.0f;
    [Tooltip("정지 상태에서 방향키+점프 입력 시 초기 도약 추진력(관성) 보정 비율 (0~1)")]
    [Range(0f, 1f)] public float standingJumpBoost = 0.75f;

    [Header("[점프 파라미터]")]
    public float jumpHeight = 2.4f;
    public float gravity = -22.0f;
    public float terminalVelocity = -30.0f;
    [Tooltip("발판 모서리를 벗어난 후 점프가 허용되는 유예 시간 (초)")]
    public float coyoteTime = 0.22f;
    [Tooltip("착지 직전 점프 입력 선입력 버퍼 시간 (초)")]
    public float jumpBufferTime = 0.18f;
    [Tooltip("발판 모서리(Ledge) 보정 감지 반경")]
    public float edgeCheckRadius = 0.45f;
    [Tooltip("발판 모서리(Ledge) 보정 하향 감지 거리")]
    public float edgeCheckDistance = 0.55f;

    [Header("[렛지 그랩 (벽 매달려 오르기)]")]
    [Tooltip("전방 벽을 감지하는 최대 거리")]
    public float ledgeGrabForwardDistance = 0.8f;
    [Tooltip("렛지로 인정하는 최소 높이(발 기준, m) — 이보다 낮으면 그냥 밟고 지나가면 되므로 제외")]
    public float ledgeGrabMinHeight = 0.9f;
    [Tooltip("렛지로 인정하는 최대 높이(발 기준, m) — 이보다 높으면 손이 안 닿아서 제외")]
    public float ledgeGrabMaxHeight = 2.3f;
    [Tooltip("렛지 위로 기어오르는 데 걸리는 시간(초)")]
    public float ledgeClimbDuration = 0.35f;

    [Header("[낙하 리스폰]")]
    public float fallThresholdY = -10.0f;
    public Vector3 spawnPosition = Vector3.up;

    [Header("[스킬 프리팹]")]
    public GameObject tempPlatformPrefab;

    private CharacterController _characterController;
    private HPlayerInputs _playerInputs;
    private Vector3 _velocity;
    private Vector3 _horizontalVelocity = Vector3.zero;
    private float _coyoteTimer;
    private float _jumpBufferTimer;
    private bool _isGrounded;
    public bool IsGrounded => _isGrounded;
    public Vector3 Velocity => _horizontalVelocity + Vector3.up * _velocity.y;
    public Vector3 HorizontalVelocity => _horizontalVelocity;
    private static readonly RaycastHit[] _edgeHitBuffer = new RaycastHit[8];
    private static readonly RaycastHit[] _ledgeWallHitBuffer = new RaycastHit[4];
    private bool _isLedgeClimbing = false;

    // 카드 스킬 상태 플래그
    private bool _canDoubleJump = false;
    private bool _isDashing = false;
    private float _gravityMultiplier = 1.0f;
    private Vector3 _dashDirection;
    private Vector3 _lastSafePosition;
    private Vector3 _externalVelocity = Vector3.zero;
    private float _launchedDurationTimer = 0f;

    [Header("[낙하 리스폰 안전 설정]")]
    [Tooltip("움직이는 발판(Move, Float, Rotate)에서 낙하 시 안전한 고정 체크포인트 발판으로 복귀 (무한 사망 원천 방지)")]
    public bool respawnOnSolidGroundOnly = true;

    [Tooltip("리스폰 후 낙하 무적/안전 착지 보장 시간(초)")]
    public float respawnSafetyDuration = 0.4f;

    // 안전 체크포인트 상태 관리
    private Vector3 _lastSolidCheckpointPosition;
    private PuzzleInteractableObject _lastStandingPlatform;
    private float _groundedDurationOnCurrentPlatform = 0f;
    private float _timeSinceLastRespawn = 999f;
    private int _consecutiveFallCount = 0;
    private float _respawnImmunityTimer = 0f;

    // 스테이지 중간 체크포인트(HStageMarker) — 등록되면 낙하 시 시작 지점 대신 이곳으로 복귀
    private bool _hasStageCheckpoint = false;
    private Vector3 _stageCheckpointPosition;

    /// <summary>낙하/함정으로 인한 리스폰(Respawn())이 발생할 때마다 호출됩니다. 데스 수 집계용 (HStageStatusHUD).</summary>
    public static event System.Action OnRespawned;

    private void Awake()
    {
        _characterController = GetComponent<CharacterController>();
        _playerInputs = GetComponent<HPlayerInputs>();

        // [콜라이더 정렬] 캐릭터 캡슐 메쉬(-1.0 ~ +1.0)에 맞춰 콜라이더 중심을 (0,0,0)으로 보장
        if (_characterController != null)
        {
            _characterController.center = Vector3.zero;
            _characterController.height = 2.0f;
            _characterController.radius = 0.5f;
        }

        // [전기/번개 기즈모 제거] PlayerInput 컴포넌트가 몸 가운데에 번개(⚡) 기즈모 아이콘을 띄우므로 자동 제거
        var pInput = GetComponent<PlayerInput>();
        if (pInput != null)
        {
            Destroy(pInput);
        }

        spawnPosition = transform.position;
        _lastSolidCheckpointPosition = spawnPosition;
        _lastSafePosition = spawnPosition;
    }

    [SerializeField] private bool _isFrozen = false;

    /// <summary>
    /// 자유 맵 둘러보기 모드 또는 카드 선택 중 플레이어의 조작 및 물리를 완전히 동결합니다.
    /// </summary>
    public void SetFreeze(bool freeze)
    {
        _isFrozen = freeze;
        _velocity = Vector3.zero;
        _horizontalVelocity = Vector3.zero;
        _externalVelocity = Vector3.zero;

        if (_playerInputs != null)
        {
            _playerInputs.move = Vector2.zero;
        }

        if (_characterController != null)
        {
            _characterController.enabled = !freeze;
        }
    }

    public override void PlayerUpdate()
    {
        // 1. 자유 맵 둘러보기 모드 중이거나 동결 상태일 때는 캐릭터 조작/물리/낙하 완전 차단
        if (_isFrozen || (HQuarterViewCamera.I != null && HQuarterViewCamera.I.isFreeMapViewMode))
        {
            _velocity = Vector3.zero;
            _horizontalVelocity = Vector3.zero;
            _externalVelocity = Vector3.zero;
            if (_playerInputs != null) _playerInputs.move = Vector2.zero;
            return;
        }

        // 2. 카드 드래프트 팝업 중이거나 게임 미시작/일시정지 상태일 때 조작 및 물리 동결
        if (UIPopupCardDraft.IsDraftActive || (HGameInstance.I != null && (!HGameInstance.I.isGameStarted || HGameInstance.I.isPaused)))
        {
            _velocity = Vector3.zero;
            _horizontalVelocity = Vector3.zero;
            _externalVelocity = Vector3.zero;
            if (_playerInputs != null) _playerInputs.move = Vector2.zero;
            return;
        }

        // 3. 렛지 그랩(기어오르기) 애니메이션 진행 중에는 일반 이동/중력/낙하 판정 전부 정지
        if (_isLedgeClimbing) return;

        UpdateGroundedState();
        HandleJumpInput();
        HandleMovement();
        CheckFallAndRespawn();
    }

    /// <summary>
    /// 캐릭터 컨트롤러 콜라이더의 최하단(실제 발바닥 접지면) 월드 좌표를 반환합니다.
    /// 콜라이더 Center가 (0,0,0)이어도 정확한 발바닥 위치를 동적으로 계산합니다.
    /// </summary>
    public Vector3 GetFootPosition()
    {
        if (_characterController != null)
        {
            return transform.position + _characterController.center - Vector3.up * (_characterController.height * 0.5f);
        }
        return transform.position - Vector3.up * 1.0f;
    }

    /// <summary>
    /// 캐릭터 중심이 블록 모서리를 살짝 벗어났을 때도 발밑 테두리/모서리(Ledge) 접지를 감지하여
    /// 점프 입력이 씹히지 않고 자연스럽게 발동되도록 보조 접지 판정을 수행합니다.
    /// </summary>
    private bool CheckEdgeGrounded()
    {
        if (_characterController == null) return false;

        // 실제 발바닥 접지면 기준으로 구체 캐스팅 원점 산출
        Vector3 footPos = GetFootPosition();
        float r = Mathf.Max(_characterController.radius, edgeCheckRadius);
        Vector3 sphereCastOrigin = footPos + Vector3.up * (r + 0.05f);

        int hitCount = Physics.SphereCastNonAlloc(
            sphereCastOrigin,
            r,
            Vector3.down,
            _edgeHitBuffer,
            edgeCheckDistance,
            Physics.AllLayers,
            QueryTriggerInteraction.Ignore
        );

        for (int i = 0; i < hitCount; i++)
        {
            var hit = _edgeHitBuffer[i];
            if (hit.collider == null) continue;
            if (hit.collider.gameObject == gameObject) continue;
            if (hit.collider.transform.IsChildOf(transform)) continue;

            // 법선 벡터가 위쪽을 향하고 있는 표면(발판 상단 또는 완만한 경사면)인지 검사
            if (hit.normal.y > 0.45f)
            {
                return true;
            }
        }

        return false;
    }

    private void UpdateGroundedState()
    {
        if (_respawnImmunityTimer > 0f)
        {
            _respawnImmunityTimer -= Time.deltaTime;
            _velocity.y = 0f; // 리스폰 직후 하강 가속도 억제하여 안전 착지 보장
        }

        _timeSinceLastRespawn += Time.deltaTime;

        // CharacterController의 기본 접지 + 모서리 구체 캐스팅 보조 접지 결합
        bool controllerGrounded = _characterController.isGrounded;
        bool edgeGrounded = CheckEdgeGrounded();
        _isGrounded = controllerGrounded || edgeGrounded;

        if (_isGrounded)
        {
            _coyoteTimer = coyoteTime;
            _canDoubleJump = false; // 착지 시 2단 점프 리셋
            _launchedDurationTimer = 0f; // 착지 시 발사 타이머 리셋

            if (_velocity.y < 0f && _respawnImmunityTimer <= 0f)
                _velocity.y = -2.0f; // 접지 상태 유지용 미세 하강력

            // 낭떠러지 이하 높이가 아닐 때 안전 발판 판정
            if (transform.position.y > fallThresholdY + 2f)
            {
                UpdateSafeCheckpoint();
            }
        }
        else
        {
            _coyoteTimer -= Time.deltaTime;
            _groundedDurationOnCurrentPlatform = 0f;
        }

        if (_jumpBufferTimer > 0f)
            _jumpBufferTimer -= Time.deltaTime;
    }

    private void UpdateSafeCheckpoint()
    {
        var platform = GetCurrentStandingPlatform();

        // 1. 발판이 없거나 정적 지형(시작 광장 바닥 등)에 서 있는 경우
        if (platform == null)
        {
            _groundedDurationOnCurrentPlatform += Time.deltaTime;
            if (_groundedDurationOnCurrentPlatform >= 0.15f)
            {
                _lastSolidCheckpointPosition = transform.position;
                _lastSafePosition = transform.position;
                _lastStandingPlatform = null;
                _consecutiveFallCount = 0;
            }
            return;
        }

        _lastStandingPlatform = platform;

        // 2. 움직이지 않는 고정 발판(Solid Platform)에 안정적으로 서 있는 경우
        if (!platform.IsMovingPlatform)
        {
            _groundedDurationOnCurrentPlatform += Time.deltaTime;
            // 0.15초 이상 안정적으로 딛고 서 있어야 체크포인트로 승인 (스치듯 지나가거나 모서리 걸침 방지)
            if (_groundedDurationOnCurrentPlatform >= 0.15f)
            {
                _lastSolidCheckpointPosition = platform.GetSafeStandingPosition();
                _lastSafePosition = _lastSolidCheckpointPosition;
                _consecutiveFallCount = 0;
            }
        }
        else
        {
            // 3. 움직이는 발판(Move, Float, Rotate) 위에 서 있는 경우
            _groundedDurationOnCurrentPlatform += Time.deltaTime;

            if (!respawnOnSolidGroundOnly)
            {
                // 실시간 동적 위치를 안전 위치로 갱신 (절대 고정 월드 좌표가 아님)
                _lastSafePosition = platform.GetSafeStandingPosition();
            }
            // respawnOnSolidGroundOnly가 true인 경우 _lastSolidCheckpointPosition을 유지!
            // 따라서 떨어지더라도 움직이는 블록 허공이 아닌, 안전한 이전 고정 발판으로 복귀!
        }
    }

    private void HandleJumpInput()
    {
        // New Input System 키보드 스페이스바 입력 감지
        bool jumpPressed = false;
        var kb = Keyboard.current;
        if (kb != null)
        {
            jumpPressed = kb.spaceKey.wasPressedThisFrame;
        }

        if (jumpPressed)
        {
            _jumpBufferTimer = jumpBufferTime;
        }

        // 점프 실행 판정
        if (_jumpBufferTimer > 0f)
        {
            // 전방에 기어오를 수 있는 렛지(발판 모서리)가 있으면 일반 점프 대신 렛지 그랩으로 기어오름
            if (!_isLedgeClimbing && TryDetectLedge(out Vector3 climbTarget))
            {
                _jumpBufferTimer = 0f;
                StartCoroutine(LedgeClimbRoutine(climbTarget));
                return;
            }

            if (_coyoteTimer > 0f)
            {
                // 일반 점프
                ExecuteJump(jumpHeight);
                _jumpBufferTimer = 0f;
                _coyoteTimer = 0f;
            }
            else if (_canDoubleJump)
            {
                // 카드 효과로 부여된 더블 점프
                ExecuteJump(jumpHeight * 0.95f);
                _canDoubleJump = false;
                _jumpBufferTimer = 0f;
            }
        }
    }

    /// <summary>
    /// 공중이든 지상이든, 전방에 기어오를 수 있는 렛지(발판 모서리)가 있는지 탐색합니다.
    /// 먼저 발 기준 렛지 최소 높이 지점에서 전방 벽을 감지하고, 그 벽 너머 위쪽에서 아래로 캐스팅해
    /// 실제로 올라설 수 있는 표면(렛지 윗면)을 찾습니다. 렛지 높이가 최소~최대 범위 안에 있을 때만 인정합니다.
    /// </summary>
    private bool TryDetectLedge(out Vector3 climbTargetPos)
    {
        climbTargetPos = Vector3.zero;

        Vector3 footPos = GetFootPosition();
        Vector3 forward = transform.forward;

        // 1. 렛지 최소 높이 지점에서 전방 벽 감지 (거의 수직인 벽면만 인정 — 윗면/경사면은 이미 밟을 수 있는 발판이므로 제외)
        Vector3 wallCheckOrigin = footPos + Vector3.up * ledgeGrabMinHeight;
        int hitCount = Physics.RaycastNonAlloc(wallCheckOrigin, forward, _ledgeWallHitBuffer, ledgeGrabForwardDistance, Physics.AllLayers, QueryTriggerInteraction.Ignore);

        float nearestWallDist = float.MaxValue;
        bool foundWall = false;
        for (int i = 0; i < hitCount; i++)
        {
            var hit = _ledgeWallHitBuffer[i];
            if (hit.collider == null) continue;
            if (hit.collider.gameObject == gameObject) continue;
            if (hit.collider.transform.IsChildOf(transform)) continue;
            if (Mathf.Abs(hit.normal.y) > 0.4f) continue; // 수직 벽면만 인정

            if (hit.distance < nearestWallDist)
            {
                nearestWallDist = hit.distance;
                foundWall = true;
            }
        }
        if (!foundWall) return false;

        // 2. 벽 너머 위쪽에서 아래로 캐스팅해서 실제 렛지(발판 윗면) 탐색
        Vector3 aboveLedgeOrigin = footPos + forward * (nearestWallDist + 0.35f) + Vector3.up * ledgeGrabMaxHeight;
        if (!Physics.Raycast(aboveLedgeOrigin, Vector3.down, out RaycastHit ledgeHit, ledgeGrabMaxHeight - ledgeGrabMinHeight + 0.6f, Physics.AllLayers, QueryTriggerInteraction.Ignore))
            return false;

        float ledgeHeightAboveFoot = ledgeHit.point.y - footPos.y;
        if (ledgeHeightAboveFoot < ledgeGrabMinHeight || ledgeHeightAboveFoot > ledgeGrabMaxHeight)
            return false;

        climbTargetPos = ledgeHit.point + forward * 0.25f + Vector3.up * 0.05f;
        return true;
    }

    /// <summary>
    /// 렛지 위로 부드럽게 기어오르는 동안 캐릭터 컨트롤러를 끄고 목표 지점까지 직접 위치를 보간합니다.
    /// </summary>
    private IEnumerator LedgeClimbRoutine(Vector3 targetPos)
    {
        _isLedgeClimbing = true;
        if (_characterController != null) _characterController.enabled = false;
        _velocity = Vector3.zero;
        _horizontalVelocity = Vector3.zero;
        _externalVelocity = Vector3.zero;

        Vector3 startPos = transform.position;
        float elapsed = 0f;
        while (elapsed < ledgeClimbDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / ledgeClimbDuration));
            transform.position = Vector3.Lerp(startPos, targetPos, t);
            yield return null;
        }
        transform.position = targetPos;

        if (_characterController != null) _characterController.enabled = true;
        _coyoteTimer = coyoteTime;
        _horizontalVelocity = Vector3.zero;
        _isLedgeClimbing = false;
    }

    private void ExecuteJump(float targetHeight)
    {
        // 점프 즉시 수직 속도를 목표 도약력으로 설정 (공중 코요테 점프 시 하강 관성 상쇄)
        _velocity.y = Mathf.Sqrt(targetHeight * -2f * gravity);
        _coyoteTimer = 0f;
        _isGrounded = false;

        // [점프 관성] 현재 조작 입력 확인
        Vector2 inputMove = _playerInputs != null ? _playerInputs.move : Vector2.zero;
        if (inputMove.sqrMagnitude < 0.01f)
        {
            var kb = Keyboard.current;
            if (kb != null)
            {
                float h = 0f, v = 0f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) h += 1f;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) h -= 1f;
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) v += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) v -= 1f;
                inputMove = new Vector2(h, v).normalized;
            }
        }

        Vector3 moveDir = Vector3.zero;
        if (HQuarterViewCamera.I != null)
        {
            moveDir = (HQuarterViewCamera.I.FlatForward * inputMove.y + HQuarterViewCamera.I.FlatRight * inputMove.x);
        }
        else
        {
            moveDir = new Vector3(inputMove.x, 0f, inputMove.y);
        }
        if (moveDir.sqrMagnitude > 1f) moveDir.Normalize();

        // 1. 정지/미속 상태에서 방향키+점프 시: 도약 초기 추진력(관성) 즉각 부여
        float minTakeoffSpeed = moveSpeed * standingJumpBoost;
        if (moveDir.sqrMagnitude > 0.01f && _horizontalVelocity.sqrMagnitude < minTakeoffSpeed * minTakeoffSpeed)
        {
            _horizontalVelocity = moveDir * minTakeoffSpeed;
        }

        // 2. 부스터 컨베이어 위에서 도약 시 컨베이어 추진력을 점프 관성에 합산 승계
        if (_externalVelocity.sqrMagnitude > 0.01f)
        {
            _horizontalVelocity += _externalVelocity;
            _externalVelocity = Vector3.zero;
        }
    }

    private void HandleMovement()
    {
        if (_isDashing) return; // 대시 중에는 별도 대시 이동 처리

        Vector2 inputMove = _playerInputs != null ? _playerInputs.move : Vector2.zero;

        // New Input System 키보드 직접 입력 백업
        if (inputMove.sqrMagnitude < 0.01f)
        {
            var kb = Keyboard.current;
            if (kb != null)
            {
                float h = 0f;
                float v = 0f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) h += 1f;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) h -= 1f;
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) v += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) v -= 1f;

                inputMove = new Vector2(h, v).normalized;
            }
        }

        // 쿼터뷰 카메라 기준 이동 방향 변환
        Vector3 moveDir = Vector3.zero;
        if (HQuarterViewCamera.I != null)
        {
            moveDir = (HQuarterViewCamera.I.FlatForward * inputMove.y + HQuarterViewCamera.I.FlatRight * inputMove.x);
        }
        else
        {
            moveDir = new Vector3(inputMove.x, 0f, inputMove.y);
        }

        if (moveDir.sqrMagnitude > 1f)
            moveDir.Normalize();

        bool hasInput = moveDir.sqrMagnitude > 0.001f;

        // [관성 및 속도 계산: 지상 이동 관성 & 공중 도약 체공 관성]
        if (_isGrounded)
        {
            if (hasInput)
            {
                Vector3 targetVelocity = moveDir * moveSpeed;
                // 역방향 입력 검사: 반대 방향 입력 시 브레이크 제동 감속 적용 (민첩한 턴/스키드)
                float currentSpeed = _horizontalVelocity.magnitude;
                float dot = currentSpeed > 0.1f ? Vector3.Dot(_horizontalVelocity / currentSpeed, moveDir) : 1f;
                float accel = (dot < -0.2f) ? groundBrakeDeceleration : groundAcceleration;

                _horizontalVelocity = Vector3.MoveTowards(_horizontalVelocity, targetVelocity, accel * Time.deltaTime);
            }
            else
            {
                // 입력 중단 시 지상 마찰 감속으로 살짝 미끄러지며 정지 (원했던 자연스러운 이동 관성 슬라이드)
                _horizontalVelocity = Vector3.MoveTowards(_horizontalVelocity, Vector3.zero, groundDeceleration * Time.deltaTime);
            }
        }
        else
        {
            // [공중 체공 상태: 점프 추진 관성 보존 및 공중 조향]
            if (_launchedDurationTimer > 0f)
            {
                _launchedDurationTimer -= Time.deltaTime;
                // 대각 발사대로 사출된 직후에는 플레이어 키 입력이 탄도 궤적을 깎지 않고 호를 그리며 날아가도록 보호
                _horizontalVelocity = Vector3.MoveTowards(_horizontalVelocity, Vector3.zero, airDeceleration * 0.5f * Time.deltaTime);
            }
            else if (hasInput)
            {
                // 공중 입력 방향으로 가속 (공중 제어력 airControl 반영)
                float maxAirSpeed = moveSpeed * Mathf.Max(0.5f, airControl);
                // 이미 도약 시 높은 속도를 가지고 전방으로 뛰는 중이면 공중 감속으로 깎지 않고 달리기 속도 유지
                float currentSpeed = _horizontalVelocity.magnitude;
                if (currentSpeed > maxAirSpeed && Vector3.Dot(_horizontalVelocity, moveDir) > 0f)
                {
                    maxAirSpeed = Mathf.Min(currentSpeed, moveSpeed);
                }

                Vector3 targetVelocity = moveDir * maxAirSpeed;
                _horizontalVelocity = Vector3.MoveTowards(_horizontalVelocity, targetVelocity, airAcceleration * Time.deltaTime);
            }
            else
            {
                // 공중에서 입력 키를 떼더라도 직전 점프 도약 관성을 유지하며 공기 저항(airDeceleration)으로 부드럽게 감속
                _horizontalVelocity = Vector3.MoveTowards(_horizontalVelocity, Vector3.zero, airDeceleration * Time.deltaTime);
            }
        }

        // 부드러운 캐릭터 회전 (입력 방향이 있으면 입력 방향 우선, 없을 때 관성으로 미끄러지는 중이면 관성 방향 유지)
        Vector3 faceDirection = hasInput ? moveDir : (_horizontalVelocity.sqrMagnitude > 0.1f ? _horizontalVelocity.normalized : Vector3.zero);
        if (faceDirection.sqrMagnitude > 0.001f)
        {
            Quaternion targetRotation = Quaternion.LookRotation(faceDirection, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, rotationSpeed * Time.deltaTime);
        }

        // 중력 가속도: 코요테 타임 유예 시간 중에는 초기 급격한 곤두박질을 방지(Coyote Fall Grace)하여 점프 타이밍 보장
        float appliedGravity = gravity * _gravityMultiplier;
        if (!_isGrounded && _coyoteTimer > 0f && _velocity.y < 0f)
        {
            appliedGravity *= 0.5f; // 모서리 이탈 직후 낙하 가속도 완충
        }

        _velocity.y += appliedGravity * Time.deltaTime;
        if (_velocity.y < terminalVelocity)
            _velocity.y = terminalVelocity;

        // 부스터(Conveyor): 실제로 밟고 있는 발판에만 적용 (_lastStandingPlatform 폴백 제거 — 잘못된 방향으로 밀림 방지)
        var standingPlatform = GetCurrentStandingPlatform();

        bool onConveyorNow = false;
        if (standingPlatform != null)
        {
            Vector3 conveyorBoost = standingPlatform.GetConveyorWorldVelocity();
            if (conveyorBoost.sqrMagnitude > 0.01f)
            {
                _externalVelocity = conveyorBoost; // 이탈/점프 시 여운용 캐시
                onConveyorNow = true;
            }
        }

        // 외력(대각 발사대 / 부스터 이탈 여운 등)에 의한 수평 추진력 적용 및 완충
        if (!onConveyorNow && _externalVelocity.sqrMagnitude > 0.01f)
        {
            _externalVelocity = Vector3.Lerp(_externalVelocity, Vector3.zero, Time.deltaTime * (_isGrounded ? 6.0f : 1.5f));
        }
        else if (!onConveyorNow)
        {
            _externalVelocity = Vector3.zero;
        }

        // 최종 이동 적용 (동결/비활성 컨트롤러에서 Move 호출 시 오류 방지)
        if (_characterController == null || !_characterController.enabled)
            return;

        Vector3 totalMovement = _horizontalVelocity + _externalVelocity + Vector3.up * _velocity.y;
        CollisionFlags flags = _characterController.Move(totalMovement * Time.deltaTime);

        // 머리 천장 충돌 시 상승 가속도 상쇄
        if ((flags & CollisionFlags.Above) != 0 && _velocity.y > 0f)
        {
            _velocity.y = 0f;
        }
    }

    private void CheckFallAndRespawn()
    {
        if (transform.position.y < fallThresholdY)
        {
            Respawn();
        }
    }

    public void Respawn()
    {
        if (_characterController != null)
            _characterController.enabled = false;

        _consecutiveFallCount = 0;
        _timeSinceLastRespawn = 0f;

        // [사망 리스폰] 기본값은 최초 시작 스폰 지점 복귀, 세이브 캠프가 등록되어 있으면 해당 거점으로 부활
        _externalVelocity = Vector3.zero;
        Vector3 respawnOrigin = _hasStageCheckpoint ? _stageCheckpointPosition : spawnPosition;
        Vector3 targetRespawnPos = GetGroundedSafePosition(respawnOrigin);

        transform.position = targetRespawnPos;
        _velocity = Vector3.zero;
        _horizontalVelocity = Vector3.zero;
        _gravityMultiplier = 1.0f;
        _coyoteTimer = 0f;
        _jumpBufferTimer = 0f;
        _groundedDurationOnCurrentPlatform = 0f;
        _respawnImmunityTimer = respawnSafetyDuration;
        _lastSolidCheckpointPosition = targetRespawnPos;
        _lastSafePosition = targetRespawnPos;
        _lastStandingPlatform = null;
        _isDashing = false;
        _canDoubleJump = false;
        _launchedDurationTimer = 0f;

        if (_characterController != null)
            _characterController.enabled = true;

        if (HQuarterViewCamera.I != null)
        {
            HQuarterViewCamera.I.SnapToTarget();
        }

        OnRespawned?.Invoke();
        Debug.Log($"<color=cyan>[스테이지 리스폰]</color> 플레이어가 {(_hasStageCheckpoint ? "체크포인트" : "시작 지점")}({respawnOrigin})으로 복귀했습니다.");
    }

    /// <summary>
    /// 스테이지 재도전 시 플레이어를 최초 스폰 위치로 완전히 초기화합니다.
    /// </summary>
    public void ResetToInitialSpawn()
    {
        _hasStageCheckpoint = false;

        if (_characterController != null)
            _characterController.enabled = false;

        _externalVelocity = Vector3.zero;
        _horizontalVelocity = Vector3.zero;

        Vector3 targetSpawn = GetGroundedSafePosition(spawnPosition);
        transform.position = targetSpawn;
        _velocity = Vector3.zero;
        _horizontalVelocity = Vector3.zero;
        _gravityMultiplier = 1.0f;
        _coyoteTimer = 0f;
        _jumpBufferTimer = 0f;
        _groundedDurationOnCurrentPlatform = 0f;
        _respawnImmunityTimer = respawnSafetyDuration;
        _lastSolidCheckpointPosition = spawnPosition;
        _lastSafePosition = spawnPosition;
        _lastStandingPlatform = null;
        _consecutiveFallCount = 0;
        _isDashing = false;
        _canDoubleJump = false;
        _launchedDurationTimer = 0f;

        if (_characterController != null)
            _characterController.enabled = true;

        if (HQuarterViewCamera.I != null)
        {
            HQuarterViewCamera.I.SnapToTarget();
        }

        Debug.Log($"<color=green>[플레이어 초기화]</color> 시작 지점({spawnPosition})으로 복귀 완료");
    }

    // [카드 스킬 효과 발동 메서드] ========================================

    /// <summary>
    /// 카드 사용 시 호출되는 효과 디스패처
    /// </summary>
    public void UseCardSkill(CardData card)
    {
        if (card == null) return;

        switch (card.effectType)
        {
            case E_CardEffect.DoubleJump:
                _canDoubleJump = true;
                if (!_isGrounded)
                {
                    ExecuteJump(jumpHeight * 1.1f);
                    _canDoubleJump = false;
                }
                break;

            case E_CardEffect.Dash:
                Vector3 dashDir = transform.forward;
                if (dashDir.sqrMagnitude < 0.1f) dashDir = Vector3.forward;
                StartCoroutine(DashRoutine(dashDir, distance: 7.0f, duration: 0.22f));
                break;

            case E_CardEffect.SuperJump:
                ExecuteJump(jumpHeight * 2.1f);
                _coyoteTimer = 0f;
                _jumpBufferTimer = 0f;
                break;

            case E_CardEffect.CreatePlatform:
                SpawnTempPlatform();
                break;

            case E_CardEffect.LowGravity:
                StartCoroutine(LowGravityRoutine(duration: 3.5f, gravityScale: 0.25f));
                break;
        }
    }

    private IEnumerator DashRoutine(Vector3 direction, float distance, float duration)
    {
        _isDashing = true;
        _velocity.y = 0f; // 대시 중 수직 이동 고정
        _horizontalVelocity = Vector3.zero;

        float speed = distance / duration;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            _characterController.Move(direction * speed * Time.deltaTime);
            elapsed += Time.deltaTime;
            yield return null;
        }

        // 대시 종료 후 자연스러운 잔여 관성 슬라이드 부여
        _horizontalVelocity = direction * (speed * 0.35f);
        _isDashing = false;
    }

    private IEnumerator LowGravityRoutine(float duration, float gravityScale)
    {
        _gravityMultiplier = gravityScale;
        if (_velocity.y < 0f) _velocity.y *= 0.3f; // 즉시 낙하 속도 감속

        yield return new WaitForSeconds(duration);

        _gravityMultiplier = 1.0f;
    }

    private void SpawnTempPlatform()
    {
        Vector3 spawnPos = transform.position - Vector3.up * 0.4f + transform.forward * 0.5f;

        if (tempPlatformPrefab != null)
        {
            Instantiate(tempPlatformPrefab, spawnPos, Quaternion.identity);
        }
        else
        {
            // 프리팹 미할당 시 런타임 큐브 발판 생성
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = "TempPlatform_Runtime";
            cube.transform.position = spawnPos;
            cube.transform.localScale = new Vector3(2.5f, 0.4f, 2.5f);
            cube.AddComponent<HTempPlatform>();

            // 반투명 머티리얼 적용
            var rend = cube.GetComponent<Renderer>();
            if (rend != null)
                rend.material.color = new Color(0.2f, 0.85f, 1.0f, 0.85f);
        }

        // 살짝 딛고 일어설 수 있도록 미세 상승
        _velocity.y = 3.0f;
    }

    /// <summary>
    /// 점프 발판 또는 바운스 블록에 의해 수직 상공으로 높이 튕겨나갈 때 호출
    /// </summary>
    public void LaunchUpward(float force)
    {
        _velocity.y = force;
        _coyoteTimer = 0f;
        _jumpBufferTimer = 0f;
    }

    /// <summary>
    /// 무빙 플랫폼이나 엘리베이터 발판 탑승 시 발판의 이동량을 플레이어에게 즉시 전달
    /// </summary>
    public void ApplyExternalMotion(Vector3 deltaMove)
    {
        if (_characterController != null && _characterController.enabled)
        {
            _characterController.Move(deltaMove);
        }
    }

    /// <summary>
    /// 포탈 발판 등에 의해 다른 지점으로 즉시 공간이동할 때 호출
    /// </summary>
    public void TeleportTo(Vector3 destination)
    {
        if (_characterController != null)
        {
            _characterController.enabled = false;
            transform.position = destination;
            _velocity = Vector3.zero;
            _horizontalVelocity = Vector3.zero;
            _externalVelocity = Vector3.zero;
            _respawnImmunityTimer = 0.35f; // 순간이동 직후 착지 보장 타이머
            _coyoteTimer = coyoteTime;     // 워프 직후 착지 점프 입력 보장
            _characterController.enabled = true;
        }
        else
        {
            transform.position = destination;
        }

        if (HQuarterViewCamera.I != null)
        {
            HQuarterViewCamera.I.SnapToTarget();
        }
    }

    /// <summary>
    /// 대각 발사대(Catapult) 등에 의해 수평 방향과 힘으로 포물선 발사될 때 호출
    /// </summary>
    public void LaunchInDirection(Vector3 horizontalDirection, float horizontalSpeed, float upwardForce)
    {
        horizontalDirection.y = 0f;
        if (horizontalDirection.sqrMagnitude > 0.01f)
            horizontalDirection.Normalize();

        _horizontalVelocity = horizontalDirection * horizontalSpeed;
        _externalVelocity = Vector3.zero;
        _velocity.y = upwardForce;
        _coyoteTimer = 0f;
        _jumpBufferTimer = 0f;
        _isGrounded = false;
        _launchedDurationTimer = 0.55f; // 대각 발사대 도약 중 포물선 궤도 보존
    }

    /// <summary>
    /// 지정된 목표 좌표 아래의 유효한 지면(플레이어 자신 제외)을 감지하여 발바닥이 바닥 위에 안전하게 오도록 Y 좌표 보정
    /// </summary>
    private Vector3 GetGroundedSafePosition(Vector3 targetPos)
    {
        float halfHeight = _characterController != null ? _characterController.height * 0.5f : 1.0f;
        RaycastHit[] hits = Physics.RaycastAll(targetPos + Vector3.up * 3.5f, Vector3.down, 8.0f, Physics.AllLayers, QueryTriggerInteraction.Ignore);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        foreach (var hit in hits)
        {
            if (hit.collider == null || hit.collider.gameObject == gameObject || hit.collider.transform.IsChildOf(transform))
                continue;

            float safeY = hit.point.y + halfHeight + 0.15f;
            targetPos.y = safeY;
            return targetPos;
        }

        targetPos.y += halfHeight + 0.15f;
        return targetPos;
    }

    /// <summary>
    /// 스테이지 중간 체크포인트(HStageMarker) 등록. 이후 낙하/함정 리스폰은 이 위치에서 이루어집니다.
    /// (카드 효과였던 세이브 캠프와 별개로, 맵에 고정 배치된 표식 전용)
    /// </summary>
    public void SetStageCheckpoint(Vector3 standingPosition)
    {
        _hasStageCheckpoint = true;
        _stageCheckpointPosition = standingPosition;
    }

    /// <summary>
    /// 세이브 캠프 기능 제거됨 (낙하 시 항상 스테이지 시작 지점으로 복귀)
    /// </summary>
    [System.Obsolete("세이브 캠프 기능 제거됨. 낙하 시 항상 스테이지 시작 지점으로 복귀합니다.")]
    public void SetTempCheckpoint(Vector3 checkpointPos)
    {
    }

    /// <summary>
    /// 상승 기류(Updraft) 등에서 하강 속도를 부드럽게 감속할 때 호출
    /// </summary>
    public void DampenFallVelocity(float factor)
    {
        if (_velocity.y < 0f)
        {
            _velocity.y *= factor;
        }
    }

    /// <summary>
    /// CharacterController가 퍼즐 발판 및 벽면과 충돌할 때 발판 능력을 실행하고 벽면 관성을 보정
    /// </summary>
    private void OnControllerColliderHit(ControllerColliderHit hit)
    {
        // 벽면 충돌 시 벽 방향으로 밀리는 수평 관성 성분 소거 (벽 비비기 및 슬라이딩 처리)
        if (hit.normal.y < 0.5f && _horizontalVelocity.sqrMagnitude > 0.001f)
        {
            float dot = Vector3.Dot(_horizontalVelocity, hit.normal);
            if (dot < 0f)
            {
                _horizontalVelocity -= hit.normal * dot;
                _horizontalVelocity.y = 0f;
            }
        }

        var puzzle = hit.collider.GetComponent<PuzzleInteractableObject>();
        if (puzzle == null) puzzle = hit.collider.GetComponentInParent<PuzzleInteractableObject>();
        if (puzzle != null)
        {
            puzzle.OnPlayerControllerHit(this, hit.normal);
        }
    }

    /// <summary>
    /// 현재 플레이어가 딛고 서 있는 퍼즐 발판을 반환
    /// </summary>
    public PuzzleInteractableObject GetCurrentStandingPlatform()
    {
        Vector3 footPos = GetFootPosition();
        // 부스터 위에서 빠르게 밀릴 때도 발판을 놓치지 않도록 여유 있게 하향 감지
        if (Physics.Raycast(footPos + Vector3.up * 0.5f, Vector3.down, out RaycastHit hit, 2.2f, Physics.AllLayers, QueryTriggerInteraction.Ignore))
        {
            var p = hit.collider.GetComponent<PuzzleInteractableObject>();
            if (p == null) p = hit.collider.GetComponentInParent<PuzzleInteractableObject>();
            return p;
        }
        return null;
    }
}

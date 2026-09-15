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
    [Header("[이동 파라미터]")]
    public float moveSpeed = 8.0f;
    public float rotationSpeed = 14.0f;
    [Range(0f, 1f)] public float airControl = 0.75f;

    [Header("[점프 파라미터]")]
    public float jumpHeight = 2.4f;
    public float gravity = -22.0f;
    public float terminalVelocity = -30.0f;
    public float coyoteTime = 0.15f;
    public float jumpBufferTime = 0.12f;

    [Header("[낙하 리스폰]")]
    public float fallThresholdY = -10.0f;
    public Vector3 spawnPosition = Vector3.up;

    [Header("[스킬 프리팹]")]
    public GameObject tempPlatformPrefab;

    private CharacterController _characterController;
    private HPlayerInputs _playerInputs;
    private Vector3 _velocity;
    private float _coyoteTimer;
    private float _jumpBufferTimer;
    private bool _isGrounded;

    // 카드 스킬 상태 플래그
    private bool _canDoubleJump = false;
    private bool _isDashing = false;
    private float _gravityMultiplier = 1.0f;
    private Vector3 _dashDirection;
    private Vector3 _lastSafePosition;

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

    private void Awake()
    {
        _characterController = GetComponent<CharacterController>();
        _playerInputs = GetComponent<HPlayerInputs>();
        spawnPosition = transform.position;
        _lastSolidCheckpointPosition = spawnPosition;
        _lastSafePosition = spawnPosition;
    }

    public override void PlayerUpdate()
    {
        if (HGameInstance.I != null && (!HGameInstance.I.isGameStarted || HGameInstance.I.isPaused))
            return;

        UpdateGroundedState();
        HandleJumpInput();
        HandleMovement();
        CheckFallAndRespawn();
    }

    private void UpdateGroundedState()
    {
        if (_respawnImmunityTimer > 0f)
        {
            _respawnImmunityTimer -= Time.deltaTime;
            _velocity.y = 0f; // 리스폰 직후 하강 가속도 억제하여 안전 착지 보장
        }

        _timeSinceLastRespawn += Time.deltaTime;
        _isGrounded = _characterController.isGrounded;

        if (_isGrounded)
        {
            _coyoteTimer = coyoteTime;
            _canDoubleJump = false; // 착지 시 2단 점프 리셋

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

    private void ExecuteJump(float targetHeight)
    {
        _velocity.y = Mathf.Sqrt(targetHeight * -2f * gravity);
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

        // 지상/공중 속도 제어
        float currentSpeed = moveSpeed * (_isGrounded ? 1.0f : airControl);
        Vector3 horizontalMove = moveDir * currentSpeed;

        // 부드러운 회전
        if (moveDir.sqrMagnitude > 0.001f)
        {
            Quaternion targetRotation = Quaternion.LookRotation(moveDir, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, rotationSpeed * Time.deltaTime);
        }

        // 중력 가속도
        _velocity.y += gravity * _gravityMultiplier * Time.deltaTime;
        if (_velocity.y < terminalVelocity)
            _velocity.y = terminalVelocity;

        // 최종 이동 적용
        Vector3 totalMovement = horizontalMove + Vector3.up * _velocity.y;
        _characterController.Move(totalMovement * Time.deltaTime);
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
        _characterController.enabled = false;

        // 최근 리스폰 후 3.0초 이내에 또 떨어졌다면 연속 낙하로 판정
        if (_timeSinceLastRespawn < 3.0f)
        {
            _consecutiveFallCount++;
        }
        else
        {
            _consecutiveFallCount = 1;
        }
        _timeSinceLastRespawn = 0f;

        Vector3 targetRespawnPos;

        // [무한 사망 루프 원천 차단]
        // 1. 연속으로 낙하했거나 (consecutiveFallCount >= 2),
        // 2. respawnOnSolidGroundOnly 옵션이 켜져 있거나,
        // 3. 마지막 탑승 발판이 움직이는 발판인 경우:
        // -> 절대 움직이는 발판이 과거에 있던 허공에 스폰하지 않고, 안전한 고정 체크포인트(Solid Checkpoint)로 리스폰!
        if (respawnOnSolidGroundOnly || _consecutiveFallCount >= 2 || (_lastStandingPlatform != null && _lastStandingPlatform.IsMovingPlatform))
        {
            targetRespawnPos = (_lastSolidCheckpointPosition.sqrMagnitude > 0.1f)
                ? _lastSolidCheckpointPosition
                : spawnPosition;
        }
        else if (_lastStandingPlatform != null)
        {
            // 움직이지 않는 발판의 현재 실시간 상단 중심 위치
            targetRespawnPos = _lastStandingPlatform.GetSafeStandingPosition();
        }
        else
        {
            targetRespawnPos = (_lastSolidCheckpointPosition.sqrMagnitude > 0.1f)
                ? _lastSolidCheckpointPosition
                : spawnPosition;
        }

        // 안전 높이 살짝 보정 (+0.2m 띄워 바닥 끼임 방지)
        targetRespawnPos += Vector3.up * 0.2f;

        transform.position = targetRespawnPos;
        _velocity = Vector3.zero;
        _coyoteTimer = 0f;
        _jumpBufferTimer = 0f;
        _groundedDurationOnCurrentPlatform = 0f;
        _respawnImmunityTimer = respawnSafetyDuration;

        _characterController.enabled = true;

        Debug.Log($"<color=cyan>[안전 리스폰]</color> 플레이어가 안전 지점으로 복귀했습니다. 위치: {targetRespawnPos} (연속낙하: {_consecutiveFallCount})");
    }

    /// <summary>
    /// 스테이지 재도전 시 플레이어를 최초 스폰 위치로 완전히 초기화합니다.
    /// </summary>
    public void ResetToInitialSpawn()
    {
        if (_characterController != null)
            _characterController.enabled = false;

        transform.position = spawnPosition + Vector3.up * 0.2f;
        _velocity = Vector3.zero;
        _coyoteTimer = 0f;
        _jumpBufferTimer = 0f;
        _groundedDurationOnCurrentPlatform = 0f;
        _respawnImmunityTimer = respawnSafetyDuration;
        _lastSolidCheckpointPosition = spawnPosition;
        _lastStandingPlatform = null;
        _consecutiveFallCount = 0;
        _isDashing = false;
        _canDoubleJump = false;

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

        float speed = distance / duration;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            _characterController.Move(direction * speed * Time.deltaTime);
            elapsed += Time.deltaTime;
            yield return null;
        }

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
            _characterController.enabled = true;
        }
        else
        {
            transform.position = destination;
        }
    }

    /// <summary>
    /// CharacterController가 퍼즐 발판과 충돌할 때 발판 능력을 즉시 실행하도록 연동
    /// </summary>
    private void OnControllerColliderHit(ControllerColliderHit hit)
    {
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
        if (Physics.Raycast(transform.position + Vector3.up * 0.5f, Vector3.down, out RaycastHit hit, 2.0f))
        {
            var p = hit.collider.GetComponent<PuzzleInteractableObject>();
            if (p == null) p = hit.collider.GetComponentInParent<PuzzleInteractableObject>();
            return p;
        }
        return null;
    }
}

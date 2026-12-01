using System.Collections;

using UnityEngine;

using UnityEngine.InputSystem;

using TMPro;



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

    public float groundAcceleration = 40.0f;

    [Tooltip("지상 감속도(마찰력): 이동 키를 뗐을 때 관성으로 살짝 미끄러지며 멈추는 빠르기 (낮을수록 더 길게 밀림)")]

    public float groundDeceleration = 52.0f;

    [Tooltip("지상 역방향 제동 감속도: 이동 중 반대 방향 입력 시 브레이크를 잡는 감속력")]

    public float groundBrakeDeceleration = 60.0f;



    [Tooltip("공중 방향 제어 계수 (0~1)")]

    [Range(0f, 1f)] public float airControl = 0.90f;

    [Tooltip("공중 가속도: 점프 체공 중 방향 전환 및 조향 가속도")]

    public float airAcceleration = 30.0f;

    [Tooltip("공중 공기 저항(감속도): 점프 중 입력 중단 시 전방 도약 관성을 유지하는 정도 (낮을수록 점프 관성이 더 길게 지속됨)")]

    public float airDeceleration = 11.0f;

    [Tooltip("정지 상태에서 방향키+점프 입력 시 초기 도약 추진력(관성) 보정 비율 (0~1)")]

    [Range(0f, 1f)] public float standingJumpBoost = 0.35f;



    [Header("[오디오 설정 (선택 사항: 미등록 시 어색한 소리 자동 배제)]")]
    [Tooltip("점프 효과음 (Resources/Sounds 의 Player_Jump 클립 자동 매핑, 미등록 시 무음)")]
    public AudioClip jumpAudioClip;
    [Tooltip("2단 점프 효과음 (Resources/Sounds 의 Player_DoubleJump 클립 자동 매핑, 미등록 시 무음)")]
    public AudioClip doubleJumpAudioClip;
    [Tooltip("착지 완충 효과음 (Resources/Sounds 의 Player_Land 클립 자동 매핑, 미등록 시 무음)")]
    public AudioClip landAudioClip;

    [Header("[점프 파라미터 (쫀득한 조작감)]")]

    public float jumpHeight = 2.55f;

    public float gravity = -22.0f;

    public float terminalVelocity = -30.0f;

    [Tooltip("점프 키를 일찍 뗐을 때 상승 감속 계수 (0~1, 낮을수록 짧게 눌렀을 때 숏점프가 됨)")]

    public float jumpCutMultiplier = 1.0f;

    [Tooltip("점프 최고점(Apex) 근처에서의 중력 완화 배율 (0~1, 정점에서 기분 좋은 체공감 부여)")]

    public float apexGravityMultiplier = 0.58f;

    [Tooltip("하강(낙하) 중력 배율 (내려올 때 더 빠르고 안정적으로 착지)")]

    public float fallGravityMultiplier = 1.35f;

    [Tooltip("발판 모서리를 벗어난 후 점프가 허용되는 유예 시간 (초)")]

    public float coyoteTime = 0.22f;

    [Tooltip("착지 직전 점프 입력 선입력 버퍼 시간 (초)")]

    public float jumpBufferTime = 0.28f;

    [Tooltip("발판 모서리(Ledge) 보정 감지 반경")]

    public float edgeCheckRadius = 0.62f;

    [Tooltip("발판 모서리(Ledge) 보정 하향 감지 거리")]

    public float edgeCheckDistance = 0.65f;



    [Header("[렛지 그랩 & 버튼 프롬프트 (벽 매달려 오르기)]")]

    [Tooltip("전방 벽을 감지하는 최대 거리")]

    public float ledgeGrabForwardDistance = 1.20f;

    [Tooltip("렛지로 인정하는 최소 높이(발 기준, m)")]

    public float ledgeGrabMinHeight = 0.30f;

    [Tooltip("렛지로 인정하는 최대 높이(발 기준, m)")]

    public float ledgeGrabMaxHeight = 1.85f;

    [Tooltip("렛지 위로 기어오르는 데 걸리는 시간(초)")]

    public float ledgeClimbDuration = 0.32f;

    [Tooltip("공중에서 벽을 향해 전진 중일 때 턱을 잡고 자연스럽게 올라가는 편의 기능")]

    public bool autoClimbOnMoveForward = true;



    [Header("[낙하 리스폰]")]

    public float fallThresholdY = -10.0f;

    public Vector3 spawnPosition = Vector3.up;



    [Header("[스킬 프리팹]")]

    public GameObject tempPlatformPrefab;



    [Header("[이동/점프 바닥 먼지 이펙트]")]

    [Tooltip("지상 이동 및 발걸음 시 발바닥에서 피어오르는 먼지 파티클")]

    public ParticleSystem moveDustParticle;

    [Tooltip("점프 도약 및 착지 시 바닥에 방사형으로 퍼지는 먼지 파티클")]

    public ParticleSystem jumpLandDustParticle;



    private float _moveDustTimer = 0f;

    private float _airborneTimer = 0f;
    private float _lastLandSoundTime = -999f;
    private float _lastPlatformStepSoundTime = -999f;

    private int _lastStepSign = 0;

    private static Material _sharedRuntimeDustMat;



    private CharacterController _characterController;

    private HPlayerInputs _playerInputs;

    private Vector3 _velocity;

    private Vector3 _horizontalVelocity = Vector3.zero;

    private float _coyoteTimer;

    private float _jumpBufferTimer;

    private bool _isGrounded;

    private bool _carriedByPlatform;

    private bool _blockedByRealCeiling;

    public bool IsGrounded => _isGrounded;

    public bool IsJumping => _isJumping;

    public Collider LastGroundCollider => _lastGroundCollider;

    public Vector3 Velocity => _horizontalVelocity + Vector3.up * _velocity.y;

    public Vector3 HorizontalVelocity => _horizontalVelocity;

    private float _prevFootY;
    private Collider _lastGroundCollider;
    private float _stompInvulnUntilTime;
    private float _lastStompTime = -10f;

    public float PreviousFootY => _prevFootY;
    public float ControllerRadius => _characterController != null ? _characterController.radius : 0.5f;
    public bool IsStompInvulnerable => Time.time < _stompInvulnUntilTime;
    public bool IsInStompChainWindow => (Time.time - _lastStompTime) <= 0.08f;

    private static readonly RaycastHit[] _edgeHitBuffer = new RaycastHit[8];

    private static readonly RaycastHit[] _ledgeWallHitBuffer = new RaycastHit[8];

    private static readonly Collider[] _overlapColliderBuffer = new Collider[8];
    private static readonly float[] LedgeSampleHeights = { 0.55f, 0.95f, 1.35f, 1.75f, 2.05f };

    private bool _isLedgeClimbing = false;



    // 사다리(HLadder) 오르기 상태 — 중력/일반 이동 정지, 이동 입력 앞/뒤로 상승/하강

    private HLadder _activeLadder;

    private float _ladderFootY;

    private float _ladderInputGraceTimer;

    private bool _ladderEnteredFromTop;

    private float _ladderLateral;

    private Vector3 _ladderEnterPosition;

    private Quaternion _ladderEnterRotation;

    private float _ladderAttachTimer;

    private const float LadderAttachDuration = 0.28f;

    private float _ladderClimbPhase = 0f;

    private float _ladderMoveBlend = 0f;

    private float _lastLadderSoundTime = -999f;
    private const float LadderStepSoundInterval = 0.32f;

    public bool IsLadderClimbing => _activeLadder != null;

    public bool CanMountLadder => _activeLadder == null && !_isFrozen && !_isLedgeClimbing && !_isDying && !_isLaunched && _ladderDismountCoroutine == null;

    private Coroutine _ledgeClimbCoroutine = null;
    private Coroutine _ladderDismountCoroutine = null;

    private Vector3 _originalLocalScale = Vector3.one;



    // 렛지 감지 상태 및 3D 월드 버튼 프롬프트 UI

    private GameObject _ledgePromptObj;

    private TMP_Text _ledgePromptText;

    private bool _hasLedgeTarget = false;
    private Camera _cachedMainCam;

    public bool HasLedgeTarget => _hasLedgeTarget;

    private Vector3 _currentClimbTargetPos;

    private Vector3 _currentLedgeEdgePos;

    private Vector3 _currentLedgeWallNormal = Vector3.forward;

    private Transform _currentLedgePlatform = null;

    private float _ledgeForwardHoldTimer = 0f;

    // 튜토리얼 착지 보조(ExecuteTutorialJumpToPlatform 전용) & 부스터 마지막 발판 캐시
    private PuzzleInteractableObject _smartLandingTargetPlatform = null;
    private Vector3 _smartLandingTargetPos = Vector3.zero;
    private bool _hasSmartLandingTarget = false;
    private PuzzleInteractableObject _lastConveyorPlatform;
    private float _defaultStepOffset = 0.3f;

    /// <summary>
    /// 충돌한 콜라이더가 밖으로 나가지 못하게 막아둔 외곽 성벽(Wall_*) 또는 경계벽인지 판별합니다.
    /// 퍼즐 발판이나 사다리/기둥이 아닌 외벽 돌출부에는 절대 올라서거나 매달릴 수 없습니다.
    /// </summary>
    public static bool IsOuterWallCollider(Collider col)
    {
        if (col == null) return false;
        string n = col.name;
        if (n.StartsWith("Wall_") || n.Contains("Wall_North") || n.Contains("Wall_South") || n.Contains("Wall_East") || n.Contains("Wall_West"))
            return true;
        Transform curr = col.transform;
        while (curr != null)
        {
            string cn = curr.name;
            if (cn.StartsWith("Wall_") || cn.Contains("Wall_North") || cn.Contains("Wall_South") || cn.Contains("Wall_East") || cn.Contains("Wall_West") ||
                cn.Contains("DungeonMap") || cn.Contains("ForestMap") || cn.Contains("Forest_Environment") || cn.Contains("ForestBoundaries") || cn.Contains("ForestCanyonCliffs"))
                return true;
            curr = curr.parent;
        }
        // 퍼즐 발판, 기둥, 사다리가 아닌 일반 벽/울타리/경계 모델
        if (col.GetComponentInParent<PuzzleInteractableObject>() == null &&
            col.GetComponentInParent<HPillar>() == null &&
            col.GetComponentInParent<HLadder>() == null &&
            (n.Contains("Wall") || n.Contains("Fence") || n.Contains("Border") || n.Contains("Outer") || n.Contains("Cliff") || n.Contains("MeadowBank") || n.Contains("ValleyBasin")))
        {
            return true;
        }
        return false;
    }

    public void SetSmartLandingTarget(PuzzleInteractableObject targetPlatform, Vector3 targetPos)
    {
        _smartLandingTargetPlatform = targetPlatform;
        _smartLandingTargetPos = targetPos;
        _hasSmartLandingTarget = (targetPlatform != null || targetPos.sqrMagnitude > 0.01f);
    }

    public void ClearSmartLandingTarget()
    {
        _smartLandingTargetPlatform = null;
        _smartLandingTargetPos = Vector3.zero;
        _hasSmartLandingTarget = false;
    }

    /// <summary>
    /// 스킬(점프, 슈퍼바운스, 투석기, 부스터 등) 활용 시 목표 발판 너머로 과도하게 날아가 추락하는 오버슈트(Overshoot)를 방지하는 스마트 안착 시스템.
    /// 목표 발판의 안전 진입점에 근접했거나 정점을 지나 하강 중일 때, 수평 속도를 목표 지점에 맞춰 부드럽게 감속 및 안정화합니다.
    /// </summary>
    private void UpdateSmartLandingCatch()
    {
        if (!_hasSmartLandingTarget) return;

        if (_isGrounded)
        {
            if (_characterController != null) _characterController.stepOffset = _defaultStepOffset;
            ClearSmartLandingTarget();
            return;
        }

        Vector3 currentPos = transform.position;
        Vector3 footPos = GetFootPosition();
        Vector3 targetPos = _smartLandingTargetPos;
        if (_smartLandingTargetPlatform != null)
        {
            targetPos = _smartLandingTargetPlatform.GetSafeStandingPosition();
            _smartLandingTargetPos = targetPos;
        }

        Vector3 toTargetH = new Vector3(targetPos.x - footPos.x, 0f, targetPos.z - footPos.z);
        float distH = toTargetH.magnitude;
        float heightAboveTarget = footPos.y - targetPos.y;

        // 상승 중이 아닐 때(하강 중) 목표 발판 아래로 떨어진 경우에만 어시스트 해제 (오르막 발사 초반에 해제되는 버그 방지)
        if (_velocity.y < -1.0f && heightAboveTarget < -0.65f)
        {
            ClearSmartLandingTarget();
            return;
        }

        // 발사 직후부터(또는 정점·하강 구간) 목표 블럭 정중앙으로 포물선 궤적을 프레임 레이트 무관하게 수렴
        if (_velocity.y <= 4.5f || distH > 1.2f)
        {
            float g = Mathf.Max(1.0f, Mathf.Abs(gravity));
            if (distH <= 0.40f && heightAboveTarget >= -0.25f)
            {
                // 목표 블럭 정중앙 도달: 오버슈트 없이 바로 중심에 수직 안착하도록 수평 속도를 즉시 중앙 정렬
                _horizontalVelocity = Vector3.ClampMagnitude(toTargetH * 3.0f, 1.5f);

                if (_velocity.y < -10.5f)
                {
                    _velocity.y = Mathf.MoveTowards(_velocity.y, -9.0f, 30.0f * Time.deltaTime);
                }
            }
            else if (heightAboveTarget >= -0.35f || _velocity.y > 0f)
            {
                float h = heightAboveTarget;
                float disc = _velocity.y * _velocity.y + 2f * g * h;
                float tRem = disc >= 0f
                    ? (_velocity.y + Mathf.Sqrt(disc)) / g
                    : Mathf.Max(0.25f, _velocity.y / g + 0.35f);
                tRem = Mathf.Clamp(tRem, 0.10f, 1.85f);

                // 남은 시간 기준으로 목표 중앙까지 필요한 속도 산출 + 중앙 근접 시 프레임 독립 제동 상한 적용
                Vector3 desiredVelH = Vector3.ClampMagnitude(toTargetH / tRem, 18.5f);
                float steerRate = _velocity.y <= 0f ? 38.0f : 22.0f;
                _horizontalVelocity = Vector3.MoveTowards(_horizontalVelocity, desiredVelH, steerRate * Time.deltaTime);

                if (distH <= 2.4f && _velocity.y <= 2.5f)
                {
                    float maxStopSpeed = Mathf.Sqrt(2f * 26.0f * Mathf.Max(0.02f, distH));
                    if (_horizontalVelocity.magnitude > maxStopSpeed)
                    {
                        Vector3 dirToCenter = toTargetH / Mathf.Max(distH, 0.001f);
                        _horizontalVelocity = dirToCenter * maxStopSpeed;
                    }
                }
            }
        }
    }



    // 모바일 UI 점프/상호작용 버튼 입력 플래그

    private bool _mobileJumpPressedThisFrame = false;

    private bool _mobileJumpReleasedThisFrame = false;

    private bool _mobileJumpHeld = false;



    public void OnMobileJumpDown()

    {

        _mobileJumpPressedThisFrame = true;

        _mobileJumpHeld = true;

    }



    public void OnMobileJumpUp()

    {

        _mobileJumpReleasedThisFrame = true;

        _mobileJumpHeld = false;

    }



    // 카드 스킬 상태 플래그

    private bool _canDoubleJump = false;

    private float _updraftGlideTimer = 0f;
    private float _updraftJumpSuppressedTimer = 0f;
    private bool _hasUsedUpdraftJump = false;

    private bool _isVineZipping = false;
    private Coroutine _vineZipCoroutine = null;

    private bool _isHangingOnVine = false;
    private Transform _vineGripNode = null;
    private HForestVineGrip _activeVineGrip = null;
    private float _vineHangElapsed = 0f;
    private float _vineRegrabCooldown = 0f;
    private float _vineSwingAngleRad = 0f;
    private float _vineSwingAngVel = 0f;
    private float _vinePumpInput = 0f;

    private float _amberShieldTimer = 0f;
    private float _amberHitInvulnTimer = 0f;
    private GameObject _amberShieldVisual = null;
    private float _purifyWindTimer = 0f;
    private GameObject _purifyWindVisual = null;

    // Phase 3: PurifyWind 에어 대시 / AmberShield 돌진·패링 도약
    private int _airDashCharges = 0;
    private float _airDashChargeTimer = 0f;
    private PuzzleInteractableObject _airDashSource = null;
    private int _amberChargesLeft = 0;
    private float _amberChargeReadyTimer = 0f;
    private float _amberChargeTimer = 0f;
    private Vector3 _amberChargeDir = Vector3.forward;
    // 대시·돌진이 끝나면 공중 속도를 moveSpeed로 되돌림 (그대로 두면 공중 조향이 빠른 속도를 착지까지 보존함)
    private float _airBurstTimer = 0f;
    private float _updraftWindGlideTimer = 0f;

    public bool IsUpdraftJumpSuppressed => _updraftJumpSuppressedTimer > 0f;
    public bool IsUpdraftGliding => _updraftGlideTimer > 0f;
    public bool IsVineZipping => _isVineZipping;
    public bool IsHangingOnVine => _isHangingOnVine;
    public bool IsHoldingVineGrip(Transform grip) => _isHangingOnVine && _vineGripNode == grip;
    public bool CanGrabVine => !_isHangingOnVine && !_isVineZipping && !_isFrozen && !_isDying && !_isLedgeClimbing && _activeLadder == null && _vineRegrabCooldown <= 0f;
    public bool HasAmberShield => _amberShieldTimer > 0f;
    public bool HasPurifyWind => _purifyWindTimer > 0f;

    private bool _isDashing = false;

    private float _gravityMultiplier = 1.0f;

    private Vector3 _dashDirection;

    private Vector3 _lastSafePosition;

    private Vector3 _externalVelocity = Vector3.zero;

    private float _launchedDurationTimer = 0f;



    // 점프 및 외력 발사(점프대) 상태 플래그

    private bool _isJumping = false;

    private bool _isLaunched = false;

    private bool _canJumpCut = false;

    private bool _isBounceJump = false;

    private bool _isCatapultLaunch = false;

    private bool _canSlimeDive = false;

    private bool _isSlimeDiving = false;

    public float LastJumpPressAge => Time.time - _lastJumpPressTime;
    public float CurrentVerticalVelocity => _velocity.y;

    private float _conveyorBoostTimer = 0f;

    private Vector3 _lastConveyorBoostDir = Vector3.forward;

    private float _lastConveyorBoostSpeed = 0f;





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



    // 지면 그립 배율 (빙판 등이 SetSurfaceGrip으로 잠깐씩 갱신 — 갱신이 끊기면 자동으로 1로 복귀)

    private float _surfaceGrip = 1f;

    private float _surfaceGripTimer = 0f;



    // 스테이지 중간 체크포인트(HStageMarker) — 등록되면 낙하 시 시작 지점 대신 이곳으로 복귀

    private bool _hasStageCheckpoint = false;

    private Vector3 _stageCheckpointPosition;



    // ch 캐릭터 비주얼 및 본 애니메이션 캐시

    private Transform _visualRoot;

    private Transform _boneSpine1;

    private Transform _boneSpine2;

    private Transform _boneHead;

    private Transform _boneShoulderL;

    private Transform _boneUpperArmL;

    private Transform _boneForearmL;

    private Transform _boneShoulderR;

    private Transform _boneUpperArmR;

    private Transform _boneForearmR;

    private Transform _boneThighL;

    private Transform _boneShinL;

    private Transform _boneThighR;

    private Transform _boneShinR;



    // FBX 원본 바인드 포즈 회전값 (씬에 저장된 프리팹 오버라이드와 무관하게 항상 일정한 기준 보장)

    private static readonly Quaternion BindSpine1Rot = Quaternion.Euler(0f, 0f, 0.29f);

    private static readonly Quaternion BindSpine2Rot = Quaternion.Euler(0f, 0f, 359.06f);

    private static readonly Quaternion BindHeadRot = Quaternion.Euler(0f, 0f, 0.87f);

    private static readonly Quaternion BindShoulderLRot = Quaternion.Euler(0f, 0f, 97.91f);

    private static readonly Quaternion BindUpperArmLRot = Quaternion.Euler(0f, 0f, 9.04f);

    private static readonly Quaternion BindForearmLRot = Quaternion.Euler(0f, 0f, 4.05f);

    private static readonly Quaternion BindShoulderRRot = Quaternion.Euler(0f, 0f, 263.97f);

    private static readonly Quaternion BindUpperArmRRot = Quaternion.Euler(0f, 0f, 350.96f);

    private static readonly Quaternion BindForearmRRot = Quaternion.Euler(0f, 0f, 355.95f);

    private static readonly Quaternion BindThighLRot = Quaternion.Euler(0f, 0f, 125.56f);

    private static readonly Quaternion BindShinLRot = Quaternion.Euler(0f, 0f, 51.59f);

    private static readonly Quaternion BindThighRRot = Quaternion.Euler(0f, 0f, 235.03f);

    private static readonly Quaternion BindShinRRot = Quaternion.Euler(0f, 0f, 308.41f);



    private float _walkCyclePhase = 0f;

    private int _climbAnimStage = 0; // 0: 일반, 1: 매달리기(Hang), 2: 끌어올리기(Vault), 3: 착지 일어서기(Settle)

    private float _climbAnimProgress = 0f;



    // [절차적 점프/착지 애니메이션 상태]

    private float _jumpLaunchTimer = 0f;        // 도약 직후 탄력적 스트레치 지속 타이머

    private float _landSquashTimer = 0f;         // 착지 순간 스쿼시 및 완충 스프링 타이머

    private float _landImpactVelocity = 0f;      // 착지 직전 하강 속도

    private bool _isDoubleJumpAction = false;    // 더블 점프 액션 감지 플래그

    private float _doubleJumpActionTimer = 0f;   // 더블 점프 에어 킥 타이머

    private static readonly Vector3 VisualBaseScale = new Vector3(0.78f, 0.78f, 0.78f);

    private const float VisualBasePosY = -1.269f;



    /// <summary>낙하/함정으로 인한 리스폰(Respawn())이 발생할 때마다 호출됩니다. 데스 수 집계용 (HStageStatusHUD).</summary>

    public static HPlatformerPlayer I { get; private set; }



    [Header("[Game Feel & Juice]")]

    [Tooltip("슬라임/바운스 도약 시 타이밍 점프 보너스 활성화")]

    public bool enablePerfectBounceBonus = true;

    [Tooltip("착지 직후 연속 도약 시 수평 모멘텀 100% 보존 (버니합)")]

    public bool enableMomentumChain = true;

    [Tooltip("고속 체공 시 다이내믹 스피드 라인 이펙트 활성화")]

    public bool enableSpeedLines = true;



    public enum EDeathCause
    {
        General,
        Lava,
        Monster,
        Spike,
        Fire,
        Water
    }

    public static EDeathCause LastDeathCause { get; private set; } = EDeathCause.General;

    private bool _isDying = false;
    public bool IsDying => _isDying;
    private Coroutine _deathCoroutine;

    private float _lastJumpPressTime = -10f;



    public static event System.Action OnRespawned;



    private void Awake()

    {

        I = this;

        EnsureSpeedLinesOverlay();

        _characterController = GetComponent<CharacterController>();

        _playerInputs = GetComponent<HPlayerInputs>();



        // [콜라이더 정렬] 캐릭터 캡슐 메쉬(-1.0 ~ +1.0)에 맞춰 콜라이더 중심을 (0,0,0)으로 보장

        if (_characterController != null)
        {
            _characterController.center = Vector3.zero;
            _characterController.height = 2.0f;
            _characterController.radius = 0.5f;
            _defaultStepOffset = _characterController.stepOffset;
        }
        _prevFootY = GetFootPosition().y;

        // [쾌적한 오르기 및 점프 조작감 보장 — PC·모바일 공통 시연용 관대한 판정]
        autoClimbOnMoveForward = true;
        jumpCutMultiplier = 1.0f;
        jumpHeight = Mathf.Max(jumpHeight, 2.55f);
        apexGravityMultiplier = Mathf.Min(apexGravityMultiplier, 0.58f);
        coyoteTime = Mathf.Clamp(Mathf.Max(coyoteTime, 0.22f), 0.18f, 0.28f);
        jumpBufferTime = Mathf.Max(jumpBufferTime, 0.28f);
        edgeCheckRadius = Mathf.Max(edgeCheckRadius, 0.62f);
        groundDeceleration = Mathf.Max(groundDeceleration, 52.0f);
        airAcceleration = Mathf.Max(airAcceleration, 30.0f);
        ledgeGrabForwardDistance = Mathf.Clamp(Mathf.Max(ledgeGrabForwardDistance, 1.20f), 1.10f, 1.35f);
        ledgeGrabMinHeight = Mathf.Min(ledgeGrabMinHeight, 0.30f);
        ledgeGrabMaxHeight = Mathf.Max(ledgeGrabMaxHeight, 1.85f);
        ledgeClimbDuration = Mathf.Min(ledgeClimbDuration, 0.32f);



        // [전기/번개 기즈모 제거] PlayerInput 컴포넌트가 몸 가운데에 번개(⚡) 기즈모 아이콘을 띄우므로 자동 제거

        var pInput = GetComponent<PlayerInput>();

        if (pInput != null)

        {

            Destroy(pInput);

        }



        spawnPosition = transform.position;

        _lastSolidCheckpointPosition = spawnPosition;

        _lastSafePosition = spawnPosition;

        _originalLocalScale = transform.localScale;



        InitializeCharacterVisual();

        InitializeDustParticles();

        CreateLedgePromptUI();

    }



    /// <summary>

    /// ch 캐릭터 모델이 자식에 있으면 기본 캡슐 렌더러를 비활성화하고 본 트랜스폼을 캐싱합니다.

    /// </summary>

    private void InitializeCharacterVisual()

    {

        _visualRoot = transform.Find("ch");

        if (_visualRoot == null) return;



        // 루트에 남아있을 수 있는 기본 캡슐 MeshRenderer 비활성화

        var rootRenderer = GetComponent<MeshRenderer>();

        if (rootRenderer != null) rootRenderer.enabled = false;



        // 콜라이더 바닥(-1.0m)에 캐릭터 발바닥이 정확히 닿도록 로컬 트랜스폼 정렬 보장

        _visualRoot.localPosition = new Vector3(0f, VisualBasePosY, 0.037f);

        _visualRoot.localRotation = Quaternion.identity;

        _visualRoot.localScale = VisualBaseScale;



        var smr = _visualRoot.GetComponentInChildren<SkinnedMeshRenderer>(true);

        if (smr != null) smr.updateWhenOffscreen = true;



        _boneSpine1 = _visualRoot.Find("Armature/Bone/hips/Spine.001");

        _boneSpine2 = _visualRoot.Find("Armature/Bone/hips/Spine.001/Spine.002");

        _boneHead = _visualRoot.Find("Armature/Bone/hips/Spine.001/Spine.002/Neck/Head");

        _boneShoulderL = _visualRoot.Find("Armature/Bone/hips/Spine.001/Spine.002/Shoulder.L");

        _boneUpperArmL = _visualRoot.Find("Armature/Bone/hips/Spine.001/Spine.002/Shoulder.L/UpperArm.L");

        _boneForearmL = _visualRoot.Find("Armature/Bone/hips/Spine.001/Spine.002/Shoulder.L/UpperArm.L/Forearm.L");

        _boneShoulderR = _visualRoot.Find("Armature/Bone/hips/Spine.001/Spine.002/Shoulder.R");

        _boneUpperArmR = _visualRoot.Find("Armature/Bone/hips/Spine.001/Spine.002/Shoulder.R/UpperArm.R");

        _boneForearmR = _visualRoot.Find("Armature/Bone/hips/Spine.001/Spine.002/Shoulder.R/UpperArm.R/Forearm.R");

        _boneThighL = _visualRoot.Find("Armature/Bone/hips/Thigh.L");

        _boneShinL = _visualRoot.Find("Armature/Bone/hips/Thigh.L/Shin.L");

        _boneThighR = _visualRoot.Find("Armature/Bone/hips/Thigh.R");

        _boneShinR = _visualRoot.Find("Armature/Bone/hips/Thigh.R/Shin.R");



        // 초기 대기 자세(양팔을 몸통 옆으로 자연스럽게 내린 차렷 자세) 즉시 적용

        if (_boneShoulderL != null) _boneShoulderL.localRotation = BindShoulderLRot * Quaternion.Euler(0f, 0f, 18f);

        if (_boneUpperArmL != null) _boneUpperArmL.localRotation = BindUpperArmLRot * Quaternion.Euler(6f, 0f, 44f);

        if (_boneForearmL != null) _boneForearmL.localRotation = BindForearmLRot * Quaternion.Euler(12f, 0f, 10f);

        if (_boneShoulderR != null) _boneShoulderR.localRotation = BindShoulderRRot * Quaternion.Euler(0f, 0f, -18f);

        if (_boneUpperArmR != null) _boneUpperArmR.localRotation = BindUpperArmRRot * Quaternion.Euler(6f, 0f, -44f);

        if (_boneForearmR != null) _boneForearmR.localRotation = BindForearmRRot * Quaternion.Euler(12f, 0f, -10f);

    }



    /// <summary>

    /// 이동 및 점프/착지 시 발바닥에서 피어오르는 먼지 파티클 시스템을 초기화합니다.

    /// </summary>

    private void InitializeDustParticles()

    {

        if (moveDustParticle == null)

        {

            var t = transform.Find("FootRunDust_PS");

            if (t != null) moveDustParticle = t.GetComponent<ParticleSystem>();

        }

        if (jumpLandDustParticle == null)

        {

            var t = transform.Find("JumpLandDust_PS");

            if (t != null) jumpLandDustParticle = t.GetComponent<ParticleSystem>();

        }



        if (moveDustParticle == null)

        {

            var go = new GameObject("FootRunDust_PS");

            go.transform.SetParent(transform, false);

            go.transform.localPosition = new Vector3(0f, -0.92f, 0f);

            moveDustParticle = go.AddComponent<ParticleSystem>();

            ConfigureDustParticleSystem(moveDustParticle, GetOrCreateRuntimeDustMaterial());

        }



        if (jumpLandDustParticle == null)

        {

            var go = new GameObject("JumpLandDust_PS");

            go.transform.SetParent(transform, false);

            go.transform.localPosition = new Vector3(0f, -0.92f, 0f);

            jumpLandDustParticle = go.AddComponent<ParticleSystem>();

            ConfigureDustParticleSystem(jumpLandDustParticle, GetOrCreateRuntimeDustMaterial());

        }

    }



    private static Material GetOrCreateRuntimeDustMaterial()

    {

        if (_sharedRuntimeDustMat != null) return _sharedRuntimeDustMat;



        // 1. Resources에서 사전 구성된 URP 먼지 머테리얼 로드 시도

        var resMat = Resources.Load<Material>("Materials/MT_FootDustParticle");

        if (resMat != null)

        {

            _sharedRuntimeDustMat = resMat;

            return _sharedRuntimeDustMat;

        }



        // 2. Resources 로드 실패 시 URP Particle Unlit 런타임 머테리얼 안전 생성

        int size = 64;

        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);

        float center = (size - 1) * 0.5f;

        for (int y = 0; y < size; y++)

        {

            for (int x = 0; x < size; x++)

            {

                float nx = (x - center) / center;

                float ny = (y - center) / center;

                float d = Mathf.Sqrt(nx * nx + ny * ny);

                float a = Mathf.Clamp01(1f - d * d);

                a = a * a;

                float shade = Mathf.Clamp01(0.85f + ny * 0.1f);

                tex.SetPixel(x, y, new Color(shade, shade, shade, a));

            }

        }

        tex.Apply();



        var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
            ?? Shader.Find("Universal Render Pipeline/Unlit")
            ?? Shader.Find("Sprites/Default");

        if (shader != null)
        {
            _sharedRuntimeDustMat = new Material(shader);
        }
        else
        {
            var res = Resources.Load<Material>("Materials/MT_FootDustParticle");
            _sharedRuntimeDustMat = res != null ? new Material(res) : new Material(Shader.Find("UI/Default"));
        }

        _sharedRuntimeDustMat.SetTexture("_BaseMap", tex);

        _sharedRuntimeDustMat.SetTexture("_MainTex", tex);

        _sharedRuntimeDustMat.SetColor("_BaseColor", new Color(0.86f, 0.84f, 0.80f, 0.85f));

        _sharedRuntimeDustMat.SetColor("_Color", new Color(0.86f, 0.84f, 0.80f, 0.85f));

        _sharedRuntimeDustMat.SetFloat("_Surface", 1f);

        _sharedRuntimeDustMat.SetFloat("_Blend", 0f);

        _sharedRuntimeDustMat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);

        _sharedRuntimeDustMat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);

        _sharedRuntimeDustMat.SetFloat("_ZWrite", 0f);

        _sharedRuntimeDustMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");

        _sharedRuntimeDustMat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;

        return _sharedRuntimeDustMat;

    }



    public static void ConfigureDustParticleSystem(ParticleSystem ps, Material mat)

    {

        if (ps == null) return;

        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);



        var main = ps.main;

        main.loop = true;

        main.playOnAwake = true;

        main.simulationSpace = ParticleSystemSimulationSpace.World;

        main.startLifetime = new ParticleSystem.MinMaxCurve(0.32f, 0.55f);

        main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.8f);

        main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.36f);

        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);

        main.gravityModifier = -0.06f;

        main.maxParticles = 200;



        var emission = ps.emission;

        emission.enabled = false;



        var shape = ps.shape;

        shape.enabled = false;



        var limitVel = ps.limitVelocityOverLifetime;

        limitVel.enabled = true;

        limitVel.limit = 0.25f;

        limitVel.dampen = 0.16f;



        var sizeOverLife = ps.sizeOverLifetime;

        sizeOverLife.enabled = true;

        var curve = new AnimationCurve();

        curve.AddKey(new Keyframe(0.0f, 0.55f));

        curve.AddKey(new Keyframe(0.35f, 1.05f));

        curve.AddKey(new Keyframe(1.0f, 1.25f));

        sizeOverLife.size = new ParticleSystem.MinMaxCurve(1.0f, curve);



        var colOverLife = ps.colorOverLifetime;

        colOverLife.enabled = true;

        var grad = new Gradient();

        grad.SetKeys(

            new GradientColorKey[]

            {

                new GradientColorKey(new Color(0.88f, 0.86f, 0.82f), 0.0f),

                new GradientColorKey(new Color(0.72f, 0.70f, 0.67f), 1.0f)

            },

            new GradientAlphaKey[]

            {

                new GradientAlphaKey(0.0f, 0.0f),

                new GradientAlphaKey(0.75f, 0.12f),

                new GradientAlphaKey(0.55f, 0.45f),

                new GradientAlphaKey(0.0f, 1.0f)

            }

        );

        colOverLife.color = new ParticleSystem.MinMaxGradient(grad);



        var psr = ps.GetComponent<ParticleSystemRenderer>();

        if (psr != null)

        {

            psr.renderMode = ParticleSystemRenderMode.Billboard;

            if (mat != null) psr.sharedMaterial = mat;

            psr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            psr.receiveShadows = false;

        }

    }



    private void EmitMoveDustPuff(int count, float sideOffsetSign = 0f, float sizeScale = 1.0f)

    {

        if (moveDustParticle == null) return;



        Vector3 footPos = GetFootPosition() + Vector3.up * 0.08f;

        Vector3 backDir = _horizontalVelocity.sqrMagnitude > 0.1f ? -_horizontalVelocity.normalized : -transform.forward;

        Vector3 rightDir = transform.right;



        for (int i = 0; i < count; i++)

        {

            var ep = new ParticleSystem.EmitParams();

            float lateral = (sideOffsetSign != 0f ? sideOffsetSign * 0.14f : Random.Range(-0.16f, 0.16f)) + Random.Range(-0.07f, 0.07f);

            ep.position = footPos + rightDir * lateral + backDir * Random.Range(0.05f, 0.18f);



            Vector3 spread = (backDir * Random.Range(0.5f, 1.35f))

                           + (rightDir * Random.Range(-0.45f, 0.45f))

                           + (Vector3.up * Random.Range(0.28f, 0.72f));

            ep.velocity = spread;

            ep.startSize = Random.Range(0.16f, 0.34f) * sizeScale;

            ep.startLifetime = Random.Range(0.28f, 0.48f);

            ep.rotation = Random.Range(0f, 360f);



            float tone = Random.Range(0.76f, 0.90f);

            ep.startColor = new Color(tone, tone * 0.98f, tone * 0.94f, Random.Range(0.65f, 0.85f));

            moveDustParticle.Emit(ep, 1);

        }

    }



    private void EmitJumpLandDustBurst(bool isLanding, float impactIntensity = 1.0f)

    {

        ParticleSystem targetPs = jumpLandDustParticle != null ? jumpLandDustParticle : moveDustParticle;

        if (targetPs == null) return;



        Vector3 footPos = GetFootPosition() + Vector3.up * (isLanding ? 0.06f : 0.10f);

        int count = isLanding ? Mathf.RoundToInt(Mathf.Lerp(7f, 12f, impactIntensity)) : 12;

        float speedScale = Mathf.Lerp(0.75f, 1.15f, impactIntensity);

        float sizeScale = Mathf.Lerp(0.85f, 1.15f, impactIntensity);



        for (int i = 0; i < count; i++)

        {

            float angle = (i / (float)count) * Mathf.PI * 2f + Random.Range(-0.22f, 0.22f);

            Vector3 radialDir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));



            var ep = new ParticleSystem.EmitParams();

            ep.position = footPos + radialDir * Random.Range(0.10f, 0.26f);



            float outSpeed = Random.Range(1.25f, 2.45f) * speedScale;

            float upSpeed = isLanding ? Random.Range(0.15f, 0.50f) : Random.Range(0.30f, 0.85f);

            ep.velocity = radialDir * outSpeed + Vector3.up * upSpeed;

            ep.startSize = Random.Range(0.22f, 0.42f) * sizeScale;

            ep.startLifetime = Random.Range(0.34f, 0.58f);

            ep.rotation = Random.Range(0f, 360f);



            float tone = Random.Range(0.78f, 0.92f);

            ep.startColor = new Color(tone, tone * 0.98f, tone * 0.94f, Random.Range(0.72f, 0.90f));

            targetPs.Emit(ep, 1);

        }

    }



    private void OnEnable()

    {

        if (_visualRoot == null)

            InitializeCharacterVisual();

    }



    private void UpdateCharacterVisualAnimation()

    {

        if (_visualRoot == null)

        {

            InitializeCharacterVisual();

            if (_visualRoot == null) return;

        }



        float dt = Time.deltaTime;

        if (dt <= 0f) return;



        // 1. 렛지 오르기(Climbing) 중일 때 전용 다단계 파쿠르 모션 실행

        if (_isLedgeClimbing && _climbAnimStage > 0)

        {

            UpdateLedgeClimbBoneAnimation(dt);

            return;

        }



        // 1.5 사다리(HLadder) 탑승 및 오르내리기 전용 절차적 본 애니메이션

        if (_activeLadder != null)
        {
            UpdateLadderClimbBoneAnimation(dt);
            return;
        }

        if (_isHangingOnVine)
        {
            UpdateVineHangBoneAnimation(dt);
            return;
        }



        // [애니메이션 타이머 갱신]

        if (_jumpLaunchTimer > 0f) _jumpLaunchTimer -= dt;

        if (_landSquashTimer > 0f) _landSquashTimer -= dt;

        if (_doubleJumpActionTimer > 0f) _doubleJumpActionTimer -= dt;

        else _isDoubleJumpAction = false;



        // 2. 일반 상태 (대기 / 달리기 / 점프 / 낙하)

        float horizSpeed = _horizontalVelocity.magnitude;

        float speedRatio = Mathf.Clamp01(horizSpeed / Mathf.Max(moveSpeed, 0.1f));



        if (_isGrounded && speedRatio > 0.05f)

        {

            _walkCyclePhase += dt * Mathf.Lerp(7.5f, 15.5f, speedRatio);

        }

        else if (!_isGrounded && speedRatio > 0.15f)

        {

            // 공중에서 이동 중일 때도 뛰는 듯한 역동적인 공중 스트라이드(Air Stride) 유지

            _walkCyclePhase += dt * 6.5f;

        }

        else

        {

            // 멈출 때 가장 가까운 반주기로 수렴하여 팔다리가 제자리로 자연스럽게 정돈

            float wrapped = Mathf.Repeat(_walkCyclePhase, Mathf.PI * 2f);

            if (wrapped > Mathf.PI) wrapped -= Mathf.PI * 2f;

            _walkCyclePhase = Mathf.MoveTowards(wrapped, 0f, dt * 10f);

        }



        float swing = Mathf.Sin(_walkCyclePhase) * speedRatio;

        float idleBreath = Mathf.Sin(Time.time * 2.6f);



        // 3. 스쿼시 & 스트레치 (Squash & Stretch) 및 점프/착지 탄력 바운스

        float scaleX = VisualBaseScale.x;

        float scaleY = VisualBaseScale.y;

        float scaleZ = VisualBaseScale.z;

        float squashOffsetY = 0f;



        if (_landSquashTimer > 0f)

        {

            // 착지 충격 스쿼시 & 감쇠 스프링 바운스 (0.26초 동안 탄력적으로 작동)

            float t = 1f - (_landSquashTimer / 0.26f);

            float impactRatio = Mathf.Clamp(_landImpactVelocity / 11f, 0.45f, 1.25f);

            float bounceCurve = Mathf.Sin(t * Mathf.PI * 2.2f) * Mathf.Exp(-t * 3.5f) * impactRatio;



            float squashAmount = bounceCurve * 0.22f; // 최대 22% 압축

            scaleY = VisualBaseScale.y * (1f - squashAmount);

            scaleX = VisualBaseScale.x * (1f + squashAmount * 0.55f);

            scaleZ = VisualBaseScale.z * (1f + squashAmount * 0.55f);



            squashOffsetY = -(VisualBaseScale.y - scaleY) * 0.95f;

        }

        else if (!_isGrounded)

        {

            // 공중: 도약 상승 스트레치 / 고속 낙하 속도감

            if (_velocity.y > 1.2f && _jumpLaunchTimer > 0f)

            {

                float launchP = _jumpLaunchTimer / 0.28f;

                float upSpeedRatio = Mathf.Clamp01(_velocity.y / 9.5f);

                float stretchAmount = launchP * upSpeedRatio * 0.16f; // 최대 16% 위로 쫄깃하게 솟구침

                scaleY = VisualBaseScale.y * (1f + stretchAmount);

                scaleX = VisualBaseScale.x * (1f - stretchAmount * 0.5f);

                scaleZ = VisualBaseScale.z * (1f - stretchAmount * 0.5f);

            }

            else if (_velocity.y < -3.5f)

            {

                float fallStretch = Mathf.Clamp01((- _velocity.y - 3.5f) / 14f) * 0.07f;

                scaleY = VisualBaseScale.y * (1f + fallStretch);

                scaleX = VisualBaseScale.x * (1f - fallStretch * 0.45f);

                scaleZ = VisualBaseScale.z * (1f - fallStretch * 0.45f);

            }

        }



        _visualRoot.localScale = new Vector3(scaleX, scaleY, scaleZ);



        // 달리기 시 수직 바운스(Bobbing) 및 착지 오프셋 적용

        float runBob = (_isGrounded && speedRatio > 0.05f) ? (Mathf.Abs(Mathf.Sin(_walkCyclePhase)) * 0.045f * speedRatio) : 0f;

        _visualRoot.localPosition = new Vector3(0f, VisualBasePosY + runBob + squashOffsetY, 0.037f);
        _visualRoot.localRotation = Quaternion.identity;



        // 4. 공중/점프 상태 팩터 계산

        float vertSpeed = _velocity.y;

        float riseFactor = Mathf.Clamp01(vertSpeed / 8.5f);            // 1.0 at launch, 0.0 at peak

        float fallFactor = Mathf.Clamp01((-vertSpeed - 0.5f) / 10.5f); // 0.0 at peak, 1.0 at fast fall

        float apexFactor = Mathf.Clamp01(1.0f - Mathf.Abs(vertSpeed) / 2.2f); // 1.0 near peak



        // 5. 상체 및 머리 (Spine1, Spine2, Head)

        float spine1Lean, spine1Twist, spine2Lean, spine2Twist, headPitch, headTwist;



        if (_isGrounded)

        {

            float landLean = 0f;

            if (_landSquashTimer > 0f)

            {

                float t = 1f - (_landSquashTimer / 0.26f);

                landLean = Mathf.Sin(t * Mathf.PI) * Mathf.Clamp(_landImpactVelocity / 11f, 0.4f, 1.2f) * 16f;

            }



            spine1Lean = speedRatio * 13.5f + idleBreath * 1.0f + landLean;

            spine1Twist = swing * 7.0f;

            spine2Lean = speedRatio * 5.5f + landLean * 0.35f;

            spine2Twist = swing * 4.5f;

            headPitch = -idleBreath * 1.2f - landLean * 0.35f;

            headTwist = -swing * 7.0f;

        }

        else

        {

            if (vertSpeed > 0.5f)

            {

                // [상승]: 전진 도약 시 앞으로 기분 좋게 기울이고, 제자리 점프 시 가슴을 살짝 열며 도약

                float forwardTilt = speedRatio * 16f;

                spine1Lean = Mathf.Lerp(-4f, 6f + forwardTilt, riseFactor);

                spine2Lean = Mathf.Lerp(-2f, 4f + forwardTilt * 0.5f, riseFactor);

                headPitch = Mathf.Lerp(-8f, 4f, speedRatio);

            }

            else if (vertSpeed < -0.5f)

            {

                // [하강]: 떨어지며 착지 지점을 바라보도록 상체를 살짝 앞으로 숙임

                spine1Lean = Mathf.Lerp(4f, 15f, fallFactor);

                spine2Lean = Mathf.Lerp(2f, 8f, fallFactor);

                headPitch = Mathf.Lerp(2f, 12f, fallFactor);

            }

            else

            {

                // [정점 (Apex)]: 편안하고 안정적인 균형

                spine1Lean = 3f + speedRatio * 6f;

                spine2Lean = 2f;

                headPitch = 0f;

            }





            // 공중 수평 이동 시 몸체의 자연스러운 회전

            spine1Twist = swing * 4.0f;

            spine2Twist = swing * 2.5f;

            headTwist = -swing * 4.0f;

        }



        float boneBlendSpeed = _isGrounded ? 16f : 18f;

        if (_landSquashTimer > 0f) boneBlendSpeed = 24f; // 착지 시 즉각적인 충격 완충



        if (_boneSpine1 != null)

        {

            Quaternion targetSpine1 = BindSpine1Rot * Quaternion.Euler(spine1Lean, spine1Twist, 0f);

            _boneSpine1.localRotation = Quaternion.Slerp(_boneSpine1.localRotation, targetSpine1, dt * boneBlendSpeed);

        }

        if (_boneSpine2 != null)

        {

            Quaternion targetSpine2 = BindSpine2Rot * Quaternion.Euler(spine2Lean, spine2Twist, 0f);

            _boneSpine2.localRotation = Quaternion.Slerp(_boneSpine2.localRotation, targetSpine2, dt * boneBlendSpeed);

        }

        if (_boneHead != null)

        {

            Quaternion targetHead = BindHeadRot * Quaternion.Euler(headPitch, headTwist, 0f);

            _boneHead.localRotation = Quaternion.Slerp(_boneHead.localRotation, targetHead, dt * boneBlendSpeed);

        }



        // 6. 양팔 (Shoulders, UpperArms, Forearms)

        float shoulderDownZL, shoulderDownZR;

        float armSwingXL, armSwingXR;

        float upperArmZL, upperArmZR;

        float armTwistL = 0f, armTwistR = 0f;

        float elbowBendL, elbowBendR;

        float forearmAngleL, forearmAngleR;



        if (_isGrounded)

        {

            float shoulderDownZ = Mathf.Lerp(18f, 5f, speedRatio);

            shoulderDownZL = shoulderDownZ;

            shoulderDownZR = -shoulderDownZ;



            float upperArmDownZ = Mathf.Lerp(44f, 15f, speedRatio);

            upperArmZL = upperArmDownZ + idleBreath * 1.0f;

            upperArmZR = -upperArmDownZ - idleBreath * 1.0f;



            float baseArmSwingX = swing * 52f;

            armSwingXL = baseArmSwingX;

            armSwingXR = -baseArmSwingX;



            armTwistL = -swing * 6f * speedRatio;

            armTwistR = swing * 6f * speedRatio;



            float baseRunElbow = Mathf.Lerp(12f, 72f, speedRatio);

            float elbowPumpL = swing * 22f;

            float elbowPumpR = -swing * 22f;

            elbowBendL = Mathf.Clamp(baseRunElbow + elbowPumpL, 12f, 95f);

            elbowBendR = Mathf.Clamp(baseRunElbow + elbowPumpR, 12f, 95f);



            if (_landSquashTimer > 0f)

            {

                float t = 1f - (_landSquashTimer / 0.26f);

                float landArmCushion = Mathf.Sin(t * Mathf.PI) * 18f;

                elbowBendL += landArmCushion;

                elbowBendR += landArmCushion;

                upperArmZL -= landArmCushion * 0.4f;

                upperArmZR += landArmCushion * 0.4f;

            }



            forearmAngleL = Mathf.Lerp(10f, 16f + swing * 5f, speedRatio);

            forearmAngleR = Mathf.Lerp(-10f, -(16f - swing * 5f), speedRatio);

        }

        else

        {

            float airFlutter = Mathf.Sin(Time.time * 9.5f) * (0.5f + fallFactor * 1.5f);



            if (_isDoubleJumpAction)

            {

                float dp = 1f - (_doubleJumpActionTimer / 0.35f);

                shoulderDownZL = 0f;

                shoulderDownZR = 0f;

                armSwingXL = Mathf.Lerp(45f, -15f, dp);

                armSwingXR = Mathf.Lerp(45f, -15f, dp);

                upperArmZL = Mathf.Lerp(-12f, 20f, dp);

                upperArmZR = Mathf.Lerp(12f, -20f, dp);

                elbowBendL = Mathf.Lerp(75f, 40f, dp);

                elbowBendR = Mathf.Lerp(75f, 40f, dp);

                forearmAngleL = 12f;

                forearmAngleR = -12f;

            }

            else if (vertSpeed > 0.5f)

            {

                // [상승 (Ascent)]: 양팔을 위/앞으로 힘차게 들어 올림 (뛰어오르는 역동적인 도약 팔 폼)

                shoulderDownZL = Mathf.Lerp(8f, -4f, riseFactor);

                shoulderDownZR = Mathf.Lerp(-8f, 4f, riseFactor);



                float upReach = riseFactor * 42f;

                float runArmOffset = speedRatio > 0.15f ? (swing * 26f) : 0f;

                armSwingXL = upReach + runArmOffset;

                armSwingXR = upReach - runArmOffset;



                upperArmZL = Mathf.Lerp(22f, 2f, riseFactor);

                upperArmZR = Mathf.Lerp(-22f, -2f, riseFactor);



                elbowBendL = Mathf.Lerp(38f, 62f, riseFactor);

                elbowBendR = Mathf.Lerp(38f, 62f, riseFactor);



                forearmAngleL = 14f;

                forearmAngleR = -14f;

            }

            else if (vertSpeed < -0.5f)

            {

                // [하강 (Fall)]: 양팔을 양옆으로 펼쳐 균형 유지 및 바람 타기 (Gliding / Wind Flutter)

                shoulderDownZL = 4f;

                shoulderDownZR = -4f;



                armSwingXL = Mathf.Lerp(8f, 18f, fallFactor) + airFlutter * 2.5f;

                armSwingXR = Mathf.Lerp(8f, 18f, fallFactor) - airFlutter * 2.5f;



                upperArmZL = Mathf.Lerp(18f, 6f, fallFactor) + airFlutter * 1.5f;

                upperArmZR = Mathf.Lerp(-18f, -6f, fallFactor) - airFlutter * 1.5f;



                elbowBendL = Mathf.Lerp(32f, 52f, fallFactor);

                elbowBendR = Mathf.Lerp(32f, 52f, fallFactor);



                forearmAngleL = 16f;

                forearmAngleR = -16f;

            }

            else

            {

                // [정점 (Apex)]: 글라이더 균형 자세

                shoulderDownZL = 5f;

                shoulderDownZR = -5f;

                armSwingXL = 12f;

                armSwingXR = 12f;

                upperArmZL = 10f;

                upperArmZR = -10f;

                elbowBendL = 36f;

                elbowBendR = 36f;

                forearmAngleL = 14f;

                forearmAngleR = -14f;

            }



        }



        if (_boneShoulderL != null && _boneShoulderR != null)

        {

            Quaternion targetShL = BindShoulderLRot * Quaternion.Euler(armSwingXL * 0.22f, 0f, shoulderDownZL);

            Quaternion targetShR = BindShoulderRRot * Quaternion.Euler(armSwingXR * 0.22f, 0f, shoulderDownZR);

            _boneShoulderL.localRotation = Quaternion.Slerp(_boneShoulderL.localRotation, targetShL, dt * boneBlendSpeed);

            _boneShoulderR.localRotation = Quaternion.Slerp(_boneShoulderR.localRotation, targetShR, dt * boneBlendSpeed);

        }



        if (_boneUpperArmL != null && _boneUpperArmR != null)

        {

            Quaternion targetUpL = BindUpperArmLRot * Quaternion.Euler(8f + armSwingXL, armTwistL, upperArmZL);

            Quaternion targetUpR = BindUpperArmRRot * Quaternion.Euler(8f + armSwingXR, armTwistR, upperArmZR);

            _boneUpperArmL.localRotation = Quaternion.Slerp(_boneUpperArmL.localRotation, targetUpL, dt * boneBlendSpeed);

            _boneUpperArmR.localRotation = Quaternion.Slerp(_boneUpperArmR.localRotation, targetUpR, dt * boneBlendSpeed);

        }



        if (_boneForearmL != null && _boneForearmR != null)

        {

            Quaternion targetFoL = BindForearmLRot * Quaternion.Euler(elbowBendL, 0f, forearmAngleL);

            Quaternion targetFoR = BindForearmRRot * Quaternion.Euler(elbowBendR, 0f, forearmAngleR);



            _boneForearmL.localRotation = Quaternion.Slerp(_boneForearmL.localRotation, targetFoL, dt * boneBlendSpeed);

            _boneForearmR.localRotation = Quaternion.Slerp(_boneForearmR.localRotation, targetFoR, dt * boneBlendSpeed);

        }



        // 7. 하체 및 다리 (Thighs & Shins) - 역동적인 달리기 도약 스트라이드 및 착지 완충

        float thighL, thighR;

        float shinL, shinR;



        if (_isGrounded)

        {

            // [지상 보행 및 달리기 스윙]

            thighL = -swing * 36f;

            thighR = swing * 36f;



            float kneeBendBackL = Mathf.Max(0f, swing) * 44f;

            float kneeBendBackR = Mathf.Max(0f, -swing) * 44f;

            shinL = -swing * 30f + kneeBendBackL;

            shinR = swing * 30f + kneeBendBackR;



            // 착지 충격 완충 (Landing Knee Cushion): 무릎을 굽혀 착지 충격 흡수

            if (_landSquashTimer > 0f)

            {

                float t = 1f - (_landSquashTimer / 0.26f);

                float landKneeCushion = Mathf.Sin(t * Mathf.PI) * Mathf.Clamp(_landImpactVelocity / 11f, 0.4f, 1.25f) * 26f;

                thighL += landKneeCushion * 0.45f;

                thighR += landKneeCushion * 0.45f;

                shinL -= landKneeCushion * 0.85f;

                shinR -= landKneeCushion * 0.85f;

            }

        }

        else

        {

            // [공중 도약 및 체공]

            if (speedRatio > 0.15f)

            {

                // [달리며 도약 (Running Leap Stride)]: 허들을 넘듯 한 다리를 힘차게 뻗어 올리고 뒷다리는 밀어차는 역동적 공중 질주 폼

                float leadThighAngle, trailThighAngle;

                float leadShinAngle, trailShinAngle;



                if (vertSpeed > 0.5f)

                {

                    // [도약 상승]: 앞다리 무릎을 높이 치켜들고(Lead Leg Tuck) 뒷다리는 뒤로 차올림(Trail Kick)

                    leadThighAngle = Mathf.Lerp(20f, 42f, riseFactor);

                    leadShinAngle = Mathf.Lerp(-22f, -50f, riseFactor);



                    trailThighAngle = Mathf.Lerp(-8f, -24f, riseFactor);

                    trailShinAngle = Mathf.Lerp(-14f, -28f, riseFactor);

                }

                else if (vertSpeed < -0.5f)

                {

                    // [하강]: 착지를 대비하여 양 다리를 바닥 쪽으로 펼치며 하강

                    leadThighAngle = Mathf.Lerp(18f, 8f, fallFactor);

                    leadShinAngle = Mathf.Lerp(-20f, -10f, fallFactor);



                    trailThighAngle = Mathf.Lerp(-8f, 4f, fallFactor);

                    trailShinAngle = Mathf.Lerp(-14f, -8f, fallFactor);

                }

                else

                {

                    // [정점 (Apex)]: 공중 체공 스트라이드

                    leadThighAngle = 22f;

                    leadShinAngle = -22f;



                    trailThighAngle = -10f;

                    trailShinAngle = -14f;

                }



                // airSwing 부호에 따라 좌/우 다리에 Lead / Trail 배분

                float s = Mathf.Clamp(Mathf.Sin(_walkCyclePhase) * 1.4f, -1f, 1f);

                float norm = (s + 1f) * 0.5f; // 0.0: 왼발 앞, 1.0: 오른발 앞



                thighR = Mathf.Lerp(trailThighAngle, leadThighAngle, norm);

                shinR = Mathf.Lerp(trailShinAngle, leadShinAngle, norm);



                thighL = Mathf.Lerp(leadThighAngle, trailThighAngle, norm);

                shinL = Mathf.Lerp(leadShinAngle, trailShinAngle, norm);

            }

            else

            {

                // [제자리 점프 (Standing Tuck Jump)]: 양 무릎을 탄력 있게 모아 뛰었다가 착지 전 다리를 뻗음

                if (vertSpeed > 0.5f)

                {

                    float tuckThigh = Mathf.Lerp(14f, 32f, riseFactor);

                    float tuckShin = Mathf.Lerp(-18f, -44f, riseFactor);

                    thighL = tuckThigh;

                    thighR = tuckThigh;

                    shinL = tuckShin;

                    shinR = tuckShin;

                }

                else if (vertSpeed < -0.5f)

                {

                    float reachThigh = Mathf.Lerp(12f, 4f, fallFactor);

                    float reachShin = Mathf.Lerp(-16f, -8f, fallFactor);

                    thighL = reachThigh;

                    thighR = reachThigh;

                    shinL = reachShin;

                    shinR = reachShin;

                }

                else

                {

                    thighL = 14f;

                    thighR = 14f;

                    shinL = -18f;

                    shinR = -18f;

                }

            }



            // [더블 점프 에어 킥]: 공중에서 한 번 더 차오를 때 다리를 순간적으로 힘차게 접었다 차는 킥 연출

            if (_isDoubleJumpAction)

            {

                float dp = 1f - (_doubleJumpActionTimer / 0.35f);

                float airKick = Mathf.Sin(dp * Mathf.PI);

                thighR = Mathf.Lerp(thighR, 36f, airKick);

                shinR = Mathf.Lerp(shinR, -46f, airKick);

                thighL = Mathf.Lerp(thighL, -16f, airKick);

                shinL = Mathf.Lerp(shinL, -26f, airKick);

            }

        }



        if (_boneThighL != null && _boneThighR != null)

        {

            Quaternion targetThighL = BindThighLRot * Quaternion.Euler(thighL, 0f, 0f);

            Quaternion targetThighR = BindThighRRot * Quaternion.Euler(thighR, 0f, 0f);



            _boneThighL.localRotation = Quaternion.Slerp(_boneThighL.localRotation, targetThighL, dt * boneBlendSpeed);

            _boneThighR.localRotation = Quaternion.Slerp(_boneThighR.localRotation, targetThighR, dt * boneBlendSpeed);

        }



        if (_boneShinL != null && _boneShinR != null)

        {

            Quaternion targetShinL = BindShinLRot * Quaternion.Euler(shinL, 0f, 0f);

            Quaternion targetShinR = BindShinRRot * Quaternion.Euler(shinR, 0f, 0f);



            _boneShinL.localRotation = Quaternion.Slerp(_boneShinL.localRotation, targetShinL, dt * boneBlendSpeed);

            _boneShinR.localRotation = Quaternion.Slerp(_boneShinR.localRotation, targetShinR, dt * boneBlendSpeed);

        }

    }



    /// <summary>

    /// 렛지 오르기(Ledge Climb) 3단계(매달리기 -> 턱 짚고 몸 끌어올리기 -> 착지 일어서기) 본 애니메이션

    /// </summary>

    private void UpdateLedgeClimbBoneAnimation(float dt)

    {

        float t = Mathf.Clamp01(_climbAnimProgress);

        float blendSpeed = dt * 28f;



        Quaternion targetSpine1 = BindSpine1Rot;

        Quaternion targetSpine2 = BindSpine2Rot;

        Quaternion targetHead = BindHeadRot;

        Quaternion targetShL = BindShoulderLRot;

        Quaternion targetUpL = BindUpperArmLRot;

        Quaternion targetFoL = BindForearmLRot;

        Quaternion targetShR = BindShoulderRRot;

        Quaternion targetUpR = BindUpperArmRRot;

        Quaternion targetFoR = BindForearmRRot;

        Quaternion targetThighL = BindThighLRot;

        Quaternion targetShinL = BindShinLRot;

        Quaternion targetThighR = BindThighRRot;

        Quaternion targetShinR = BindShinRRot;



        if (_climbAnimStage == 1)

        {

            // [1단계: 양손을 뻗어 턱 모서리를 짚고 매달리는 포즈 (Hang & Grab)]

            targetSpine1 = BindSpine1Rot * Quaternion.Euler(-6f, 0f, 0f);

            targetSpine2 = BindSpine2Rot * Quaternion.Euler(-4f, 0f, 0f);

            targetHead = BindHeadRot * Quaternion.Euler(-16f, 0f, 0f);



            targetShL = BindShoulderLRot * Quaternion.Euler(35f, 0f, -26f);

            targetUpL = BindUpperArmLRot * Quaternion.Euler(48f, -20f, -22f);

            targetFoL = BindForearmLRot * Quaternion.Euler(26f, 0f, -10f);



            targetShR = BindShoulderRRot * Quaternion.Euler(35f, 0f, 26f);

            targetUpR = BindUpperArmRRot * Quaternion.Euler(48f, 20f, 22f);

            targetFoR = BindForearmRRot * Quaternion.Euler(26f, 0f, 10f);



            // 오른발을 먼저 벽에 디딜 준비

            targetThighL = BindThighLRot * Quaternion.Euler(-12f, 0f, 0f);

            targetShinL = BindShinLRot * Quaternion.Euler(-22f, 0f, 0f);

            targetThighR = BindThighRRot * Quaternion.Euler(24f, 0f, 0f);

            targetShinR = BindShinRRot * Quaternion.Euler(-28f, 0f, 0f);

        }

        else if (_climbAnimStage == 2)

        {

            // [2단계: 양손으로 턱을 힘껏 누르며 상체를 앞으로 숙이고 다리를 번갈아 디뎌 올라가는 포즈 (Pull-Up & Clamber)]

            if (t < 0.55f)

            {

                float p = t / 0.55f;

                // 팔이 위에서 가슴/허리 앞쪽으로 강하게 턱을 누르며 내려옴

                targetSpine1 = BindSpine1Rot * Quaternion.Euler(Mathf.Lerp(-6f, 18f, p), 0f, 0f);

                targetSpine2 = BindSpine2Rot * Quaternion.Euler(Mathf.Lerp(-4f, 10f, p), 0f, 0f);

                targetHead = BindHeadRot * Quaternion.Euler(Mathf.Lerp(-16f, -10f, p), 0f, 0f);



                targetShL = BindShoulderLRot * Quaternion.Euler(Mathf.Lerp(35f, 22f, p), 0f, Mathf.Lerp(-26f, 8f, p));

                targetUpL = BindUpperArmLRot * Quaternion.Euler(Mathf.Lerp(48f, 40f, p), Mathf.Lerp(-20f, -10f, p), Mathf.Lerp(-22f, 22f, p));

                targetFoL = BindForearmLRot * Quaternion.Euler(Mathf.Lerp(26f, 44f, p), 0f, Mathf.Lerp(-10f, 6f, p));



                targetShR = BindShoulderRRot * Quaternion.Euler(Mathf.Lerp(35f, 22f, p), 0f, Mathf.Lerp(26f, -8f, p));

                targetUpR = BindUpperArmRRot * Quaternion.Euler(Mathf.Lerp(48f, 40f, p), Mathf.Lerp(20f, 10f, p), Mathf.Lerp(22f, -22f, p));

                targetFoR = BindForearmRRot * Quaternion.Euler(Mathf.Lerp(26f, 44f, p), 0f, Mathf.Lerp(10f, -6f, p));



                // 오른발로 턱을 딛고 밀면서 왼발을 높이 끌어올림

                targetThighR = BindThighRRot * Quaternion.Euler(Mathf.Lerp(24f, -14f, p), 0f, 0f);

                targetShinR = BindShinRRot * Quaternion.Euler(Mathf.Lerp(-28f, -8f, p), 0f, 0f);

                targetThighL = BindThighLRot * Quaternion.Euler(Mathf.Lerp(-12f, 32f, p), 0f, 0f);

                targetShinL = BindShinLRot * Quaternion.Euler(Mathf.Lerp(-22f, -32f, p), 0f, 0f);

            }

            else

            {

                float p = (t - 0.55f) / 0.45f;

                // 턱 위로 올라서며 양손을 허리 옆으로 밀어 끝까지 몸을 일으킴

                targetSpine1 = BindSpine1Rot * Quaternion.Euler(Mathf.Lerp(18f, 12f, p), 0f, 0f);

                targetSpine2 = BindSpine2Rot * Quaternion.Euler(Mathf.Lerp(10f, 6f, p), 0f, 0f);

                targetHead = BindHeadRot * Quaternion.Euler(Mathf.Lerp(-10f, -5f, p), 0f, 0f);



                targetShL = BindShoulderLRot * Quaternion.Euler(Mathf.Lerp(22f, 8f, p), 0f, Mathf.Lerp(8f, 16f, p));

                targetUpL = BindUpperArmLRot * Quaternion.Euler(Mathf.Lerp(40f, 16f, p), Mathf.Lerp(-10f, 0f, p), Mathf.Lerp(22f, 40f, p));

                targetFoL = BindForearmLRot * Quaternion.Euler(Mathf.Lerp(44f, 18f, p), 0f, Mathf.Lerp(6f, 10f, p));



                targetShR = BindShoulderRRot * Quaternion.Euler(Mathf.Lerp(22f, 8f, p), 0f, Mathf.Lerp(-8f, -16f, p));

                targetUpR = BindUpperArmRRot * Quaternion.Euler(Mathf.Lerp(40f, 16f, p), Mathf.Lerp(10f, 0f, p), Mathf.Lerp(-22f, -40f, p));

                targetFoR = BindForearmRRot * Quaternion.Euler(Mathf.Lerp(44f, 18f, p), 0f, Mathf.Lerp(-6f, -10f, p));



                // 왼발도 발판 위에 착지

                targetThighL = BindThighLRot * Quaternion.Euler(Mathf.Lerp(32f, 12f, p), 0f, 0f);

                targetShinL = BindShinLRot * Quaternion.Euler(Mathf.Lerp(-32f, -12f, p), 0f, 0f);

                targetThighR = BindThighRRot * Quaternion.Euler(Mathf.Lerp(-14f, -6f, p), 0f, 0f);

                targetShinR = BindShinRRot * Quaternion.Euler(Mathf.Lerp(-8f, -6f, p), 0f, 0f);

            }

        }

        else

        {

            // [3단계: 발판 위 안착 후 상체를 펴고 자연스러운 대기 자세로 복귀 (Settle)]

            targetSpine1 = BindSpine1Rot * Quaternion.Euler(Mathf.Lerp(12f, 0f, t), 0f, 0f);

            targetSpine2 = BindSpine2Rot * Quaternion.Euler(Mathf.Lerp(6f, 0f, t), 0f, 0f);

            targetHead = BindHeadRot * Quaternion.Euler(Mathf.Lerp(-5f, 0f, t), 0f, 0f);



            targetShL = BindShoulderLRot * Quaternion.Euler(Mathf.Lerp(8f, 0f, t), 0f, Mathf.Lerp(16f, 18f, t));

            targetUpL = BindUpperArmLRot * Quaternion.Euler(Mathf.Lerp(16f, 6f, t), 0f, Mathf.Lerp(40f, 44f, t));

            targetFoL = BindForearmLRot * Quaternion.Euler(Mathf.Lerp(18f, 12f, t), 0f, 10f);



            targetShR = BindShoulderRRot * Quaternion.Euler(Mathf.Lerp(8f, 0f, t), 0f, Mathf.Lerp(-16f, -18f, t));

            targetUpR = BindUpperArmRRot * Quaternion.Euler(Mathf.Lerp(16f, 6f, t), 0f, Mathf.Lerp(-40f, -44f, t));

            targetFoR = BindForearmRRot * Quaternion.Euler(Mathf.Lerp(18f, 12f, t), 0f, -10f);



            targetThighL = BindThighLRot * Quaternion.Euler(Mathf.Lerp(12f, 0f, t), 0f, 0f);

            targetShinL = BindShinLRot * Quaternion.Euler(Mathf.Lerp(-12f, 0f, t), 0f, 0f);

            targetThighR = BindThighRRot * Quaternion.Euler(Mathf.Lerp(-6f, 0f, t), 0f, 0f);

            targetShinR = BindShinRRot * Quaternion.Euler(Mathf.Lerp(-6f, 0f, t), 0f, 0f);

        }



        if (_boneSpine1 != null) _boneSpine1.localRotation = Quaternion.Slerp(_boneSpine1.localRotation, targetSpine1, blendSpeed);

        if (_boneSpine2 != null) _boneSpine2.localRotation = Quaternion.Slerp(_boneSpine2.localRotation, targetSpine2, blendSpeed);

        if (_boneHead != null) _boneHead.localRotation = Quaternion.Slerp(_boneHead.localRotation, targetHead, blendSpeed);

        if (_boneShoulderL != null) _boneShoulderL.localRotation = Quaternion.Slerp(_boneShoulderL.localRotation, targetShL, blendSpeed);

        if (_boneUpperArmL != null) _boneUpperArmL.localRotation = Quaternion.Slerp(_boneUpperArmL.localRotation, targetUpL, blendSpeed);

        if (_boneForearmL != null) _boneForearmL.localRotation = Quaternion.Slerp(_boneForearmL.localRotation, targetFoL, blendSpeed);

        if (_boneShoulderR != null) _boneShoulderR.localRotation = Quaternion.Slerp(_boneShoulderR.localRotation, targetShR, blendSpeed);

        if (_boneUpperArmR != null) _boneUpperArmR.localRotation = Quaternion.Slerp(_boneUpperArmR.localRotation, targetUpR, blendSpeed);

        if (_boneForearmR != null) _boneForearmR.localRotation = Quaternion.Slerp(_boneForearmR.localRotation, targetFoR, blendSpeed);

        if (_boneThighL != null) _boneThighL.localRotation = Quaternion.Slerp(_boneThighL.localRotation, targetThighL, blendSpeed);

        if (_boneShinL != null) _boneShinL.localRotation = Quaternion.Slerp(_boneShinL.localRotation, targetShinL, blendSpeed);

        if (_boneThighR != null) _boneThighR.localRotation = Quaternion.Slerp(_boneThighR.localRotation, targetThighR, blendSpeed);

        if (_boneShinR != null) _boneShinR.localRotation = Quaternion.Slerp(_boneShinR.localRotation, targetShinR, blendSpeed);

    }



    private void OnDestroy()

    {

        StopAllCoroutines();

        if (I == this) I = null;

        if (_ledgePromptObj != null)

        {

            Destroy(_ledgePromptObj);

            _ledgePromptObj = null;

        }

        if (_pooledBonusTextObj != null)
        {
            Destroy(_pooledBonusTextObj);
            _pooledBonusTextObj = null;
            _pooledBonusTmp = null;
        }

    }



    private void LateUpdate()

    {
        if (_isDying) return;


        UpdateCharacterVisualAnimation();



        // 렛지 프롬프트 UI가 켜져 있으면 항상 카메라 정면을 바라보도록 빌보드 회전

        if (_ledgePromptObj != null && _ledgePromptObj.activeSelf)

        {

            if (_cachedMainCam == null)
            {
                _cachedMainCam = Camera.main;
                if (_cachedMainCam == null && HQuarterViewCamera.I != null)
                    _cachedMainCam = HQuarterViewCamera.I.GetComponent<Camera>();
            }

            if (_cachedMainCam != null)
            {
                _ledgePromptObj.transform.rotation = _cachedMainCam.transform.rotation;
            }

        }

    }



    [SerializeField] private bool _isFrozen = false;

    [HideInInspector] public bool isMovementInputBlocked = false;
    [HideInInspector] public bool isJumpInputBlocked = false;

    public bool IsFrozen => _isFrozen;
    public bool IsLedgeClimbing => _isLedgeClimbing;
    public bool IsOnLadder => _activeLadder != null;
    public float VerticalVelocity => _velocity.y;

    public void SetTutorialInputLock(bool blockMovement, bool blockJump, bool stopHorizontalVelocity = false)
    {
        isMovementInputBlocked = blockMovement;
        isJumpInputBlocked = blockJump;

        if ((blockMovement || stopHorizontalVelocity) && _playerInputs != null)
            _playerInputs.move = Vector2.zero;

        if (blockJump)
        {
            _mobileJumpPressedThisFrame = false;
            _mobileJumpReleasedThisFrame = false;
            _mobileJumpHeld = false;
            _jumpBufferTimer = 0f;
        }

        if (stopHorizontalVelocity)
        {
            _horizontalVelocity = Vector3.zero;
            _externalVelocity = Vector3.zero;
        }
    }

    /// <summary>

    /// 자유 맵 둘러보기 모드, 카드 선택 중, 또는 클리어 후 플레이어의 조작 및 물리를 완전히 동결합니다.

    /// </summary>

    public void SetFreeze(bool freeze)

    {

        _isFrozen = freeze;

        if (freeze)

        {

            ForceExitLadder();

            CancelLedgeClimb();

            _jumpBufferTimer = 0f;
            _coyoteTimer = 0f;
            _isDashing = false;

        }



        _velocity = Vector3.zero;

        _horizontalVelocity = Vector3.zero;

        _externalVelocity = Vector3.zero;

        _isJumping = false;

        _isLaunched = false;

        _canJumpCut = false;

        ResetConveyorHopState(clearBoostTimer: true);

        if (_ledgePromptObj != null)

            _ledgePromptObj.SetActive(false);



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
        if (_isDying || Time.timeScale <= 0.0001f) return;


        // 1. 자유 맵 둘러보기 모드, 동결 상태, 또는 스테이지 클리어 완료 시 캐릭터 조작/물리/낙하 완전 차단

        if (_isFrozen
            || (GameScene.I != null && GameScene.I.IsStageCleared)
            || (HQuarterViewCamera.I != null && HQuarterViewCamera.I.isFreeMapViewMode))

        {

            _velocity = Vector3.zero;

            _horizontalVelocity = Vector3.zero;

            _externalVelocity = Vector3.zero;

            if (_playerInputs != null) _playerInputs.move = Vector2.zero;

            if (_ledgePromptObj != null) _ledgePromptObj.SetActive(false);

            return;

        }



        // 2. 카드 드래프트 팝업 중이거나 게임 미시작/일시정지/설정창 오픈 상태일 때 조작 및 물리 동결

        if ((HGameInstance.I != null && (!HGameInstance.I.isGameStarted || HGameInstance.I.isPaused))
            || HRenewSettingsModal.IsOpen
            || HDungeonSettingsModal.IsOpen
            || HDungeonStoryIntroCutscene.IsPlaying)

        {

            _velocity = Vector3.zero;

            _horizontalVelocity = Vector3.zero;

            _externalVelocity = Vector3.zero;

            _jumpBufferTimer = 0f;

            if (_playerInputs != null) _playerInputs.move = Vector2.zero;

            if (_ledgePromptObj != null) _ledgePromptObj.SetActive(false);

            return;

        }



        // 2-1. 사다리를 타는 중에는 전용 처리만 수행 (일반 이동/중력/낙하 판정 정지)
        if (_activeLadder != null)
        {
            UpdateLadderClimb();
            return;
        }

        // 2-2. 덩굴 매달리기 대기 상태 -> 점프 키 입력 시 앞으로 스윙 도약
        if (_isHangingOnVine)
        {
            UpdateVineHanging();
            return;
        }

        // 2-3. 덩굴 짚라인 횡단 중에는 전용 코루틴이 궤적을 제어
        if (_isVineZipping) return;

        // 3. 렛지 그랩(기어오르기) 애니메이션 진행 중에는 일반 이동/중력/낙하 판정 전부 정지

        if (_isLedgeClimbing) return;



        UpdateGroundedState();

        // 점프를 오르기 감지보다 먼저 처리해, 같은 프레임의 렛지 판정이 점프 입력을 삼키지 않게 한다.

        HandleJumpInput();

        UpdateLedgeDetectionAndPrompt();

        HandleMovement();

        CheckFallAndRespawn();

        ClampToMapBounds();

    }



    // =========================================================================

    // 사다리 오르기 (HLadder)

    // =========================================================================



    /// <summary>사다리에 올라탑니다. startFootY는 올라탈 때 발 높이(월드 Y)입니다.</summary>

    public bool EnterLadder(HLadder ladder, float startFootY)

    {

        if (ladder == null || !CanMountLadder || _velocity.y > 1.2f) return false;



        _activeLadder = ladder;

        _ladderFootY = Mathf.Clamp(startFootY, ladder.BottomFootY, ladder.TopFootY);

        // 승차에 쓴 이동 키가 곧바로 반대 방향(위/아래) 입력으로 읽혀 바로 내려버리지 않도록 잠깐 반대 입력을 무시

        _ladderEnteredFromTop = _ladderFootY > ladder.BottomFootY + ladder.height * 0.5f;

        bool nearEnd = _ladderFootY < ladder.BottomFootY + 1.0f || _ladderFootY > ladder.TopFootY - 1.0f;

        _ladderInputGraceTimer = nearEnd ? 0.35f : 0f;



        // 닿은 위치/회전에서 0.28초 동안 유기적으로 사다리에 밀착 & 가로대 파지 모션(텔레포트 원천 차단)

        _ladderLateral = 0f;

        _ladderEnterPosition = transform.position;

        _ladderEnterRotation = transform.rotation;

        _ladderAttachTimer = LadderAttachDuration;

        _ladderClimbPhase = 0f;

        _ladderMoveBlend = 0f;



        _velocity = Vector3.zero;

        _horizontalVelocity = Vector3.zero;

        _externalVelocity = Vector3.zero;

        _isGrounded = false;

        _isJumping = false;

        _isLaunched = false;

        _isBounceJump = false;

        _canJumpCut = false;

        _canDoubleJump = false;

        ResetConveyorHopState(clearBoostTimer: true);

        _jumpBufferTimer = 0f;

        _launchedDurationTimer = 0f;

        if (_ledgePromptObj != null) _ledgePromptObj.SetActive(false);



        if (_characterController != null) _characterController.enabled = false;

        _lastLadderSoundTime = Time.unscaledTime;
        HSoundMng.PlayEffectIfExists(SoundClipNames.PlayerClimb);

        PlaceOnLadder();

        return true;

    }



    private float GetFootToRootOffset()

    {

        return transform.position.y - GetFootPosition().y;

    }



    private void PlaceOnLadder()

    {

        if (_activeLadder == null) return;



        Vector3 rail = _activeLadder.GetRailPoint(_ladderFootY, _ladderLateral);

        Vector3 target = new Vector3(rail.x, rail.y + GetFootToRootOffset(), rail.z);

        Vector3 faceDir = -_activeLadder.Normal;

        Quaternion targetRot = faceDir.sqrMagnitude > 0.001f ? Quaternion.LookRotation(faceDir, Vector3.up) : transform.rotation;



        if (_ladderAttachTimer > 0f)

        {

            float progress = Mathf.Clamp01(1f - _ladderAttachTimer / LadderAttachDuration);

            // 부드러운 스무스스텝 이징 곡선으로 위치 및 시선 회전 동시 보간

            float ease = Mathf.SmoothStep(0f, 1f, progress);

            transform.position = Vector3.Lerp(_ladderEnterPosition, target, ease);

            transform.rotation = Quaternion.Slerp(_ladderEnterRotation, targetRot, ease);

        }

        else

        {

            transform.position = target;

            transform.rotation = targetRot;

        }

    }



    private float GetLadderVerticalInput()

    {

        float v = _playerInputs != null ? _playerInputs.move.y : 0f;

        var kb = Keyboard.current;

        if (kb != null)

        {

            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) v = 1f;

            else if (kb.sKey.isPressed || kb.downArrowKey.isPressed) v = -1f;

        }

        if (_activeLadder != null)
        {
            Vector3 camForward = HQuarterViewCamera.I != null ? HQuarterViewCamera.I.FlatForward : Vector3.forward;
            // 사다리의 등반 방향(-Normal)이 카메라 전방과 반대쪽을 향하는 경우(예: 뒤쪽을 바라보는 사다리) 아래 입력으로 오르고 위 입력으로 내려가도록 반전
            if (Vector3.Dot(-_activeLadder.Normal, camForward) < 0f)
            {
                v = -v;
            }
        }

        return Mathf.Clamp(v, -1f, 1f);

    }



    private void UpdateLadderClimb()

    {

        var ladder = _activeLadder;

        if (ladder == null) return;



        var kb = Keyboard.current;

        if (kb != null && kb.spaceKey.wasPressedThisFrame)

        {

            LeaveLadder(ladder.GetRailPoint(_ladderFootY, _ladderLateral) + ladder.Normal * 0.4f, jumpAway: true);

            return;

        }



        if (_ladderAttachTimer > 0f)

        {

            _ladderAttachTimer -= Time.deltaTime;

            if (_ladderAttachTimer < 0f) _ladderAttachTimer = 0f;

        }



        float v = GetLadderVerticalInput();

        if (_ladderInputGraceTimer > 0f)

        {

            _ladderInputGraceTimer -= Time.deltaTime;

            v = _ladderEnteredFromTop ? Mathf.Min(v, 0f) : Mathf.Max(v, 0f);

        }

        _ladderFootY += v * ladder.climbSpeed * Time.deltaTime;

        if (Mathf.Abs(v) > 0.1f && Time.unscaledTime - _lastLadderSoundTime >= LadderStepSoundInterval)
        {
            _lastLadderSoundTime = Time.unscaledTime;
            HSoundMng.PlayEffectIfExists(SoundClipNames.PlatformStep);
        }



        if (_ladderFootY >= ladder.TopFootY)

        {

            StartLadderTopDismount(ladder);

            return;

        }

        if (_ladderFootY <= ladder.BottomFootY && v < 0f)

        {

            LeaveLadder(ladder.GetBottomExitPoint(), jumpAway: false);

            return;

        }



        _ladderFootY = Mathf.Max(_ladderFootY, ladder.BottomFootY);

        PlaceOnLadder();

    }



    private void LeaveLadder(Vector3 footExitPoint, bool jumpAway)

    {

        var ladder = _activeLadder;

        _activeLadder = null;

        _ladderAttachTimer = 0f;



        transform.position = new Vector3(footExitPoint.x, footExitPoint.y + GetFootToRootOffset() + 0.05f, footExitPoint.z);

        _velocity = Vector3.zero;

        _horizontalVelocity = Vector3.zero;



        if (jumpAway && ladder != null)

        {

            _horizontalVelocity = ladder.Normal * 4f;

            _velocity.y = 5f;

            _isJumping = true;

        }



        if (_characterController != null) _characterController.enabled = true;

        if (ladder != null) ladder.NotifyPlayerLeft(jumpAway ? 0.9f : 0.5f);

    }

    /// <summary>
    /// 사다리 정상 도착 시 발판(기둥 윗면)으로 자연스럽게 올라서서 내리는 유기적 하차 모션
    /// </summary>
    private void StartLadderTopDismount(HLadder ladder)
    {
        if (_isLedgeClimbing) return;
        if (_ladderDismountCoroutine != null)
        {
            StopCoroutine(_ladderDismountCoroutine);
            _ladderDismountCoroutine = null;
        }
        _ladderDismountCoroutine = StartCoroutine(LadderTopDismountRoutine(ladder));
    }

    private IEnumerator LadderTopDismountRoutine(HLadder ladder)
    {
        _isLedgeClimbing = true;
        _climbAnimStage = 1;
        _climbAnimProgress = 0f;
        _hasLedgeTarget = false;
        _activeLadder = null;
        _ladderAttachTimer = 0f;

        if (_characterController != null) _characterController.enabled = false;
        _velocity = Vector3.zero;
        _horizontalVelocity = Vector3.zero;
        _externalVelocity = Vector3.zero;
        ResetConveyorHopState(clearBoostTimer: true);
        if (_ledgePromptObj != null) _ledgePromptObj.SetActive(false);

        Vector3 startPos = transform.position;
        Vector3 baseScale = _originalLocalScale;
        Vector3 wallNormal = ladder != null ? ladder.Normal : transform.forward;
        Quaternion targetRot = Quaternion.LookRotation(-wallNormal, Vector3.up);
        Quaternion startRot = transform.rotation;

        Vector3 footExit = ladder != null ? ladder.GetTopExitPoint() : (startPos - wallNormal * 0.9f);
        Vector3 targetPos = new Vector3(footExit.x, (ladder != null ? ladder.TopFootY : footExit.y) + GetFootToRootOffset() + 0.04f, footExit.z);

        // 1단계: 사다리 최상단 손잡이를 굳게 쥐고 상체를 기둥 상단 위로 끌어올리는 모션 (약 0.14초)
        _climbAnimStage = 1;
        _climbAnimProgress = 0f;
        float pullDuration = 0.14f;
        float elapsed = 0f;
        Vector3 pullPos = startPos + Vector3.up * 0.40f - wallNormal * 0.15f;

        while (elapsed < pullDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / pullDuration));
            _climbAnimProgress = t;
            transform.position = Vector3.Lerp(startPos, pullPos, t);
            transform.rotation = Quaternion.Slerp(startRot, targetRot, t * 1.5f);

            float stretch = Mathf.Sin(t * Mathf.PI * 0.5f) * 0.05f;
            transform.localScale = new Vector3(baseScale.x * (1f - stretch * 0.5f), baseScale.y * (1f + stretch), baseScale.z * (1f - stretch * 0.5f));
            yield return null;
        }

        // 2단계: 기둥 턱 너머로 몸을 앞으로 기울이며 한쪽 발을 디딤돌 위로 올리는 포물선(Arc) 궤적 (약 0.22초)
        _climbAnimStage = 2;
        _climbAnimProgress = 0f;
        float vaultDuration = 0.22f;
        elapsed = 0f;
        Vector3 apexPos = (pullPos + targetPos) * 0.5f + Vector3.up * 0.18f;

        while (elapsed < vaultDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / vaultDuration);
            _climbAnimProgress = t;

            Vector3 m1 = Vector3.Lerp(pullPos, apexPos, t);
            Vector3 m2 = Vector3.Lerp(apexPos, targetPos, t);
            transform.position = Vector3.Lerp(m1, m2, t);

            float tiltAngle = Mathf.Sin(t * Mathf.PI) * 12.0f;
            transform.rotation = targetRot * Quaternion.Euler(tiltAngle, 0f, 0f);

            float vaultSquash = Mathf.Sin(t * Mathf.PI) * 0.06f;
            transform.localScale = new Vector3(baseScale.x * (1f + vaultSquash * 0.5f), baseScale.y * (1f - vaultSquash), baseScale.z * (1f + vaultSquash * 0.5f));
            yield return null;
        }

        // 3단계: 기둥 윗면 착지 및 똑바로 일어서는 복귀 모션 (약 0.10초)
        _climbAnimStage = 3;
        _climbAnimProgress = 0f;
        float settleDuration = 0.10f;
        elapsed = 0f;
        transform.position = targetPos;

        while (elapsed < settleDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / settleDuration);
            _climbAnimProgress = t;
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, t * 8f);
            transform.localScale = Vector3.Lerp(transform.localScale, baseScale, t * 10f);
            yield return null;
        }

        // 완료 복귀
        transform.position = targetPos;
        transform.rotation = targetRot;
        transform.localScale = baseScale;
        _isLedgeClimbing = false;
        _climbAnimStage = 0;
        _climbAnimProgress = 0f;

        if (_characterController != null) _characterController.enabled = true;
        if (ladder != null) ladder.NotifyPlayerLeft();
        _isGrounded = true;
        _velocity = Vector3.zero;
        _horizontalVelocity = Vector3.zero;
        _externalVelocity = Vector3.zero;
        ResetConveyorHopState(clearBoostTimer: true);
        _ladderDismountCoroutine = null;
    }



    /// <summary>리스폰/동결/순간이동 등으로 사다리 상태를 강제로 해제합니다(위치는 호출한 쪽에서 정함).</summary>

    private void ForceExitLadder()

    {

        if (_activeLadder == null) return;

        var ladder = _activeLadder;

        _activeLadder = null;

        _ladderAttachTimer = 0f;

        ladder.NotifyPlayerLeft();

        if (_characterController != null) _characterController.enabled = true;

    }



    /// <summary>

    /// 사다리 탑승 및 오르내리기 전용 절차적 본 애니메이션.

    /// - 사다리 부착 시(Attach): 손을 뻗어 사다리 가로대를 잡는 유기적 트랜지션

    /// - 사다리 오를 때/내릴 때(Climbing): 양팔과 양다리가 번갈아 가로대를 짚고 끌어당기며 디디는 등반 모션

    /// - 사다리 정지 시(Idle Grip): 가로대를 단단히 쥐고 안정적으로 지탱하는 대기 자세

    /// </summary>

    private void UpdateLadderClimbBoneAnimation(float dt)

    {

        if (_visualRoot == null || _activeLadder == null) return;



        float v = GetLadderVerticalInput();

        if (_ladderInputGraceTimer > 0f)

        {

            v = _ladderEnteredFromTop ? Mathf.Min(v, 0f) : Mathf.Max(v, 0f);

        }



        bool isMoving = Mathf.Abs(v) > 0.05f;

        if (isMoving)

        {

            _ladderClimbPhase += v * dt * 7.5f;

            _ladderMoveBlend = Mathf.MoveTowards(_ladderMoveBlend, 1f, dt * 10f);

        }

        else

        {

            _ladderMoveBlend = Mathf.MoveTowards(_ladderMoveBlend, 0f, dt * 6f);

        }



        float sinP = Mathf.Sin(_ladderClimbPhase);

        float cosP = Mathf.Cos(_ladderClimbPhase);



        // 부착 진행률 (0: 진입 직후 손 뻗기, 1: 사다리 완전 밀착)

        float attachProgress = _ladderAttachTimer > 0f ? Mathf.Clamp01(1f - _ladderAttachTimer / LadderAttachDuration) : 1f;

        float attachReach = 1f - attachProgress; // 부착 초기 손 뻗기 강조



        // 1. 척추 & 머리 (기둥/벽 쪽으로 밀착하며 사다리 위를 응시)

        float spinePitch = Mathf.Lerp(6f, 8.5f + Mathf.Abs(cosP) * 1.5f * _ladderMoveBlend, attachProgress);

        float spineRoll = sinP * 3.2f * _ladderMoveBlend;

        float spineTwist = sinP * 2.0f * _ladderMoveBlend;

        float headPitch = Mathf.Lerp(-6f, -14f + (v > 0f ? -4f : 4f) * _ladderMoveBlend, attachProgress);



        Quaternion targetSpine1 = BindSpine1Rot * Quaternion.Euler(spinePitch, spineTwist, spineRoll);

        Quaternion targetSpine2 = BindSpine2Rot * Quaternion.Euler(spinePitch * 0.6f, spineTwist * 0.5f, spineRoll * 0.7f);

        Quaternion targetHead = BindHeadRot * Quaternion.Euler(headPitch, -spineTwist * 0.8f, 0f);



        // 2. 양팔 (Shoulders, UpperArms, Forearms)

        // 기본 그립 자세 (정지 시 양손으로 가슴/어깨 높이 가로대를 쥐는 안정적인 자세)

        float baseShX = 28f, baseShZ_L = -18f, baseShZ_R = 18f;

        float baseUpX = 42f, baseUpY_L = -12f, baseUpY_R = 12f, baseUpZ_L = -12f, baseUpZ_R = 12f;

        float baseFoX = 46f, baseFoZ_L = -8f, baseFoZ_R = 8f;



        // 등반 시 번갈아 가로대를 짚고 당기는 모션

        // sinP > 0: 왼손이 위 가로대를 뻗어 쥐고, 오른손은 아래 가로대를 당겨 가슴 쪽으로 밀착

        // sinP < 0: 오른손이 위 가로대를 뻗어 쥐고, 왼손은 아래 가로대를 당겨 가슴 쪽으로 밀착

        float armCycleL = sinP * _ladderMoveBlend;

        float armCycleR = -sinP * _ladderMoveBlend;



        // 부착 초기에 사다리를 향해 손을 활짝 뻗는 모션(Attach Reach)

        float reachShX = attachReach * 15f;

        float reachUpX = attachReach * 20f;

        float reachFoX = -attachReach * 18f;



        float shXL = baseShX + armCycleL * 18f + reachShX;

        float shZL = baseShZ_L - armCycleL * 8f;

        float upXL = baseUpX + armCycleL * 24f + reachUpX;

        float upYL = baseUpY_L;

        float upZL = baseUpZ_L - armCycleL * 12f;

        float foXL = Mathf.Clamp(baseFoX - armCycleL * 14f + reachFoX, 15f, 75f);

        float foZL = baseFoZ_L;



        float shXR = baseShX + armCycleR * 18f + reachShX;

        float shZR = baseShZ_R + armCycleR * 8f;

        float upXR = baseUpX + armCycleR * 24f + reachUpX;

        float upYR = baseUpY_R;

        float upZR = baseUpZ_R + armCycleR * 12f;

        float foXR = Mathf.Clamp(baseFoX - armCycleR * 14f + reachFoX, 15f, 75f);

        float foZR = baseFoZ_R;



        Quaternion targetShL = BindShoulderLRot * Quaternion.Euler(shXL, 0f, shZL);

        Quaternion targetUpL = BindUpperArmLRot * Quaternion.Euler(upXL, upYL, upZL);

        Quaternion targetFoL = BindForearmLRot * Quaternion.Euler(foXL, 0f, foZL);



        Quaternion targetShR = BindShoulderRRot * Quaternion.Euler(shXR, 0f, shZR);

        Quaternion targetUpR = BindUpperArmRRot * Quaternion.Euler(upXR, upYR, upZR);

        Quaternion targetFoR = BindForearmRRot * Quaternion.Euler(foXR, 0f, foZR);



        // 3. 양다리 (Thighs, Shins)

        // 팔과 반대 위상으로 가로대를 디디며 밀어올림 (왼손 뻗을 때 오른발 디딤 & 왼무릎 접어 다음 가로대 디딤 준비)

        float legCycleL = -sinP * _ladderMoveBlend;

        float legCycleR = sinP * _ladderMoveBlend;



        float baseThighX_L = 12f, baseShinX_L = -18f;

        float baseThighX_R = 8f, baseShinX_R = -14f;



        float thighXL = Mathf.Lerp(0f, baseThighX_L + legCycleL * 22f, attachProgress);

        float shinXL = Mathf.Lerp(0f, baseShinX_L - Mathf.Max(0f, legCycleL * 22f), attachProgress);



        float thighXR = Mathf.Lerp(0f, baseThighX_R + legCycleR * 22f, attachProgress);

        float shinXR = Mathf.Lerp(0f, baseShinX_R - Mathf.Max(0f, legCycleR * 22f), attachProgress);



        Quaternion targetThighL = BindThighLRot * Quaternion.Euler(thighXL, 0f, 0f);

        Quaternion targetShinL = BindShinLRot * Quaternion.Euler(shinXL, 0f, 0f);



        Quaternion targetThighR = BindThighRRot * Quaternion.Euler(thighXR, 0f, 0f);

        Quaternion targetShinR = BindShinRRot * Quaternion.Euler(shinXR, 0f, 0f);



        // 4. 로컬 스케일 & 바운스 정렬

        _visualRoot.localScale = VisualBaseScale;

        float climbBob = Mathf.Abs(sinP) * 0.024f * _ladderMoveBlend;

        _visualRoot.localPosition = new Vector3(0f, VisualBasePosY + climbBob, 0.037f);



        // 5. 부드러운 본 보간 적용

        float blendSpeed = (_ladderAttachTimer > 0f) ? 22f : 16f;

        if (_boneSpine1 != null) _boneSpine1.localRotation = Quaternion.Slerp(_boneSpine1.localRotation, targetSpine1, dt * blendSpeed);

        if (_boneSpine2 != null) _boneSpine2.localRotation = Quaternion.Slerp(_boneSpine2.localRotation, targetSpine2, dt * blendSpeed);

        if (_boneHead != null) _boneHead.localRotation = Quaternion.Slerp(_boneHead.localRotation, targetHead, dt * blendSpeed);



        if (_boneShoulderL != null) _boneShoulderL.localRotation = Quaternion.Slerp(_boneShoulderL.localRotation, targetShL, dt * blendSpeed);

        if (_boneUpperArmL != null) _boneUpperArmL.localRotation = Quaternion.Slerp(_boneUpperArmL.localRotation, targetUpL, dt * blendSpeed);

        if (_boneForearmL != null) _boneForearmL.localRotation = Quaternion.Slerp(_boneForearmL.localRotation, targetFoL, dt * blendSpeed);



        if (_boneShoulderR != null) _boneShoulderR.localRotation = Quaternion.Slerp(_boneShoulderR.localRotation, targetShR, dt * blendSpeed);

        if (_boneUpperArmR != null) _boneUpperArmR.localRotation = Quaternion.Slerp(_boneUpperArmR.localRotation, targetUpR, dt * blendSpeed);

        if (_boneForearmR != null) _boneForearmR.localRotation = Quaternion.Slerp(_boneForearmR.localRotation, targetFoR, dt * blendSpeed);



        if (_boneThighL != null) _boneThighL.localRotation = Quaternion.Slerp(_boneThighL.localRotation, targetThighL, dt * blendSpeed);

        if (_boneShinL != null) _boneShinL.localRotation = Quaternion.Slerp(_boneShinL.localRotation, targetShinL, dt * blendSpeed);



        if (_boneThighR != null) _boneThighR.localRotation = Quaternion.Slerp(_boneThighR.localRotation, targetThighR, dt * blendSpeed);

        if (_boneShinR != null) _boneShinR.localRotation = Quaternion.Slerp(_boneShinR.localRotation, targetShinR, dt * blendSpeed);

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

        if (_characterController == null || _velocity.y > 0.05f || _isJumping || _isLaunched) return false;



        // 실제 발바닥 접지면 기준으로 구체 캐스팅 원점 산출

        Vector3 footPos = GetFootPosition();

        float r = Mathf.Max(_characterController.radius, edgeCheckRadius);

        Vector3 sphereCastOrigin = footPos + Vector3.up * (r + 0.05f);



        // 보조 접지는 발밑 바로 아래(최대 0.22m)만 탐색하여 허공 접지 및 조기 점프 리셋 원천 방지

        float castDist = Mathf.Min(edgeCheckDistance, 0.22f);



        int hitCount = Physics.SphereCastNonAlloc(

            sphereCastOrigin,

            r,

            Vector3.down,

            _edgeHitBuffer,

            castDist,

            Physics.AllLayers,

            QueryTriggerInteraction.Ignore

        );



        for (int i = 0; i < hitCount; i++)

        {

            var hit = _edgeHitBuffer[i];

            if (hit.collider == null) continue;

            if (hit.collider.gameObject == gameObject) continue;

            if (hit.collider.transform.IsChildOf(transform)) continue;

            if (IsOuterWallCollider(hit.collider)) continue; // 외곽 경계벽은 접지 판정에서 제외



            // 법선 벡터가 위쪽을 향하고 있고, 플레이어 발바닥이 충돌 지점 윗면과 같거나 위에 있어야 접지로 인정
            // 발바닥이 블록 상단보다 아래에 있는 상태(벽면 비비기)는 허공 접지 및 꼼수 생존 원천 차단
            if (hit.normal.y > 0.55f && footPos.y >= hit.point.y - 0.08f)
            {
                _lastGroundCollider = hit.collider;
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

            // 점프/발사 상승 중에는 속도를 꺾지 않고, 비정상적인 급강하 속도만 억제해 스폰 직후 점프 캔슬을 방지합니다.
            if (!_isJumping && !_isLaunched && _velocity.y < -2.5f)
            {
                _velocity.y = -2.5f;
            }

        }



        _timeSinceLastRespawn += Time.deltaTime;



        // 발사 상태는 정점 도달 시(하강 시작 시) 해제하여 하강 중 렛지 잡기 및 안전 착지 허용

        if (_isLaunched && _velocity.y <= 0f)

        {

            _isLaunched = false;

        }



        bool wasGrounded = _isGrounded;

        float preLandVelocityY = _velocity.y;

        bool carriedByPlatform = _carriedByPlatform;

        _carriedByPlatform = false;



        // 상승 중(_velocity.y > 0.05f)이거나 점프/발사 중에는 지면 접지 판정을 엄격히 배제 (공중 오판정 및 더블 점프 방지)

        bool isRising = _velocity.y > 0.05f;



        bool controllerGrounded = !isRising && _characterController.isGrounded;

        bool edgeGrounded = !isRising && CheckEdgeGrounded();

        // 부유 발판이 올라가는 프레임은 CharacterController 접지가 끊긴다. 직전 탑승이면 점프를 허용한다.

        bool platformGrounded = carriedByPlatform && !isRising && !_isJumping && !_isLaunched;

        _isGrounded = controllerGrounded || edgeGrounded || platformGrounded;

        if (!_isGrounded && _velocity.y > 0.1f)
            _lastGroundCollider = null;

        if (_isGrounded)
        {
            // 외곽 경계벽이나 몰딩 턱에 발을 걸치고 서 있는 경우 접지를 강제 해제하고 미끄러져 떨어지도록 처리
            Vector3 checkFoot = GetFootPosition() + Vector3.up * 0.15f;
            if (Physics.Raycast(checkFoot, Vector3.down, out RaycastHit wallCheckHit, 0.45f, Physics.AllLayers, QueryTriggerInteraction.Ignore))
            {
                if (IsOuterWallCollider(wallCheckHit.collider))
                {
                    _isGrounded = false;
                    _velocity.y = -6.0f; // 즉시 아래로 낙하
                    Vector3 slideDir = new Vector3(wallCheckHit.normal.x, 0f, wallCheckHit.normal.z).normalized;
                    if (slideDir.sqrMagnitude < 0.01f)
                    {
                        var sc = GameScene.I;
                        Vector3 center = (sc != null && sc.HasMapBounds) ? sc.MapBounds.center : Vector3.zero;
                        slideDir = (center - transform.position);
                        slideDir.y = 0f;
                        slideDir.Normalize();
                    }
                    _horizontalVelocity = slideDir * 6.0f;
                }
            }
        }

        if (_isGrounded)
        {
            if (_characterController != null) _characterController.stepOffset = _defaultStepOffset;
            ClearSmartLandingTarget();

            // 공중 체공 후 착지한 순간 바닥 먼지 이펙트 및 착지 완충 스쿼시 발동

            if (!wasGrounded && _airborneTimer > 0.08f && _respawnImmunityTimer <= 0f)

            {

                float impactIntensity = Mathf.Clamp01(Mathf.Abs(preLandVelocityY) / 14.0f);

                EmitJumpLandDustBurst(isLanding: true, impactIntensity: Mathf.Max(0.45f, impactIntensity));
                // 착지 사운드: 유저 클립 또는 Resources/Sounds/Player_Land 등록 시에만 재생 (어색한 먹는 소리 배제)
                if (landAudioClip != null)
                {
                    if (HSoundMng.I != null)
                    {
                        HSoundMng.I.PlayClipSafe(landAudioClip);
                        _lastLandSoundTime = Time.unscaledTime;
                    }
                }
                else if (HSoundMng.HasClip(SoundClipNames.PlayerLand))
                {
                    HSoundMng.PlayEffect(SoundClipNames.PlayerLand);
                    _lastLandSoundTime = Time.unscaledTime;
                }



                _landSquashTimer = 0.26f;

                _landImpactVelocity = Mathf.Abs(preLandVelocityY);

                _jumpLaunchTimer = 0f;

                _isDoubleJumpAction = false;

                _doubleJumpActionTimer = 0f;

            }



            _airborneTimer = 0f;

            _coyoteTimer = coyoteTime;

            _canDoubleJump = false; // 착지 시 2단 점프 리셋
            ResetUpdraftJumpState();

            _isJumping = false;     // 착지 시 점프 상태 해제

            _isLaunched = false;    // 착지 시 발사 상태 해제

            _isBounceJump = false;

            _isCatapultLaunch = false;  // 착지 시 슬라임/바운스 점프 상태 해제

            _canJumpCut = false;

            _launchedDurationTimer = 0f; // 착지 시 발사 타이머 리셋

            var standingNow = GetCurrentStandingPlatform();
            if (standingNow == null || standingNow.CurrentTrait != E_CardEffect.Conveyor)
                _conveyorBoostTimer = 0f;

            _updraftWindGlideTimer = 0f;

            if (_isSlimeDiving && _respawnImmunityTimer <= 0f)
            {
                _isSlimeDiving = false;
                _canSlimeDive = false;
                Vector3 diveDir = GetInputMoveDirection();
                if (diveDir.sqrMagnitude > 0.05f)
                    _horizontalVelocity = Vector3.Lerp(_horizontalVelocity, diveDir.normalized * Mathf.Max(moveSpeed * 0.85f, _horizontalVelocity.magnitude), 0.7f);
                if (HSoundMng.HasClip("Platform_Bounce"))
                    HSoundMng.PlayEffect("Platform_Bounce");
                HVfxManager.PlayBounceVfx(GetFootPosition(), isSuper: false);
                LaunchUpward(12.4f);
                return;
            }
            _canSlimeDive = false;
            _isSlimeDiving = false;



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
            if (_characterController != null) _characterController.stepOffset = 0f; // 공중/낙하 중 벽면 턱 걸침 원천 차단
            _airborneTimer += Time.deltaTime;
            _coyoteTimer -= Time.deltaTime;
            _groundedDurationOnCurrentPlatform = 0f;
        }



        if (_jumpBufferTimer > 0f)

            _jumpBufferTimer -= Time.deltaTime;

        if (_updraftGlideTimer > 0f)
            _updraftGlideTimer -= Time.deltaTime;
        if (_updraftJumpSuppressedTimer > 0f)
            _updraftJumpSuppressedTimer -= Time.deltaTime;
        if (_updraftWindGlideTimer > 0f)
            _updraftWindGlideTimer = Mathf.Max(0f, _updraftWindGlideTimer - Time.deltaTime);

        if (_vineRegrabCooldown > 0f)
            _vineRegrabCooldown = Mathf.Max(0f, _vineRegrabCooldown - Time.deltaTime);
        if (_amberHitInvulnTimer > 0f)
            _amberHitInvulnTimer = Mathf.Max(0f, _amberHitInvulnTimer - Time.deltaTime);
        TickBuffVisual(ref _amberShieldTimer, _amberShieldVisual, 70f, Time.deltaTime);
        TickBuffVisual(ref _purifyWindTimer, _purifyWindVisual, 115f, Time.deltaTime);
        if (_airDashChargeTimer > 0f)
        {
            _airDashChargeTimer -= Time.deltaTime;
            if (_airDashChargeTimer <= 0f) _airDashCharges = 0;
        }
        if (_amberChargeReadyTimer > 0f)
        {
            _amberChargeReadyTimer -= Time.deltaTime;
            if (_amberChargeReadyTimer <= 0f) _amberChargesLeft = 0;
        }
        if (_amberChargeTimer > 0f)
            _amberChargeTimer = Mathf.Max(0f, _amberChargeTimer - Time.deltaTime);
        if (_airBurstTimer > 0f)
        {
            _airBurstTimer -= Time.deltaTime;
            if (_airBurstTimer <= 0f && !_isGrounded)
                _horizontalVelocity = Vector3.ClampMagnitude(_horizontalVelocity, moveSpeed);
        }

    }



    private void UpdateSafeCheckpoint()

    {

        var platform = GetCurrentStandingPlatform();



        // 1. 발판이 없거나 정적 지형(시작 광장 바닥 등)에 서 있는 경우
        if (platform == null)
        {
            Vector3 checkFoot = GetFootPosition() + Vector3.up * 0.15f;
            if (Physics.Raycast(checkFoot, Vector3.down, out RaycastHit hit, 0.45f, Physics.AllLayers, QueryTriggerInteraction.Ignore))
            {
                if (IsOuterWallCollider(hit.collider))
                    return; // 외벽 위는 절대 체크포인트로 기록하지 않음
            }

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



        if (platform != _lastStandingPlatform && _respawnImmunityTimer <= 0f && !_isDying && Time.timeSinceLevelLoad > 0.3f)
        {
            bool hasImmediateLaunchTrait = platform.HasTrait &&
                (platform.CurrentTrait == E_CardEffect.Jump ||
                 platform.CurrentTrait == E_CardEffect.SuperBounce ||
                 platform.CurrentTrait == E_CardEffect.Teleport ||
                 platform.CurrentTrait == E_CardEffect.Catapult);
            if (!hasImmediateLaunchTrait
                && Time.unscaledTime - _lastLandSoundTime > 0.25f
                && Time.unscaledTime - _lastPlatformStepSoundTime > 0.25f)
            {
                HSoundMng.PlayEffectIfExists(SoundClipNames.PlatformStep);
                _lastPlatformStepSoundTime = Time.unscaledTime;
            }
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
        if (isJumpInputBlocked)
        {
            bool triedJump = _mobileJumpPressedThisFrame;
            _mobileJumpPressedThisFrame = false;
            _mobileJumpReleasedThisFrame = false;
            _mobileJumpHeld = false;
            _jumpBufferTimer = 0f;
            var blockedKb = Keyboard.current;
            if (blockedKb != null && blockedKb.spaceKey.wasPressedThisFrame)
                triedJump = true;
            if (triedJump)
                HStage1InteractiveTutorial.NotifyBlockedAction("jump");
            return;
        }

        // 키보드 스페이스바 및 모바일 점프/상호작용 버튼 입력 통합 감지

        bool jumpPressed = _mobileJumpPressedThisFrame;

        bool jumpReleased = _mobileJumpReleasedThisFrame;

        _mobileJumpPressedThisFrame = false;

        _mobileJumpReleasedThisFrame = false;



        var kb = Keyboard.current;

        if (kb != null)

        {

            jumpPressed |= kb.spaceKey.wasPressedThisFrame;

            jumpReleased |= kb.spaceKey.wasReleasedThisFrame;

        }



        // 가변 점프 (Jump Cut): 일반 점프에서 점프 키를 짧게 뗐을 때만 상승 속도를 즉시 완화

        // 점프대/발사대로 사출된 상태(_isLaunched)에서는 스페이스를 떼도 도약력이 절대 상쇄되지 않음!

        if (jumpCutMultiplier < 0.99f && jumpReleased && _canJumpCut && !_isLaunched && _velocity.y > 0f && !_isGrounded)

        {

            _velocity.y *= jumpCutMultiplier;

            _canJumpCut = false;

        }



        if (jumpPressed)

        {

            _lastJumpPressTime = Time.time;

            _jumpBufferTimer = jumpBufferTime;

            if (PuzzleInteractableObject.TryHandleActiveTraitJumpInput(this))
            {
                _jumpBufferTimer = 0f;
                return;
            }

            bool nearVine = CanGrabVine && HForestVineGrip.IsGrabbableVineNear(transform.position + Vector3.up * 1.45f, 3.1f);
            if (_canSlimeDive && !_isGrounded && !_isLedgeClimbing && !_isHangingOnVine && !nearVine)
            {
                TriggerSlimeDive();
                _jumpBufferTimer = 0f;
                return;
            }

            if (!nearVine && (TryAmberCharge() || TryAirDash()))
            {
                _jumpBufferTimer = 0f;
                return;
            }

        }



        // 점프 및 렛지 상호작용 실행 판정

        if (_jumpBufferTimer > 0f || (jumpPressed && !_isGrounded) || (_mobileJumpHeld && _hasLedgeTarget && !_isGrounded && _velocity.y <= 0.5f))

        {

            // 1. 지면 또는 코요테 타임 구간에서의 정규 점프

            // 점프 상승 중이거나 점프대 발사 중(_isLaunched)일 때는 지면 점프 발동 금지!

            if (_jumpBufferTimer > 0f && _coyoteTimer > 0f && !_isJumping && !_isLaunched && _velocity.y <= 0.05f)

            {

                ExecuteJump(jumpHeight);

                return;

            }







            // 2. 공중에서 렛지 오르기(상호작용) 판정
            // 단, 점프대 발사 중이거나 고속 상승 중(_velocity.y > 3.5f)이거나 잡을 수 있는 덩굴이 바로 근처에 있을 때는 렛지 가로채기 제외
            bool nearGrabbableVine = CanGrabVine && HForestVineGrip.IsGrabbableVineNear(transform.position + Vector3.up * 1.45f, 3.1f);
            if (!nearGrabbableVine && (jumpPressed || _mobileJumpHeld || _jumpBufferTimer > 0f) && !_isGrounded && !_isLedgeClimbing && !_isLaunched && _velocity.y <= 3.5f)

            {

                bool hasFreshLedge = TryDetectLedge(out Vector3 freshClimbTarget, out Vector3 freshLedgeEdge, out Vector3 freshWallNormal, out Transform freshLedgePlatform);

                if (hasFreshLedge && IsValidLedgeClimbTarget(freshClimbTarget, freshLedgeEdge, freshLedgePlatform, 3.5f))

                {

                    _hasLedgeTarget = true;

                    _currentClimbTargetPos = freshClimbTarget;

                    _currentLedgeEdgePos = freshLedgeEdge;

                    _currentLedgeWallNormal = freshWallNormal;

                    _currentLedgePlatform = freshLedgePlatform;

                    _jumpBufferTimer = 0f;

                    StartLedgeClimb(freshClimbTarget, freshLedgeEdge, freshWallNormal, freshLedgePlatform);

                    return;

                }

                else if (_hasLedgeTarget)

                {

                    // 직전 프레임 감지 결과를 쓸 때는 TryDetectLedge 실패 시 out 초기화로 오염되지 않았고 손이 닿는 거리(2.2m 이내)일 때만 허용

                    if (IsValidLedgeClimbTarget(_currentClimbTargetPos, _currentLedgeEdgePos, _currentLedgePlatform, 2.2f))

                    {

                        _jumpBufferTimer = 0f;

                        StartLedgeClimb(_currentClimbTargetPos, _currentLedgeEdgePos, _currentLedgeWallNormal, _currentLedgePlatform);

                        return;

                    }

                    ClearLedgeTarget();

                }

            }



            // 3. 더블 점프 (카드 효과) 또는 하피 돌개바람(Updraft) 활공 중 점프
            bool canUpdraftGlideJump = !_isGrounded && !_isLedgeClimbing &&
                _updraftGlideTimer > 0f && !_hasUsedUpdraftJump;

            if (_jumpBufferTimer > 0f && (_canDoubleJump || canUpdraftGlideJump))
            {
                bool useDoubleJumpCard = _canDoubleJump;
                float airJumpH = useDoubleJumpCard ? jumpHeight * 0.95f : jumpHeight;
                ExecuteJump(airJumpH, isDoubleJump: true);

                if (useDoubleJumpCard)
                    _canDoubleJump = false;
                else
                {
                    _hasUsedUpdraftJump = true;
                    _updraftJumpSuppressedTimer = 0.38f;
                    _updraftWindGlideTimer = 1.65f;
                }

                _jumpBufferTimer = 0f;
            }

        }

    }







    /// <summary>
    /// 잡을 수 있는 턱 위치에 피그마 UI 프레임+아이콘 기반 3D 월드 버튼 프롬프트 배지를 생성합니다.
    /// </summary>
    private void CreateLedgePromptUI()
    {
        if (_ledgePromptObj != null) return;

        _ledgePromptObj = new GameObject("WorldLedgePromptUI", typeof(RectTransform), typeof(Canvas));
        _ledgePromptObj.transform.SetParent(null, false);

        var canvas = _ledgePromptObj.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingOrder = 40;

        var rootRect = _ledgePromptObj.GetComponent<RectTransform>();
        rootRect.sizeDelta = new Vector2(244f, 42f);
        rootRect.localScale = Vector3.one * 0.0115f;

        var badgeObj = new GameObject("BadgeBg", typeof(RectTransform), typeof(UnityEngine.UI.Image));
        badgeObj.transform.SetParent(_ledgePromptObj.transform, false);
        var badgeRect = badgeObj.GetComponent<RectTransform>();
        badgeRect.anchorMin = Vector2.zero;
        badgeRect.anchorMax = Vector2.one;
        badgeRect.offsetMin = Vector2.zero;
        badgeRect.offsetMax = Vector2.zero;

        var bgImg = badgeObj.GetComponent<UnityEngine.UI.Image>();
        var promptSpr = Resources.Load<Sprite>("UI/Tutorial/Tut_WorldPrompt_Badge") ?? Resources.Load<Sprite>("UI/Tutorial/Tut_TargetBadge_Bg");
        if (promptSpr != null)
        {
            bgImg.sprite = promptSpr;
            bgImg.type = UnityEngine.UI.Image.Type.Sliced;
            bgImg.color = Color.white;
        }
        else
        {
            bgImg.color = new Color(0.07f, 0.05f, 0.11f, 0.95f);
        }
        bgImg.raycastTarget = false;

        var iconSpr = Resources.Load<Sprite>("UI/icon_jump_action");
        if (iconSpr != null)
        {
            var iconObj = new GameObject("JumpIcon", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            iconObj.transform.SetParent(badgeObj.transform, false);
            var ir = iconObj.GetComponent<RectTransform>();
            ir.anchorMin = new Vector2(0f, 0.5f);
            ir.anchorMax = new Vector2(0f, 0.5f);
            ir.pivot = new Vector2(0f, 0.5f);
            ir.anchoredPosition = new Vector2(14f, 0f);
            ir.sizeDelta = new Vector2(24f, 24f);
            var iImg = iconObj.GetComponent<UnityEngine.UI.Image>();
            iImg.sprite = iconSpr;
            iImg.preserveAspect = true;
            iImg.color = new Color(0.98f, 0.85f, 0.45f, 1f);
            iImg.raycastTarget = false;
        }

        var txtObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        txtObj.transform.SetParent(badgeObj.transform, false);
        var tr = txtObj.GetComponent<RectTransform>();
        tr.anchorMin = Vector2.zero;
        tr.anchorMax = Vector2.one;
        tr.offsetMin = new Vector2(iconSpr != null ? 42f : 14f, 4f);
        tr.offsetMax = new Vector2(-14f, -4f);

        var tmp = txtObj.GetComponent<TextMeshProUGUI>();
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.enableAutoSizing = true;
        tmp.fontSizeMin = 13f;
        tmp.fontSizeMax = 16.5f;
        tmp.richText = true;
        tmp.text = "<b><color=#F3C969>점프 / SPACE</color>  <color=#FFF8E7>오르기</color></b>";
        tmp.raycastTarget = false;

        var font = Resources.Load<TMP_FontAsset>("Fonts/Malgun_Clean_SDF");
        if (font == null) font = Resources.Load<TMP_FontAsset>("Fonts & Materials/Maplestory Bold SDF");
        if (font != null) tmp.font = font;

        _ledgePromptText = tmp;
        _ledgePromptObj.SetActive(false);
    }



    /// <summary>

    /// 플레이어 주변의 기어오를 수 있는 턱(Ledge)을 매 프레임 감지하고,

    /// 발견 시 3D 버튼 프롬프트를 띄우며, 전방 이동 중일 경우 알아서 기어오르도록 유도합니다.

    /// </summary>

    private void UpdateLedgeDetectionAndPrompt()

    {

        if (_isLedgeClimbing)

        {

            if (_ledgePromptObj != null && _ledgePromptObj.activeSelf)

                _ledgePromptObj.SetActive(false);

            _hasLedgeTarget = false;

            _ledgeForwardHoldTimer = 0f;

            return;

        }



        // [오작동 원천 차단] 지상에 접지해 있거나 고속 상승 중이거나 잡을 수 있는 덩굴 근처일 때는 렛지 감지 및 프롬프트를 전면 숨김
        bool nearGrabbableVine = CanGrabVine && HForestVineGrip.IsGrabbableVineNear(transform.position + Vector3.up * 1.45f, 3.1f);
        if (_isGrounded || _velocity.y > 3.5f || _isLaunched || nearGrabbableVine)

        {

            _hasLedgeTarget = false;

            _ledgeForwardHoldTimer = 0f;

            if (_ledgePromptObj != null && _ledgePromptObj.activeSelf)

                _ledgePromptObj.SetActive(false);

            return;

        }



        bool ledgeDetected = TryDetectLedge(out Vector3 climbTarget, out Vector3 ledgeEdge, out Vector3 wallNormal, out Transform ledgePlatform);



        if (ledgeDetected)

        {

            _hasLedgeTarget = true;

            _currentClimbTargetPos = climbTarget;

            _currentLedgeEdgePos = ledgeEdge;

            _currentLedgeWallNormal = wallNormal;

            _currentLedgePlatform = ledgePlatform;



            // 3D 프롬프트 표시 (턱 모서리 위 0.45m 상공에서 부드러운 둥둥 호버링)

            if (_ledgePromptObj == null) CreateLedgePromptUI();

            if (_ledgePromptObj != null)

            {

                _ledgePromptObj.SetActive(true);

                float hoverBob = Mathf.Sin(Time.time * 7.0f) * 0.08f;

                _ledgePromptObj.transform.position = ledgeEdge + Vector3.up * (0.45f + hoverBob);

            }



            // [편의 기능] 공중에서 벽을 향해 전진(W/방향키)을 0.12초 이상 지속 입력할 때만 자연스럽게 자동 기어오름.

            // 점프 상승 중에는 자동 오르기가 도약을 끊지 않는다. 정점을 지나 떨어질 때부터 다시 센다.

            if (autoClimbOnMoveForward)

            {

                Vector3 moveDir = GetInputMoveDirection();

                bool isPushingTowardWall = moveDir.sqrMagnitude > 0.05f && Vector3.Dot(moveDir, -wallNormal) > 0.20f;

                bool risingFromJump = _velocity.y > 1.2f;



                if (isPushingTowardWall && !risingFromJump)

                {

                    _ledgeForwardHoldTimer += Time.deltaTime;

                    if (_ledgeForwardHoldTimer >= 0.04f)

                    {

                        StartLedgeClimb(climbTarget, ledgeEdge, wallNormal, ledgePlatform);

                    }

                }

                else if (!isPushingTowardWall)

                {

                    _ledgeForwardHoldTimer = 0f;

                }

            }

        }

        else

        {

            _hasLedgeTarget = false;

            _currentLedgePlatform = null;

            _ledgeForwardHoldTimer = 0f;

            if (_ledgePromptObj != null && _ledgePromptObj.activeSelf)

            {

                _ledgePromptObj.SetActive(false);

            }

        }

    }



    /// <summary>

    /// 전방에 기어오를 수 있는 렛지(발판 턱/모서리)가 있는지 다각도로 감지합니다.

    /// 공중 체공 중 손이 닿는 높이의 턱만 정밀 감지하며, 지상에서는 작동하지 않습니다.

    /// </summary>

    private bool TryDetectLedge(out Vector3 climbTargetPos, out Vector3 ledgeEdgePos, out Vector3 wallNormal, out Transform ledgePlatform)

    {

        climbTargetPos = Vector3.zero;

        ledgeEdgePos = Vector3.zero;

        wallNormal = Vector3.forward;

        ledgePlatform = null;



        // 1. 지상에 서 있거나 급강하 중이거나 발사/고속 상승 중일 때는 렛지 감지 비활성화 (오발동 방지)

        if (_isGrounded || _velocity.y < -20.0f || _velocity.y > 3.5f || _isLaunched)

            return false;



        Vector3 footPos = GetFootPosition();

        Vector3 forward = transform.forward;

        if (forward.sqrMagnitude < 0.01f) forward = Vector3.forward;



        // 2. 발바닥 위 0.55m ~ 2.05m (다중 높이)에서 전방 수직 벽면 탐색

        bool foundWall = false;

        RaycastHit bestWallHit = default;

        float minWallDist = float.MaxValue;



        for (int i = 0; i < LedgeSampleHeights.Length; i++)

        {

            Vector3 origin = footPos + Vector3.up * LedgeSampleHeights[i];

            int hitCount = Physics.RaycastNonAlloc(origin, forward, _ledgeWallHitBuffer, ledgeGrabForwardDistance, Physics.AllLayers, QueryTriggerInteraction.Ignore);

            for (int k = 0; k < hitCount; k++)

            {

                var hit = _ledgeWallHitBuffer[k];

                if (hit.collider == null || hit.collider.gameObject == gameObject || hit.collider.transform.IsChildOf(transform))
                    continue;

                if (IsOuterWallCollider(hit.collider))
                    continue;



                // 수직에 가까운 벽면만 인정 (경사면/평지 제외, normal.y가 거의 0)

                if (Mathf.Abs(hit.normal.y) > 0.25f) continue;



                // 벽과 플레이어가 대향하고 있는지 확인 (대각선 조이스틱 진입 허용, 등지고 있는 경우 제외)

                Vector3 flatNormal = new Vector3(hit.normal.x, 0f, hit.normal.z).normalized;

                if (Vector3.Dot(forward, -flatNormal) < 0.20f) continue;



                if (hit.distance < minWallDist)

                {

                    minWallDist = hit.distance;

                    bestWallHit = hit;

                    foundWall = true;

                }

            }

        }



        if (!foundWall) return false;



        Vector3 bestWallNormal = new Vector3(bestWallHit.normal.x, 0f, bestWallHit.normal.z).normalized;



        // 3. 벽면에서 발판 안쪽으로 0.35m 지점의 상공에서 아래로 캐스팅하여 디딜 수 있는 상단 표면 탐색

        Vector3 checkAbove = bestWallHit.point - bestWallNormal * 0.35f + Vector3.up * (ledgeGrabMaxHeight + 0.4f);

        float castDistance = (ledgeGrabMaxHeight - ledgeGrabMinHeight) + 1.0f;



        if (!Physics.Raycast(checkAbove, Vector3.down, out RaycastHit ledgeHit, castDistance, Physics.AllLayers, QueryTriggerInteraction.Ignore))

            return false;



        // 윗면이 수평에 가깝고(normal.y > 0.65f) 자신 또는 자식 콜라이더가 아닌지 검사
        if (ledgeHit.collider == null || ledgeHit.collider.gameObject == gameObject || ledgeHit.collider.transform.IsChildOf(transform))
            return false;

        if (ledgeHit.normal.y < 0.65f) return false;

        // 외곽 경계벽이나 몰딩 턱은 절대 매달리거나 오를 수 없음
        if (IsOuterWallCollider(bestWallHit.collider) || IsOuterWallCollider(ledgeHit.collider))
            return false;

        // 퍼즐 발판, 이동 블록, 기둥, 사다리가 아닌 일반 맵 장식/구조물은 렛지 제외
        if (ledgeHit.collider.GetComponentInParent<PuzzleInteractableObject>() == null &&
            ledgeHit.collider.GetComponentInParent<HMovingBlock>() == null &&
            ledgeHit.collider.GetComponentInParent<HPillar>() == null &&
            ledgeHit.collider.GetComponentInParent<HLadder>() == null)
            return false;



        float ledgeHeightAboveFoot = ledgeHit.point.y - footPos.y;

        if (ledgeHeightAboveFoot < ledgeGrabMinHeight || ledgeHeightAboveFoot > ledgeGrabMaxHeight)

            return false;



        // 4. 캐릭터 중심 높이와 착지 위치 계산 (★발판 파묻힘/끼임 원천 해결★)

        // 캐릭터의 CharacterController height는 2.0m, 발바닥은 position.y - 1.0m 이므로

        // 캐릭터 중심 높이는 발판 윗면(ledgeHit.point.y) + (height * 0.5f) + 0.03f 여유분

        float charHalfHeight = _characterController != null ? (_characterController.height * 0.5f - _characterController.center.y) : 1.0f;

        float standingY = ledgeHit.point.y + charHalfHeight + 0.03f;



        // 착지 수평 위치: 벽면에서 발판 안쪽으로 0.45m 들어간 위치

        Vector3 landPos = new Vector3(bestWallHit.point.x, standingY, bestWallHit.point.z) - bestWallNormal * 0.45f;



        // 5. 착지 위치에 충분한 서 있을 공간(머리 위/천장 캡슐 여유)이 있는지 검사 (끼임 방지)

        float charRadius = _characterController != null ? _characterController.radius : 0.5f;

        Vector3 capBottom = landPos + Vector3.up * (charRadius * 0.8f);

        Vector3 capTop = landPos + Vector3.up * (charHalfHeight * 2.0f - charRadius * 0.8f);



        int overlapCount = Physics.OverlapCapsuleNonAlloc(capBottom, capTop, charRadius * 0.85f, _overlapColliderBuffer, Physics.AllLayers, QueryTriggerInteraction.Ignore);

        for (int i = 0; i < overlapCount; i++)

        {

            var col = _overlapColliderBuffer[i];

            if (col != null && col.gameObject != gameObject && !col.transform.IsChildOf(transform))

            {

                // 천장이 막혀 있거나 장애물 콜라이더가 서 있는 공간을 침범하면 오르지 않음

                return false;

            }

        }



        // 턱 모서리 지점, 벽 법선, 대상 플랫폼 트랜스폼 (이동 블록 추적용)

        ledgeEdgePos = new Vector3(bestWallHit.point.x, ledgeHit.point.y, bestWallHit.point.z);

        climbTargetPos = landPos;

        wallNormal = bestWallNormal;

        ledgePlatform = ledgeHit.collider.transform;

        return true;

    }



    /// <summary>

    /// 안전하게 렛지 오르기 코루틴을 시작합니다.

    /// </summary>

    private static bool IsFiniteVector(Vector3 value)
    {
        return !float.IsNaN(value.x) && !float.IsInfinity(value.x) &&
               !float.IsNaN(value.y) && !float.IsInfinity(value.y) &&
               !float.IsNaN(value.z) && !float.IsInfinity(value.z);
    }

    private bool IsValidLedgeClimbTarget(Vector3 targetPos, Vector3 ledgeEdge, Transform targetPlatform, float maxFootDistance)
    {
        if (!IsFiniteVector(targetPos) || !IsFiniteVector(ledgeEdge)) return false;
        if (targetPlatform == null || !targetPlatform.gameObject.activeInHierarchy) return false;
        if ((ledgeEdge - GetFootPosition()).sqrMagnitude > maxFootDistance * maxFootDistance) return false;
        if ((targetPos - ledgeEdge).sqrMagnitude > 9.0f) return false;
        return true;
    }

    private void ClearLedgeTarget()
    {
        _hasLedgeTarget = false;
        _currentClimbTargetPos = Vector3.zero;
        _currentLedgeEdgePos = Vector3.zero;
        _currentLedgeWallNormal = Vector3.forward;
        _currentLedgePlatform = null;
        if (_ledgePromptObj != null && _ledgePromptObj.activeSelf)
            _ledgePromptObj.SetActive(false);
    }

    private void StartLedgeClimb(Vector3 targetPos, Vector3 ledgeEdge, Vector3 wallNormal, Transform targetPlatform = null)

    {

        if (_isLedgeClimbing) return;

        if (!IsValidLedgeClimbTarget(targetPos, ledgeEdge, targetPlatform, 3.5f))

        {

            ClearLedgeTarget();

            return;

        }

        if (_ledgeClimbCoroutine != null)

        {

            StopCoroutine(_ledgeClimbCoroutine);

        }

        _jumpBufferTimer = 0f;

        HSoundMng.PlayEffectIfExists(SoundClipNames.PlayerClimb);

        _ledgeClimbCoroutine = StartCoroutine(LedgeClimbRoutine(targetPos, ledgeEdge, wallNormal, targetPlatform));

    }



    /// <summary>

    /// 렛지 오르기 동작을 안전하게 강제 취소하고 스케일/물리 상태를 원상 복구합니다.

    /// </summary>

    private void CancelLedgeClimb()

    {

        if (_ladderDismountCoroutine != null)

        {

            StopCoroutine(_ladderDismountCoroutine);

            _ladderDismountCoroutine = null;

        }

        if (_ledgeClimbCoroutine != null)

        {

            StopCoroutine(_ledgeClimbCoroutine);

            _ledgeClimbCoroutine = null;

        }

        _isLedgeClimbing = false;

        _climbAnimStage = 0;

        _climbAnimProgress = 0f;

        _hasLedgeTarget = false;

        _currentLedgePlatform = null;

        _ledgeForwardHoldTimer = 0f;

        _isJumping = false;

        _isLaunched = false;

        _canJumpCut = false;

        transform.localScale = _originalLocalScale;

        transform.rotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);

        if (_characterController != null) _characterController.enabled = true;

        if (_ledgePromptObj != null) _ledgePromptObj.SetActive(false);

    }



    /// <summary>

    /// 턱을 양손으로 짚고 매달린 후, 몸을 끌어올려 안전하게 착지하는 자연스러운 파쿠르 렛지 클라임 연출.

    /// 발판 내부 파묻힘이나 끼임이 전혀 발생하지 않도록 안착 높이와 안전 호(Arc)를 정밀 보장합니다.

    /// </summary>

    private static void EvaluateLedgeWorldTransforms(
        Transform targetPlatform,
        Vector3 localEdge,
        Vector3 localNormal,
        Vector3 fallbackTargetPos,
        Vector3 fallbackEdge,
        Vector3 fallbackNormal,
        float charHalfHeight,
        out Vector3 hangPos,
        out Vector3 targetPos,
        out Quaternion targetRot)
    {
        Vector3 liveEdge = targetPlatform != null ? targetPlatform.TransformPoint(localEdge) : fallbackEdge;
        Vector3 liveNormal = targetPlatform != null ? targetPlatform.TransformDirection(localNormal) : fallbackNormal;
        liveNormal.y = 0f;
        if (liveNormal.sqrMagnitude < 0.0001f)
            liveNormal = fallbackNormal;
        else
            liveNormal.Normalize();

        hangPos = liveEdge + liveNormal * 0.42f;
        hangPos.y = liveEdge.y + charHalfHeight - 1.25f;

        if (targetPlatform != null)
        {
            targetPos = liveEdge - liveNormal * 0.45f;
            targetPos.y = liveEdge.y + charHalfHeight + 0.03f;
        }
        else
        {
            targetPos = fallbackTargetPos;
        }

        targetRot = Quaternion.LookRotation(-liveNormal, Vector3.up);
    }

    private IEnumerator LedgeClimbRoutine(Vector3 targetPos, Vector3 ledgeEdge, Vector3 wallNormal, Transform targetPlatform = null)

    {

        _isLedgeClimbing = true;

        _climbAnimStage = 1;

        _climbAnimProgress = 0f;

        _hasLedgeTarget = false;

        _currentLedgePlatform = null;

        _ledgeForwardHoldTimer = 0f;

        if (_characterController != null) _characterController.enabled = false;

        _velocity = Vector3.zero;

        _horizontalVelocity = Vector3.zero;

        _externalVelocity = Vector3.zero;

        if (_ledgePromptObj != null) _ledgePromptObj.SetActive(false);



        Vector3 startPos = transform.position;

        Vector3 baseScale = _originalLocalScale;

        Quaternion startRot = transform.rotation;



        // 1단계 목표: 턱 모서리 바로 바깥 매달리는 위치 (Hang)

        // 벽면 바깥쪽으로 캐릭터 반지름만큼(0.42m) 떨어지고, 머리/손이 턱 모서리에 걸치는 높이

        float charHalfHeight = _characterController != null ? (_characterController.height * 0.5f - _characterController.center.y) : 1.0f;

        // 이동/부유/회전 발판에서도 렛지 오르기 도중 발판이 이동할 수 있으므로 로컬 기준점을 저장해 매 프레임 추적
        bool hadPlatform = targetPlatform != null;
        Vector3 localEdge = targetPlatform != null ? targetPlatform.InverseTransformPoint(ledgeEdge) : Vector3.zero;
        Vector3 localNormal = targetPlatform != null ? targetPlatform.InverseTransformDirection(wallNormal) : Vector3.zero;
        bool completedNormally = false;



        try

        {

            // 1단계: 벽 턱으로 손을 뻗어 매달리는 동작 (Hang) - 약 0.10초

            _climbAnimStage = 1;

            _climbAnimProgress = 0f;

            float hangDuration = ledgeClimbDuration * 0.22f;

            float elapsed = 0f;



            while (elapsed < hangDuration)

            {

                if (hadPlatform && (targetPlatform == null || !targetPlatform.gameObject.activeInHierarchy)) yield break;

                elapsed += Time.deltaTime;

                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / hangDuration));

                _climbAnimProgress = t;

                EvaluateLedgeWorldTransforms(targetPlatform, localEdge, localNormal, targetPos, ledgeEdge, wallNormal, charHalfHeight,
                    out Vector3 liveHangPos, out _, out Quaternion liveTargetRot);

                transform.position = Vector3.Lerp(startPos, liveHangPos, t);

                transform.rotation = Quaternion.Slerp(startRot, liveTargetRot, t * 1.5f);



                // 매달려 살짝 팽팽하게 늘어난 텐션 스케일

                float stretch = Mathf.Sin(t * Mathf.PI * 0.5f) * 0.06f;

                transform.localScale = new Vector3(baseScale.x * (1f - stretch * 0.5f), baseScale.y * (1f + stretch), baseScale.z * (1f - stretch * 0.5f));

                yield return null;

            }



            // 2단계: 양손으로 턱을 짚고 몸을 당겨 올리는 포물선(Arc) 궤적 + 앞으로 숙여지는 모션 - 약 0.22초

            _climbAnimStage = 2;

            _climbAnimProgress = 0f;

            float vaultDuration = ledgeClimbDuration * 0.56f;

            elapsed = 0f;



            while (elapsed < vaultDuration)

            {

                if (hadPlatform && (targetPlatform == null || !targetPlatform.gameObject.activeInHierarchy)) yield break;

                elapsed += Time.deltaTime;

                float t = Mathf.Clamp01(elapsed / vaultDuration);

                _climbAnimProgress = t;

                EvaluateLedgeWorldTransforms(targetPlatform, localEdge, localNormal, targetPos, ledgeEdge, wallNormal, charHalfHeight,
                    out Vector3 liveHangPos, out Vector3 liveTargetPos, out Quaternion liveTargetRot);

                // 호(Arc)의 정점 높이를 목표 착지 높이보다 +0.22m 더 높게 설정하여 발판 콜라이더 침범 원천 차단
                Vector3 liveVaultApexPos = (liveHangPos + liveTargetPos) * 0.5f + Vector3.up * 0.22f;



                // 2차 베지어 곡선으로 위쪽으로 둥글게 호를 그리며 턱 너머로 안전하게 넘어감

                Vector3 m1 = Vector3.Lerp(liveHangPos, liveVaultApexPos, t);

                Vector3 m2 = Vector3.Lerp(liveVaultApexPos, liveTargetPos, t);

                transform.position = Vector3.Lerp(m1, m2, t);



                // 앞으로 살짝 숙여지는 피치 틸트 연출 (최대 14도)

                float tiltAngle = Mathf.Sin(t * Mathf.PI) * 14.0f;

                transform.rotation = liveTargetRot * Quaternion.Euler(tiltAngle, 0f, 0f);



                // 올라탈 때의 스케일 수축

                float vaultSquash = Mathf.Sin(t * Mathf.PI) * 0.08f;

                transform.localScale = new Vector3(baseScale.x * (1f + vaultSquash * 0.5f), baseScale.y * (1f - vaultSquash), baseScale.z * (1f + vaultSquash * 0.5f));

                yield return null;

            }



            // 3단계: 발판 위 안전 안착 및 복귀 - 약 0.10초

            _climbAnimStage = 3;

            _climbAnimProgress = 0f;

            float settleDuration = ledgeClimbDuration * 0.22f;

            elapsed = 0f;



            while (elapsed < settleDuration)

            {

                if (hadPlatform && (targetPlatform == null || !targetPlatform.gameObject.activeInHierarchy)) yield break;

                elapsed += Time.deltaTime;

                float t = Mathf.Clamp01(elapsed / settleDuration);

                _climbAnimProgress = t;

                EvaluateLedgeWorldTransforms(targetPlatform, localEdge, localNormal, targetPos, ledgeEdge, wallNormal, charHalfHeight,
                    out _, out Vector3 liveTargetPos, out Quaternion liveTargetRot);

                transform.position = liveTargetPos;

                transform.rotation = liveTargetRot;



                // 착지 스쿼시 후 복원

                float landSquash = Mathf.Sin((1f - t) * Mathf.PI * 0.5f) * 0.10f;

                transform.localScale = new Vector3(baseScale.x * (1f + landSquash * 0.4f), baseScale.y * (1f - landSquash), baseScale.z * (1f + landSquash * 0.4f));

                yield return null;

            }

            completedNormally = true;

        }

        finally

        {

            // [안전 복원] 정상 완료 시에만 발판의 현재 위치에 맞춰 착지 동기화 (강제 취소/사망 시 원위치 텔레포트 방지)
            if (completedNormally)
            {
                EvaluateLedgeWorldTransforms(targetPlatform, localEdge, localNormal, targetPos, ledgeEdge, wallNormal, charHalfHeight,
                    out _, out Vector3 finalTargetPos, out Quaternion finalTargetRot);

                transform.position = finalTargetPos;

                transform.rotation = finalTargetRot;

                _isGrounded = true;

                _carriedByPlatform = targetPlatform != null;

                _coyoteTimer = coyoteTime;

                if (targetPlatform != null)
                {
                    var standingPlatform = targetPlatform.GetComponentInParent<PuzzleInteractableObject>();
                    if (standingPlatform != null)
                        _lastStandingPlatform = standingPlatform;
                }
            }

            transform.localScale = baseScale;



            if (_characterController != null)

            {

                _characterController.enabled = true;

            }

            if (completedNormally)
            {
                Physics.SyncTransforms();
            }

            _velocity = Vector3.zero;

            _horizontalVelocity = Vector3.zero;

            _externalVelocity = Vector3.zero;

            _isJumping = false;

            _isLaunched = false;

            _canJumpCut = false;

            _isLedgeClimbing = false;

            _climbAnimStage = 0;

            _climbAnimProgress = 0f;

            _hasLedgeTarget = false;

            _currentLedgePlatform = null;

            _ledgeClimbCoroutine = null;

        }

    }



    /// <summary>

    /// 현재 조작 입력(PlayerInputs 또는 키보드)을 쿼터뷰 카메라 기준으로 변환한 정규화 수평 이동 방향을 반환합니다.

    /// </summary>

    public Vector3 GetInputMoveDirection()

    {
        if (isMovementInputBlocked)
        {
            var blockedKb = Keyboard.current;
            if (blockedKb != null && (
                blockedKb.wKey.wasPressedThisFrame || blockedKb.aKey.wasPressedThisFrame ||
                blockedKb.sKey.wasPressedThisFrame || blockedKb.dKey.wasPressedThisFrame ||
                blockedKb.upArrowKey.wasPressedThisFrame || blockedKb.leftArrowKey.wasPressedThisFrame ||
                blockedKb.downArrowKey.wasPressedThisFrame || blockedKb.rightArrowKey.wasPressedThisFrame))
            {
                HStage1InteractiveTutorial.NotifyBlockedAction("move");
            }
            return Vector3.zero;
        }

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

        return moveDir;

    }



    private void ExecuteJump(float targetHeight, bool isDoubleJump = false)

    {

        _isBounceJump = false;

        float effectiveHeight = targetHeight;

        float targetJumpVelocity = Mathf.Sqrt(effectiveHeight * -2f * gravity);



        if (!isDoubleJump)

        {

            // 부스터 위에서 수동 점프 시: 자동 발사·유도 없이 부스터의 전방 가속을 그대로 공중 관성으로 이어감
            if (_conveyorBoostTimer > 0f)
            {
                float boostSpeed = Mathf.Max(_lastConveyorBoostSpeed, 14.5f);
                Vector3 inputDir = GetInputMoveDirection();
                Vector3 jumpDir = inputDir.sqrMagnitude > 0.05f
                    ? Vector3.Lerp(_lastConveyorBoostDir, inputDir.normalized, 0.32f).normalized
                    : _lastConveyorBoostDir;
                _horizontalVelocity = jumpDir * boostSpeed;
                _externalVelocity = Vector3.zero;
                _conveyorBoostTimer = 0.45f;
                _lastConveyorPlatform = null;
                _isBounceJump = true;
            }

            // 연속 도약(모멘텀 체인): 착지 직후 빠른 점프 시 지상 마찰 감속 없이 100% 모멘텀 보존

            else if (enableMomentumChain && _airborneTimer < 0.15f && _horizontalVelocity.sqrMagnitude > 9f)

            {

                _horizontalVelocity *= 1.05f;

            }

        }



        if (isDoubleJump)

        {

            // 더블 점프: 공중 상승 중이면 상승 관성에 추진력을 더하고, 하강 중이면 즉시 상승으로 반전

            if (_velocity.y > 0f)

                _velocity.y = Mathf.Max(_velocity.y + targetJumpVelocity * 0.5f, targetJumpVelocity);

            else

                _velocity.y = targetJumpVelocity;



            _isLaunched = false;

        }

        else

        {

            // 지상/코요테 점프: 이미 외력(점프대 등)으로 더 빠르게 상승 중이라면 속도를 깎지 않음

            _velocity.y = Mathf.Max(_velocity.y, targetJumpVelocity);

        }



        _coyoteTimer = 0f;

        _respawnImmunityTimer = 0f;

        _isGrounded = false;

        _isJumping = true;

        _canJumpCut = true;

        _jumpBufferTimer = 0f;

        _jumpLaunchTimer = 0.28f;

        _landSquashTimer = 0f;

        if (isDoubleJump)

        {

            _isDoubleJumpAction = true;

            _doubleJumpActionTimer = 0.35f;

        }

        // 방금 점프로 쓴 전진 유지 시간이 곧바로 자동 오르기를 켜지 않게 초기화

        _ledgeForwardHoldTimer = 0f;
        // 점프 사운드: 유저 클립 또는 Resources/Sounds/Player_Jump, Player_DoubleJump 등록 시에만 재생 (먹는 소리/폭발음 배제)
        if (isDoubleJump)
        {
            if (doubleJumpAudioClip != null)
            {
                if (HSoundMng.I != null) HSoundMng.I.PlayClipSafe(doubleJumpAudioClip);
            }
            else if (HSoundMng.HasClip(SoundClipNames.PlayerDoubleJump))
            {
                HSoundMng.PlayEffect(SoundClipNames.PlayerDoubleJump);
            }
        }
        else
        {
            if (jumpAudioClip != null)
            {
                if (HSoundMng.I != null) HSoundMng.I.PlayClipSafe(jumpAudioClip);
            }
            else if (HSoundMng.HasClip(SoundClipNames.PlayerJump))
            {
                HSoundMng.PlayEffect(SoundClipNames.PlayerJump);
            }
        }



        // 도약 카메라 탄력 펄스 (도약의 쫀득한 반동과 손맛 부여)

        if (HQuarterViewCamera.I != null)

        {

            HQuarterViewCamera.I.TriggerJumpImpulse(targetHeight, isDoubleJump);

        }



        // [점프 관성] 현재 조작 입력 확인

        Vector3 moveDir = GetInputMoveDirection();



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



        // 3. 점프 도약 순간 바닥 먼지 방사형 방출

        EmitJumpLandDustBurst(isLanding: false, impactIntensity: isDoubleJump ? 0.85f : 1.0f);

    }



    private void HandleMovement()

    {

        if (_isDashing) return; // 대시 중에는 별도 대시 이동 처리



        Vector3 moveDir = GetInputMoveDirection();

        bool hasInput = moveDir.sqrMagnitude > 0.001f;



        if (_surfaceGripTimer > 0f) _surfaceGripTimer -= Time.deltaTime;

        else _surfaceGrip = 1f;







        // [관성 및 속도 계산: 지상 이동 관성 & 공중 도약 체공 관성]

        if (_isGrounded)
        {
            var groundPlat = GetCurrentStandingPlatform();
            bool isOnConveyor = groundPlat != null && groundPlat.CurrentTrait == E_CardEffect.Conveyor;

            if (hasInput)
            {
                float speedBoost = GetActiveHorizontalSpeedMultiplier();
                Vector3 targetVelocity = moveDir * (moveSpeed * speedBoost);
                if (isOnConveyor)
                {
                    targetVelocity = moveDir * 4.2f;
                }

                // 역방향 입력 검사: 반대 방향 입력 시 브레이크 제동 감속 적용 (민첩한 턴/스키드)
                float currentSpeed = _horizontalVelocity.magnitude;
                float dot = currentSpeed > 0.1f ? Vector3.Dot(_horizontalVelocity / currentSpeed, moveDir) : 1f;
                float accel = ((dot < -0.2f) ? groundBrakeDeceleration : groundAcceleration) * _surfaceGrip;

                // 급제동(스키드) 턴 시 발밑에 먼지 추가 방출
                if (dot < -0.2f && currentSpeed > 3.2f && _moveDustTimer <= 0f)
                {
                    EmitMoveDustPuff(3, 0f, 1.15f);
                    _moveDustTimer = 0.09f;
                }

                _horizontalVelocity = Vector3.MoveTowards(_horizontalVelocity, targetVelocity, accel * Time.deltaTime);
            }
            else
            {
                // 입력 중단 시 지상 마찰 감속으로 살짝 미끄러지며 정지 (원했던 자연스러운 이동 관성 슬라이드)
                _horizontalVelocity = Vector3.MoveTowards(_horizontalVelocity, Vector3.zero, groundDeceleration * _surfaceGrip * Time.deltaTime);
            }



            // 지상 이동 중 발걸음 및 달리기 먼지 방출

            float groundSpeed = _horizontalVelocity.magnitude;

            if (groundSpeed > 1.0f)

            {

                _moveDustTimer -= Time.deltaTime;

                float speedRatio = Mathf.Clamp01(groundSpeed / Mathf.Max(moveSpeed, 0.1f));



                // 보행 주기의 왼발/오른발 교차 시점마다 리드미컬한 발걸음 먼지 방출

                float sinPhase = Mathf.Sin(_walkCyclePhase);

                int currentStepSign = sinPhase >= 0f ? 1 : -1;

                if (currentStepSign != _lastStepSign && speedRatio > 0.2f)

                {

                    _lastStepSign = currentStepSign;

                    EmitMoveDustPuff(2, currentStepSign, Mathf.Lerp(0.8f, 1.05f, speedRatio));

                }



                // 달리는 동안 연속적인 잔잔한 흙먼지 트레일 방출

                if (_moveDustTimer <= 0f)

                {

                    EmitMoveDustPuff(1, 0f, Mathf.Lerp(0.75f, 1.0f, speedRatio));

                    _moveDustTimer = Mathf.Lerp(0.11f, 0.055f, speedRatio);

                }

            }

            else

            {

                _moveDustTimer = 0f;

            }

        }

        else

        {

            // [공중 체공 상태: 점프 추진 관성 보존 및 공중 조향]

            if (_launchedDurationTimer > 0f)
            {
                _launchedDurationTimer -= Time.deltaTime;
                if (_isCatapultLaunch || _hasSmartLandingTarget)
                {
                    // [투석기/가속발판/스마트 바운스]: 비행 초기 탄속을 보존하며, 모바일 오입력이 궤적을 크게 틀지 않도록 미세 보정만 허용
                    if (hasInput)
                    {
                        float steerPower = _hasSmartLandingTarget ? 3.5f : 6.5f;
                        Vector3 steer = moveDir * steerPower * Time.deltaTime;
                        _horizontalVelocity = Vector3.ClampMagnitude(_horizontalVelocity + steer, 25.0f);
                    }
                }
                else
                {
                    _horizontalVelocity = Vector3.MoveTowards(_horizontalVelocity, Vector3.zero, airDeceleration * 0.35f * Time.deltaTime);
                }
            }
            else if (hasInput)
            {
                // 공중에서도 플레이어의 최대 달리기 속도(moveSpeed) + 활성 버프 속도를 유지하며 자유 조향
                float maxAirSpeed = moveSpeed * GetActiveHorizontalSpeedMultiplier();
                float currentSpeed = _horizontalVelocity.magnitude;
                if (currentSpeed > maxAirSpeed && Vector3.Dot(_horizontalVelocity, moveDir) > 0f)
                {
                    maxAirSpeed = currentSpeed; // 외력 등으로 얻은 속도가 빨랐다면 그 빠른 속도를 한도로 보존
                }

                if (_conveyorBoostTimer > 0f)
                {
                    maxAirSpeed = Mathf.Max(maxAirSpeed, _lastConveyorBoostSpeed);
                }

                Vector3 targetVelocity = moveDir * maxAirSpeed;
                bool isGuidedAir = _hasSmartLandingTarget && (_isCatapultLaunch || _isBounceJump);
                float airAccel = isGuidedAir
                    ? 4.5f
                    : ((_isBounceJump || _conveyorBoostTimer > 0f) ? Mathf.Max(airAcceleration, 26.0f) : airAcceleration);
                _horizontalVelocity = Vector3.MoveTowards(_horizontalVelocity, targetVelocity, airAccel * Time.deltaTime);
            }

            else

            {

                // 입력이 없을 때: 투석기/바운스/부스터 점프 직후면 탄속을 부드럽게 유지, 일반 점프면 서서히 감속

                bool preserveAirMomentum = _isCatapultLaunch || _isBounceJump || _conveyorBoostTimer > 0f;

                float decelRate = preserveAirMomentum ? airDeceleration * 0.15f : airDeceleration;

                _horizontalVelocity = Vector3.MoveTowards(_horizontalVelocity, Vector3.zero, decelRate * Time.deltaTime);

            }

        }

        // 스킬 점프/도약 시 다음 목표 발판 너머로 날아가지 않도록 스마트 안착 어시스트 수행
        UpdateSmartLandingCatch();

        // 부드러운 캐릭터 회전 (입력 방향이 있으면 입력 방향 우선, 없을 때 관성으로 미끄러지는 중이면 관성 방향 유지)

        Vector3 faceDirection = hasInput ? moveDir : (_horizontalVelocity.sqrMagnitude > 0.1f ? _horizontalVelocity.normalized : Vector3.zero);

        if (faceDirection.sqrMagnitude > 0.001f)

        {

            Quaternion targetRotation = Quaternion.LookRotation(faceDirection, Vector3.up);

            transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, rotationSpeed * Time.deltaTime);

        }



        // [정밀 중력 곡선: 상승, 정점 체공(Apex Hang), 하강(Fall) 분리]

        float appliedGravity = gravity * _gravityMultiplier;

        if (!_isGrounded)

        {

            if (_coyoteTimer > 0f && _velocity.y < 0f)

            {

                appliedGravity *= 0.5f; // 모서리 이탈 직후 유예

            }

            else if (!_isBounceJump) // 슬라임/슈퍼바운스 등 고공 점프 시에는 정점 인위적 감속(Apex Hang) 및 급격한 낙하 가속을 배제하여 100% 매끄러운 자연 포물선 유지!

            {

                if (Mathf.Abs(_velocity.y) < 2.5f)

                {

                    // 1) 일반 점프 정점(Apex Hang): 중력을 완화해 기분 좋은 체공감과 정밀 착지 조준 기회 부여

                    appliedGravity *= apexGravityMultiplier;

                }

                else if (_velocity.y < -2.5f)
                {
                    // 2) 일반 점프 하강(Fall): 기류 활공 상태면 부드럽게 감속 활공 (점프 홀드 시 더 완만한 글라이딩)
                    bool isGlideHeld = _mobileJumpHeld || (Keyboard.current != null && Keyboard.current.spaceKey.isPressed);
                    float glideGravityMult = _updraftWindGlideTimer > 0f ? (isGlideHeld ? 0.24f : 0.42f) : fallGravityMultiplier;
                    appliedGravity *= glideGravityMult;
                }
            }
        }

        _velocity.y += appliedGravity * Time.deltaTime;
        if (!_isGrounded && _updraftWindGlideTimer > 0f)
        {
            bool isGlideHeld = _mobileJumpHeld || (Keyboard.current != null && Keyboard.current.spaceKey.isPressed);
            float maxGlideFall = isGlideHeld ? -2.6f : -5.2f;
            if (_velocity.y < maxGlideFall)
                _velocity.y = Mathf.MoveTowards(_velocity.y, maxGlideFall, 24f * Time.deltaTime);
        }

        if (_velocity.y < terminalVelocity)

            _velocity.y = terminalVelocity;



        // 부스터(Conveyor): 실제로 밟고 있는 발판 방향 그대로 가속(자동 점프·자동 발판 유도 없음)
        var standingPlatform = GetCurrentStandingPlatform();

        bool onConveyorNow = false;
        if (standingPlatform != null)
        {
            Vector3 conveyorBoost = standingPlatform.GetConveyorWorldVelocity(GetFootPosition());
            if (conveyorBoost.sqrMagnitude > 0.01f)
            {
                _externalVelocity = conveyorBoost;
                _lastConveyorBoostDir = conveyorBoost.normalized;
                _lastConveyorBoostSpeed = conveyorBoost.magnitude;
                _conveyorBoostTimer = 0.25f;
                _lastConveyorPlatform = standingPlatform;
                onConveyorNow = true;
            }
        }

        if (!onConveyorNow)
        {
            if (_conveyorBoostTimer > 0f)
                _conveyorBoostTimer -= Time.deltaTime;

            if ((standingPlatform != null && standingPlatform != _lastConveyorPlatform) || _conveyorBoostTimer <= 0f)
            {
                ResetConveyorHopState(clearBoostTimer: false);
            }
        }



        // 외력(대각 발사대 / 부스터 이탈 여운 등)에 의한 수평 추진력 적용 및 완충

        if (!onConveyorNow && _externalVelocity.sqrMagnitude > 0.01f)

        {

            _externalVelocity = Vector3.Lerp(_externalVelocity, Vector3.zero, Time.deltaTime * (_isGrounded ? 10.0f : 1.5f));

        }

        else if (!onConveyorNow)

        {

            _externalVelocity = Vector3.zero;

        }



        // 최종 이동 적용 (동결/비활성 컨트롤러에서 Move 호출 시 오류 방지)

        if (_characterController == null || !_characterController.enabled)

            return;



        Vector3 totalMovement = _horizontalVelocity + _externalVelocity + Vector3.up * _velocity.y;

        _blockedByRealCeiling = false;

        _prevFootY = GetFootPosition().y;
        CollisionFlags flags = _characterController.Move(totalMovement * Time.deltaTime);



        // 머리 위 실제 천장만 상승을 끊는다. 올라가는 발판에 발이 살짝 파고든 경우는 점프를 유지한다.

        if ((flags & CollisionFlags.Above) != 0 && _velocity.y > 0f && _blockedByRealCeiling)

        {

            _velocity.y = 0f;

        }

    }



    /// <summary>플레이 중인 맵의 성벽 안쪽을 벗어나지 못하게 위치를 안으로 되돌리고, 바깥쪽 속도는 0으로 만듭니다.</summary>

    private void ClampToMapBounds()

    {

        if (_activeLadder != null) return;

        var scene = GameScene.I;

        if (scene == null || !scene.HasMapBounds) return;



        Bounds b = scene.MapBounds;

        Vector3 p = transform.position;

        Vector3 c = new Vector3(Mathf.Clamp(p.x, b.min.x, b.max.x), p.y, Mathf.Clamp(p.z, b.min.z, b.max.z));

        c.y = Mathf.Min(p.y, b.max.y);

        if ((c - p).sqrMagnitude < 0.000001f) return;



        bool wasEnabled = _characterController != null && _characterController.enabled;

        if (_characterController != null) _characterController.enabled = false;

        transform.position = c;

        if (_characterController != null) _characterController.enabled = wasEnabled;



        if (!Mathf.Approximately(c.x, p.x)) { _horizontalVelocity.x = 0f; _externalVelocity.x = 0f; }

        if (!Mathf.Approximately(c.z, p.z)) { _horizontalVelocity.z = 0f; _externalVelocity.z = 0f; }

        if (c.y < p.y && _velocity.y > 0f) _velocity.y = 0f;

    }



    private void CheckFallAndRespawn()

    {

        if (transform.position.y < fallThresholdY)

        {

            if (!_isDying)
            {
                bool isForest = HChapterContext.GetActiveSceneChapter() == HChapterContext.ChapterForest;
                Die(isForest ? EDeathCause.Water : EDeathCause.Lava, isForest ? "숲 협곡 아래로 떨어졌습니다" : "낙하/용암 데스존");
            }

        }

    }



    public void Respawn()
    {
        if (!Application.isPlaying)
        {
            CompleteRespawn();
            return;
        }

        if (_isDying) return;
        Die(EDeathCause.General, "일반 리스폰");
    }

    public void Die(EDeathCause cause, string reason = "", Vector3 hitSource = default)
    {
        LastDeathCause = cause;
        if (_isDying) return;

        if (cause != EDeathCause.Lava && cause != EDeathCause.Water)
        {
            if (_amberHitInvulnTimer > 0f) return;
            if (_amberChargeTimer > 0f)
            {
                TriggerAmberParry();
                return;
            }
            if (_amberShieldTimer > 0f)
            {
                _amberShieldTimer = 0f;
                _amberHitInvulnTimer = 1.35f;
                if (_amberShieldVisual != null) _amberShieldVisual.SetActive(false);
                ClearSmartLandingTarget();
                _isCatapultLaunch = false;
                _isBounceJump = false;
                _conveyorBoostTimer = 0f;
                _launchedDurationTimer = 0f;
                _horizontalVelocity *= 0.25f;
                float gAbs = Mathf.Max(1f, Mathf.Abs(gravity));
                _velocity.y = Mathf.Sqrt(2f * gAbs * (jumpHeight * 0.65f));
                _isGrounded = false;
                HVfxManager.PlayCardInstallVfx(transform.position + Vector3.up * 0.8f, E_CardEffect.AmberShield);
                TriggerFloatingBonusText("<color=#FBBF24>호박 수호막 방어!</color>");
                return;
            }
        }

        if (!Application.isPlaying)
        {
            CompleteRespawn();
            return;
        }

        _isDying = true;
        ForceExitLadder();
        CancelLedgeClimb();

        if (_characterController != null)
            _characterController.enabled = false;

        _velocity = Vector3.zero;
        _horizontalVelocity = Vector3.zero;
        _externalVelocity = Vector3.zero;
        ResetConveyorHopState(clearBoostTimer: true);
        if (_playerInputs != null) _playerInputs.move = Vector2.zero;
        if (_ledgePromptObj != null) _ledgePromptObj.SetActive(false);

        if (_deathCoroutine != null) StopCoroutine(_deathCoroutine);
        _deathCoroutine = StartCoroutine(DeathRoutine(cause, reason, hitSource));
    }

    private IEnumerator DeathRoutine(EDeathCause cause, string reason, Vector3 hitSource)
    {
        switch (cause)
        {
            case EDeathCause.Lava:
                yield return SinkDeathRoutine(isLava: true);
                break;
            case EDeathCause.Water:
                yield return SinkDeathRoutine(isLava: false);
                break;
            case EDeathCause.Monster:
                yield return MonsterDeathRoutine(hitSource);
                break;
            case EDeathCause.Spike:
                yield return SpikeDeathRoutine();
                break;
            case EDeathCause.Fire:
                yield return FireDeathRoutine(hitSource);
                break;
            default:
                yield return GeneralDeathRoutine();
                break;
        }

        CompleteRespawn();
    }

    private IEnumerator SinkDeathRoutine(bool isLava)
    {
        float duration = isLava ? 0.85f : 0.72f;
        float elapsed = 0f;

        if (isLava)
        {
            HSoundMng.PlayEffectIfExists(SoundClipNames.LavaSplash);
            HVfxManager.SpawnParticleBurst(transform.position, new Color(1f, 0.45f, 0.05f), new Color(1f, 0.12f, 0.02f), 28, 1.5f, 4.0f, 0.15f, 0.35f, 0.8f, false);
            HVfxManager.SpawnParticleBurst(transform.position + Vector3.up * 0.3f, new Color(0.25f, 0.2f, 0.2f, 0.7f), new Color(0.08f, 0.08f, 0.08f, 0f), 14, 0.4f, 1.2f, 0.2f, 0.45f, -0.2f, false);
            if (HQuarterViewCamera.I != null) HQuarterViewCamera.I.TriggerShake(0.35f, 0.4f);
        }
        else
        {
            HSoundMng.PlayEffectIfExists(SoundClipNames.WaterSplash);
            HVfxManager.SpawnParticleBurst(transform.position, new Color(0.45f, 0.78f, 0.74f, 0.85f), new Color(0.84f, 0.96f, 0.94f, 0.90f), 22, 1.4f, 3.6f, 0.14f, 0.30f, 1.2f, false);
            HVfxManager.SpawnParticleBurst(transform.position + Vector3.up * 0.25f, new Color(0.65f, 0.84f, 0.78f, 0.45f), new Color(0.85f, 0.95f, 0.92f, 0f), 10, 0.3f, 1.0f, 0.22f, 0.40f, -0.15f, false);
            if (HQuarterViewCamera.I != null) HQuarterViewCamera.I.TriggerShake(0.16f, 0.20f);
        }

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);

            if (_visualRoot != null)
            {
                float sinkY = Mathf.Lerp(VisualBasePosY, VisualBasePosY - 0.95f, t * t);
                _visualRoot.localPosition = new Vector3(0f, sinkY, 0.037f);
                _visualRoot.localScale = new Vector3(VisualBaseScale.x * (1f + 0.25f * t), VisualBaseScale.y * Mathf.Max(0.12f, 1f - 0.75f * t), VisualBaseScale.z * (1f + 0.25f * t));
            }

            float flailL = Mathf.Sin(elapsed * 26f) * 45f;
            float flailR = Mathf.Sin(elapsed * 26f + Mathf.PI) * 45f;
            if (_boneUpperArmL != null) _boneUpperArmL.localRotation = BindUpperArmLRot * Quaternion.Euler(flailL, 0f, 65f);
            if (_boneUpperArmR != null) _boneUpperArmR.localRotation = BindUpperArmRRot * Quaternion.Euler(flailR, 0f, -65f);
            if (_boneForearmL != null) _boneForearmL.localRotation = BindForearmLRot * Quaternion.Euler(30f, 0f, 0f);
            if (_boneForearmR != null) _boneForearmR.localRotation = BindForearmRRot * Quaternion.Euler(30f, 0f, 0f);
            if (_boneHead != null) _boneHead.localRotation = BindHeadRot * Quaternion.Euler(-30f + Mathf.Sin(elapsed * 18f) * 12f, 0f, 0f);

            yield return null;
        }
    }

    private IEnumerator FireDeathRoutine(Vector3 hitSource)
    {
        float duration = 0.90f;
        float elapsed = 0f;

        HSoundMng.PlayEffectIfExists(SoundClipNames.ExplosionFireball);
        HVfxManager.SpawnParticleBurst(transform.position + Vector3.up * 0.45f, new Color(1f, 0.72f, 0.12f), new Color(1f, 0.18f, 0.02f), 32, 1.4f, 4.2f, 0.14f, 0.34f, -1.8f, false);
        HVfxManager.SpawnParticleBurst(transform.position + Vector3.up * 0.75f, new Color(0.22f, 0.16f, 0.14f, 0.75f), new Color(0.05f, 0.05f, 0.05f, 0f), 16, 0.5f, 1.5f, 0.22f, 0.48f, -1.1f, false);
        if (HQuarterViewCamera.I != null) HQuarterViewCamera.I.TriggerShake(0.32f, 0.38f);

        Vector3 recoilDir = transform.position - hitSource;
        recoilDir.y = 0f;
        if (recoilDir.sqrMagnitude < 0.001f) recoilDir = -transform.forward;
        recoilDir.Normalize();

        Vector3 startPos = transform.position;
        Vector3 recoilPos = startPos + recoilDir * 0.28f;
        bool spawnedSecondaryEmbers = false;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);

            if (t < 0.38f)
            {
                float hopT = t / 0.38f;
                float hopArcY = Mathf.Sin(hopT * Mathf.PI) * 0.28f;
                transform.position = Vector3.Lerp(startPos, recoilPos, hopT) + Vector3.up * hopArcY;

                float flail = Mathf.Sin(elapsed * 32f) * 24f;
                if (_boneSpine1 != null) _boneSpine1.localRotation = BindSpine1Rot * Quaternion.Euler(-22f, 0f, 0f);
                if (_boneSpine2 != null) _boneSpine2.localRotation = BindSpine2Rot * Quaternion.Euler(-18f, 0f, 0f);
                if (_boneHead != null) _boneHead.localRotation = BindHeadRot * Quaternion.Euler(-26f, flail * 0.5f, 0f);
                if (_boneUpperArmL != null) _boneUpperArmL.localRotation = BindUpperArmLRot * Quaternion.Euler(-48f + flail, 0f, 38f);
                if (_boneForearmL != null) _boneForearmL.localRotation = BindForearmLRot * Quaternion.Euler(78f, 0f, -20f);
                if (_boneUpperArmR != null) _boneUpperArmR.localRotation = BindUpperArmRRot * Quaternion.Euler(-48f - flail, 0f, -38f);
                if (_boneForearmR != null) _boneForearmR.localRotation = BindForearmRRot * Quaternion.Euler(78f, 0f, 20f);
            }
            else
            {
                if (!spawnedSecondaryEmbers)
                {
                    spawnedSecondaryEmbers = true;
                    HVfxManager.SpawnParticleBurst(transform.position + Vector3.up * 0.35f, new Color(1f, 0.55f, 0.08f), new Color(0.35f, 0.08f, 0.02f), 18, 0.8f, 2.2f, 0.10f, 0.24f, -1.4f, false);
                }

                float fallT = Mathf.Clamp01((t - 0.38f) / 0.42f);
                float easeFall = Mathf.Sin(fallT * Mathf.PI * 0.5f);

                if (_visualRoot != null)
                {
                    // 발판 위에 쓰러지며 침몰(LavaDeathRoutine)과 달리 바닥 아래로 가라앉지 않음
                    _visualRoot.localRotation = Quaternion.Euler(Mathf.Lerp(0f, 78f, easeFall), 0f, 0f);
                    _visualRoot.localPosition = new Vector3(0f, Mathf.Lerp(VisualBasePosY, VisualBasePosY + 0.10f, easeFall), 0.037f);
                }

                if (_boneSpine1 != null) _boneSpine1.localRotation = BindSpine1Rot * Quaternion.Euler(Mathf.Lerp(-22f, 26f, easeFall), 0f, 0f);
                if (_boneSpine2 != null) _boneSpine2.localRotation = BindSpine2Rot * Quaternion.Euler(Mathf.Lerp(-18f, 18f, easeFall), 0f, 0f);
                if (_boneHead != null) _boneHead.localRotation = BindHeadRot * Quaternion.Euler(Mathf.Lerp(-26f, 22f, easeFall), 0f, 0f);
                if (_boneThighL != null) _boneThighL.localRotation = BindThighLRot * Quaternion.Euler(Mathf.Lerp(0f, -45f, easeFall), 0f, 0f);
                if (_boneShinL != null) _boneShinL.localRotation = BindShinLRot * Quaternion.Euler(Mathf.Lerp(0f, 75f, easeFall), 0f, 0f);
                if (_boneThighR != null) _boneThighR.localRotation = BindThighRRot * Quaternion.Euler(Mathf.Lerp(0f, -35f, easeFall), 0f, 0f);
                if (_boneShinR != null) _boneShinR.localRotation = BindShinRRot * Quaternion.Euler(Mathf.Lerp(0f, 65f, easeFall), 0f, 0f);
                if (_boneUpperArmL != null) _boneUpperArmL.localRotation = BindUpperArmLRot * Quaternion.Euler(Mathf.Lerp(-48f, 28f, easeFall), 0f, 25f);
                if (_boneUpperArmR != null) _boneUpperArmR.localRotation = BindUpperArmRRot * Quaternion.Euler(Mathf.Lerp(-48f, 28f, easeFall), 0f, -25f);
            }

            yield return null;
        }
    }

    private IEnumerator MonsterDeathRoutine(Vector3 hitSource)
    {
        float duration = 1.0f;
        float elapsed = 0f;

        HSoundMng.PlayEffect(SoundClipNames.PlayerHitMonster);

        Vector3 knockDir = (transform.position - hitSource);
        knockDir.y = 0f;
        if (knockDir.sqrMagnitude < 0.001f) knockDir = -transform.forward;
        knockDir.Normalize();

        HVfxManager.SpawnDirectionalSparkBurst(transform.position + Vector3.up * 0.8f, -knockDir, 45f, new Color(1f, 0.9f, 0.3f), new Color(1f, 0.2f, 0.1f), 22, 2.5f, 5.5f, 0.12f, 0.28f);
        if (HQuarterViewCamera.I != null) HQuarterViewCamera.I.TriggerShake(0.4f, 0.45f);

        Vector3 startPos = transform.position;
        Vector3 targetPos = startPos + knockDir * 1.5f;

        while (elapsed < duration)
        {
            float dt = Time.deltaTime;
            elapsed += dt;
            float t = Mathf.Clamp01(elapsed / duration);

            if (t < 0.42f)
            {
                float arcT = t / 0.42f;
                float arcY = Mathf.Sin(arcT * Mathf.PI) * 0.65f;
                transform.position = Vector3.Lerp(startPos, targetPos, arcT) + Vector3.up * arcY;

                if (_boneSpine1 != null) _boneSpine1.localRotation = BindSpine1Rot * Quaternion.Euler(-26f, 0f, 0f);
                if (_boneSpine2 != null) _boneSpine2.localRotation = BindSpine2Rot * Quaternion.Euler(-30f, 0f, 0f);
                if (_boneHead != null) _boneHead.localRotation = BindHeadRot * Quaternion.Euler(-38f, 0f, 0f);
                if (_boneUpperArmL != null) _boneUpperArmL.localRotation = BindUpperArmLRot * Quaternion.Euler(-30f, 0f, 75f);
                if (_boneUpperArmR != null) _boneUpperArmR.localRotation = BindUpperArmRRot * Quaternion.Euler(-30f, 0f, -75f);
            }
            else
            {
                float fallT = Mathf.Clamp01((t - 0.42f) / 0.38f);
                float easeFall = Mathf.Sin(fallT * Mathf.PI * 0.5f);
                if (_visualRoot != null)
                {
                    _visualRoot.localRotation = Quaternion.Euler(Mathf.Lerp(0f, -85f, easeFall), 0f, 0f);
                    _visualRoot.localPosition = new Vector3(0f, Mathf.Lerp(VisualBasePosY, VisualBasePosY + 0.15f, easeFall), 0.037f);
                }
            }

            yield return null;
        }
    }

    private IEnumerator SpikeDeathRoutine()
    {
        float duration = 0.85f;
        float elapsed = 0f;

        HSoundMng.PlayEffect(SoundClipNames.PlayerHitSpike);

        HVfxManager.SpawnParticleBurst(transform.position + Vector3.up * 0.6f, new Color(0.9f, 0.05f, 0.05f), new Color(0.45f, 0.02f, 0.02f), 26, 1.8f, 4.2f, 0.14f, 0.35f, 1.4f, false);
        if (HQuarterViewCamera.I != null) HQuarterViewCamera.I.TriggerShake(0.32f, 0.4f);

        if (_boneSpine1 != null) _boneSpine1.localRotation = BindSpine1Rot * Quaternion.Euler(32f, 0f, 0f);
        if (_boneSpine2 != null) _boneSpine2.localRotation = BindSpine2Rot * Quaternion.Euler(24f, 0f, 0f);
        if (_boneHead != null) _boneHead.localRotation = BindHeadRot * Quaternion.Euler(38f, 0f, 0f);
        if (_boneUpperArmL != null) _boneUpperArmL.localRotation = BindUpperArmLRot * Quaternion.Euler(42f, 0f, -20f);
        if (_boneForearmL != null) _boneForearmL.localRotation = BindForearmLRot * Quaternion.Euler(75f, 0f, 25f);
        if (_boneShoulderL != null) _boneShoulderL.localRotation = BindShoulderLRot * Quaternion.Euler(15f, 0f, 0f);
        if (_boneUpperArmR != null) _boneUpperArmR.localRotation = BindUpperArmRRot * Quaternion.Euler(42f, 0f, 20f);
        if (_boneForearmR != null) _boneForearmR.localRotation = BindForearmRRot * Quaternion.Euler(75f, 0f, -25f);
        if (_boneShoulderR != null) _boneShoulderR.localRotation = BindShoulderRRot * Quaternion.Euler(15f, 0f, 0f);

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float shudderAmp = (1f - t) * 0.08f;
            if (_visualRoot != null)
            {
                float sx = UnityEngine.Random.Range(-shudderAmp, shudderAmp);
                float sy = VisualBasePosY + UnityEngine.Random.Range(-shudderAmp, shudderAmp);
                float sz = 0.037f + UnityEngine.Random.Range(-shudderAmp, shudderAmp);
                _visualRoot.localPosition = new Vector3(sx, sy, sz);
            }
            yield return null;
        }
    }

    private IEnumerator GeneralDeathRoutine()
    {
        float duration = 0.7f;
        float elapsed = 0f;
        if (HQuarterViewCamera.I != null) HQuarterViewCamera.I.TriggerShake(0.2f, 0.25f);

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / 0.4f);
            if (_visualRoot != null)
            {
                _visualRoot.localRotation = Quaternion.Euler(Mathf.Lerp(0f, 75f, t), 0f, 0f);
            }
            yield return null;
        }
    }

    public void ResetVisualToBindPose()
    {
        if (_visualRoot != null)
        {
            _visualRoot.localPosition = new Vector3(0f, VisualBasePosY, 0.037f);
            _visualRoot.localRotation = Quaternion.identity;
            _visualRoot.localScale = VisualBaseScale;
        }

        if (_boneShoulderL != null) _boneShoulderL.localRotation = BindShoulderLRot * Quaternion.Euler(0f, 0f, 18f);
        if (_boneUpperArmL != null) _boneUpperArmL.localRotation = BindUpperArmLRot * Quaternion.Euler(6f, 0f, 44f);
        if (_boneForearmL != null) _boneForearmL.localRotation = BindForearmLRot * Quaternion.Euler(12f, 0f, 10f);
        if (_boneShoulderR != null) _boneShoulderR.localRotation = BindShoulderRRot * Quaternion.Euler(0f, 0f, -18f);
        if (_boneUpperArmR != null) _boneUpperArmR.localRotation = BindUpperArmRRot * Quaternion.Euler(6f, 0f, -44f);
        if (_boneForearmR != null) _boneForearmR.localRotation = BindForearmRRot * Quaternion.Euler(12f, 0f, -10f);

        if (_boneSpine1 != null) _boneSpine1.localRotation = BindSpine1Rot;
        if (_boneSpine2 != null) _boneSpine2.localRotation = BindSpine2Rot;
        if (_boneHead != null) _boneHead.localRotation = BindHeadRot;

        if (_boneThighL != null) _boneThighL.localRotation = BindThighLRot;
        if (_boneShinL != null) _boneShinL.localRotation = BindShinLRot;
        if (_boneThighR != null) _boneThighR.localRotation = BindThighRRot;
        if (_boneShinR != null) _boneShinR.localRotation = BindShinRRot;
    }

    public void CompleteRespawn()
    {
        if (_deathCoroutine != null)
        {
            StopCoroutine(_deathCoroutine);
            _deathCoroutine = null;
        }

        ResetVisualToBindPose();

        ForceExitLadder();
        CancelLedgeClimb();

        if (_characterController != null)
            _characterController.enabled = false;

        _consecutiveFallCount = 0;
        _timeSinceLastRespawn = 0f;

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
        _stompInvulnUntilTime = 0f;
        _lastStompTime = -10f;
        _prevFootY = GetFootPosition().y;
        _lastSolidCheckpointPosition = targetRespawnPos;
        _lastSafePosition = targetRespawnPos;
        _lastStandingPlatform = null;
        _isDashing = false;
        _canDoubleJump = false;
        ResetUpdraftJumpState();
        CancelForestCardEffects();
        _isJumping = false;
        _isLaunched = false;
        _canJumpCut = false;
        _launchedDurationTimer = 0f;
        ResetConveyorHopState(clearBoostTimer: true);
        _jumpLaunchTimer = 0f;
        _landSquashTimer = 0f;
        _isDoubleJumpAction = false;
        _doubleJumpActionTimer = 0f;

        if (_ledgePromptObj != null) _ledgePromptObj.SetActive(false);

        if (_characterController != null)
            _characterController.enabled = true;

        if (HQuarterViewCamera.I != null)
        {
            HQuarterViewCamera.I.SnapToTarget();
        }

        bool wasDying = _isDying;
        _isDying = false;
        _lastGroundCollider = null;

        if (Application.isPlaying && wasDying)
        {
            HSoundMng.PlayEffect(SoundClipNames.PlayerRespawn);
        }

        OnRespawned?.Invoke();
        Debug.Log($"<color=cyan>[스테이지 리스폰]</color> 플레이어가 {(_hasStageCheckpoint ? "체크포인트" : "시작 지점")}({respawnOrigin})으로 복귀했습니다.");
    }

    public void ResetToInitialSpawn()

    {
        if (_deathCoroutine != null)
        {
            StopCoroutine(_deathCoroutine);
            _deathCoroutine = null;
        }
        _isDying = false;
        _lastGroundCollider = null;
        _isFrozen = false;
        isMovementInputBlocked = false;
        isJumpInputBlocked = false;
        ResetVisualToBindPose();


        _hasStageCheckpoint = false;

        ForceExitLadder();

        CancelLedgeClimb();



        if (_characterController != null)

            _characterController.enabled = false;



        _externalVelocity = Vector3.zero;

        _horizontalVelocity = Vector3.zero;



        Vector3 targetSpawn = GetGroundedSafePosition(spawnPosition);

        transform.position = targetSpawn;

        Physics.SyncTransforms();

        _velocity = new Vector3(0f, -2.0f, 0f);

        _horizontalVelocity = Vector3.zero;

        _gravityMultiplier = 1.0f;

        _isGrounded = (_characterController != null && _characterController.isGrounded) || CheckEdgeGrounded();

        _coyoteTimer = _isGrounded ? coyoteTime : 0f;

        _jumpBufferTimer = 0f;

        _groundedDurationOnCurrentPlatform = 0f;

        _respawnImmunityTimer = respawnSafetyDuration;

        _stompInvulnUntilTime = 0f;
        _lastStompTime = -10f;
        _prevFootY = GetFootPosition().y;

        _lastSolidCheckpointPosition = spawnPosition;

        _lastSafePosition = spawnPosition;

        _lastStandingPlatform = null;

        _consecutiveFallCount = 0;

        _isDashing = false;

        _canDoubleJump = false;

        ResetUpdraftJumpState();

        CancelForestCardEffects();

        _isJumping = false;

        _isLaunched = false;

        _canJumpCut = false;

        _launchedDurationTimer = 0f;

        ResetConveyorHopState(clearBoostTimer: true);

        if (_ledgePromptObj != null) _ledgePromptObj.SetActive(false);



        if (_characterController != null)

            _characterController.enabled = true;



        if (HQuarterViewCamera.I != null)

        {

            HQuarterViewCamera.I.SnapToTarget();

        }



        Debug.Log($"<color=green>[플레이어 초기화]</color> 시작 지점({spawnPosition})으로 복귀 완료");

    }

    private void ResetConveyorHopState(bool clearBoostTimer)
    {
        if (clearBoostTimer) _conveyorBoostTimer = 0f;
        _lastConveyorPlatform = null;
    }

    /// <summary>
    /// 몹을 밟아 처치(Stomp)했을 때 보상으로 공중 추가 점프(Double Jump) 1회를 즉시 부여합니다.
    /// </summary>
    public void GrantStompAirJump()
    {
        _canDoubleJump = true;
    }

    /// <summary>
    /// 몹을 밟아 처치한 직후 짧은 무적(인접 몹 접촉 사망 방지)과 동시 겹침 연쇄 스톰프 윈도우를 기록합니다.
    /// </summary>
    public void OnStompedMonster(float invulnDuration = 0.28f)
    {
        _lastStompTime = Time.time;
        _stompInvulnUntilTime = Mathf.Max(_stompInvulnUntilTime, Time.time + invulnDuration);
        ClearSmartLandingTarget();
        _isCatapultLaunch = false;
        _isBounceJump = false;
        _conveyorBoostTimer = 0f;
        _launchedDurationTimer = 0f;
    }



    // [카드 스킬 효과 발동 메서드] ========================================



    /// <summary>

    /// 카드 사용 시 호출되는 효과 디스패처

    /// </summary>

    public void UseCardSkill(CardData card)

    {

        if (card == null || _isFrozen || _isDying || (GameScene.I != null && GameScene.I.IsStageCleared)) return;



        switch (card.effectType)

        {

            case E_CardEffect.DoubleJump:

                _canDoubleJump = true;

                if (!_isGrounded)

                {

                    ExecuteJump(jumpHeight * 1.1f, isDoubleJump: true);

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



        EmitJumpLandDustBurst(isLanding: false, impactIntensity: 1.1f);



        // 대시 순간 다이내믹 카메라 FOV 펀치 & 질주 셰이크

        if (HQuarterViewCamera.I != null)

        {

            HQuarterViewCamera.I.TriggerFovPunch(7.0f);

            HQuarterViewCamera.I.TriggerShake(0.22f, 0.18f);

        }



        float speed = distance / duration;

        float elapsed = 0f;

        float dashDustTimer = 0f;



        while (elapsed < duration)

        {

            _characterController.Move(direction * speed * Time.deltaTime);

            elapsed += Time.deltaTime;

            dashDustTimer -= Time.deltaTime;

            if (dashDustTimer <= 0f)

            {

                EmitMoveDustPuff(2, 0f, 1.15f);

                dashDustTimer = 0.04f;

            }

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

        // 사다리(HLadder) 주변에는 임시 발판 설치 불가
        foreach (var ladder in FindObjectsByType<HLadder>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (ladder == null) continue;
            Vector3 diff = spawnPos - ladder.transform.position;
            diff.y = 0f;
            if (diff.magnitude < 3.0f && spawnPos.y >= ladder.BottomFootY - 1.0f && spawnPos.y <= ladder.TopFootY + 1.5f)
            {
                Debug.LogWarning("[SpawnTempPlatform] 사다리 구역에는 임시 발판을 설치할 수 없습니다!");
                return;
            }
        }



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



            // 반투명 공유 머티리얼 적용 (인스턴스 누수 방지)
            var rend = cube.GetComponent<Renderer>();
            if (rend != null)
                rend.sharedMaterial = GetOrCreateTempPlatformMaterial();

        }



        // 살짝 딛고 일어설 수 있도록 미세 상승

        _velocity.y = 3.0f;

    }

    private static Material _sharedTempPlatformMaterial;
    private static Material GetOrCreateTempPlatformMaterial()
    {
        if (_sharedTempPlatformMaterial != null) return _sharedTempPlatformMaterial;
        var resMat = Resources.Load<Material>("Materials/M_TempPlatform");
        if (resMat != null)
        {
            _sharedTempPlatformMaterial = new Material(resMat);
            return _sharedTempPlatformMaterial;
        }
        var shader = Shader.Find("Universal Render Pipeline/Lit")
            ?? Shader.Find("Universal Render Pipeline/Unlit")
            ?? Shader.Find("Sprites/Default");
        if (shader != null)
        {
            _sharedTempPlatformMaterial = new Material(shader);
            _sharedTempPlatformMaterial.color = new Color(0.2f, 0.85f, 1.0f, 0.85f);
        }
        else
        {
            var brick = Resources.Load<Material>("Materials/M_DungeonBrickPlatform");
            _sharedTempPlatformMaterial = brick != null ? new Material(brick) : new Material(Shader.Find("UI/Default"));
        }
        return _sharedTempPlatformMaterial;
    }




    /// <summary>

    /// 점프 발판 또는 바운스 블록에 의해 수직 상공으로 높이 튕겨나갈 때 호출

    /// </summary>

    public void LaunchUpward(float force)

    {

        // 스페이스 연타는 높이를 올리지 않는다. 버퍼만 지워서 같은 프레임의 일반 점프가 바운스를 덮지 않게 한다.

        _jumpBufferTimer = 0f;

        _velocity.y = force;

        _coyoteTimer = 0f;

        _respawnImmunityTimer = 0f;

        _isGrounded = false;

        _isJumping = false;

        _isLaunched = true;

        _isBounceJump = true;

        _canJumpCut = false;

        _launchedDurationTimer = 0f; // 슬라임 점프는 수직 도약이므로 수평 조향/이동 입력을 차단하지 않고 즉시 100% 온전하게 허용



        float finalForce = force;

        bool isPerfect = false;



        // 퍼펙트 바운스: 슬라임 닿기 직전(-0.25s) 또는 직후(+0.15s)에 점프 키를 누른 경우 리듬 액션 보너스!
        if (enablePerfectBounceBonus && (Time.time - _lastJumpPressTime <= 0.25f))
        {
            isPerfect = true;
            finalForce *= 1.10f; // +10% 적정 도약력 증폭

            if (HQuarterViewCamera.I != null)
            {
                HQuarterViewCamera.I.TriggerFovPunch(5.5f);
                HQuarterViewCamera.I.TriggerShake(0.16f, 0.20f);
            }

            if (HSoundMng.HasClip("Platform_Trampoline"))
            {
                HSoundMng.PlayEffect("Platform_Trampoline");
            }
        }

        _velocity.y = finalForce;

        EmitJumpLandDustBurst(isLanding: false, impactIntensity: isPerfect ? 1.4f : 1.15f);

        if (HQuarterViewCamera.I != null && !isPerfect)
        {
            HQuarterViewCamera.I.TriggerFovPunch(4.5f);
            HQuarterViewCamera.I.TriggerLandingDip(0.35f);
        }
    }

    /// <summary>
    /// 몬스터 스톰프 반동 도약: 이전 발판의 스마트 유도/가속 관성을 모두 해제하고 순수 수직 반동만 부여합니다.
    /// (연쇄 스톰프 시 다음 몬스터로 자동 유도되는 현상 차단)
    /// </summary>
    public void BounceFromMonsterStomp(float verticalForce)
    {
        ClearSmartLandingTarget();
        _isCatapultLaunch = false;
        _isBounceJump = false;
        _conveyorBoostTimer = 0f;
        _launchedDurationTimer = 0f;
        _jumpBufferTimer = 0f;
        _coyoteTimer = 0f;
        _respawnImmunityTimer = 0f;
        _isGrounded = false;
        _isJumping = false;
        _isLaunched = true;
        _canJumpCut = false;
        _velocity.y = verticalForce;
        EmitJumpLandDustBurst(isLanding: false, impactIntensity: 1.15f);
    }

    /// <summary>플레이어 발바닥을 지정된 월드 좌표로 안전하게 보정합니다.</summary>
    public void PlaceFootAtSafePosition(Vector3 worldFootPos)
    {
        if (_characterController == null) _characterController = GetComponent<CharacterController>();
        float footOffsetY = transform.position.y - GetFootPosition().y;
        bool wasEnabled = _characterController != null && _characterController.enabled;
        if (_characterController != null) _characterController.enabled = false;
        transform.position = new Vector3(worldFootPos.x, worldFootPos.y + footOffsetY, worldFootPos.z);
        if (_characterController != null) _characterController.enabled = wasEnabled;
        _prevFootY = GetFootPosition().y;
    }

    /// <summary>1스테이지 튜토리얼 땅 끝 멈춤 상태에서 점프 입력 시 목표 발판으로 포물선 도약합니다.</summary>
    public void ExecuteTutorialJumpToPlatform(PuzzleInteractableObject targetPlatform)
    {
        if (targetPlatform == null)
        {
            ExecuteJump(jumpHeight);
            return;
        }

        Vector3 footPos = GetFootPosition();
        Vector3 targetPos = targetPlatform.GetSafeEntryLandingPosition(footPos);
        Vector3 toTarget = targetPos - footPos;
        float deltaY = toTarget.y;
        Vector3 flat = new Vector3(toTarget.x, 0f, toTarget.z);
        float distH = flat.magnitude;
        Vector3 launchDir = distH > 0.01f ? flat / distH : transform.forward;

        float g = Mathf.Max(1f, Mathf.Abs(gravity));
        float desiredApex = Mathf.Max(2.25f, deltaY + 1.55f);
        float upForce = Mathf.Clamp(Mathf.Sqrt(2f * g * desiredApex), 9.5f, 15.0f);
        float actualApexH = (upForce * upForce) / (2f * g);
        float tUp = upForce / g;
        float tDown = Mathf.Sqrt(2f * Mathf.Max(0.05f, actualApexH - deltaY) / g);
        float flightTime = Mathf.Max(0.35f, tUp + tDown);
        float horizSpeed = distH > 0.05f ? Mathf.Clamp(distH / flightTime, 4.5f, 13.0f) : 0f;

        SetSmartLandingTarget(targetPlatform, targetPos);

        _jumpBufferTimer = 0f;
        _coyoteTimer = 0f;
        _respawnImmunityTimer = 0f;
        _isGrounded = false;
        _isJumping = true;
        _isLaunched = true;
        _isBounceJump = false;
        _isCatapultLaunch = false;
        _canJumpCut = false;
        _externalVelocity = Vector3.zero;
        _launchedDurationTimer = Mathf.Clamp(flightTime, 0.45f, 1.4f);
        _jumpLaunchTimer = 0.28f;
        _landSquashTimer = 0f;
        _velocity.y = upForce;
        _horizontalVelocity = launchDir * horizSpeed;
        transform.rotation = Quaternion.LookRotation(launchDir, Vector3.up);

        if (jumpAudioClip != null)
        {
            if (HSoundMng.I != null) HSoundMng.I.PlayClipSafe(jumpAudioClip);
        }
        else if (HSoundMng.HasClip(SoundClipNames.PlayerJump))
        {
            HSoundMng.PlayEffect(SoundClipNames.PlayerJump);
        }

        EmitJumpLandDustBurst(isLanding: false, impactIntensity: 1.0f);
        if (HQuarterViewCamera.I != null)
            HQuarterViewCamera.I.TriggerJumpImpulse(jumpHeight, false);
    }

    /// <summary>
    /// 점프 발판 또는 바운스 블록에서 다음 목표 발판을 향해 정밀하게 도약할 때 호출 (수직 도약력 + 수평 유도 속도 통합)
    /// </summary>
    public void LaunchUpwardSmart(float force, Vector3 horizVelocity, float expectedFlightTime = 1.0f)
    {
        _jumpBufferTimer = 0f;
        _velocity.y = force;
        _coyoteTimer = 0f;
        _isGrounded = false;
        _isJumping = false;
        _isLaunched = true;
        _isBounceJump = true;
        _isCatapultLaunch = false;
        _canJumpCut = false;
        _externalVelocity = Vector3.zero; // 부스터 잔여 외력이 수평 도약 속도에 이중 합산되지 않도록 초기화
        _launchedDurationTimer = Mathf.Clamp(expectedFlightTime, 0.55f, 1.65f); // 전 비행 구간 동안 목표 발판 중심을 향한 유도 탄속 보호

        if (horizVelocity.sqrMagnitude > 0.01f)
        {
            _horizontalVelocity = horizVelocity;
        }

        float finalForce = force;
        bool isPerfect = false;

        if (enablePerfectBounceBonus && (Time.time - _lastJumpPressTime <= 0.25f))
        {
            isPerfect = true;
            finalForce *= 1.08f;

            if (HQuarterViewCamera.I != null)
            {
                HQuarterViewCamera.I.TriggerFovPunch(5.5f);
                HQuarterViewCamera.I.TriggerShake(0.16f, 0.20f);
            }
        }

        _velocity.y = finalForce;

        EmitJumpLandDustBurst(isLanding: false, impactIntensity: isPerfect ? 1.4f : 1.15f);

        if (HQuarterViewCamera.I != null && !isPerfect)
        {
            HQuarterViewCamera.I.TriggerFovPunch(4.5f);
            HQuarterViewCamera.I.TriggerLandingDip(0.35f);
        }
    }



    /// <summary>

    /// 무빙 플랫폼이나 엘리베이터 발판 탑승 시 발판의 이동량을 플레이어에게 즉시 전달

    /// </summary>

    public void ApplyExternalMotion(Vector3 deltaMove)
    {
        if (_characterController == null) _characterController = GetComponent<CharacterController>();
        if (_characterController != null && _characterController.enabled)
        {
            _characterController.Move(deltaMove);
            _carriedByPlatform = true;
        }
    }



    /// <summary>

    /// 부유 발판 탑승 중 발바닥을 발판 윗면에 맞춘다.

    /// 점프나 발사로 떠나고 있으면 끌어내리지 않는다.

    /// </summary>

    public void StickFeetToSurface(float platformTopY)
    {
        if (_characterController == null || !_characterController.enabled) return;
        if (_isJumping || _isLaunched || _velocity.y > 0.5f || _isLedgeClimbing) return;

        float lift = platformTopY + 0.03f - GetFootPosition().y;
        // 실제 발판 위에 서 있을 때의 발 파묻힘/뜸 미세 보정(최대 0.25m)만 허용
        // 발판 옆이나 허공에서 떨어지는 플레이어를 억지로 위로 끌어올리는 비정상 생존 차단
        if (lift < -0.25f || lift > 0.25f) return;

        if (lift > 0.02f)
        {
            _characterController.enabled = false;
            transform.position += Vector3.up * lift;
            _characterController.enabled = true;
        }

        else if (lift < -0.001f || lift > 0.001f)

        {

            _characterController.Move(Vector3.up * lift);

        }



        if (_velocity.y < 0f)

            _velocity.y = -2f;

        _carriedByPlatform = true;

    }



    /// <summary>

    /// 포탈 발판 등에 의해 다른 지점으로 즉시 공간이동할 때 호출

    /// </summary>

    public void TeleportTo(Vector3 destination, bool preserveAirGrace = false)

    {

        ForceExitLadder();

        CancelLedgeClimb();

        _canSlimeDive = false;
        _isSlimeDiving = false;

        if (_characterController != null)

        {

            _characterController.enabled = false;

            transform.position = destination;

            _velocity = preserveAirGrace ? new Vector3(0f, 4.2f, 0f) : Vector3.zero;

            _horizontalVelocity = Vector3.zero;

            _externalVelocity = Vector3.zero;

            _isJumping = preserveAirGrace;

            _isLaunched = false;

            _canJumpCut = false;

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

    public void EnableSlimeDive()
    {
        _canSlimeDive = true;
        _isSlimeDiving = false;
    }

    public void TriggerSlimeDive()
    {
        if (!_canSlimeDive || _isGrounded) return;
        _canSlimeDive = false;
        _isSlimeDiving = true;
        _velocity.y = -26.0f;
        _horizontalVelocity *= 0.45f;
        _canJumpCut = false;
        if (HSoundMng.HasClip(SoundClipNames.PlayerJump))
            HSoundMng.PlayEffect(SoundClipNames.PlayerJump);
        HVfxManager.PlayCardInstallVfx(transform.position + Vector3.up * 0.5f, E_CardEffect.SuperBounce);
    }

    public void LaunchSlimeSling(Vector3 horizontalDirection, float horizontalSpeed, float upwardForce)
    {
        horizontalDirection.y = 0f;
        if (horizontalDirection.sqrMagnitude < 0.01f)
            horizontalDirection = transform.forward;
        horizontalDirection.Normalize();

        _jumpBufferTimer = 0f;
        _coyoteTimer = 0f;
        _isGrounded = false;
        _isJumping = false;
        _isLaunched = true;
        _isBounceJump = true;
        _isCatapultLaunch = false;
        _canJumpCut = false;
        _externalVelocity = Vector3.zero;
        _launchedDurationTimer = 0.25f;
        _horizontalVelocity = horizontalDirection * Mathf.Max(0f, horizontalSpeed);
        _velocity.y = upwardForce;
        EnableSlimeDive();
        EmitJumpLandDustBurst(isLanding: false, impactIntensity: 1.25f);
    }



    /// <summary>

    /// 대각 발사대(Catapult) 등에 의해 수평 방향과 힘으로 포물선 발사될 때 호출

    /// </summary>

    public void LaunchInDirection(Vector3 horizontalDirection, float horizontalSpeed, float upwardForce, float expectedFlightTime = 1.25f)

    {

        horizontalDirection.y = 0f;
        if (horizontalDirection.sqrMagnitude > 0.01f)
            horizontalDirection.Normalize();

        _jumpBufferTimer = 0f;

        _horizontalVelocity = horizontalDirection * horizontalSpeed;
        _externalVelocity = Vector3.zero;
        _velocity.y = upwardForce;

        _coyoteTimer = 0f;

        _respawnImmunityTimer = 0f;

        _jumpBufferTimer = 0f;

        _isGrounded = false;

        _isJumping = false;

        _isLaunched = true;

        _isBounceJump = true; // Apex Hang/낙하 중력 급증을 우회하여 호쾌한 포물선 탄도 비행 보장

        _isCatapultLaunch = true; // 공중 감속 브레이크 면제 및 시원한 탄속 보존

        _canJumpCut = false;

        _launchedDurationTimer = Mathf.Clamp(expectedFlightTime, 0.55f, 1.85f); // 전체 포물선 비행 구간 동안 탄속 정밀 보호



        EmitJumpLandDustBurst(isLanding: false, impactIntensity: 2.6f);



        // 오우거 투석기 발사음 (등록 시 재생)
        if (HSoundMng.HasClip("Catapult_Launch"))
        {
            HSoundMng.PlayEffect("Catapult_Launch");
        }



        if (HQuarterViewCamera.I != null)

        {

            HQuarterViewCamera.I.TriggerFovPunch(11.5f);

            HQuarterViewCamera.I.TriggerShake(0.36f, 0.28f);

        }

    }



    /// <summary>

    /// 지정된 목표 좌표 아래의 유효한 지면(플레이어 자신 제외)을 감지하여 발바닥이 바닥 위에 안전하게 오도록 Y 좌표 보정

    /// </summary>

    private Vector3 GetGroundedSafePosition(Vector3 targetPos)

    {

        float halfHeight = _characterController != null ? _characterController.height * 0.5f : 1.0f;
        int hitCount = Physics.RaycastNonAlloc(targetPos + Vector3.up * 3.5f, Vector3.down, _edgeHitBuffer, 8.0f, Physics.AllLayers, QueryTriggerInteraction.Ignore);

        float minDistance = float.MaxValue;
        RaycastHit closestHit = default;
        bool found = false;

        for (int i = 0; i < hitCount; i++)
        {
            var hit = _edgeHitBuffer[i];
            if (hit.collider == null || hit.collider.gameObject == gameObject || hit.collider.transform.IsChildOf(transform))
                continue;

            if (hit.distance < minDistance)
            {
                minDistance = hit.distance;
                closestHit = hit;
                found = true;
            }
        }

        if (found)
        {
            // CharacterController의 skinWidth 바로 위에 스폰하여 공중 부유(대기 낙하) 없이 첫 프레임부터 착지 점프 가능하게 합니다.
            float groundClearance = (_characterController != null ? _characterController.skinWidth : 0.08f) + 0.005f;
            float safeY = closestHit.point.y + halfHeight + groundClearance;
            targetPos.y = safeY;
            return targetPos;
        }



        targetPos.y += halfHeight + 0.15f;

        return targetPos;

    }



    /// <summary>

    /// 지면 그립 배율 설정(1 = 일반, 작을수록 미끄러움). 빙판이 서 있는 동안 매 프레임 호출하며,

    /// 호출이 끊기면 duration 뒤 자동으로 일반 그립으로 돌아갑니다.

    /// </summary>

    public void SetSurfaceGrip(float grip, float duration = 0.15f)

    {

        _surfaceGrip = Mathf.Clamp(grip, 0.02f, 1f);

        _surfaceGripTimer = duration;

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

    /// 하피 상승 기류(Updraft) 활공 상태 및 점프 억제 타이머를 초기화합니다.

    /// </summary>

    private void ResetUpdraftJumpState()
    {
        _hasUsedUpdraftJump = false;
        _updraftGlideTimer = 0f;
        _updraftJumpSuppressedTimer = 0f;
    }

    private void CancelForestCardEffects()
    {
        if (_activeVineGrip != null)
        {
            _activeVineGrip.EndPlayerSwing(false);
            _activeVineGrip = null;
        }
        _isHangingOnVine = false;
        _vineGripNode = null;
        _vineHangElapsed = 0f;
        _vineRegrabCooldown = 0f;
        _vineSwingAngleRad = 0f;
        _vineSwingAngVel = 0f;
        _vinePumpInput = 0f;
        _amberShieldTimer = 0f;
        _amberHitInvulnTimer = 0f;
        _airDashCharges = 0;
        _airDashChargeTimer = 0f;
        _airDashSource = null;
        _amberChargesLeft = 0;
        _amberChargeReadyTimer = 0f;
        _amberChargeTimer = 0f;
        _airBurstTimer = 0f;
        if (_amberShieldVisual != null) _amberShieldVisual.SetActive(false);
        _purifyWindTimer = 0f;
        if (_purifyWindVisual != null) _purifyWindVisual.SetActive(false);
        _updraftWindGlideTimer = 0f;
        if (_vineZipCoroutine != null)
        {
            StopCoroutine(_vineZipCoroutine);
            _vineZipCoroutine = null;
        }
        _isVineZipping = false;
    }

    private float GetActiveHorizontalSpeedMultiplier()
    {
        float mult = 1f;
        if (_updraftWindGlideTimer > 0f && !_isGrounded)
            mult = Mathf.Max(mult, 1.32f);
        return mult;
    }

    private static void TickBuffVisual(ref float timer, GameObject visual, float rotSpeed, float dt)
    {
        if (timer > 0f)
        {
            timer = Mathf.Max(0f, timer - dt);
            if (visual != null)
            {
                visual.SetActive(timer > 0f);
                visual.transform.Rotate(Vector3.up, rotSpeed * dt, Space.Self);
            }
        }
        else if (visual != null && visual.activeSelf)
        {
            visual.SetActive(false);
        }
    }

    private GameObject EnsureOrbitingAuraVisual(ref GameObject auraObj, string goName, string childPrefix, PrimitiveType prim, Color color, string fallbackMatPath, int count, float radius, float yOffset, Vector3 partScale, Vector3 partEuler, float phaseOffsetDeg)
    {
        if (auraObj != null) return auraObj;
        var ring = new GameObject(goName);
        ring.transform.SetParent(transform, false);
        ring.transform.localPosition = new Vector3(0f, yOffset, 0f);

        Material mat = HVfxManager.GetGlowMaterial() ?? Resources.Load<Material>(fallbackMatPath);
        Material instMat = null;
        if (mat != null)
        {
            instMat = new Material(mat);
            instMat.color = color;
            if (instMat.HasProperty("_BaseColor")) instMat.SetColor("_BaseColor", color);
        }

        for (int i = 0; i < count; i++)
        {
            float ang = (i * (360f / count) + phaseOffsetDeg) * Mathf.Deg2Rad;
            var part = GameObject.CreatePrimitive(prim);
            part.name = $"{childPrefix}_{i}";
            var c = part.GetComponent<Collider>();
            if (c != null) Destroy(c);
            part.transform.SetParent(ring.transform, false);
            part.transform.localPosition = new Vector3(Mathf.Cos(ang) * radius, (i % 2 == 0 ? 0.10f : -0.06f), Mathf.Sin(ang) * radius);
            part.transform.localRotation = Quaternion.Euler(partEuler.x, -i * (360f / count), partEuler.z);
            part.transform.localScale = partScale;
            var r = part.GetComponent<Renderer>();
            if (r != null)
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                if (instMat != null) r.sharedMaterial = instMat;
            }
        }
        auraObj = ring;
        return auraObj;
    }

    /// <summary>
    /// 고대 호박 수호막(AmberShield) 버프를 부여해 1회 피격 방어를 제공합니다.
    /// </summary>
    public void ActivateAmberShield(float duration = 10.0f)
    {
        _amberShieldTimer = Mathf.Max(_amberShieldTimer, duration);
        var aura = EnsureOrbitingAuraVisual(
            ref _amberShieldVisual, "ForestAmberShieldAura", "AmberShard",
            PrimitiveType.Cube, new Color(0.96f, 0.72f, 0.24f, 0.90f),
            "Materials/Forest/Palette/M_Forest_FlowerYellow",
            3, 0.78f, 0.92f, new Vector3(0.18f, 0.34f, 0.18f), new Vector3(22f, 0f, 18f), 0f);
        if (aura != null) aura.SetActive(true);
    }

    /// <summary>
    /// 숲정령의 정화 순풍(PurifyWind) 오라를 표시합니다 (에어 대시 준비 표시용, 속도·점프 보정 없음).
    /// </summary>
    public void ActivatePurifyWindBuff(float duration = 6.5f)
    {
        _purifyWindTimer = Mathf.Max(_purifyWindTimer, duration);
        var aura = EnsureOrbitingAuraVisual(
            ref _purifyWindVisual, "ForestPurifyWindAura", "WindLeaf",
            PrimitiveType.Sphere, new Color(0.58f, 0.95f, 0.76f, 0.88f),
            "Materials/Forest/Palette/M_Forest_FoliageBright",
            4, 0.70f, 0.82f, new Vector3(0.24f, 0.10f, 0.14f), new Vector3(12f, 0f, -15f), 20f);
        if (aura != null) aura.SetActive(true);
    }

    /// <summary>하피 상승 기류(Updraft) 내에서 벗어난 뒤 활공 속도와 느린 낙하를 부여합니다.</summary>
    public void ActivateUpdraftWindGlideBuff(float duration = 1.65f)
    {
        _updraftWindGlideTimer = Mathf.Max(_updraftWindGlideTimer, duration);
    }

    public void BoostUpdraftRing(Vector3 forwardDir)
    {
        forwardDir.y = 0f;
        Vector3 dir = forwardDir.sqrMagnitude > 0.01f ? forwardDir.normalized : transform.forward;
        _updraftWindGlideTimer = Mathf.Max(_updraftWindGlideTimer, 2.2f);
        _velocity.y = Mathf.Max(_velocity.y, 7.2f);
        Vector3 targetHoriz = dir * moveSpeed;
        if (_horizontalVelocity.magnitude < moveSpeed)
            _horizontalVelocity = Vector3.Lerp(_horizontalVelocity, targetHoriz, 0.65f);
        TriggerFloatingBonusText("<color=#67E8F9>바람 고리 가속!</color>");
    }

    /// <summary>PurifyWind 발판을 밟으면 공중 [점프]로 쓸 수 있는 에어 대시 1회를 부여합니다.</summary>
    public void GrantAirDash(float duration, PuzzleInteractableObject source)
    {
        _airDashCharges = 1;
        _airDashChargeTimer = duration;
        _airDashSource = source;
    }

    /// <summary>AmberShield 발판을 밟으면 공중 [점프]로 쓸 수 있는 돌진 1회를 부여합니다.</summary>
    public void GrantAmberCharge(float duration)
    {
        _amberChargesLeft = 1;
        _amberChargeReadyTimer = duration;
    }

    /// <summary>점프 높이(jumpHeight)의 배수에 해당하는 초기 상승 속도를 반환합니다.</summary>
    public float GetJumpLaunchSpeed(float heightMultiplier)
    {
        float gAbs = Mathf.Max(1f, Mathf.Abs(gravity));
        return Mathf.Sqrt(2f * gAbs * jumpHeight * heightMultiplier);
    }

    /// <summary>슬라임 급강하를 켜지 않는 방향 도약 (컨베이어 끝단 점프·에어 대시·돌진 공용).</summary>
    public void LaunchDirectional(Vector3 horizontalDirection, float horizontalSpeed, float upwardSpeed, float protectSeconds)
    {
        horizontalDirection.y = 0f;
        if (horizontalDirection.sqrMagnitude < 0.01f)
            horizontalDirection = transform.forward;
        horizontalDirection.Normalize();

        _jumpBufferTimer = 0f;
        _coyoteTimer = 0f;
        _isGrounded = false;
        _isJumping = false;
        _isLaunched = true;
        _isBounceJump = true;
        _isCatapultLaunch = false;
        _canJumpCut = false;
        _externalVelocity = Vector3.zero;
        ResetConveyorHopState(clearBoostTimer: true);
        _launchedDurationTimer = protectSeconds;
        _horizontalVelocity = horizontalDirection * Mathf.Max(0f, horizontalSpeed);
        _velocity.y = upwardSpeed;
        EmitJumpLandDustBurst(isLanding: false, impactIntensity: 1.25f);
    }

    private bool CanUseAirAbility()
    {
        return !_isGrounded && _coyoteTimer <= 0f && !_hasLedgeTarget
            && !_isHangingOnVine && !_isVineZipping && !_isLedgeClimbing
            && !_isDying && !_isFrozen && _activeLadder == null;
    }

    private Vector3 GetAirAbilityDirection()
    {
        Vector3 dir = GetInputMoveDirection();
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.04f)
        {
            dir = _horizontalVelocity;
            dir.y = 0f;
        }
        if (dir.sqrMagnitude < 0.04f)
            dir = transform.forward;
        return dir.normalized;
    }

    /// <summary>공중에서 [점프]: 입력 방향으로 짧게 대시하며 주변 함정을 정화합니다 (PurifyWind).</summary>
    private bool TryAirDash()
    {
        if (_airDashCharges <= 0 || !CanUseAirAbility()) return false;

        _airDashCharges = 0;
        _airDashChargeTimer = 0f;
        _purifyWindTimer = 0f; // 대시 준비 오라 해제
        LaunchDirectional(GetAirAbilityDirection(), 14.5f, 2.5f, 0.22f);
        _airBurstTimer = 0.22f;

        if (_airDashSource != null)
            _airDashSource.PurifyHazardsAround(transform.position, 6.5f);
        if (HSoundMng.HasClip(SoundClipNames.PlayerJump))
            HSoundMng.PlayEffect(SoundClipNames.PlayerJump);
        HVfxManager.PlayCardInstallVfx(transform.position + Vector3.up * 0.6f, E_CardEffect.PurifyWind);
        TriggerFloatingBonusText("<color=#86EFAC>에어 대시!</color>");
        return true;
    }

    /// <summary>공중에서 [점프]: 호박 방패로 돌진합니다. 돌진 중 함정·몬스터에 닿으면 패링 도약이 발동됩니다 (AmberShield).</summary>
    private bool TryAmberCharge()
    {
        if (_amberShieldTimer <= 0f || _amberChargesLeft <= 0 || !CanUseAirAbility()) return false;

        _amberChargesLeft = 0;
        _amberChargeReadyTimer = 0f;
        _amberChargeDir = GetAirAbilityDirection();
        _amberChargeTimer = 0.45f;
        LaunchDirectional(_amberChargeDir, 16.5f, 1.8f, 0.45f);
        _airBurstTimer = 0.45f;

        if (HSoundMng.HasClip(SoundClipNames.CatapultLaunch))
            HSoundMng.PlayEffect(SoundClipNames.CatapultLaunch);
        HVfxManager.PlayCardInstallVfx(transform.position + Vector3.up * 0.8f, E_CardEffect.AmberShield);
        TriggerFloatingBonusText("<color=#FBBF24>호박 돌진!</color>");
        return true;
    }

    /// <summary>돌진 중 피격을 막아내고 위·앞으로 도약하며 돌진 1회를 돌려받습니다.</summary>
    private void TriggerAmberParry()
    {
        _amberChargeTimer = 0f;
        _amberHitInvulnTimer = 0.7f;
        _amberChargesLeft = 1;
        _amberChargeReadyTimer = Mathf.Max(_amberChargeReadyTimer, 4f);
        _amberShieldTimer = Mathf.Max(_amberShieldTimer, 4f);
        LaunchDirectional(_amberChargeDir, 7.5f, GetJumpLaunchSpeed(1.5f), 0.6f);
        HVfxManager.PlayCardInstallVfx(transform.position + Vector3.up * 0.8f, E_CardEffect.AmberShield);
        TriggerFloatingBonusText("<color=#FBBF24>패링 도약!</color>");
    }

    /// <summary>돌진 중 톱날/포자 피해를 소모 없이 돌파하도록 짧은 무적을 부여합니다.</summary>
    public void ActivateAmberChargeInvuln(float duration = 0.90f)
    {
        _amberHitInvulnTimer = Mathf.Max(_amberHitInvulnTimer, duration);
    }

    /// <summary>
    /// 요정의 덩굴에 점프해 매달릴 때 호출됩니다. 방향키로 몸을 흔들어 진자 반동을 모은 뒤 점프 입력 시 앞으로 도약합니다.
    /// </summary>
    public void EnterVineHang(Transform gripNode, Vector3 targetLandingPos, PuzzleInteractableObject targetPlat = null)
    {
        if (!CanGrabVine || gripNode == null) return;
        CancelLedgeClimb();
        ForceExitLadder();

        Vector3 entryHorizVel = _horizontalVelocity + _externalVelocity;

        _isHangingOnVine = true;
        _vineGripNode = gripNode;
        _activeVineGrip = gripNode.GetComponent<HForestVineGrip>();
        _vineHangElapsed = 0f;
        _vinePumpInput = 0f;

        _velocity = Vector3.zero;
        _horizontalVelocity = Vector3.zero;
        _externalVelocity = Vector3.zero;
        _isGrounded = false;
        _isJumping = false;
        _isLaunched = false;

        if (_activeVineGrip != null)
        {
            _activeVineGrip.BeginPlayerSwing(entryHorizVel);
            _vineSwingAngleRad = _activeVineGrip.SwingAngleRad;
            _vineSwingAngVel = _activeVineGrip.SwingAngularVelocity;
        }
        else
        {
            _vineSwingAngleRad = 0f;
            _vineSwingAngVel = 0f;
        }

        Vector3 face = _activeVineGrip != null ? _activeVineGrip.SwingForwardDir : transform.forward;
        face.y = 0f;
        if (face.sqrMagnitude > 0.01f)
            transform.rotation = Quaternion.LookRotation(face.normalized, Vector3.up);

        SyncBodyToVineGripTransform();
        Physics.SyncTransforms();

        if (HSoundMng.HasClip(SoundClipNames.PlayerClimb))
            HSoundMng.PlayEffect(SoundClipNames.PlayerClimb);
        HVfxManager.PlayCardInstallVfx(gripNode.position, E_CardEffect.VineZip);
        if (_activeVineGrip != null && _activeVineGrip.HasClimbElevation)
            TriggerFloatingBonusText("<color=#6EE7B7>덩굴 등반 중! 위로 올라가 흔들어 [점프] 도약</color>");
        else
            TriggerFloatingBonusText("<color=#6EE7B7>덩굴 잡기! 방향키로 흔들어 [점프] 타이밍 도약</color>");
    }

    private void SyncBodyToVineGripTransform()
    {
        if (_vineGripNode == null) return;

        float bodyPitchDeg = -_vineSwingAngleRad * Mathf.Rad2Deg * 0.85f + _vinePumpInput * 10f;
        Quaternion bodyPitchRot = Quaternion.Euler(bodyPitchDeg, 0f, 0f);
        if (_visualRoot != null)
            _visualRoot.localRotation = bodyPitchRot;

        Vector3 handLocalFromVisualRoot = new Vector3(0f, 2.86f, 0.06f);
        Vector3 handLocalOffset = new Vector3(0f, VisualBasePosY, 0.037f) + bodyPitchRot * handLocalFromVisualRoot;
        transform.position = _vineGripNode.position - transform.rotation * handLocalOffset;
    }

    private void UpdateVineHanging()
    {
        if (_vineGripNode == null || !_vineGripNode.gameObject.activeInHierarchy)
        {
            if (_activeVineGrip != null)
            {
                _activeVineGrip.EndPlayerSwing(false);
                _activeVineGrip = null;
            }
            _isHangingOnVine = false;
            if (_visualRoot != null) _visualRoot.localRotation = Quaternion.identity;
            return;
        }

        float dt = Time.deltaTime;
        _vineHangElapsed += dt;

        Vector3 face = _activeVineGrip != null ? _activeVineGrip.SwingForwardDir : transform.forward;
        face.y = 0f;
        Vector3 forwardDir = face.sqrMagnitude > 0.01f ? face.normalized : transform.forward;
        Vector3 rightDir = Vector3.Cross(Vector3.up, forwardDir).normalized;
        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(forwardDir, Vector3.up), dt * 14f);

        Vector3 moveDir = GetInputMoveDirection();
        float rawPump = moveDir.sqrMagnitude > 0.01f
            ? Mathf.Clamp(Vector3.Dot(moveDir.normalized, forwardDir), -1f, 1f)
            : 0f;
        float rawSide = moveDir.sqrMagnitude > 0.01f
            ? Mathf.Clamp(Vector3.Dot(moveDir.normalized, rightDir), -1f, 1f)
            : 0f;
        _vinePumpInput = Mathf.Lerp(_vinePumpInput, rawPump, dt * 12f);

        if (_activeVineGrip != null)
        {
            _activeVineGrip.StepPlayerSwing(rawPump, rawSide, dt);
            _vineSwingAngleRad = _activeVineGrip.SwingAngleRad;
            _vineSwingAngVel = _activeVineGrip.SwingAngularVelocity;
        }
        else
        {
            _vineSwingAngleRad = Mathf.Sin(_vineHangElapsed * 2.4f) * 0.45f;
            _vineSwingAngVel = Mathf.Cos(_vineHangElapsed * 2.4f) * 1.1f;
        }

        SyncBodyToVineGripTransform();

        bool jumpPressed = !isJumpInputBlocked &&
            (_mobileJumpPressedThisFrame || (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame));
        if (_vineHangElapsed > 0.14f && jumpPressed)
        {
            _mobileJumpPressedThisFrame = false;
            LaunchVineSwingForward(moveDir);
        }
    }

    private void LaunchVineSwingForward(Vector3 moveDir)
    {
        Vector3 releaseHorizVel;
        float releaseUpVel;
        bool isForwardSwing;
        bool isStrongRebound;
        Vector3 swingForward = _activeVineGrip != null ? _activeVineGrip.SwingForwardDir : transform.forward;

        if (_activeVineGrip != null)
        {
            _activeVineGrip.ComputePendulumReleaseVelocity(
                moveDir, out releaseHorizVel, out releaseUpVel, out isForwardSwing, out isStrongRebound);
            _activeVineGrip.EndPlayerSwing(addRecoilOnJump: true);
            _activeVineGrip = null;
        }
        else
        {
            releaseHorizVel = swingForward * 4.5f;
            releaseUpVel = 7.5f;
            isForwardSwing = true;
            isStrongRebound = false;
        }

        _isHangingOnVine = false;
        _vineRegrabCooldown = 0.75f;
        _vineSwingAngleRad = 0f;
        _vineSwingAngVel = 0f;
        _vinePumpInput = 0f;
        if (_visualRoot != null)
            _visualRoot.localRotation = Quaternion.identity;

        // 자동 경로 찾기·목표 발판 유도 완전 제거: 순수 스윙 이탈 각도·속도로 포물선 도약 + 공중 자유 조향
        ClearSmartLandingTarget();
        _vineGripNode = null;

        float horizSpeed = releaseHorizVel.magnitude;
        float cappedSpeed = Mathf.Min(horizSpeed, moveSpeed);
        Vector3 dir = horizSpeed > 0.05f ? releaseHorizVel / horizSpeed : swingForward;

        HVfxManager.PlayCardInstallVfx(transform.position + Vector3.up * 0.7f, E_CardEffect.VineZip);
        if (!isForwardSwing)
            TriggerFloatingBonusText("<color=#F87171>뒤쪽 스윙 이탈! 앞으로 흔들릴 때 뛰세요</color>");
        else if (isStrongRebound)
            TriggerFloatingBonusText("<color=#6EE7B7>덩굴 도약!</color>");
        else
            TriggerFloatingBonusText("<color=#FCD34D>반동 약함! 크게 흔든 뒤 뛰세요</color>");

        _jumpBufferTimer = 0f;
        _coyoteTimer = 0f;
        _respawnImmunityTimer = 0f;
        _horizontalVelocity = dir * cappedSpeed;
        _externalVelocity = Vector3.zero;
        _velocity.y = releaseUpVel;
        _isGrounded = false;
        _isJumping = true;
        _isLaunched = false;
        _isBounceJump = false;
        _isCatapultLaunch = false;
        _canJumpCut = false;
        _launchedDurationTimer = 0f;

        if (HSoundMng.HasClip(SoundClipNames.PlayerJump))
            HSoundMng.PlayEffect(SoundClipNames.PlayerJump);
        if (HQuarterViewCamera.I != null)
            HQuarterViewCamera.I.TriggerJumpImpulse(jumpHeight, isDoubleJump: false);
        EmitJumpLandDustBurst(isLanding: false, impactIntensity: 0.9f);
    }

    private void UpdateVineHangBoneAnimation(float dt)
    {
        if (_visualRoot == null) return;

        float swingNorm = Mathf.Clamp(_vineSwingAngleRad / (52f * Mathf.Deg2Rad), -1f, 1f);
        float velNorm = Mathf.Clamp(_vineSwingAngVel / 2.6f, -1f, 1f);
        float idleMicro = Mathf.Sin(_vineHangElapsed * 2.2f) * 0.15f;
        float kick = swingNorm * 28f + _vinePumpInput * 18f + velNorm * 9f;

        Quaternion targetSpine1 = BindSpine1Rot * Quaternion.Euler(-8f + _vinePumpInput * 10f - swingNorm * 6f, idleMicro * 4f, swingNorm * 3f);
        Quaternion targetSpine2 = BindSpine2Rot * Quaternion.Euler(-6f + _vinePumpInput * 8f - swingNorm * 5f, idleMicro * 3f, swingNorm * 2f);
        Quaternion targetHead = BindHeadRot * Quaternion.Euler(-10f + swingNorm * 8f, 0f, -idleMicro * 4f);

        Quaternion targetShL = BindShoulderLRot * Quaternion.Euler(40f, 0f, -18f);
        Quaternion targetUpL = BindUpperArmLRot * Quaternion.Euler(76f, -12f, -14f);
        Quaternion targetFoL = BindForearmLRot * Quaternion.Euler(28f, 0f, -10f);

        Quaternion targetShR = BindShoulderRRot * Quaternion.Euler(40f, 0f, 18f);
        Quaternion targetUpR = BindUpperArmRRot * Quaternion.Euler(76f, 12f, 14f);
        Quaternion targetFoR = BindForearmRRot * Quaternion.Euler(28f, 0f, 10f);

        // 반동을 모을 때 양다리가 진자·입력 박자에 맞춰 시원하게 차고 굽혀짐
        float kneeBend = Mathf.Lerp(-24f, -52f, Mathf.Abs(swingNorm) * 0.6f + Mathf.Abs(_vinePumpInput) * 0.4f);
        Quaternion targetThighL = BindThighLRot * Quaternion.Euler(14f + kick + idleMicro * 8f, 0f, 0f);
        Quaternion targetShinL = BindShinLRot * Quaternion.Euler(kneeBend - velNorm * 16f, 0f, 0f);
        Quaternion targetThighR = BindThighRRot * Quaternion.Euler(10f + kick * 0.85f - idleMicro * 8f, 0f, 0f);
        Quaternion targetShinR = BindShinRRot * Quaternion.Euler(kneeBend - velNorm * 14f, 0f, 0f);

        _visualRoot.localScale = VisualBaseScale;
        _visualRoot.localPosition = new Vector3(0f, VisualBasePosY, 0.037f);

        float s = dt * 16f;
        if (_boneSpine1 != null) _boneSpine1.localRotation = Quaternion.Slerp(_boneSpine1.localRotation, targetSpine1, s);
        if (_boneSpine2 != null) _boneSpine2.localRotation = Quaternion.Slerp(_boneSpine2.localRotation, targetSpine2, s);
        if (_boneHead != null) _boneHead.localRotation = Quaternion.Slerp(_boneHead.localRotation, targetHead, s);
        if (_boneShoulderL != null) _boneShoulderL.localRotation = Quaternion.Slerp(_boneShoulderL.localRotation, targetShL, s);
        if (_boneUpperArmL != null) _boneUpperArmL.localRotation = Quaternion.Slerp(_boneUpperArmL.localRotation, targetUpL, s);
        if (_boneForearmL != null) _boneForearmL.localRotation = Quaternion.Slerp(_boneForearmL.localRotation, targetFoL, s);
        if (_boneShoulderR != null) _boneShoulderR.localRotation = Quaternion.Slerp(_boneShoulderR.localRotation, targetShR, s);
        if (_boneUpperArmR != null) _boneUpperArmR.localRotation = Quaternion.Slerp(_boneUpperArmR.localRotation, targetUpR, s);
        if (_boneForearmR != null) _boneForearmR.localRotation = Quaternion.Slerp(_boneForearmR.localRotation, targetFoR, s);
        if (_boneThighL != null) _boneThighL.localRotation = Quaternion.Slerp(_boneThighL.localRotation, targetThighL, s);
        if (_boneShinL != null) _boneShinL.localRotation = Quaternion.Slerp(_boneShinL.localRotation, targetShinL, s);
        if (_boneThighR != null) _boneThighR.localRotation = Quaternion.Slerp(_boneThighR.localRotation, targetThighR, s);
        if (_boneShinR != null) _boneShinR.localRotation = Quaternion.Slerp(_boneShinR.localRotation, targetShinR, s);
    }

    /// <summary>
    /// 요정의 덩굴 짚라인(VineZip)으로 지정된 목표 착지점까지 부드럽게 활강 횡단합니다.
    /// </summary>
    public void BeginVineZip(Vector3 startAnchor, Vector3 targetLandingPos, Transform pulleyVisual = null, float duration = 0.80f)
    {
        if (_isVineZipping || _isDying || _isFrozen) return;
        CancelLedgeClimb();
        if (_vineZipCoroutine != null) StopCoroutine(_vineZipCoroutine);
        _vineZipCoroutine = StartCoroutine(VineZipRoutine(startAnchor, targetLandingPos, pulleyVisual, duration));
    }

    private System.Collections.IEnumerator VineZipRoutine(Vector3 startAnchor, Vector3 targetLandingPos, Transform pulleyVisual, float duration)
    {
        _isVineZipping = true;
        _isGrounded = false;
        _isJumping = false;
        _isLaunched = true;
        _isBounceJump = false;
        _velocity = Vector3.zero;
        _horizontalVelocity = Vector3.zero;
        _externalVelocity = Vector3.zero;

        Vector3 p0 = transform.position;
        Vector3 p1 = targetLandingPos;
        Vector3 flatDir = p1 - p0;
        flatDir.y = 0f;
        if (flatDir.sqrMagnitude > 0.001f)
            transform.rotation = Quaternion.LookRotation(flatDir.normalized, Vector3.up);

        float dur = Mathf.Max(0.35f, duration);
        float elapsed = 0f;
        float arcLift = Mathf.Clamp(Vector3.Distance(p0, p1) * 0.14f, 0.9f, 2.2f);

        while (elapsed < dur && !_isDying && !_isFrozen)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / dur);
            float eased = t * t * (3f - 2f * t);

            Vector3 pos = Vector3.Lerp(p0, p1, eased);
            pos.y += Mathf.Sin(t * Mathf.PI) * arcLift;

            Vector3 delta = pos - transform.position;
            if (_characterController != null && _characterController.enabled)
                _characterController.Move(delta);
            else
                transform.position = pos;

            if (pulleyVisual != null)
            {
                pulleyVisual.position = transform.position + Vector3.up * 2.05f;
            }

            bool vineCancelJump = !isJumpInputBlocked &&
                (_mobileJumpPressedThisFrame || (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame));
            if (elapsed > 0.20f && vineCancelJump)
            {
                _mobileJumpPressedThisFrame = false;
                _isVineZipping = false;
                _vineZipCoroutine = null;
                ExecuteJump(jumpHeight * 0.85f, isDoubleJump: true);
                yield break;
            }

            yield return null;
        }

        if (!_isDying)
        {
            TeleportTo(targetLandingPos);
            _velocity = new Vector3(0f, -1.5f, 0f);
            EmitJumpLandDustBurst(isLanding: true, impactIntensity: 1.0f);
        }

        if (pulleyVisual != null)
        {
            pulleyVisual.position = startAnchor + Vector3.up * 2.05f;
        }

        _isVineZipping = false;
        _isLaunched = false;
        _vineZipCoroutine = null;
    }



    /// <summary>

    /// 하피 상승 기류(Updraft) 내에서 부유·활공 중임을 알리고, 정점 안착 시 활공 점프를 재충전합니다.

    /// </summary>

    public void NotifyUpdraftGliding(bool isHoverApex)

    {

        _updraftGlideTimer = 0.18f;



        if (_hasUsedUpdraftJump && _updraftJumpSuppressedTimer <= 0f && isHoverApex && _velocity.y <= 0.25f)

        {

            _hasUsedUpdraftJump = false;

        }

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
        // 외곽 경계벽이나 몰딩 턱에 충돌/비비는 경우: 즉시 중심 방향으로 튕겨내고 아래로 미끄러뜨림 (벽 위 기어오르기/올라서기 원천 차단)
        if (hit.collider != null && IsOuterWallCollider(hit.collider))
        {
            Vector3 pushDir = new Vector3(hit.normal.x, 0f, hit.normal.z).normalized;
            if (pushDir.sqrMagnitude < 0.01f)
            {
                var sc = GameScene.I;
                Vector3 center = (sc != null && sc.HasMapBounds) ? sc.MapBounds.center : Vector3.zero;
                pushDir = (center - transform.position);
                pushDir.y = 0f;
                pushDir.Normalize();
            }
            if (hit.normal.y > 0.01f || transform.position.y >= hit.point.y)
            {
                _velocity.y = Mathf.Min(_velocity.y, -4.5f);
            }
            _horizontalVelocity += pushDir * 3.5f;
            return;
        }

        if (hit.collider != null && (hit.normal.y >= 0.15f || (hit.moveDirection.y < -0.15f && hit.point.y <= GetFootPosition().y + 0.35f)))
        {
            _lastGroundCollider = hit.collider;
        }

        // 머리보다 위에서 아래로 누르는 면만 진짜 천장이다. 발밑 발판은 점프를 취소하지 않는다.

        if (hit.normal.y < -0.45f && hit.point.y > transform.position.y + 0.2f)

            _blockedByRealCeiling = true;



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
        // 발바닥 바로 아래(최대 0.35m)에 실제로 닿아 있는 발판만 반환 (허공 비행 중 오감지 원천 차단)
        if (Physics.Raycast(footPos + Vector3.up * 0.15f, Vector3.down, out RaycastHit hit, 0.45f, Physics.AllLayers, QueryTriggerInteraction.Ignore))
        {
            var p = hit.collider.GetComponent<PuzzleInteractableObject>();
            if (p == null) p = hit.collider.GetComponentInParent<PuzzleInteractableObject>();
            return p;
        }
        return null;
    }



    /// <summary>

    /// 플레이어 머리 위에 화려한 3D 보너스 텍스트를 일시적으로 띄웁니다.

    /// </summary>

    private GameObject _pooledBonusTextObj;
    private TextMeshPro _pooledBonusTmp;
    private Coroutine _bonusTextCoroutine;

    public void TriggerFloatingBonusText(string text)
    {
        // [유저 요청]: 화면을 가리는 글씨 도배(플로팅 보너스 텍스트) 완전 제거 -> 3D 이펙트 & 캐릭터 모션으로 피드백 일원화
        if (_pooledBonusTextObj != null && _pooledBonusTextObj.activeSelf)
        {
            _pooledBonusTextObj.SetActive(false);
        }
    }

    private System.Collections.IEnumerator FloatingBonusTextRoutine(string text)
    {
        if (_pooledBonusTextObj == null)
        {
            _pooledBonusTextObj = new GameObject("FloatingBonusText");
            _pooledBonusTmp = _pooledBonusTextObj.AddComponent<TextMeshPro>();
            _pooledBonusTmp.alignment = TextAlignmentOptions.Center;
            _pooledBonusTmp.fontSize = 5.0f;
            _pooledBonusTmp.richText = true;

            var font = Resources.Load<TMP_FontAsset>("Fonts/Malgun_Clean_SDF");
            if (font == null) font = Resources.Load<TMP_FontAsset>("Fonts & Materials/Maplestory Bold SDF");
            if (font != null) _pooledBonusTmp.font = font;

            _pooledBonusTextObj.SetActive(false);
        }

        var textObj = _pooledBonusTextObj;
        var tmp = _pooledBonusTmp;
        tmp.text = text;
        textObj.transform.position = transform.position + Vector3.up * 2.2f;
        textObj.SetActive(true);

        if (_cachedMainCam == null)
        {
            _cachedMainCam = Camera.main;
            if (_cachedMainCam == null && HQuarterViewCamera.I != null)
                _cachedMainCam = HQuarterViewCamera.I.GetComponent<Camera>();
        }

        float duration = 0.7f;
        float elapsed = 0f;
        Vector3 startPos = textObj.transform.position;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float p = elapsed / duration;

            if (textObj != null)
            {
                textObj.transform.position = startPos + Vector3.up * (p * 1.2f);
                if (_cachedMainCam != null)
                {
                    textObj.transform.rotation = Quaternion.LookRotation(_cachedMainCam.transform.forward, _cachedMainCam.transform.up);
                }
                float alpha = Mathf.Clamp01((1f - p) * 1.5f);
                tmp.color = new Color(tmp.color.r, tmp.color.g, tmp.color.b, alpha);
            }
            yield return null;
        }

        if (textObj != null) textObj.SetActive(false);
    }



    private void EnsureSpeedLinesOverlay()

    {

        if (!enableSpeedLines) return;

        var hud = FindObjectOfType<UICardInventoryHUD>();

        if (hud != null)

        {

            var canvas = hud.GetComponentInParent<Canvas>();

            if (canvas != null && canvas.GetComponentInChildren<HSpeedLinesOverlay>() == null)

            {

                var overlayObj = new GameObject("HSpeedLinesOverlay");

                overlayObj.transform.SetParent(canvas.transform, false);

                overlayObj.AddComponent<HSpeedLinesOverlay>();

            }

        }

    }

}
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

    [Range(0f, 1f)] public float standingJumpBoost = 0.60f;



    [Header("[오디오 설정 (선택 사항: 미등록 시 어색한 소리 자동 배제)]")]
    [Tooltip("점프 효과음 (Resources/Sounds 의 Player_Jump 클립 자동 매핑, 미등록 시 무음)")]
    public AudioClip jumpAudioClip;
    [Tooltip("2단 점프 효과음 (Resources/Sounds 의 Player_DoubleJump 클립 자동 매핑, 미등록 시 무음)")]
    public AudioClip doubleJumpAudioClip;
    [Tooltip("착지 완충 효과음 (Resources/Sounds 의 Player_Land 클립 자동 매핑, 미등록 시 무음)")]
    public AudioClip landAudioClip;

    [Header("[점프 파라미터 (쫀득한 조작감)]")]

    public float jumpHeight = 2.35f;

    public float gravity = -22.0f;

    public float terminalVelocity = -30.0f;

    [Tooltip("점프 키를 일찍 뗐을 때 상승 감속 계수 (0~1, 낮을수록 짧게 눌렀을 때 숏점프가 됨)")]

    public float jumpCutMultiplier = 0.5f;

    [Tooltip("점프 최고점(Apex) 근처에서의 중력 완화 배율 (0~1, 정점에서 기분 좋은 체공감 부여)")]

    public float apexGravityMultiplier = 0.65f;

    [Tooltip("하강(낙하) 중력 배율 (내려올 때 더 빠르고 안정적으로 착지)")]

    public float fallGravityMultiplier = 1.35f;

    [Tooltip("발판 모서리를 벗어난 후 점프가 허용되는 유예 시간 (초)")]

    public float coyoteTime = 0.12f;

    [Tooltip("착지 직전 점프 입력 선입력 버퍼 시간 (초)")]

    public float jumpBufferTime = 0.20f;

    [Tooltip("발판 모서리(Ledge) 보정 감지 반경")]

    public float edgeCheckRadius = 0.55f;

    [Tooltip("발판 모서리(Ledge) 보정 하향 감지 거리")]

    public float edgeCheckDistance = 0.65f;



    [Header("[렛지 그랩 & 버튼 프롬프트 (벽 매달려 오르기)]")]

    [Tooltip("전방 벽을 감지하는 최대 거리")]

    public float ledgeGrabForwardDistance = 0.90f;

    [Tooltip("렛지로 인정하는 최소 높이(발 기준, m)")]

    public float ledgeGrabMinHeight = 0.4f;

    [Tooltip("렛지로 인정하는 최대 높이(발 기준, m)")]

    public float ledgeGrabMaxHeight = 1.55f;

    [Tooltip("렛지 위로 기어오르는 데 걸리는 시간(초)")]

    public float ledgeClimbDuration = 0.42f;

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

    public Vector3 Velocity => _horizontalVelocity + Vector3.up * _velocity.y;

    public Vector3 HorizontalVelocity => _horizontalVelocity;

    private static readonly RaycastHit[] _edgeHitBuffer = new RaycastHit[8];

    private static readonly RaycastHit[] _ledgeWallHitBuffer = new RaycastHit[8];

    private static readonly Collider[] _overlapColliderBuffer = new Collider[8];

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

    private Coroutine _ledgeClimbCoroutine = null;
    private Coroutine _ladderDismountCoroutine = null;

    private Vector3 _originalLocalScale = Vector3.one;



    // 렛지 감지 상태 및 3D 월드 버튼 프롬프트 UI

    private GameObject _ledgePromptObj;

    private TextMeshPro _ledgePromptText;

    private bool _hasLedgeTarget = false;
    private Camera _cachedMainCam;

    public bool HasLedgeTarget => _hasLedgeTarget;

    private Vector3 _currentClimbTargetPos;

    private Vector3 _currentLedgeEdgePos;

    private Vector3 _currentLedgeWallNormal = Vector3.forward;

    private float _ledgeForwardHoldTimer = 0f;

    // 스마트 착지 보정 (패시브 스킬 도약 시 다음 발판을 지나쳐 떨어지지 않도록 유도)
    private PuzzleInteractableObject _smartLandingTargetPlatform = null;
    private Vector3 _smartLandingTargetPos = Vector3.zero;
    private bool _hasSmartLandingTarget = false;
    private bool _wasOnConveyor = false;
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
            if (cn.StartsWith("Wall_") || cn.Contains("Wall_North") || cn.Contains("Wall_South") || cn.Contains("Wall_East") || cn.Contains("Wall_West") || cn.Contains("DungeonMap"))
                return true;
            curr = curr.parent;
        }
        // 퍼즐 발판, 기둥, 사다리가 아닌 일반 벽/울타리/경계 모델
        if (col.GetComponentInParent<PuzzleInteractableObject>() == null &&
            col.GetComponentInParent<HPillar>() == null &&
            col.GetComponentInParent<HLadder>() == null &&
            (n.Contains("Wall") || n.Contains("Fence") || n.Contains("Border") || n.Contains("Outer")))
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
        Vector3 targetPos = _smartLandingTargetPos;
        if (_smartLandingTargetPlatform != null)
        {
            targetPos = _smartLandingTargetPlatform.GetSafeEntryLandingPosition(currentPos);
            _smartLandingTargetPos = targetPos;
        }

        Vector3 toTarget = targetPos - currentPos;
        Vector3 toTargetH = new Vector3(toTarget.x, 0f, toTarget.z);
        float distH = toTargetH.magnitude;

        // 플레이어가 목표 발판보다 아래에 있는 경우(도약 높이 부족으로 실패)는 안착 어시스트를 해제하여 자연스럽게 낙하
        if (currentPos.y < targetPos.y - 0.35f)
        {
            ClearSmartLandingTarget();
            return;
        }

        // 플레이어가 정점 부근(Y속도 <= 2.5m/s)이거나 하강 중일 때 작동
        if (_velocity.y <= 2.5f)
        {
            float moveDot = (_horizontalVelocity.sqrMagnitude > 0.01f && distH > 0.01f)
                ? Vector3.Dot(_horizontalVelocity.normalized, toTargetH.normalized)
                : 1f;

            // 목표 지점을 지나쳐 넘어가려고 하는 경우 (moveDot < -0.1f)
            bool passedTarget = (_horizontalVelocity.sqrMagnitude > 0.1f && moveDot < -0.1f && distH < 3.5f);

            if (passedTarget)
            {
                // 즉시 전방 속도를 소거하고 발판 중심 방향으로 부드럽게 제동하여 낭떠러지 추락 차단
                _horizontalVelocity = Vector3.MoveTowards(_horizontalVelocity, Vector3.zero, 36.0f * Time.deltaTime);
                if (distH > 0.2f)
                {
                    _horizontalVelocity += toTargetH.normalized * (distH * 3.5f * Time.deltaTime);
                }
            }
            else if (distH <= 1.4f)
            {
                // 목표 발판 바로 위 상공: 수평 속도를 부드럽게 0으로 감속하여 안전하게 '착' 안착
                float brakePower = Mathf.Lerp(30.0f, 15.0f, distH / 1.4f);
                _horizontalVelocity = Vector3.MoveTowards(_horizontalVelocity, Vector3.zero, brakePower * Time.deltaTime);

                if (_velocity.y < -11.0f)
                {
                    _velocity.y = Mathf.MoveTowards(_velocity.y, -7.5f, 25.0f * Time.deltaTime);
                }
            }
            else if (distH <= 3.2f && _velocity.y <= 0f)
            {
                // 하강 시 과도한 수평 속도로 발판을 스쳐 날아가지 않도록 거리 비례 속도 상한 클램핑
                float maxAllowedSpeed = Mathf.Max(distH * 3.2f, 2.8f);
                if (_horizontalVelocity.magnitude > maxAllowedSpeed)
                {
                    _horizontalVelocity = _horizontalVelocity.normalized * maxAllowedSpeed;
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
        Spike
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

        // [쾌적한 오르기 및 점프 조작감 보장]
        autoClimbOnMoveForward = true;
        ledgeGrabForwardDistance = Mathf.Clamp(ledgeGrabForwardDistance, 0.85f, 0.95f);
        coyoteTime = Mathf.Clamp(coyoteTime, 0.10f, 0.15f);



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

        if (_ledgePromptObj != null)

        {

            Destroy(_ledgePromptObj);

            _ledgePromptObj = null;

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



    /// <summary>

    /// 자유 맵 둘러보기 모드 또는 카드 선택 중 플레이어의 조작 및 물리를 완전히 동결합니다.

    /// </summary>

    public void SetFreeze(bool freeze)

    {

        _isFrozen = freeze;

        if (freeze)

        {

            ForceExitLadder();

            CancelLedgeClimb();

        }



        _velocity = Vector3.zero;

        _horizontalVelocity = Vector3.zero;

        _externalVelocity = Vector3.zero;

        _isJumping = false;

        _isLaunched = false;

        _canJumpCut = false;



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
        if (_isDying) return;


        // 1. 자유 맵 둘러보기 모드 중이거나 동결 상태일 때는 캐릭터 조작/물리/낙하 완전 차단

        if (_isFrozen || (HQuarterViewCamera.I != null && HQuarterViewCamera.I.isFreeMapViewMode))

        {

            _velocity = Vector3.zero;

            _horizontalVelocity = Vector3.zero;

            _externalVelocity = Vector3.zero;

            if (_playerInputs != null) _playerInputs.move = Vector2.zero;

            if (_ledgePromptObj != null) _ledgePromptObj.SetActive(false);

            return;

        }



        // 2. 카드 드래프트 팝업 중이거나 게임 미시작/일시정지 상태일 때 조작 및 물리 동결

        if (HGameInstance.I != null && (!HGameInstance.I.isGameStarted || HGameInstance.I.isPaused))

        {

            _velocity = Vector3.zero;

            _horizontalVelocity = Vector3.zero;

            _externalVelocity = Vector3.zero;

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

        if (ladder == null || _activeLadder != null || _isFrozen || _isLedgeClimbing) return false;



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

        _conveyorBoostTimer = 0f;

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

        if (ladder != null) ladder.NotifyPlayerLeft();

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

            _isJumping = false;     // 착지 시 점프 상태 해제

            _isLaunched = false;    // 착지 시 발사 상태 해제

            _isBounceJump = false;

            _isCatapultLaunch = false;  // 착지 시 슬라임/바운스 점프 상태 해제

            _canJumpCut = false;

            _launchedDurationTimer = 0f; // 착지 시 발사 타이머 리셋

            _conveyorBoostTimer = 0f;    // 착지 시 부스터 공중 유지 리셋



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

        if (jumpReleased && _canJumpCut && !_isLaunched && _velocity.y > 0f && !_isGrounded)

        {

            _velocity.y *= jumpCutMultiplier;

            _canJumpCut = false;

        }



        if (jumpPressed)

        {

            _lastJumpPressTime = Time.time;

            _jumpBufferTimer = jumpBufferTime;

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

            // 단, 점프대 발사 중이거나 고속 상승 중(_velocity.y > 2.5f)일 때는 렛지가 점프를 삼키지 않도록 제외

            if ((jumpPressed || _mobileJumpHeld || _jumpBufferTimer > 0f) && !_isGrounded && !_isLedgeClimbing && !_isLaunched && _velocity.y <= 2.5f &&

                (_hasLedgeTarget || TryDetectLedge(out _currentClimbTargetPos, out _currentLedgeEdgePos, out _currentLedgeWallNormal)))

            {

                _jumpBufferTimer = 0f;

                StartLedgeClimb(_currentClimbTargetPos, _currentLedgeEdgePos, _currentLedgeWallNormal);

                return;

            }



            // 3. 더블 점프 (카드 효과)

            if (_jumpBufferTimer > 0f && _canDoubleJump)

            {

                ExecuteJump(jumpHeight * 0.95f, isDoubleJump: true);

                _canDoubleJump = false;

                _jumpBufferTimer = 0f;

            }

        }

    }







    /// <summary>

    /// 잡을 수 있는 턱 위치에 3D 버튼 프롬프트 UI를 생성합니다.

    /// </summary>

    private void CreateLedgePromptUI()

    {

        if (_ledgePromptObj != null) return;



        _ledgePromptObj = new GameObject("WorldLedgePromptUI");

        _ledgePromptObj.transform.SetParent(null, false);



        _ledgePromptText = _ledgePromptObj.AddComponent<TextMeshPro>();

        _ledgePromptText.alignment = TextAlignmentOptions.Center;

        _ledgePromptText.fontSize = 4.4f;

        _ledgePromptText.richText = true;

        _ledgePromptText.text = "<b><color=#00E5FF>[점프 / SPACE]</color></b> <color=#FFFFFF>오르기</color>";



        var font = Resources.Load<TMP_FontAsset>("Fonts/Malgun_Clean_SDF");

        if (font == null) font = Resources.Load<TMP_FontAsset>("Fonts & Materials/Maplestory Bold SDF");

        if (font != null) _ledgePromptText.font = font;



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



        // [오작동 원천 차단] 지상에 접지해 있거나 고속 상승 중일 때는 감지 및 UI 프롬프트를 전면 숨김

        if (_isGrounded || _velocity.y > 2.5f || _isLaunched)

        {

            _hasLedgeTarget = false;

            _ledgeForwardHoldTimer = 0f;

            if (_ledgePromptObj != null && _ledgePromptObj.activeSelf)

                _ledgePromptObj.SetActive(false);

            return;

        }



        bool ledgeDetected = TryDetectLedge(out Vector3 climbTarget, out Vector3 ledgeEdge, out Vector3 wallNormal);



        if (ledgeDetected)

        {

            _hasLedgeTarget = true;

            _currentClimbTargetPos = climbTarget;

            _currentLedgeEdgePos = ledgeEdge;

            _currentLedgeWallNormal = wallNormal;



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

                bool isPushingTowardWall = moveDir.sqrMagnitude > 0.05f && Vector3.Dot(moveDir, -wallNormal) > 0.45f;

                bool risingFromJump = _velocity.y > 0.5f;



                if (isPushingTowardWall && !risingFromJump)

                {

                    _ledgeForwardHoldTimer += Time.deltaTime;

                    if (_ledgeForwardHoldTimer >= 0.12f)

                    {

                        StartLedgeClimb(climbTarget, ledgeEdge, wallNormal);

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

    private bool TryDetectLedge(out Vector3 climbTargetPos, out Vector3 ledgeEdgePos, out Vector3 wallNormal)

    {

        climbTargetPos = Vector3.zero;

        ledgeEdgePos = Vector3.zero;

        wallNormal = Vector3.forward;



        // 1. 지상에 서 있거나 급강하 중이거나 발사/고속 상승 중일 때는 렛지 감지 비활성화 (오발동 방지)

        if (_isGrounded || _velocity.y < -16.0f || _velocity.y > 2.5f || _isLaunched)

            return false;



        Vector3 footPos = GetFootPosition();

        Vector3 forward = transform.forward;

        if (forward.sqrMagnitude < 0.01f) forward = Vector3.forward;



        // 2. 발바닥 위 0.85m ~ 1.95m (손과 상체 높이) 다중 높이에서 전방 수직 벽면 탐색

        float[] sampleHeights = { 0.85f, 1.25f, 1.65f, 1.95f };

        bool foundWall = false;

        RaycastHit bestWallHit = default;

        float minWallDist = float.MaxValue;



        for (int i = 0; i < sampleHeights.Length; i++)

        {

            Vector3 origin = footPos + Vector3.up * sampleHeights[i];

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



                // 벽과 플레이어가 정면으로 대향하고 있는지 확인 (비스듬히 스치거나 등지고 있는 경우 제외)

                Vector3 flatNormal = new Vector3(hit.normal.x, 0f, hit.normal.z).normalized;

                if (Vector3.Dot(forward, -flatNormal) < 0.45f) continue;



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

        // 퍼즐 발판, 기둥, 사다리가 아닌 일반 맵 장식/구조물은 렛지 제외
        if (ledgeHit.collider.GetComponentInParent<PuzzleInteractableObject>() == null &&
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



        // 턱 모서리 지점 및 벽 법선

        ledgeEdgePos = new Vector3(bestWallHit.point.x, ledgeHit.point.y, bestWallHit.point.z);

        climbTargetPos = landPos;

        wallNormal = bestWallNormal;

        return true;

    }



    /// <summary>

    /// 안전하게 렛지 오르기 코루틴을 시작합니다.

    /// </summary>

    private void StartLedgeClimb(Vector3 targetPos, Vector3 ledgeEdge, Vector3 wallNormal)

    {

        if (_isLedgeClimbing) return;

        if (_ledgeClimbCoroutine != null)

        {

            StopCoroutine(_ledgeClimbCoroutine);

        }

        _jumpBufferTimer = 0f;

        HSoundMng.PlayEffectIfExists(SoundClipNames.PlayerClimb);

        _ledgeClimbCoroutine = StartCoroutine(LedgeClimbRoutine(targetPos, ledgeEdge, wallNormal));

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

    private IEnumerator LedgeClimbRoutine(Vector3 targetPos, Vector3 ledgeEdge, Vector3 wallNormal)

    {

        _isLedgeClimbing = true;

        _climbAnimStage = 1;

        _climbAnimProgress = 0f;

        _hasLedgeTarget = false;

        _ledgeForwardHoldTimer = 0f;

        if (_characterController != null) _characterController.enabled = false;

        _velocity = Vector3.zero;

        _horizontalVelocity = Vector3.zero;

        _externalVelocity = Vector3.zero;

        if (_ledgePromptObj != null) _ledgePromptObj.SetActive(false);



        Vector3 startPos = transform.position;

        Vector3 baseScale = _originalLocalScale;

        Quaternion targetRot = Quaternion.LookRotation(-wallNormal, Vector3.up);

        Quaternion startRot = transform.rotation;



        // 1단계 목표: 턱 모서리 바로 바깥 매달리는 위치 (Hang)

        // 벽면 바깥쪽으로 캐릭터 반지름만큼(0.42m) 떨어지고, 머리/손이 턱 모서리에 걸치는 높이

        float charHalfHeight = _characterController != null ? (_characterController.height * 0.5f - _characterController.center.y) : 1.0f;

        Vector3 hangPos = ledgeEdge + wallNormal * 0.42f;

        hangPos.y = ledgeEdge.y + charHalfHeight - 1.25f;



        try

        {

            // 1단계: 벽 턱으로 손을 뻗어 매달리는 동작 (Hang) - 약 0.10초

            _climbAnimStage = 1;

            _climbAnimProgress = 0f;

            float hangDuration = ledgeClimbDuration * 0.22f;

            float elapsed = 0f;



            while (elapsed < hangDuration)

            {

                elapsed += Time.deltaTime;

                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / hangDuration));

                _climbAnimProgress = t;

                transform.position = Vector3.Lerp(startPos, hangPos, t);

                transform.rotation = Quaternion.Slerp(startRot, targetRot, t * 1.5f);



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

            // 호(Arc)의 정점 높이를 목표 착지 높이보다 +0.22m 더 높게 설정하여 발판 콜라이더 침범 원천 차단

            Vector3 vaultApexPos = (hangPos + targetPos) * 0.5f + Vector3.up * 0.22f;



            while (elapsed < vaultDuration)

            {

                elapsed += Time.deltaTime;

                float t = Mathf.Clamp01(elapsed / vaultDuration);

                _climbAnimProgress = t;

                // 2차 베지어 곡선으로 위쪽으로 둥글게 호를 그리며 턱 너머로 안전하게 넘어감

                Vector3 m1 = Vector3.Lerp(hangPos, vaultApexPos, t);

                Vector3 m2 = Vector3.Lerp(vaultApexPos, targetPos, t);

                transform.position = Vector3.Lerp(m1, m2, t);



                // 앞으로 살짝 숙여지는 피치 틸트 연출 (최대 14도)

                float tiltAngle = Mathf.Sin(t * Mathf.PI) * 14.0f;

                transform.rotation = targetRot * Quaternion.Euler(tiltAngle, 0f, 0f);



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

            transform.position = targetPos;

            transform.rotation = targetRot;



            while (elapsed < settleDuration)

            {

                elapsed += Time.deltaTime;

                float t = Mathf.Clamp01(elapsed / settleDuration);

                _climbAnimProgress = t;

                // 착지 스쿼시 후 복원

                float landSquash = Mathf.Sin((1f - t) * Mathf.PI * 0.5f) * 0.10f;

                transform.localScale = new Vector3(baseScale.x * (1f + landSquash * 0.4f), baseScale.y * (1f - landSquash), baseScale.z * (1f + landSquash * 0.4f));

                yield return null;

            }

        }

        finally

        {

            // [안전 복원] 코루틴이 도중에 중단(Cancel)되거나 예외가 발생해도 100% 정상 상태로 원상 복구

            transform.position = targetPos;

            transform.rotation = targetRot;

            transform.localScale = baseScale;



            if (_characterController != null)

            {

                _characterController.enabled = true;

            }

            _velocity = Vector3.zero;

            _horizontalVelocity = Vector3.zero;

            _externalVelocity = Vector3.zero;

            _isJumping = false;

            _isLaunched = false;

            _canJumpCut = false;

            _coyoteTimer = coyoteTime;

            _isLedgeClimbing = false;

            _climbAnimStage = 0;

            _climbAnimProgress = 0f;

            _hasLedgeTarget = false;

            _ledgeClimbCoroutine = null;

        }

    }



    /// <summary>

    /// 현재 조작 입력(PlayerInputs 또는 키보드)을 쿼터뷰 카메라 기준으로 변환한 정규화 수평 이동 방향을 반환합니다.

    /// </summary>

    public Vector3 GetInputMoveDirection()

    {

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

        float targetJumpVelocity = Mathf.Sqrt(targetHeight * -2f * gravity);



        if (!isDoubleJump)

        {

            // 부스터 위에서 도약 시: 고블린의 돌진 가속을 온전히 다음 발판을 향한 도약 탄도로 이양!
            // 다음 발판의 높이차와 거리에 맞는 정밀 상향 도약력(launchVy)과 전방 속도를 부여하여 안착 보장
            if (_conveyorBoostTimer > 0f)
            {
                PuzzleInteractableObject convPlat = GetCurrentStandingPlatform() ?? _lastStandingPlatform;
                if (convPlat != null && convPlat.CurrentTrait == E_CardEffect.Conveyor &&
                    convPlat.GetConveyorLeapParameters(GetFootPosition(), gravity, out float cVy, out Vector3 cVh, out var targetPlat, out var targetPos))
                {
                    SetSmartLandingTarget(targetPlat, targetPos);
                    LaunchUpwardSmart(cVy, cVh);
                    _conveyorBoostTimer = 0f;
                    _isBounceJump = true;
                    if (HSoundMng.HasClip("Booster_Launch"))
                    {
                        HSoundMng.PlayEffect("Booster_Launch");
                    }
                    if (HQuarterViewCamera.I != null)
                    {
                        HQuarterViewCamera.I.TriggerFovPunch(3.5f);
                    }
                    Debug.Log($"<color=cyan>[고블린 돌진 도약 Jump]</color> Vy={cVy:F1}m/s, Vh={cVh.magnitude:F1}m/s, 목표={targetPlat?.name}");
                    return;
                }
                else
                {
                    float boostSpeed = Mathf.Clamp(_lastConveyorBoostSpeed, 7.5f, 11.5f);
                    _horizontalVelocity = _lastConveyorBoostDir * boostSpeed;
                    _externalVelocity = Vector3.zero;
                    _conveyorBoostTimer = 0.5f;
                    _isBounceJump = true;
                    targetJumpVelocity = Mathf.Max(targetJumpVelocity, 12.0f);
                }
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

            if (hasInput)

            {

                Vector3 targetVelocity = moveDir * moveSpeed;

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

                if (_isCatapultLaunch)

                {

                    // [오우거의 투석기]: 공중 브레이킹(감속) 완전 면제! 튕겨나가는 쾌속 탄속 100% 보존

                    // WASD 입력 시 궤적 미세 조향(Steering)만 허용하여 착지 지점 정밀 보정

                    if (hasInput)

                    {

                        Vector3 steer = moveDir * 6.5f * Time.deltaTime;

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

                // 공중에서도 플레이어의 최대 달리기 속도(moveSpeed) 100%를 즉시 낼 수 있음

                float maxAirSpeed = moveSpeed;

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

                float airAccel = (_isBounceJump || _conveyorBoostTimer > 0f) ? Mathf.Max(airAcceleration, 24.0f) : airAcceleration;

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

                    // 2) 일반 점프 하강(Fall): 붕 뜨지 않고 경쾌하고 묵직하게 안정 착지

                    appliedGravity *= fallGravityMultiplier;

                }

            }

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

                _lastConveyorBoostDir = conveyorBoost.normalized;

                _lastConveyorBoostSpeed = conveyorBoost.magnitude;

                _conveyorBoostTimer = 0.35f;

                onConveyorNow = true;

                if (standingPlatform.ConveyorTargetPlatform != null)
                {
                    Vector3 safeLandingPos = standingPlatform.ConveyorTargetPlatform.GetSafeEntryLandingPosition(transform.position);
                    SetSmartLandingTarget(standingPlatform.ConveyorTargetPlatform, safeLandingPos);
                }

            }

        }



        if (!onConveyorNow && _conveyorBoostTimer > 0f)
        {
            _conveyorBoostTimer -= Time.deltaTime;
        }

        // 부스터 발판 끝에서 점프를 누르지 않고 달려 나갔을 때도 시원하게 전방으로 사출 도약하여 다음 발판에 안착
        if (_wasOnConveyor && !onConveyorNow && !_isGrounded && _velocity.y <= 0.1f)
        {
            PuzzleInteractableObject convPlat = _lastStandingPlatform;
            if (convPlat != null && convPlat.CurrentTrait == E_CardEffect.Conveyor &&
                convPlat.GetConveyorLeapParameters(GetFootPosition(), gravity, out float cVy, out Vector3 cVh, out var targetPlat, out var targetPos))
            {
                SetSmartLandingTarget(targetPlat, targetPos);
                LaunchUpwardSmart(cVy * 0.95f, cVh);
                _conveyorBoostTimer = 0f;
                _isBounceJump = true;
                if (HSoundMng.HasClip("Booster_Launch"))
                {
                    HSoundMng.PlayEffect("Booster_Launch");
                }
                if (HQuarterViewCamera.I != null)
                {
                    HQuarterViewCamera.I.TriggerFovPunch(3.5f);
                }
                Debug.Log($"<color=cyan>[고블린 돌진 사출 Leap]</color> Vy={cVy * 0.95f:F1}m/s, Vh={cVh.magnitude:F1}m/s, 목표={targetPlat?.name}");
            }
        }
        _wasOnConveyor = onConveyorNow;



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

        _blockedByRealCeiling = false;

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

            if (!_isDying) Die(EDeathCause.Lava, "낙하/용암 데스존");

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
                yield return LavaDeathRoutine();
                break;
            case EDeathCause.Monster:
                yield return MonsterDeathRoutine(hitSource);
                break;
            case EDeathCause.Spike:
                yield return SpikeDeathRoutine();
                break;
            default:
                yield return GeneralDeathRoutine();
                break;
        }

        CompleteRespawn();
    }

    private IEnumerator LavaDeathRoutine()
    {
        float duration = 0.85f;
        float elapsed = 0f;

        HSoundMng.PlayEffectIfExists(SoundClipNames.LavaSplash);
        HVfxManager.SpawnParticleBurst(transform.position, new Color(1f, 0.45f, 0.05f), new Color(1f, 0.12f, 0.02f), 28, 1.5f, 4.0f, 0.15f, 0.35f, 0.8f, false);
        HVfxManager.SpawnParticleBurst(transform.position + Vector3.up * 0.3f, new Color(0.25f, 0.2f, 0.2f, 0.7f), new Color(0.08f, 0.08f, 0.08f, 0f), 14, 0.4f, 1.2f, 0.2f, 0.45f, -0.2f, false);
        if (HQuarterViewCamera.I != null) HQuarterViewCamera.I.TriggerShake(0.35f, 0.4f);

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
        _lastSolidCheckpointPosition = targetRespawnPos;
        _lastSafePosition = targetRespawnPos;
        _lastStandingPlatform = null;
        _isDashing = false;
        _canDoubleJump = false;
        _isJumping = false;
        _isLaunched = false;
        _canJumpCut = false;
        _launchedDurationTimer = 0f;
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

        _isJumping = false;

        _isLaunched = false;

        _canJumpCut = false;

        _launchedDurationTimer = 0f;

        if (_ledgePromptObj != null) _ledgePromptObj.SetActive(false);



        if (_characterController != null)

            _characterController.enabled = true;



        if (HQuarterViewCamera.I != null)

        {

            HQuarterViewCamera.I.SnapToTarget();

        }



        Debug.Log($"<color=green>[플레이어 초기화]</color> 시작 지점({spawnPosition})으로 복귀 완료");

    }

    /// <summary>
    /// 몹을 밟아 처치(Stomp)했을 때 보상으로 공중 추가 점프(Double Jump) 1회를 즉시 부여합니다.
    /// </summary>
    public void GrantStompAirJump()
    {
        _canDoubleJump = true;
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
    /// 점프 발판 또는 바운스 블록에서 다음 목표 발판을 향해 정밀하게 도약할 때 호출 (수직 도약력 + 수평 유도 속도 통합)
    /// </summary>
    public void LaunchUpwardSmart(float force, Vector3 horizVelocity)
    {
        _jumpBufferTimer = 0f;
        _velocity.y = force;
        _coyoteTimer = 0f;
        _isGrounded = false;
        _isJumping = false;
        _isLaunched = true;
        _isBounceJump = true;
        _canJumpCut = false;
        _launchedDurationTimer = 0.45f; // 목표 발판을 향한 유도 탄속 부드럽게 보호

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

    public void TeleportTo(Vector3 destination)

    {

        ForceExitLadder();

        if (_characterController != null)

        {

            _characterController.enabled = false;

            transform.position = destination;

            _velocity = Vector3.zero;

            _horizontalVelocity = Vector3.zero;

            _externalVelocity = Vector3.zero;

            _isJumping = false;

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



    /// <summary>

    /// 대각 발사대(Catapult) 등에 의해 수평 방향과 힘으로 포물선 발사될 때 호출

    /// </summary>

    public void LaunchInDirection(Vector3 horizontalDirection, float horizontalSpeed, float upwardForce)

    {

        horizontalDirection.y = 0f;
        if (horizontalDirection.sqrMagnitude > 0.01f)
            horizontalDirection.Normalize();

        _jumpBufferTimer = 0f;

        _horizontalVelocity = horizontalDirection * horizontalSpeed;
        _externalVelocity = Vector3.zero;
        _velocity.y = upwardForce;

        _coyoteTimer = 0f;

        _jumpBufferTimer = 0f;

        _isGrounded = false;

        _isJumping = false;

        _isLaunched = true;

        _isBounceJump = true; // Apex Hang/낙하 중력 급증을 우회하여 호쾌한 포물선 탄도 비행 보장

        _isCatapultLaunch = true; // 공중 감속 브레이크 면제 및 시원한 탄속 보존

        _canJumpCut = false;

        _launchedDurationTimer = 0.95f; // 투석 비행 구간 동안 탄속 완벽 보호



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
            float safeY = closestHit.point.y + halfHeight + 0.15f;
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
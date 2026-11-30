using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 점프맵 전용 고성능 다이내믹 쿼터뷰 카메라 컨트롤러.
/// 착지 시의 잔떨림(Jitter/Wobble)과 화면 떨림을 100% 제거하고,
/// 비단결처럼 매끄러운 60fps 추적과 찰진 손맛을 구현한 카메라:
/// 1. [잔떨림 0% 단방향 착지 딥 (Zero-Jitter Smooth Dip)]: 스프링 오버슈트 진동 없이 SmoothDamp로 매끄럽게 안착
/// 2. [착지 시 고주파 셰이크 배제]: 착지할 때 화면이 바르르 떠는 노이즈를 완전 차단하여 깨끗한 시야 보장
/// 3. [낙하 시 상향 쏠림 (Fall Upward Bias & Drop Sense)]: 위에서 아래로 떨어질 때 카메라가 위로 쏠려 아찔한 낙하 고도감 연출
/// 4. [점프/하강 피치 어시스트 (Pitch Assist)]: 도약 시 상공 조망, 낙하 시 착지 발판 조망
/// 5. [시원한 질주 & 낙하 FOV (Dynamic Speed & Fall FOV)]: 질주 및 급강하 시 시원하게 확장되는 속도감
/// 6. [진행 전방 시선 리드 (Forward Lead)]: 좌우 덜렁거림 없이 다음 발판을 미리 조준하는 쾌적한 시야
/// 7. [절제된 마이크로 뱅킹 (Micro Banking)]: 0.7도 내외의 미세한 틸트로 굳어있지 않은 생동감 연출
/// 8. [자유 맵 둘러보기 모드 (FreeMapView)]: 완벽 지원
/// </summary>
public class HQuarterViewCamera : MonoBehaviour
{
    public static HQuarterViewCamera I { get; private set; }

    [Header("[추적 대상]")]
    public Transform targetTransform;

    [Header("[기본 쿼터뷰 각도 및 거리]")]
    [Tooltip("기본 상하 각도 (Pitch)")]
    public float pitchAngle = 38.0f;
    [Tooltip("기본 좌우 각도 (Yaw, 45도 쿼터뷰)")]
    public float yawAngle = 45.0f;
    [Tooltip("기본 카메라 거리")]
    public float distance = 16.5f;
    [Tooltip("플레이어 중심 높이 오프셋")]
    public float heightOffset = 1.2f;

    [Header("[1. 시선 리드 (Look-Ahead, 최적 조준선)]")]
    [Tooltip("진행 전방으로 카메라가 미리 앞을 비추는 최대 거리 (도약 발판 시야 확보)")]
    public float maxLeadDistance = 1.2f;
    [Tooltip("시선 리드 부드러움 시간")]
    public float leadSmoothTime = 0.22f;
    [Tooltip("좌우 흔들림 차단: 카메라 전방(Forward) 위주로 리드하여 시야 안정성 유지")]
    public bool leadForwardDominant = true;

    [Header("[2. 부드러운 3D 추적 & 도약 고도감]")]
    [Tooltip("카메라 3D 위치 추적 지연 시간 (비단결 같은 매끄러운 궤적)")]
    public float followSmoothTime = 0.09f;
    [Tooltip("점프 도약 시 상공을 올려다보는 피치 보정 각도 (높이감 체감)")]
    public float jumpPitchAssist = 2.4f;

    /// <summary>에디터 셋업 스크립트 하위 호환성 유지용 프로퍼티</summary>
    public float followSpeed
    {
        get => followSmoothTime;
        set => followSmoothTime = Mathf.Clamp(value, 0.04f, 0.25f);
    }

    [Header("[3. 착지 & 도약 임팩트 딥 (잔떨림 완전 제거)]")]
    [Tooltip("착지 시 카메라가 아래로 살짝 내려앉는 부드러운 깊이")]
    public float landingDipIntensity = 0.16f;
    [Tooltip("착지 딥 복원 시간 (오버슈트 진동 없이 단 한 번에 비단결처럼 제자리로 복귀)")]
    public float landingDipRecoverTime = 0.18f;

    [Header("[4. 동적 질주 FOV & 낙하 상향 쏠림 (Fall Feeling)]")]
    [Tooltip("기본 카메라 FOV")]
    public float baseFov = 58.0f;
    [Tooltip("최고 속도 질주 시 최대 FOV (시원한 질주감)")]
    public float maxSpeedFov = 66.0f;
    [Tooltip("FOV 보간 반응 속도")]
    public float fovSmoothSpeed = 5.0f;
    [Tooltip("공중 낙하 시 카메라가 위로 남겨지며 쏠리는 최대 높이 (낙하 고도감 및 시야 확보)")]
    public float maxFallUpwardOffset = 2.4f;
    [Tooltip("낙하 시 상향 쏠림 추종 시간")]
    public float fallBiasSmoothTime = 0.18f;
    [Tooltip("착지 후 원래 높이로 복귀하는 부드러움 시간")]
    public float fallBiasRecoverTime = 0.28f;
    [Tooltip("급강하 낙하 시 착지 지점을 시원하게 조망하는 피치 각도")]
    public float fallPitchAccent = 3.2f;

    [Header("[5. 생동감 넘치는 마이크로 뱅킹 (Micro Banking)]")]
    [Tooltip("좌우 회전 시 카메라 미세 롤 기울임 (0.7도 내외의 절제된 생동감)")]
    public float maxRollTiltAngle = 0.70f;
    public float rollSmoothSpeed = 6.0f;

    [Header("[자유 맵 둘러보기 모드]")]
    public bool isFreeMapViewMode = false;
    public float freeMoveSpeed = 18.0f;
    public float freeZoomSpeed = 10.0f;
    public float freeRotateSpeed = 2.5f;

    // 내부 추적 상태
    private Camera _cam;
    private HPlatformerPlayer _playerController;
    private Vector3 _currentFollowPos;
    private Vector3 _followVelocity3D = Vector3.zero;
    private Vector3 _currentLeadOffset = Vector3.zero;
    private Vector3 _leadVelocity = Vector3.zero;
    private float _currentDipOffset = 0f;
    private float _dipVelocity = 0f;
    private float _currentFallUpwardOffset = 0f;
    private float _fallUpwardVelocity = 0f;
    private float _currentRollTilt = 0f;
    private float _currentPitchOffset = 0f;
    private float _currentFovBonus = 0f;

    // 카메라 셰이크 (오직 대시/폭발 등 특수 이벤트 전용, 착지 시에는 절대 흔들지 않음)
    private float _shakeIntensity = 0f;
    private float _shakeDuration = 0f;
    private float _shakeTimer = 0f;

    // 플레이어 체공/착지 상태 감지 캐시
    private bool _wasGroundedLastFrame = true;
    private float _lastAirborneVerticalVelocity = 0f;

    // 자유 모드 캐시
    private Vector3 _freeFocusPoint;
    private float _savedDistance;
    private float _savedPitch;
    private float _savedYaw;
    private float _savedFov;

    /// <summary>카메라 시점의 수평(XZ 평면) 전방 벡터</summary>
    public Vector3 FlatForward { get; private set; } = Vector3.forward;

    /// <summary>카메라 시점의 수평(XZ 평면) 우측 벡터</summary>
    public Vector3 FlatRight { get; private set; } = Vector3.right;

    private void Awake()
    {
        I = this;
        _cam = GetComponent<Camera>();
        if (_cam != null)
        {
            _cam.fieldOfView = baseFov;
            ApplyDarkAbyssBackground(_cam);
        }
        UpdateCameraVectors();
    }

    public static void ApplyDarkAbyssBackground(Camera cam)
    {
        if (HChapterContext.IsForestScene())
        {
            ApplyForestCanopyBackground(cam);
            return;
        }

        Color abyssColor = new Color(0.012f, 0.010f, 0.015f, 1f);
        if (cam != null)
        {
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = abyssColor;
        }

        var skyMat = Resources.Load<Material>("Materials/M_DungeonAbyssSkybox");
        if (skyMat != null)
        {
            RenderSettings.skybox = skyMat;
        }
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.25f, 0.22f, 0.20f, 1f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = abyssColor;
        RenderSettings.fogStartDistance = 42f;
        RenderSettings.fogEndDistance = 95f;

        HStormAbyssAtmosphere.EnsureAtmosphere();
    }

    public static void ApplyForestCanopyBackground(Camera cam)
    {
        Color mistColor = new Color(0.42f, 0.56f, 0.49f, 1f);
        var skyMat = Resources.Load<Material>("Materials/Forest/M_ForestCanopySkybox");
        if (cam != null)
        {
            cam.clearFlags = skyMat != null ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
            cam.backgroundColor = mistColor;
        }
        if (skyMat != null)
        {
            RenderSettings.skybox = skyMat;
        }
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.64f, 0.72f, 0.65f, 1f);
        RenderSettings.ambientEquatorColor = new Color(0.45f, 0.52f, 0.44f, 1f);
        RenderSettings.ambientGroundColor = new Color(0.28f, 0.33f, 0.27f, 1f);
        RenderSettings.ambientIntensity = 0.86f;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = mistColor;
        RenderSettings.fogDensity = 0.0102f;
    }

    private void Start()
    {
        if (targetTransform == null)
        {
            var player = GameObject.Find("HPlayer");
            if (player != null)
                targetTransform = player.transform;
        }

        if (targetTransform != null)
        {
            _playerController = targetTransform.GetComponent<HPlatformerPlayer>();
            _currentFollowPos = targetTransform.position + Vector3.up * heightOffset;
        }

        SnapToTarget();
    }

    private void LateUpdate()
    {
        if (isFreeMapViewMode)
        {
            HandleFreeMapViewUpdate();
            return;
        }

        if (targetTransform == null) return;

        UpdateCameraVectors();
        UpdateDynamicPlatformerCamera();
    }

    /// <summary>
    /// 점프맵 다이내믹 카메라 연출 업데이트 (착지 시 잔떨림 0% 보장 & 낙하 상향 쏠림 지원)
    /// </summary>
    private void UpdateDynamicPlatformerCamera()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        if (_playerController == null && targetTransform != null)
        {
            _playerController = targetTransform.GetComponent<HPlatformerPlayer>();
        }

        Vector3 playerPos = targetTransform.position;
        Vector3 playerVel = _playerController != null ? _playerController.Velocity : Vector3.zero;
        Vector3 horizVel = _playerController != null ? _playerController.HorizontalVelocity : Vector3.zero;
        bool isGroundedNow = _playerController != null ? _playerController.IsGrounded : true;
        float horizSpeed = horizVel.magnitude;

        // -------------------------------------------------------------
        // [1. 착지 감지 및 잔떨림 없는 단방향 딥 (Zero-Jitter Smooth Landing)]
        // -------------------------------------------------------------
        if (!_wasGroundedLastFrame && isGroundedNow)
        {
            float impact = Mathf.Abs(Mathf.Min(0f, _lastAirborneVerticalVelocity));
            if (impact > 2.5f)
            {
                // 착지 임팩트에 비례하여 아래로 아주 부드럽고 가볍게 쿵 (-0.04m ~ -0.16m)
                float dipAmount = Mathf.Clamp(impact * 0.012f, 0.04f, landingDipIntensity);
                _currentDipOffset = -dipAmount;
                _dipVelocity = 0f;
                // ★ 잔떨림의 주범이었던 화면 노이즈 진동(TriggerShake)은 착지 시 완전 배제!
            }
        }

        if (!isGroundedNow)
        {
            _lastAirborneVerticalVelocity = playerVel.y;
        }
        _wasGroundedLastFrame = isGroundedNow;

        // ★ [잔떨림 0% 단방향 복원] 통통 튀는 스프링 진동 대신 SmoothDamp로 오버슈트 없이 매끄럽게 안착!
        _currentDipOffset = Mathf.SmoothDamp(_currentDipOffset, 0f, ref _dipVelocity, landingDipRecoverTime);

        // -------------------------------------------------------------
        // [2. 진행 방향 시선 리드 (Look-Ahead, 전방 중심 조준)]
        // -------------------------------------------------------------
        Vector3 desiredLead = Vector3.zero;
        if (horizSpeed > 0.4f)
        {
            Vector3 velDir = horizVel.normalized;
            float maxSpeed = _playerController != null ? _playerController.moveSpeed : 9.0f;
            float speedRatio = Mathf.Clamp01(horizSpeed / maxSpeed);

            if (leadForwardDominant)
            {
                // 전방(Forward)을 100% 반영하고, 좌우(Right)는 25%만 반영하여 좌우 요동 차단
                float fwdDot = Vector3.Dot(velDir, FlatForward);
                float rgtDot = Vector3.Dot(velDir, FlatRight);
                Vector3 filteredDir = (FlatForward * fwdDot) + (FlatRight * (rgtDot * 0.25f));
                desiredLead = filteredDir * (maxLeadDistance * speedRatio);
            }
            else
            {
                desiredLead = velDir * (maxLeadDistance * speedRatio);
            }
        }

        // SmoothDamp로 쫀득하게 감쇠
        _currentLeadOffset = Vector3.SmoothDamp(_currentLeadOffset, desiredLead, ref _leadVelocity, leadSmoothTime);

        // -------------------------------------------------------------
        // [3. 단일 통합 3D SmoothDamp 추적 & 낙하 상향 쏠림 (Fall Upward Bias)]
        // -------------------------------------------------------------
        Vector3 targetFocusCenter = playerPos + Vector3.up * heightOffset;
        _currentFollowPos = Vector3.SmoothDamp(_currentFollowPos, targetFocusCenter, ref _followVelocity3D, followSmoothTime);

        // ★ [위에서 아래로 떨어질 때 카메라 상향 쏠림 연출 (Fall Upward Lag & Drop Sense)]
        // 플레이어가 하강할 때 카메라 초점을 위로 띄워주어, 캐릭터가 화면 아래로 내려앉으며 아찔한 고도감 선사
        float targetFallOffset = 0f;
        if (!isGroundedNow && playerVel.y < -1.2f)
        {
            float fallSpeed = -playerVel.y;
            float fallRatio = Mathf.Clamp01((fallSpeed - 1.2f) / 18.0f);
            targetFallOffset = maxFallUpwardOffset * (fallRatio * fallRatio);
        }

        // 공중 낙하 중에는 신속하게 위로 쏠리고, 착지 시에는 부드럽게 원래 높이로 복귀
        float currentFallSmoothTime = isGroundedNow ? fallBiasRecoverTime : fallBiasSmoothTime;
        _currentFallUpwardOffset = Mathf.SmoothDamp(_currentFallUpwardOffset, targetFallOffset, ref _fallUpwardVelocity, currentFallSmoothTime);

        // 최종 카메라 초점 위치 (착지 딥 + 낙하 상향 쏠림 통합)
        Vector3 finalFocusPoint = _currentFollowPos + _currentLeadOffset + Vector3.up * (_currentDipOffset + _currentFallUpwardOffset);

        // -------------------------------------------------------------
        // [4. 점프/하강 피치 어시스트 (도약 상공 조망 & 하강 지면 조망)]
        // -------------------------------------------------------------
        float targetPitchOffset = 0f;
        if (!isGroundedNow && playerVel.y > 1.0f)
        {
            // 도약 상승 중: 카메라가 시원하게 상공을 올려다보아 도약 고도감 극대화
            float riseRatio = Mathf.Clamp01(playerVel.y / 13.0f);
            targetPitchOffset = -jumpPitchAssist * riseRatio;
        }
        else if (!isGroundedNow && playerVel.y < -2.0f)
        {
            // 하강 중: 카메라가 위로 쏠린 채 아래 착지 지점을 시원하게 조망
            float fallRatio = Mathf.Clamp01((-playerVel.y - 2.0f) / 18.0f);
            targetPitchOffset = fallPitchAccent * fallRatio;
        }
        _currentPitchOffset = Mathf.Lerp(_currentPitchOffset, targetPitchOffset, dt * 5.0f);

        // -------------------------------------------------------------
        // [5. 생동감 넘치는 마이크로 뱅킹 (Micro Banking)]
        // -------------------------------------------------------------
        float targetRoll = 0f;
        if (maxRollTiltAngle > 0.01f && horizSpeed > 1.0f)
        {
            float lateralDot = Vector3.Dot(horizVel.normalized, FlatRight);
            targetRoll = -lateralDot * maxRollTiltAngle;
        }
        _currentRollTilt = Mathf.Lerp(_currentRollTilt, targetRoll, dt * rollSmoothSpeed);

        // -------------------------------------------------------------
        // [6. 동적 질주 및 낙하 FOV]
        // -------------------------------------------------------------
        if (_cam != null)
        {
            float maxSpeed = _playerController != null ? _playerController.moveSpeed : 9.0f;
            float speedRatio = Mathf.Clamp01(horizSpeed / maxSpeed);
            float targetFov = Mathf.Lerp(baseFov, maxSpeedFov, speedRatio);

            // 고속 낙하 시 추가되는 공기 저항/체공 다이내믹 FOV (최대 +3.5도)
            if (!isGroundedNow && playerVel.y < -4.0f)
            {
                float fallFovRatio = Mathf.Clamp01((-playerVel.y - 4.0f) / 18.0f);
                targetFov += 3.5f * fallFovRatio;
            }

            // 추가 보너스 FOV (대시/부스터 펀치) 감쇠
            _currentFovBonus = Mathf.Lerp(_currentFovBonus, 0f, dt * 5.0f);
            targetFov += _currentFovBonus;

            _cam.fieldOfView = Mathf.Lerp(_cam.fieldOfView, targetFov, dt * fovSmoothSpeed);
        }

        // -------------------------------------------------------------
        // [7. 화면 셰이크 오프셋 계산 (오직 대시/폭발 등 특수 액션 전용)]
        // -------------------------------------------------------------
        Vector3 shakeOffset = Vector3.zero;
        if (_shakeTimer > 0f)
        {
            _shakeTimer -= dt;
            float t = _shakeTimer / _shakeDuration;
            float damper = t * t;
            float noiseX = (Mathf.PerlinNoise(Time.time * 28f, 0f) - 0.5f) * 2f;
            float noiseY = (Mathf.PerlinNoise(0f, Time.time * 28f) - 0.5f) * 2f;
            shakeOffset = (FlatRight * noiseX + Vector3.up * noiseY) * (_shakeIntensity * damper);
        }

        // -------------------------------------------------------------
        // [8. 최종 트랜스폼 반영]
        // -------------------------------------------------------------
        float finalPitch = pitchAngle + _currentPitchOffset;
        Quaternion targetRotation = Quaternion.Euler(finalPitch, yawAngle, _currentRollTilt);
        transform.rotation = targetRotation;

        Vector3 desiredPosition = finalFocusPoint - (transform.forward * distance) + shakeOffset;
        transform.position = desiredPosition;
    }

    /// <summary>
    /// 점프 도약 순간 호출되는 카메라 탄력 펄스 (도약의 쫀득한 손맛 제공)
    /// </summary>
    public void TriggerJumpImpulse(float jumpHeight, bool isDoubleJump = false)
    {
        // 도약 반동: 미세하게 살짝 가라앉았다가 부드럽게 복귀
        float impulse = isDoubleJump ? 0.08f : 0.05f;
        _currentDipOffset = -impulse;
        _dipVelocity = 0f;

        // 도약 FOV 펀치
        float fovPunch = isDoubleJump ? 2.5f : 1.8f;
        TriggerFovPunch(fovPunch);
    }

    /// <summary>
    /// 플레이어 위치로 카메라를 지연 없이 즉시 동기화합니다 (리스폰/씬 로드 시)
    /// </summary>
    public void SnapToTarget()
    {
        if (targetTransform == null) return;

        UpdateCameraVectors();
        _currentFollowPos = targetTransform.position + Vector3.up * heightOffset;
        _followVelocity3D = Vector3.zero;
        _currentLeadOffset = Vector3.zero;
        _leadVelocity = Vector3.zero;
        _currentDipOffset = 0f;
        _dipVelocity = 0f;
        _currentFallUpwardOffset = 0f;
        _fallUpwardVelocity = 0f;
        _currentRollTilt = 0f;
        _currentPitchOffset = 0f;
        _currentFovBonus = 0f;
        _shakeTimer = 0f;

        Quaternion targetRotation = Quaternion.Euler(pitchAngle, yawAngle, 0f);
        transform.rotation = targetRotation;

        Vector3 focusPoint = _currentFollowPos;
        transform.position = focusPoint - (transform.forward * distance);

        if (_cam != null)
        {
            _cam.fieldOfView = baseFov;
        }
    }

    /// <summary>
    /// 외부 액션(대시/폭발 등) 시 호출 가능한 화면 흔들림 효과 (착지 시에는 불필요한 떨림 방지를 위해 호출되지 않음)
    /// </summary>
    public void TriggerShake(float intensity, float duration = 0.2f)
    {
        if (intensity > _shakeIntensity || _shakeTimer <= 0f)
        {
            _shakeIntensity = intensity;
            _shakeDuration = Mathf.Max(0.05f, duration);
            _shakeTimer = _shakeDuration;
        }
    }

    /// <summary>
    /// 대시, 부스터, 점프대 발사 시 순간적인 FOV 펀치 효과 부여
    /// </summary>
    public void TriggerFovPunch(float bonusFov)
    {
        _currentFovBonus = Mathf.Clamp(_currentFovBonus + bonusFov, -8f, 12f);
    }

    /// <summary>
    /// 강제 수직 딥 오프셋 부여 (점프대/특수 기믹 작동 시)
    /// </summary>
    public void TriggerLandingDip(float dipAmount)
    {
        _currentDipOffset = -Mathf.Clamp(dipAmount, 0.02f, 0.45f);
        _dipVelocity = 0f;
    }

    public void EnterFreeMapViewMode()
    {
        isFreeMapViewMode = true;
        _savedDistance = distance;
        _savedPitch = pitchAngle;
        _savedYaw = yawAngle;
        if (_cam != null) _savedFov = _cam.fieldOfView;

        if (targetTransform != null)
            _freeFocusPoint = targetTransform.position + Vector3.up * heightOffset;
        else
            _freeFocusPoint = new Vector3(10f, 2f, 12f);

        // 플레이어 캐릭터 이동/조작/낙하 완전 동결
        var player = targetTransform != null ? targetTransform.GetComponent<HPlatformerPlayer>() : null;
        if (player == null) player = FindObjectOfType<HPlatformerPlayer>();
        if (player != null)
        {
            player.SetFreeze(true);
        }
    }

    public void ExitFreeMapViewMode()
    {
        isFreeMapViewMode = false;
        distance = _savedDistance;
        pitchAngle = _savedPitch;
        yawAngle = _savedYaw;
        if (_cam != null && _savedFov > 10f) _cam.fieldOfView = _savedFov;

        // 플레이어 동결 해제
        var player = targetTransform != null ? targetTransform.GetComponent<HPlatformerPlayer>() : null;
        if (player == null) player = FindObjectOfType<HPlatformerPlayer>();
        if (player != null)
        {
            player.SetFreeze(false);
        }

        SnapToTarget();
    }

    private void HandleFreeMapViewUpdate()
    {
        UpdateCameraVectors();

        // 1. 키보드 이동 입력 (W, A, S, D / 방향키, Q, E로 높이 조절)
        var kb = Keyboard.current;
        if (kb != null)
        {
            float h = 0f;
            float v = 0f;
            float elevation = 0f;

            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) v += 1f;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) v -= 1f;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) h += 1f;
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) h -= 1f;
            if (kb.eKey.isPressed || kb.pageUpKey.isPressed) elevation += 1f;
            if (kb.qKey.isPressed || kb.pageDownKey.isPressed) elevation -= 1f;

            float speed = freeMoveSpeed * (kb.leftShiftKey.isPressed ? 2.2f : 1.0f);
            Vector3 moveDelta = (FlatForward * v + FlatRight * h + Vector3.up * elevation) * (speed * Time.unscaledDeltaTime);
            _freeFocusPoint += moveDelta;
        }

        // 2. 마우스 입력 (우클릭 드래그로 회전, 휠 스크롤로 줌)
        var mouse = Mouse.current;
        if (mouse != null)
        {
            if (mouse.rightButton.isPressed)
            {
                Vector2 delta = mouse.delta.ReadValue();
                yawAngle += delta.x * freeRotateSpeed * 0.1f;
                pitchAngle = Mathf.Clamp(pitchAngle - delta.y * freeRotateSpeed * 0.1f, 10f, 85f);
            }

            float scroll = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(scroll) > 0.01f)
            {
                distance = Mathf.Clamp(distance - Mathf.Sign(scroll) * freeZoomSpeed * 0.5f, 5f, 65f);
            }
        }

        // 3. 카메라 트랜스폼 반영
        Quaternion targetRotation = Quaternion.Euler(pitchAngle, yawAngle, 0f);
        transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, Time.unscaledDeltaTime * 15f);

        Vector3 desiredPosition = _freeFocusPoint - (transform.forward * distance);
        transform.position = Vector3.Lerp(transform.position, desiredPosition, Time.unscaledDeltaTime * 12f);
    }

    private void UpdateCameraVectors()
    {
        Vector3 fwd = Quaternion.Euler(0f, yawAngle, 0f) * Vector3.forward;
        Vector3 rgt = Quaternion.Euler(0f, yawAngle, 0f) * Vector3.right;

        fwd.y = 0f;
        rgt.y = 0f;

        FlatForward = fwd.normalized;
        FlatRight = rgt.normalized;
    }
}

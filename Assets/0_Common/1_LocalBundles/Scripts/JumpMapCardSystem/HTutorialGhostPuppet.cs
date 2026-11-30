using System.Collections;
using UnityEngine;

/// <summary>
/// 튜토리얼 시연 전용 데모 캐릭터(수습 기사 토마스 복제본).
/// HPlatformerPlayer의 절차적 본 애니메이션 공식을 100% 그대로 사용하여
/// 1) 조작키 이동 & 점프, 2) 벽 모서리 잡고 오르기(Ledge Climb), 3) 특성 카드 설치 & 슬라임 슈퍼 도약을
/// 실제 인게임 던전 안에서 자연스러운 모션으로 시연합니다.
/// </summary>
public class HTutorialGhostPuppet : MonoBehaviour
{
    public enum EDemoKey
    {
        None,
        KeyW,
        KeyA,
        KeyS,
        KeyD,
        KeyJump,
        ClimbPrompt,
        CardDenyDrag,
        CardDrag,
        CardDrop
    }

    [Header("[진행 정보]")]
    public int currentChapter = 1;
    public float chapterProgress = 0f;
    public EDemoKey activeKey = EDemoKey.None;

    // 본(Bone) 트랜스폼 캐시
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

    // FBX 원본 바인드 포즈 회전값 (HPlatformerPlayer와 100% 동일)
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

    private static readonly Vector3 VisualBaseScale = new Vector3(0.78f, 0.78f, 0.78f);
    private const float VisualBasePosY = -1.269f;

    // 애니메이션 상태 변수 (HPlatformerPlayer.UpdateCharacterVisualAnimation 동일 구조)
    private bool _isGrounded = true;
    private float _speedRatio = 0f;
    private float _vertSpeed = 0f;
    private float _walkCyclePhase = 0f;
    private float _jumpLaunchTimer = 0f;
    private float _landSquashTimer = 0f;
    private float _landImpactVelocity = 8f;

    private bool _isLedgeClimbing = false;
    private int _climbAnimStage = 0; // 1: Hang, 2: Vault, 3: Settle
    private float _climbAnimProgress = 0f;

    private Coroutine _chapterRoutine;
    private HTutorialVideoStage _stage;
    private float _dustTimer = 0f;

    public void Initialize(HTutorialVideoStage stage)
    {
        _stage = stage;
        CacheBones();
    }

    private void CacheBones()
    {
        _visualRoot = transform.Find("ch");
        if (_visualRoot == null && transform.childCount > 0)
        {
            _visualRoot = transform.GetChild(0);
        }
        if (_visualRoot == null) return;

        var rootRenderer = GetComponent<MeshRenderer>();
        if (rootRenderer != null) rootRenderer.enabled = false;

        // 모든 하위 트랜스폼 활성화 및 Default 레이어(0) 보장
        foreach (var tr in _visualRoot.GetComponentsInChildren<Transform>(true))
        {
            tr.gameObject.SetActive(true);
            tr.gameObject.layer = 0;
        }

        // 혹시 남아있을 수 있는 Animator 비활성화 (절차적 본 회전 보장)
        foreach (var anim in _visualRoot.GetComponentsInChildren<Animator>(true))
        {
            anim.enabled = false;
        }

        _visualRoot.localPosition = new Vector3(0f, VisualBasePosY, 0.037f);
        _visualRoot.localRotation = Quaternion.identity;
        _visualRoot.localScale = VisualBaseScale;

        foreach (var smr in _visualRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            smr.updateWhenOffscreen = true;
            smr.enabled = true;
        }
        foreach (var mr in _visualRoot.GetComponentsInChildren<MeshRenderer>(true))
        {
            mr.enabled = true;
        }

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

        ApplyInitialStandingPose();
    }

    private void ApplyInitialStandingPose()
    {
        if (_boneSpine1 != null) _boneSpine1.localRotation = BindSpine1Rot;
        if (_boneSpine2 != null) _boneSpine2.localRotation = BindSpine2Rot;
        if (_boneHead != null) _boneHead.localRotation = BindHeadRot;
        if (_boneShoulderL != null) _boneShoulderL.localRotation = BindShoulderLRot * Quaternion.Euler(0f, 0f, 18f);
        if (_boneUpperArmL != null) _boneUpperArmL.localRotation = BindUpperArmLRot * Quaternion.Euler(6f, 0f, 44f);
        if (_boneForearmL != null) _boneForearmL.localRotation = BindForearmLRot * Quaternion.Euler(12f, 0f, 10f);
        if (_boneShoulderR != null) _boneShoulderR.localRotation = BindShoulderRRot * Quaternion.Euler(0f, 0f, -18f);
        if (_boneUpperArmR != null) _boneUpperArmR.localRotation = BindUpperArmRRot * Quaternion.Euler(6f, 0f, -44f);
        if (_boneForearmR != null) _boneForearmR.localRotation = BindForearmRRot * Quaternion.Euler(12f, 0f, -10f);
        if (_boneThighL != null) _boneThighL.localRotation = BindThighLRot;
        if (_boneShinL != null) _boneShinL.localRotation = BindShinLRot;
        if (_boneThighR != null) _boneThighR.localRotation = BindThighRRot;
        if (_boneShinR != null) _boneShinR.localRotation = BindShinRRot;
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;
        if (dt <= 0f || dt > 0.1f) dt = 0.016f;

        UpdateCharacterVisualAnimation(dt);

        // 달리기 중 발밑 먼지 이펙트
        if (_isGrounded && !_isLedgeClimbing && _speedRatio > 0.4f)
        {
            _dustTimer -= dt;
            if (_dustTimer <= 0f)
            {
                _dustTimer = 0.16f;
                Vector3 footPos = transform.position + Vector3.down * 0.95f;
                HVfxManager.SpawnParticleBurst(
                    footPos,
                    new Color(0.82f, 0.76f, 0.65f, 0.75f),
                    new Color(0.95f, 0.92f, 0.85f, 0.5f),
                    count: 3, speedMin: 0.4f, speedMax: 1.2f, sizeMin: 0.12f, sizeMax: 0.22f, gravity: -0.1f, useStar: false);
            }
        }
    }

    private void TriggerJumpLaunch(float upVelocity = 9.5f)
    {
        _isGrounded = false;
        _vertSpeed = upVelocity;
        _jumpLaunchTimer = 0.28f;
        Vector3 footPos = transform.position + Vector3.down * 0.95f;
        HVfxManager.SpawnParticleBurst(
            footPos,
            new Color(0.88f, 0.82f, 0.70f, 0.85f),
            Color.white,
            count: 8, speedMin: 0.8f, speedMax: 2.2f, sizeMin: 0.15f, sizeMax: 0.28f, gravity: 0.2f, useStar: false);
    }

    private void TriggerLanding(float impactVel = 9.0f)
    {
        _isGrounded = true;
        _vertSpeed = 0f;
        _landImpactVelocity = impactVel;
        _landSquashTimer = 0.26f;
        Vector3 footPos = transform.position + Vector3.down * 0.95f;
        HVfxManager.SpawnParticleBurst(
            footPos,
            new Color(0.88f, 0.82f, 0.70f, 0.85f),
            Color.white,
            count: 10, speedMin: 1.0f, speedMax: 2.6f, sizeMin: 0.16f, sizeMax: 0.30f, gravity: 0.3f, useStar: false);
    }

    private void ResetAnimState()
    {
        _isGrounded = true;
        _speedRatio = 0f;
        _vertSpeed = 0f;
        _walkCyclePhase = 0f;
        _jumpLaunchTimer = 0f;
        _landSquashTimer = 0f;
        _isLedgeClimbing = false;
        _climbAnimStage = 0;
        _climbAnimProgress = 0f;
        transform.localScale = Vector3.one;
        if (_visualRoot != null)
        {
            _visualRoot.localPosition = new Vector3(0f, VisualBasePosY, 0.037f);
            _visualRoot.localRotation = Quaternion.identity;
            _visualRoot.localScale = VisualBaseScale;
        }
        ApplyInitialStandingPose();
    }

    public void PlayChapter(int chapter)
    {
        currentChapter = Mathf.Clamp(chapter, 1, 3);
        if (_chapterRoutine != null)
        {
            StopCoroutine(_chapterRoutine);
        }

        ResetAnimState();

        switch (currentChapter)
        {
            case 1:
                _chapterRoutine = StartCoroutine(RoutineChapter1_Movement());
                break;
            case 2:
                _chapterRoutine = StartCoroutine(RoutineChapter2_LedgeClimb());
                break;
            case 3:
                _chapterRoutine = StartCoroutine(RoutineChapter3_CardInteraction());
                break;
        }
    }

    // =========================================================================
    // 챕터 1: 조작키 이동 & 기본 점프 시연 (WASD / 조이스틱 + 점프)
    // =========================================================================
    private IEnumerator RoutineChapter1_Movement()
    {
        const float totalDuration = 5.2f;

        while (true)
        {
            ResetAnimState();
            Vector3 origin = _stage.StageRootPos;
            Vector3 startPos = origin + new Vector3(0f, 1.5f, -2.0f);
            transform.position = startPos;
            transform.rotation = Quaternion.Euler(0f, 0f, 0f);
            activeKey = EDemoKey.None;
            chapterProgress = 0f;
            float elapsed = 0f;

            // 1. 대기 자세 (0.0s ~ 0.5s)
            float stepDur = 0.5f;
            float t = 0f;
            while (t < stepDur)
            {
                float dt = Time.unscaledDeltaTime;
                t += dt;
                elapsed += dt;
                chapterProgress = elapsed / totalDuration;
                _isGrounded = true;
                _speedRatio = 0f;
                yield return null;
            }

            // 2. [A] 키 좌측 대각선 이동 (0.5s ~ 1.3s)
            activeKey = EDemoKey.KeyA;
            Vector3 p0 = transform.position;
            Vector3 p1 = origin + new Vector3(-1.6f, 1.5f, -0.6f);
            Quaternion targetRot = Quaternion.LookRotation((p1 - p0).normalized, Vector3.up);
            stepDur = 0.8f;
            t = 0f;
            while (t < stepDur)
            {
                float dt = Time.unscaledDeltaTime;
                t += dt;
                elapsed += dt;
                float p = Mathf.Clamp01(t / stepDur);
                float sp = Mathf.SmoothStep(0f, 1f, p);
                transform.position = Vector3.Lerp(p0, p1, sp);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, dt * 14f);
                _isGrounded = true;
                _speedRatio = Mathf.Sin(p * Mathf.PI) * 0.25f + 0.78f;
                chapterProgress = elapsed / totalDuration;
                yield return null;
            }

            // 3. [D] 키 우측 대각선 이동 (1.3s ~ 2.2s)
            activeKey = EDemoKey.KeyD;
            p0 = transform.position;
            p1 = origin + new Vector3(1.6f, 1.5f, 0.8f);
            targetRot = Quaternion.LookRotation((p1 - p0).normalized, Vector3.up);
            stepDur = 0.9f;
            t = 0f;
            while (t < stepDur)
            {
                float dt = Time.unscaledDeltaTime;
                t += dt;
                elapsed += dt;
                float p = Mathf.Clamp01(t / stepDur);
                float sp = Mathf.SmoothStep(0f, 1f, p);
                transform.position = Vector3.Lerp(p0, p1, sp);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, dt * 14f);
                _isGrounded = true;
                _speedRatio = Mathf.Sin(p * Mathf.PI) * 0.25f + 0.78f;
                chapterProgress = elapsed / totalDuration;
                yield return null;
            }

            // 4. [W] 키 정면 질주 (2.2s ~ 3.0s)
            activeKey = EDemoKey.KeyW;
            p0 = transform.position;
            p1 = origin + new Vector3(0f, 1.5f, 2.4f);
            targetRot = Quaternion.LookRotation((p1 - p0).normalized, Vector3.up);
            stepDur = 0.8f;
            t = 0f;
            while (t < stepDur)
            {
                float dt = Time.unscaledDeltaTime;
                t += dt;
                elapsed += dt;
                float p = Mathf.Clamp01(t / stepDur);
                transform.position = Vector3.Lerp(p0, p1, Mathf.SmoothStep(0f, 1f, p));
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, dt * 14f);
                _isGrounded = true;
                _speedRatio = 1.0f;
                chapterProgress = elapsed / totalDuration;
                yield return null;
            }

            // 5. [JUMP] 용암 위 발판 간격 뛰어넘기 도약! (3.0s ~ 3.75s)
            activeKey = EDemoKey.KeyJump;
            TriggerJumpLaunch(9.5f);
            p0 = transform.position;
            p1 = origin + new Vector3(0f, 1.5f, 6.2f);
            targetRot = Quaternion.Euler(0f, 0f, 0f);
            stepDur = 0.75f;
            t = 0f;
            while (t < stepDur)
            {
                float dt = Time.unscaledDeltaTime;
                t += dt;
                elapsed += dt;
                float p = Mathf.Clamp01(t / stepDur);
                float arcY = 4f * p * (1f - p) * 2.05f;
                Vector3 horiz = Vector3.Lerp(p0, p1, p);
                transform.position = new Vector3(horiz.x, horiz.y + arcY, horiz.z);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, dt * 14f);
                _isGrounded = false;
                _speedRatio = 0.9f;
                _vertSpeed = Mathf.Lerp(9.5f, -9.5f, p);
                chapterProgress = elapsed / totalDuration;
                yield return null;
            }

            // 6. 착지 후 앞으로 두 걸음 더 달린 뒤 정지 (3.75s ~ 5.2s)
            TriggerLanding(9.5f);
            activeKey = EDemoKey.KeyW;
            p0 = transform.position;
            p1 = origin + new Vector3(0f, 1.5f, 7.6f);
            stepDur = 0.55f;
            t = 0f;
            while (t < stepDur)
            {
                float dt = Time.unscaledDeltaTime;
                t += dt;
                elapsed += dt;
                float p = Mathf.Clamp01(t / stepDur);
                transform.position = Vector3.Lerp(p0, p1, Mathf.SmoothStep(0f, 1f, p));
                _isGrounded = true;
                _speedRatio = Mathf.Lerp(0.9f, 0f, p);
                chapterProgress = elapsed / totalDuration;
                yield return null;
            }

            activeKey = EDemoKey.None;
            _speedRatio = 0f;
            stepDur = 0.9f;
            t = 0f;
            while (t < stepDur)
            {
                float dt = Time.unscaledDeltaTime;
                t += dt;
                elapsed += dt;
                chapterProgress = Mathf.Clamp01(elapsed / totalDuration);
                yield return null;
            }
        }
    }

    // =========================================================================
    // 챕터 2: 벽 모서리 잡고 오르기 (Ledge Climb) 시연
    // =========================================================================
    private IEnumerator RoutineChapter2_LedgeClimb()
    {
        const float totalDuration = 4.8f;

        while (true)
        {
            ResetAnimState();
            Vector3 origin = _stage.StageRootPos;
            Vector3 startPos = origin + new Vector3(0f, 1.5f, -1.2f);
            transform.position = startPos;
            transform.rotation = Quaternion.Euler(0f, 0f, 0f);
            activeKey = EDemoKey.None;
            chapterProgress = 0f;
            _stage.SetLedgePromptVisible(false);
            float elapsed = 0f;

            // 1. 준비 대기 (0.0s ~ 0.45s)
            float stepDur = 0.45f;
            float t = 0f;
            while (t < stepDur)
            {
                float dt = Time.unscaledDeltaTime;
                t += dt;
                elapsed += dt;
                _isGrounded = true;
                _speedRatio = 0f;
                chapterProgress = elapsed / totalDuration;
                yield return null;
            }

            // 2. [W] 높은 성벽 단차를 향해 질주 (0.45s ~ 1.35s)
            activeKey = EDemoKey.KeyW;
            Vector3 wallFootPos = origin + new Vector3(0f, 1.5f, 1.55f);
            stepDur = 0.9f;
            t = 0f;
            while (t < stepDur)
            {
                float dt = Time.unscaledDeltaTime;
                t += dt;
                elapsed += dt;
                float p = Mathf.Clamp01(t / stepDur);
                transform.position = Vector3.Lerp(startPos, wallFootPos, Mathf.SmoothStep(0f, 1f, p));
                _isGrounded = true;
                _speedRatio = 1.0f;
                chapterProgress = elapsed / totalDuration;
                yield return null;
            }

            // 3. [JUMP] 성벽 모서리를 향해 도약! (1.35s ~ 1.85s)
            activeKey = EDemoKey.KeyJump;
            TriggerJumpLaunch(9.2f);
            // 성벽 전면 Z = 2.95, 상단 표면 Y = 2.80
            Vector3 ledgeEdge = origin + new Vector3(0f, 2.80f, 2.95f);
            Vector3 wallNormal = Vector3.back;
            Vector3 hangPos = ledgeEdge + wallNormal * 0.42f;
            hangPos.y = ledgeEdge.y + 1.0f - 1.25f; // Y = 2.55 (손이 정확히 2.80 모서리에 걸침)

            stepDur = 0.5f;
            t = 0f;
            while (t < stepDur)
            {
                float dt = Time.unscaledDeltaTime;
                t += dt;
                elapsed += dt;
                float p = Mathf.Clamp01(t / stepDur);
                // 상승 포물선으로 벽 턱 바로 앞까지 도약
                Vector3 pos = Vector3.Lerp(wallFootPos, hangPos, p);
                pos.y += Mathf.Sin(p * Mathf.PI) * 0.35f;
                transform.position = pos;
                _isGrounded = false;
                _speedRatio = 0.6f;
                _vertSpeed = Mathf.Lerp(9.2f, 1.0f, p);
                chapterProgress = elapsed / totalDuration;
                yield return null;
            }

            // 4. [1단계: Hang & Grab] 턱 모서리를 양손으로 짚고 매달림 + [SPACE 오르기] 표시 (1.85s ~ 2.35s)
            activeKey = EDemoKey.ClimbPrompt;
            _stage.SetLedgePromptVisible(true);
            _isLedgeClimbing = true;
            _climbAnimStage = 1;
            _climbAnimProgress = 0f;
            transform.position = hangPos;
            transform.rotation = Quaternion.Euler(0f, 0f, 0f);

            stepDur = 0.5f;
            t = 0f;
            while (t < stepDur)
            {
                float dt = Time.unscaledDeltaTime;
                t += dt;
                elapsed += dt;
                float p = Mathf.Clamp01(t / stepDur);
                _climbAnimProgress = p;
                chapterProgress = elapsed / totalDuration;
                yield return null;
            }

            // 5. [2단계: Pull-Up & Clamber] 턱을 힘껏 누르며 2차 베지어 곡선으로 성벽 위로 올라탐 (2.35s ~ 3.05s)
            activeKey = EDemoKey.KeyJump;
            _stage.SetLedgePromptVisible(false);
            _climbAnimStage = 2;
            _climbAnimProgress = 0f;
            Vector3 targetTopPos = origin + new Vector3(0f, 3.80f, 3.85f); // 성벽 상단 Y = 2.80 + 캐릭터 반높이 1.0 = 3.80
            Vector3 vaultApexPos = (hangPos + targetTopPos) * 0.5f + Vector3.up * 0.25f;

            stepDur = 0.7f;
            t = 0f;
            while (t < stepDur)
            {
                float dt = Time.unscaledDeltaTime;
                t += dt;
                elapsed += dt;
                float p = Mathf.Clamp01(t / stepDur);
                _climbAnimProgress = p;

                Vector3 m1 = Vector3.Lerp(hangPos, vaultApexPos, p);
                Vector3 m2 = Vector3.Lerp(vaultApexPos, targetTopPos, p);
                transform.position = Vector3.Lerp(m1, m2, p);

                float tiltAngle = Mathf.Sin(p * Mathf.PI) * 14.0f;
                transform.rotation = Quaternion.Euler(tiltAngle, 0f, 0f);

                chapterProgress = elapsed / totalDuration;
                yield return null;
            }

            // 6. [3단계: Settle] 성벽 상단 안착 및 자세 복귀 (3.05s ~ 3.35s)
            _climbAnimStage = 3;
            _climbAnimProgress = 0f;
            transform.position = targetTopPos;
            transform.rotation = Quaternion.Euler(0f, 0f, 0f);
            TriggerLanding(6.0f);

            stepDur = 0.3f;
            t = 0f;
            while (t < stepDur)
            {
                float dt = Time.unscaledDeltaTime;
                t += dt;
                elapsed += dt;
                _climbAnimProgress = Mathf.Clamp01(t / stepDur);
                chapterProgress = elapsed / totalDuration;
                yield return null;
            }

            // 7. 성벽 위를 앞으로 당당하게 달려가며 마무리 (3.35s ~ 4.8s)
            _isLedgeClimbing = false;
            _climbAnimStage = 0;
            activeKey = EDemoKey.KeyW;
            Vector3 endWalkPos = origin + new Vector3(0f, 3.80f, 5.6f);
            stepDur = 0.75f;
            t = 0f;
            while (t < stepDur)
            {
                float dt = Time.unscaledDeltaTime;
                t += dt;
                elapsed += dt;
                float p = Mathf.Clamp01(t / stepDur);
                transform.position = Vector3.Lerp(targetTopPos, endWalkPos, Mathf.SmoothStep(0f, 1f, p));
                _isGrounded = true;
                _speedRatio = Mathf.Lerp(0.95f, 0f, p * p);
                chapterProgress = elapsed / totalDuration;
                yield return null;
            }

            activeKey = EDemoKey.None;
            _speedRatio = 0f;
            stepDur = 0.7f;
            t = 0f;
            while (t < stepDur)
            {
                float dt = Time.unscaledDeltaTime;
                t += dt;
                elapsed += dt;
                chapterProgress = Mathf.Clamp01(elapsed / totalDuration);
                yield return null;
            }
        }
    }

    // =========================================================================
    // 챕터 3: 특성 카드 드래그 설치 & 슬라임 슈퍼 도약 상호작용 시연
    // =========================================================================
    private IEnumerator RoutineChapter3_CardInteraction()
    {
        const float totalDuration = 7.4f;

        while (true)
        {
            ResetAnimState();
            Vector3 origin = _stage.StageRootPos;
            Vector3 startPos = origin + new Vector3(-0.9f, 1.5f, -1.8f);
            Vector3 edgePos = origin + new Vector3(-0.9f, 1.5f, 0.2f);
            Vector3 cardPadStandPos = origin + new Vector3(-0.9f, 1.45f, 3.0f);
            Vector3 highGoalStandPos = origin + new Vector3(-0.9f, 5.5f, 10.2f);

            transform.position = startPos;
            transform.rotation = Quaternion.Euler(0f, 0f, 0f);
            activeKey = EDemoKey.None;
            chapterProgress = 0f;
            _stage.SetMovingPadDenyState(false);
            _stage.SetCardHoverState(false);
            _stage.SetCardInstalled(false);
            float elapsed = 0f;

            // 1. 대기 자세 (0.0s ~ 0.45s)
            float stepDur = 0.45f;
            float t = 0f;
            while (t < stepDur)
            {
                float dt = Time.unscaledDeltaTime;
                t += dt;
                elapsed += dt;
                _isGrounded = true;
                _speedRatio = 0f;
                chapterProgress = elapsed / totalDuration;
                yield return null;
            }

            // 2. 움직이는 발판 위로 카드 드래그 시 -> 붉은색 [배치 불가] 표시! (0.45s ~ 2.25s)
            activeKey = EDemoKey.CardDenyDrag;
            stepDur = 1.8f;
            t = 0f;
            while (t < stepDur)
            {
                float dt = Time.unscaledDeltaTime;
                t += dt;
                elapsed += dt;
                float p = Mathf.Clamp01(t / stepDur);
                _stage.SetMovingPadDenyState(p > 0.30f);
                // 토마스가 움직이는 발판 쪽을 바라봄
                Quaternion lookMoving = Quaternion.Euler(0f, 34f, 0f);
                transform.rotation = Quaternion.Slerp(transform.rotation, lookMoving, dt * 8f);
                chapterProgress = elapsed / totalDuration;
                yield return null;
            }
            _stage.SetMovingPadDenyState(false);

            // 3. 일반 발판 위로 카드를 옮겨 [배치 가능] 하이라이트 표시 (2.25s ~ 3.45s)
            activeKey = EDemoKey.CardDrag;
            stepDur = 1.2f;
            t = 0f;
            while (t < stepDur)
            {
                float dt = Time.unscaledDeltaTime;
                t += dt;
                elapsed += dt;
                float p = Mathf.Clamp01(t / stepDur);
                _stage.SetCardHoverState(p > 0.38f);
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.identity, dt * 10f);
                chapterProgress = elapsed / totalDuration;
                yield return null;
            }

            // 4. 발판에 카드 드롭! -> 슬라임 머티리얼 변환 & 탄성 스쿼시 (3.45s ~ 3.95s)
            activeKey = EDemoKey.CardDrop;
            _stage.SetCardHoverState(false);
            _stage.SetCardInstalled(true);
            transform.rotation = Quaternion.identity;
            stepDur = 0.5f;
            t = 0f;
            while (t < stepDur)
            {
                float dt = Time.unscaledDeltaTime;
                t += dt;
                elapsed += dt;
                chapterProgress = elapsed / totalDuration;
                yield return null;
            }

            // 5. [W] + [JUMP] 슬라임 특성이 부여된 발판 위로 달려가 도약 착지! (3.95s ~ 4.90s)
            activeKey = EDemoKey.KeyW;
            stepDur = 0.45f;
            t = 0f;
            while (t < stepDur)
            {
                float dt = Time.unscaledDeltaTime;
                t += dt;
                elapsed += dt;
                float p = Mathf.Clamp01(t / stepDur);
                transform.position = Vector3.Lerp(startPos, edgePos, Mathf.SmoothStep(0f, 1f, p));
                _isGrounded = true;
                _speedRatio = 1.0f;
                chapterProgress = elapsed / totalDuration;
                yield return null;
            }

            activeKey = EDemoKey.KeyJump;
            TriggerJumpLaunch(8.5f);
            stepDur = 0.5f;
            t = 0f;
            while (t < stepDur)
            {
                float dt = Time.unscaledDeltaTime;
                t += dt;
                elapsed += dt;
                float p = Mathf.Clamp01(t / stepDur);
                float arcY = 4f * p * (1f - p) * 1.25f;
                Vector3 horiz = Vector3.Lerp(edgePos, cardPadStandPos, p);
                transform.position = new Vector3(horiz.x, horiz.y + arcY, horiz.z);
                _isGrounded = false;
                _speedRatio = 0.85f;
                _vertSpeed = Mathf.Lerp(8.5f, -8.5f, p);
                chapterProgress = elapsed / totalDuration;
                yield return null;
            }

            // 6. 슬라임 발판 착지 즉시 초고공 바운스 발동! (4.90s ~ 6.25s)
            _stage.TriggerSuperBounceFx();
            TriggerJumpLaunch(16.5f);
            stepDur = 1.35f;
            t = 0f;
            while (t < stepDur)
            {
                float dt = Time.unscaledDeltaTime;
                t += dt;
                elapsed += dt;
                float p = Mathf.Clamp01(t / stepDur);

                float baseH = Mathf.Lerp(cardPadStandPos.y, highGoalStandPos.y, p);
                float arcY = 4f * p * (1f - p) * 3.8f;
                Vector3 horiz = Vector3.Lerp(cardPadStandPos, highGoalStandPos, p);
                transform.position = new Vector3(horiz.x, baseH + arcY, horiz.z);

                _isGrounded = false;
                _speedRatio = 0.95f;
                _vertSpeed = Mathf.Lerp(16.0f, -12.0f, p);
                chapterProgress = elapsed / totalDuration;
                yield return null;
            }

            // 7. 고공 성벽 발판에 안전하게 착지 후 앞으로 전진 (6.25s ~ 7.40s)
            TriggerLanding(12.0f);
            activeKey = EDemoKey.KeyW;
            Vector3 goalWalkEnd = highGoalStandPos + new Vector3(0f, 0f, 1.3f);
            stepDur = 0.55f;
            t = 0f;
            while (t < stepDur)
            {
                float dt = Time.unscaledDeltaTime;
                t += dt;
                elapsed += dt;
                float p = Mathf.Clamp01(t / stepDur);
                transform.position = Vector3.Lerp(highGoalStandPos, goalWalkEnd, Mathf.SmoothStep(0f, 1f, p));
                _isGrounded = true;
                _speedRatio = Mathf.Lerp(0.85f, 0f, p);
                chapterProgress = elapsed / totalDuration;
                yield return null;
            }

            activeKey = EDemoKey.None;
            _speedRatio = 0f;
            stepDur = 0.6f;
            t = 0f;
            while (t < stepDur)
            {
                float dt = Time.unscaledDeltaTime;
                t += dt;
                elapsed += dt;
                chapterProgress = Mathf.Clamp01(elapsed / totalDuration);
                yield return null;
            }
        }
    }

    // =========================================================================
    // HPlatformerPlayer 원본 절차적 본 애니메이션 엔진 (100% 동일 이식)
    // =========================================================================

    private void UpdateCharacterVisualAnimation(float dt)
    {
        if (_visualRoot == null) return;

        // 1. 렛지 오르기(Climbing) 중일 때 전용 3단계 파쿠르 모션 실행
        if (_isLedgeClimbing && _climbAnimStage > 0)
        {
            UpdateLedgeClimbBoneAnimation(dt);
            return;
        }

        if (_jumpLaunchTimer > 0f) _jumpLaunchTimer -= dt;
        if (_landSquashTimer > 0f) _landSquashTimer -= dt;

        float speedRatio = Mathf.Clamp01(_speedRatio);

        if (_isGrounded && speedRatio > 0.05f)
        {
            _walkCyclePhase += dt * Mathf.Lerp(7.5f, 15.5f, speedRatio);
        }
        else if (!_isGrounded && speedRatio > 0.15f)
        {
            _walkCyclePhase += dt * 6.5f;
        }
        else
        {
            float wrapped = Mathf.Repeat(_walkCyclePhase, Mathf.PI * 2f);
            if (wrapped > Mathf.PI) wrapped -= Mathf.PI * 2f;
            _walkCyclePhase = Mathf.MoveTowards(wrapped, 0f, dt * 10f);
        }

        float swing = Mathf.Sin(_walkCyclePhase) * speedRatio;
        float idleBreath = Mathf.Sin(Time.unscaledTime * 2.6f);

        // 스쿼시 & 스트레치
        float scaleX = VisualBaseScale.x;
        float scaleY = VisualBaseScale.y;
        float scaleZ = VisualBaseScale.z;
        float squashOffsetY = 0f;

        if (_landSquashTimer > 0f)
        {
            float t = 1f - (_landSquashTimer / 0.26f);
            float impactRatio = Mathf.Clamp(_landImpactVelocity / 11f, 0.45f, 1.25f);
            float bounceCurve = Mathf.Sin(t * Mathf.PI * 2.2f) * Mathf.Exp(-t * 3.5f) * impactRatio;
            float squashAmount = bounceCurve * 0.22f;
            scaleY = VisualBaseScale.y * (1f - squashAmount);
            scaleX = VisualBaseScale.x * (1f + squashAmount * 0.55f);
            scaleZ = VisualBaseScale.z * (1f + squashAmount * 0.55f);
            squashOffsetY = -(VisualBaseScale.y - scaleY) * 0.95f;
        }
        else if (!_isGrounded)
        {
            if (_vertSpeed > 1.2f && _jumpLaunchTimer > 0f)
            {
                float launchP = _jumpLaunchTimer / 0.28f;
                float upSpeedRatio = Mathf.Clamp01(_vertSpeed / 9.5f);
                float stretchAmount = launchP * upSpeedRatio * 0.16f;
                scaleY = VisualBaseScale.y * (1f + stretchAmount);
                scaleX = VisualBaseScale.x * (1f - stretchAmount * 0.5f);
                scaleZ = VisualBaseScale.z * (1f - stretchAmount * 0.5f);
            }
            else if (_vertSpeed < -3.5f)
            {
                float fallStretch = Mathf.Clamp01((-_vertSpeed - 3.5f) / 14f) * 0.07f;
                scaleY = VisualBaseScale.y * (1f + fallStretch);
                scaleX = VisualBaseScale.x * (1f - fallStretch * 0.45f);
                scaleZ = VisualBaseScale.z * (1f - fallStretch * 0.45f);
            }
        }

        _visualRoot.localScale = new Vector3(scaleX, scaleY, scaleZ);
        float runBob = (_isGrounded && speedRatio > 0.05f) ? (Mathf.Abs(Mathf.Sin(_walkCyclePhase)) * 0.045f * speedRatio) : 0f;
        _visualRoot.localPosition = new Vector3(0f, VisualBasePosY + runBob + squashOffsetY, 0.037f);
        _visualRoot.localRotation = Quaternion.identity;

        float vertSpeed = _vertSpeed;
        float riseFactor = Mathf.Clamp01(vertSpeed / 8.5f);
        float fallFactor = Mathf.Clamp01((-vertSpeed - 0.5f) / 10.5f);

        // 상체 및 머리 (Spine1, Spine2, Head)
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
                float forwardTilt = speedRatio * 16f;
                spine1Lean = Mathf.Lerp(-4f, 6f + forwardTilt, riseFactor);
                spine2Lean = Mathf.Lerp(-2f, 4f + forwardTilt * 0.5f, riseFactor);
                headPitch = Mathf.Lerp(-8f, 4f, speedRatio);
            }
            else if (vertSpeed < -0.5f)
            {
                spine1Lean = Mathf.Lerp(4f, 15f, fallFactor);
                spine2Lean = Mathf.Lerp(2f, 8f, fallFactor);
                headPitch = Mathf.Lerp(2f, 12f, fallFactor);
            }
            else
            {
                spine1Lean = 3f + speedRatio * 6f;
                spine2Lean = 2f;
                headPitch = 0f;
            }
            spine1Twist = swing * 4.0f;
            spine2Twist = swing * 2.5f;
            headTwist = -swing * 4.0f;
        }

        float boneBlendSpeed = _isGrounded ? 16f : 18f;
        if (_landSquashTimer > 0f) boneBlendSpeed = 24f;

        if (_boneSpine1 != null)
            _boneSpine1.localRotation = Quaternion.Slerp(_boneSpine1.localRotation, BindSpine1Rot * Quaternion.Euler(spine1Lean, spine1Twist, 0f), dt * boneBlendSpeed);
        if (_boneSpine2 != null)
            _boneSpine2.localRotation = Quaternion.Slerp(_boneSpine2.localRotation, BindSpine2Rot * Quaternion.Euler(spine2Lean, spine2Twist, 0f), dt * boneBlendSpeed);
        if (_boneHead != null)
            _boneHead.localRotation = Quaternion.Slerp(_boneHead.localRotation, BindHeadRot * Quaternion.Euler(headPitch, headTwist, 0f), dt * boneBlendSpeed);

        // 양팔 (Shoulders, UpperArms, Forearms)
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
            elbowBendL = Mathf.Clamp(baseRunElbow + swing * 22f, 12f, 95f);
            elbowBendR = Mathf.Clamp(baseRunElbow - swing * 22f, 12f, 95f);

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
            float airFlutter = Mathf.Sin(Time.unscaledTime * 9.5f) * (0.5f + fallFactor * 1.5f);
            if (vertSpeed > 0.5f)
            {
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
            _boneShoulderL.localRotation = Quaternion.Slerp(_boneShoulderL.localRotation, BindShoulderLRot * Quaternion.Euler(armSwingXL * 0.22f, 0f, shoulderDownZL), dt * boneBlendSpeed);
            _boneShoulderR.localRotation = Quaternion.Slerp(_boneShoulderR.localRotation, BindShoulderRRot * Quaternion.Euler(armSwingXR * 0.22f, 0f, shoulderDownZR), dt * boneBlendSpeed);
        }
        if (_boneUpperArmL != null && _boneUpperArmR != null)
        {
            _boneUpperArmL.localRotation = Quaternion.Slerp(_boneUpperArmL.localRotation, BindUpperArmLRot * Quaternion.Euler(8f + armSwingXL, armTwistL, upperArmZL), dt * boneBlendSpeed);
            _boneUpperArmR.localRotation = Quaternion.Slerp(_boneUpperArmR.localRotation, BindUpperArmRRot * Quaternion.Euler(8f + armSwingXR, armTwistR, upperArmZR), dt * boneBlendSpeed);
        }
        if (_boneForearmL != null && _boneForearmR != null)
        {
            _boneForearmL.localRotation = Quaternion.Slerp(_boneForearmL.localRotation, BindForearmLRot * Quaternion.Euler(elbowBendL, 0f, forearmAngleL), dt * boneBlendSpeed);
            _boneForearmR.localRotation = Quaternion.Slerp(_boneForearmR.localRotation, BindForearmRRot * Quaternion.Euler(elbowBendR, 0f, forearmAngleR), dt * boneBlendSpeed);
        }

        // 하체 및 다리 (Thighs & Shins)
        float thighL, thighR, shinL, shinR;
        if (_isGrounded)
        {
            thighL = -swing * 36f;
            thighR = swing * 36f;
            float kneeBendBackL = Mathf.Max(0f, swing) * 44f;
            float kneeBendBackR = Mathf.Max(0f, -swing) * 44f;
            shinL = -swing * 30f + kneeBendBackL;
            shinR = swing * 30f + kneeBendBackR;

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
            if (speedRatio > 0.15f)
            {
                float leadThighAngle, trailThighAngle, leadShinAngle, trailShinAngle;
                if (vertSpeed > 0.5f)
                {
                    leadThighAngle = Mathf.Lerp(20f, 42f, riseFactor);
                    leadShinAngle = Mathf.Lerp(-22f, -50f, riseFactor);
                    trailThighAngle = Mathf.Lerp(-8f, -24f, riseFactor);
                    trailShinAngle = Mathf.Lerp(-14f, -28f, riseFactor);
                }
                else if (vertSpeed < -0.5f)
                {
                    leadThighAngle = Mathf.Lerp(18f, 8f, fallFactor);
                    leadShinAngle = Mathf.Lerp(-20f, -10f, fallFactor);
                    trailThighAngle = Mathf.Lerp(-8f, 4f, fallFactor);
                    trailShinAngle = Mathf.Lerp(-14f, -8f, fallFactor);
                }
                else
                {
                    leadThighAngle = 22f;
                    leadShinAngle = -22f;
                    trailThighAngle = -10f;
                    trailShinAngle = -14f;
                }

                float s = Mathf.Clamp(Mathf.Sin(_walkCyclePhase) * 1.4f, -1f, 1f);
                float norm = (s + 1f) * 0.5f;
                thighR = Mathf.Lerp(trailThighAngle, leadThighAngle, norm);
                shinR = Mathf.Lerp(trailShinAngle, leadShinAngle, norm);
                thighL = Mathf.Lerp(leadThighAngle, trailThighAngle, norm);
                shinL = Mathf.Lerp(leadShinAngle, trailShinAngle, norm);
            }
            else
            {
                if (vertSpeed > 0.5f)
                {
                    thighL = thighR = Mathf.Lerp(14f, 32f, riseFactor);
                    shinL = shinR = Mathf.Lerp(-18f, -44f, riseFactor);
                }
                else
                {
                    thighL = thighR = Mathf.Lerp(12f, 4f, fallFactor);
                    shinL = shinR = Mathf.Lerp(-16f, -8f, fallFactor);
                }
            }
        }

        if (_boneThighL != null && _boneThighR != null)
        {
            _boneThighL.localRotation = Quaternion.Slerp(_boneThighL.localRotation, BindThighLRot * Quaternion.Euler(thighL, 0f, 0f), dt * boneBlendSpeed);
            _boneThighR.localRotation = Quaternion.Slerp(_boneThighR.localRotation, BindThighRRot * Quaternion.Euler(thighR, 0f, 0f), dt * boneBlendSpeed);
        }
        if (_boneShinL != null && _boneShinR != null)
        {
            _boneShinL.localRotation = Quaternion.Slerp(_boneShinL.localRotation, BindShinLRot * Quaternion.Euler(shinL, 0f, 0f), dt * boneBlendSpeed);
            _boneShinR.localRotation = Quaternion.Slerp(_boneShinR.localRotation, BindShinRRot * Quaternion.Euler(shinR, 0f, 0f), dt * boneBlendSpeed);
        }
    }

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
            targetSpine1 = BindSpine1Rot * Quaternion.Euler(-6f, 0f, 0f);
            targetSpine2 = BindSpine2Rot * Quaternion.Euler(-4f, 0f, 0f);
            targetHead = BindHeadRot * Quaternion.Euler(-16f, 0f, 0f);

            targetShL = BindShoulderLRot * Quaternion.Euler(35f, 0f, -26f);
            targetUpL = BindUpperArmLRot * Quaternion.Euler(48f, -20f, -22f);
            targetFoL = BindForearmLRot * Quaternion.Euler(26f, 0f, -10f);

            targetShR = BindShoulderRRot * Quaternion.Euler(35f, 0f, 26f);
            targetUpR = BindUpperArmRRot * Quaternion.Euler(48f, 20f, 22f);
            targetFoR = BindForearmRRot * Quaternion.Euler(26f, 0f, 10f);

            targetThighL = BindThighLRot * Quaternion.Euler(-12f, 0f, 0f);
            targetShinL = BindShinLRot * Quaternion.Euler(-22f, 0f, 0f);
            targetThighR = BindThighRRot * Quaternion.Euler(24f, 0f, 0f);
            targetShinR = BindShinRRot * Quaternion.Euler(-28f, 0f, 0f);
        }
        else if (_climbAnimStage == 2)
        {
            if (t < 0.55f)
            {
                float p = t / 0.55f;
                targetSpine1 = BindSpine1Rot * Quaternion.Euler(Mathf.Lerp(-6f, 18f, p), 0f, 0f);
                targetSpine2 = BindSpine2Rot * Quaternion.Euler(Mathf.Lerp(-4f, 10f, p), 0f, 0f);
                targetHead = BindHeadRot * Quaternion.Euler(Mathf.Lerp(-16f, -10f, p), 0f, 0f);

                targetShL = BindShoulderLRot * Quaternion.Euler(Mathf.Lerp(35f, 22f, p), 0f, Mathf.Lerp(-26f, 8f, p));
                targetUpL = BindUpperArmLRot * Quaternion.Euler(Mathf.Lerp(48f, 40f, p), Mathf.Lerp(-20f, -10f, p), Mathf.Lerp(-22f, 22f, p));
                targetFoL = BindForearmLRot * Quaternion.Euler(Mathf.Lerp(26f, 44f, p), 0f, Mathf.Lerp(-10f, 6f, p));

                targetShR = BindShoulderRRot * Quaternion.Euler(Mathf.Lerp(35f, 22f, p), 0f, Mathf.Lerp(26f, -8f, p));
                targetUpR = BindUpperArmRRot * Quaternion.Euler(Mathf.Lerp(48f, 40f, p), Mathf.Lerp(20f, 10f, p), Mathf.Lerp(22f, -22f, p));
                targetFoR = BindForearmRRot * Quaternion.Euler(Mathf.Lerp(26f, 44f, p), 0f, Mathf.Lerp(10f, -6f, p));

                targetThighR = BindThighRRot * Quaternion.Euler(Mathf.Lerp(24f, -14f, p), 0f, 0f);
                targetShinR = BindShinRRot * Quaternion.Euler(Mathf.Lerp(-28f, -8f, p), 0f, 0f);
                targetThighL = BindThighLRot * Quaternion.Euler(Mathf.Lerp(-12f, 32f, p), 0f, 0f);
                targetShinL = BindShinLRot * Quaternion.Euler(Mathf.Lerp(-22f, -32f, p), 0f, 0f);
            }
            else
            {
                float p = (t - 0.55f) / 0.45f;
                targetSpine1 = BindSpine1Rot * Quaternion.Euler(Mathf.Lerp(18f, 12f, p), 0f, 0f);
                targetSpine2 = BindSpine2Rot * Quaternion.Euler(Mathf.Lerp(10f, 6f, p), 0f, 0f);
                targetHead = BindHeadRot * Quaternion.Euler(Mathf.Lerp(-10f, -5f, p), 0f, 0f);

                targetShL = BindShoulderLRot * Quaternion.Euler(Mathf.Lerp(22f, 8f, p), 0f, Mathf.Lerp(8f, 16f, p));
                targetUpL = BindUpperArmLRot * Quaternion.Euler(Mathf.Lerp(40f, 16f, p), Mathf.Lerp(-10f, 0f, p), Mathf.Lerp(22f, 40f, p));
                targetFoL = BindForearmLRot * Quaternion.Euler(Mathf.Lerp(44f, 18f, p), 0f, Mathf.Lerp(6f, 10f, p));

                targetShR = BindShoulderRRot * Quaternion.Euler(Mathf.Lerp(22f, 8f, p), 0f, Mathf.Lerp(-8f, -16f, p));
                targetUpR = BindUpperArmRRot * Quaternion.Euler(Mathf.Lerp(40f, 16f, p), Mathf.Lerp(10f, 0f, p), Mathf.Lerp(-22f, -40f, p));
                targetFoR = BindForearmRRot * Quaternion.Euler(Mathf.Lerp(44f, 18f, p), 0f, Mathf.Lerp(-6f, -10f, p));

                targetThighL = BindThighLRot * Quaternion.Euler(Mathf.Lerp(32f, 12f, p), 0f, 0f);
                targetShinL = BindShinLRot * Quaternion.Euler(Mathf.Lerp(-32f, -12f, p), 0f, 0f);
                targetThighR = BindThighRRot * Quaternion.Euler(Mathf.Lerp(-14f, -6f, p), 0f, 0f);
                targetShinR = BindShinRRot * Quaternion.Euler(Mathf.Lerp(-8f, -6f, p), 0f, 0f);
            }
        }
        else
        {
            targetSpine1 = BindSpine1Rot * Quaternion.Euler(Mathf.Lerp(12f, 0f, t), 0f, 0f);
            targetSpine2 = BindSpine2Rot * Quaternion.Euler(Mathf.Lerp(6f, 0f, t), 0f, 0f);
            targetHead = BindHeadRot * Quaternion.Euler(Mathf.Lerp(-5f, 0f, t), 0f, 0f);

            targetShL = BindShoulderLRot * Quaternion.Euler(Mathf.Lerp(8f, 0f, t), 0f, Mathf.Lerp(16f, 18f, t));
            targetUpL = BindUpperArmLRot * Quaternion.Euler(Mathf.Lerp(16f, 6f, t), 0f, Mathf.Lerp(40f, 44f, t));
            targetFoL = BindForearmLRot * Quaternion.Euler(Mathf.Lerp(18f, 12f, t), 0f, 10f);

            targetShR = BindShoulderRRot * Quaternion.Euler(8f, 0f, Mathf.Lerp(-16f, -18f, t));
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
}

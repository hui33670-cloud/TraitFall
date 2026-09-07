using System.Collections.Generic;
using KGSHLib;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// KGSHLib.SingleState 사용 예제입니다. 경비병이 한 번에 행동 하나만 합니다.
/// </summary>
/// <remarks>
/// 역할:
/// 따로 둔 <c>PatrolState</c> / <c>AlertState</c> / <c>ChaseState</c> / <c>ReturnState</c> 를
/// 거리 조건으로 전환합니다. 히스토리 뒤/앞은 보여 주지 않습니다.
/// 본편 매니저·로컬라이즈는 쓰지 않습니다.
///
/// 동작:
/// 1. <c>Awake</c> 전에 각 상태 오브젝트를 <c>StateList</c> 에 넣습니다.
/// 2. 순찰 중 침입자가 발견 반경에 들어오면 경계, 곧 추적합니다.
/// 3. 추적 반경 밖으로 나가면 마지막 순찰 지점으로 돌아갑니다.
///
/// 이 씬에서 확인하는 것:
/// - 파란 경비병이 웨이포인트를 왕복하는지
/// - WASD / 방향키로 노란 상자를 원 안에 두면 경계 후 추적
/// - 원 밖으로 빼면 복귀 후 다시 순찰
///
/// 사용 위치:
/// 씬 <c>Assets/Scenes/Example/SingleState_Guard.unity</c> 만 Play 합니다.
/// 본편 빌드에는 넣지 않습니다. HUD는 <see cref="SingleStateGuardExampleHud"/> 입니다.
/// </remarks>
public class SingleStateGuardExample : SingleState<SingleStateGuardExample>
{
    public const string PatrolStateName = "PatrolState";
    public const string AlertStateName = "AlertState";
    public const string ChaseStateName = "ChaseState";
    public const string ReturnStateName = "ReturnState";

    [Header("[경비병]")]
    [Space(10f)]
    public Transform[] waypoints;
    public Transform targetTransform;
    public Renderer bodyRenderer;
    public Transform visionDiscTransform;
    public float patrolSpeed = 2f;
    public float chaseSpeed = 3.5f;
    public float returnSpeed = 2.5f;
    public float detectRadius = 3f;
    public float chaseRadius = 5f;
    public float alertSeconds = 0.7f;
    public float arriveDistance = 0.12f;
    public float targetMoveSpeed = 6f;
    public float moveBound = 11f;

    public Vector3 lastPatrolPoint { get; private set; }
    public int waypointIndex { get; set; }

    private Color _patrolColor = new Color(0.25f, 0.55f, 1f);
    private Color _alertColor = new Color(1f, 0.85f, 0.2f);
    private Color _chaseColor = new Color(0.95f, 0.25f, 0.2f);
    private Color _returnColor = new Color(0.55f, 0.55f, 0.58f);

    /// <summary>싱글톤 생성자. 외부에서 new 하지 않습니다.</summary>
    protected SingleStateGuardExample() { }

    /// <summary>상태 오브젝트를 StateList 에 넣은 뒤 부모 맵을 만듭니다.</summary>
    void Awake()
    {
        BindStateList();
        base.Awake();
    }

    /// <summary>시작 시 순찰 상태로 들어갑니다.</summary>
    void Start()
    {
        Initialized();
    }

    /// <summary>현재 상태 Execute 와 노란 상자 키보드 이동을 돌립니다.</summary>
    public override void Update()
    {
        base.Update();
        MoveTargetFromKeyboard();
    }

    /// <summary>파괴 시 DLL 캐시를 비우고 Destroy 를 호출합니다.</summary>
    protected override void OnDestroy()
    {
        base.OnDestroy();
        Destroy();
    }

    //[사용자 정의 함수]=====================================================================
    //====================================================================================
    //====================================================================================
    //====================================================================================
    //====================================================================================
    //====================================================================================

    /// <summary>순찰 시작 지점을 기억하고 순찰 상태로 전환합니다.</summary>
    public void Initialized()
    {
        lastPatrolPoint = transform.position;
        waypointIndex = 0;
        ChangeState(PatrolStateName);
    }

    /// <summary>StateList 가 비면 따로 둔 네 상태를 찾아 넣습니다.</summary>
    void BindStateList()
    {
        if (StateList != null && StateList.Count > 0)
            return;

        StateList = new List<StateRoot>();
        var patrolState = FindFirstObjectByType<PatrolState>(FindObjectsInactive.Include);
        var alertState = FindFirstObjectByType<AlertState>(FindObjectsInactive.Include);
        var chaseState = FindFirstObjectByType<ChaseState>(FindObjectsInactive.Include);
        var returnState = FindFirstObjectByType<ReturnState>(FindObjectsInactive.Include);
        if (patrolState != null)
            StateList.Add(patrolState);
        if (alertState != null)
            StateList.Add(alertState);
        if (chaseState != null)
            StateList.Add(chaseState);
        if (returnState != null)
            StateList.Add(returnState);
    }

    /// <summary>정리. 이 예제에서는 할 일이 없습니다.</summary>
    public void Destroy()
    {
    }

    /// <summary>침입자 Transform 이 있으면 true 입니다.</summary>
    public bool HasTarget()
    {
        return targetTransform != null;
    }

    /// <summary>침입자가 발견 반경 안에 있으면 true 입니다.</summary>
    public bool IsTargetInDetectRange()
    {
        return IsTargetInRange(detectRadius);
    }

    /// <summary>침입자가 추적 반경 안에 있으면 true 입니다.</summary>
    public bool IsTargetInChaseRange()
    {
        return IsTargetInRange(chaseRadius);
    }

    /// <summary>높이는 유지한 채 목표로 이동하고, 도착하면 true 입니다.</summary>
    public bool MoveTowards(Vector3 worldPoint, float speed)
    {
        Vector3 current = transform.position;
        Vector3 target = new Vector3(worldPoint.x, current.y, worldPoint.z);
        transform.position = Vector3.MoveTowards(current, target, speed * Time.deltaTime);
        FaceTowards(target);
        return HasArrived(target);
    }

    /// <summary>수평으로만 목표를 바라봅니다.</summary>
    public void FaceTowards(Vector3 worldPoint)
    {
        Vector3 look = worldPoint - transform.position;
        look.y = 0f;
        if (look.sqrMagnitude < 0.0001f)
            return;

        transform.rotation = Quaternion.LookRotation(look, Vector3.up);
    }

    /// <summary>지금 위치를 복귀 지점으로 저장합니다.</summary>
    public void RememberPatrolPoint()
    {
        lastPatrolPoint = transform.position;
    }

    /// <summary>지금 향하는 웨이포인트를 반환합니다.</summary>
    public Transform GetCurrentWaypoint()
    {
        if (waypoints == null || waypoints.Length == 0)
            return null;

        if (waypointIndex < 0 || waypointIndex >= waypoints.Length)
            waypointIndex = 0;

        return waypoints[waypointIndex];
    }

    /// <summary>다음 웨이포인트로 인덱스를 넘깁니다.</summary>
    public void AdvanceWaypoint()
    {
        if (waypoints == null || waypoints.Length == 0)
            return;

        waypointIndex = (waypointIndex + 1) % waypoints.Length;
    }

    /// <summary>순찰 색과 발견 반경 원을 맞춥니다.</summary>
    public void ApplyPatrolLook()
    {
        ApplyBodyColor(_patrolColor);
        ApplyVisionRadius(detectRadius);
    }

    /// <summary>경계 색과 발견 반경 원을 맞춥니다.</summary>
    public void ApplyAlertLook()
    {
        ApplyBodyColor(_alertColor);
        ApplyVisionRadius(detectRadius);
    }

    /// <summary>추적 색과 더 큰 추적 반경 원을 맞춥니다.</summary>
    public void ApplyChaseLook()
    {
        ApplyBodyColor(_chaseColor);
        ApplyVisionRadius(chaseRadius);
    }

    /// <summary>복귀 색과 발견 반경 원을 맞춥니다.</summary>
    public void ApplyReturnLook()
    {
        ApplyBodyColor(_returnColor);
        ApplyVisionRadius(detectRadius);
    }

    /// <summary>지금 상태를 한글 이름으로 반환합니다.</summary>
    public string GetCurrentStateLabel()
    {
        var current = GetCurrentState();
        if (current is PatrolState)
            return "순찰";
        if (current is AlertState)
            return "경계";
        if (current is ChaseState)
            return "추적";
        if (current is ReturnState)
            return "복귀";
        return "(없음)";
    }

    /// <summary>지금 상태에서 할 일을 한 줄로 반환합니다.</summary>
    public string GetCurrentStateHint()
    {
        var current = GetCurrentState();
        if (current is PatrolState)
            return "웨이포인트를 왕복합니다. 노란 상자를 파란 원 안에 두면 경계를 켭니다.";
        if (current is AlertState)
            return "발견했습니다. 잠깐 쳐다본 뒤 추적합니다.";
        if (current is ChaseState)
            return "침입자를 따라갑니다. 빨간 원 밖으로 나가면 복귀합니다.";
        if (current is ReturnState)
            return "마지막 순찰 지점으로 돌아갑니다. 다시 발견되면 경계를 켭니다.";
        return "";
    }

    /// <summary>WASD / 방향키로 노란 상자를 바닥 범위 안에서 옮깁니다.</summary>
    void MoveTargetFromKeyboard()
    {
        if (targetTransform == null)
            return;

        var keyboard = Keyboard.current;
        if (keyboard == null)
            return;

        Vector2 input = Vector2.zero;
        if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed)
            input.y += 1f;
        if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed)
            input.y -= 1f;
        if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed)
            input.x -= 1f;
        if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed)
            input.x += 1f;
        if (input.sqrMagnitude < 0.0001f)
            return;

        input.Normalize();
        Vector3 next = targetTransform.position;
        next.x += input.x * targetMoveSpeed * Time.deltaTime;
        next.z += input.y * targetMoveSpeed * Time.deltaTime;
        next.x = Mathf.Clamp(next.x, -moveBound, moveBound);
        next.z = Mathf.Clamp(next.z, -moveBound, moveBound);
        targetTransform.position = next;
    }

    /// <summary>침입자와 수평 거리가 반경 안이면 true 입니다.</summary>
    bool IsTargetInRange(float radius)
    {
        if (targetTransform == null)
            return false;

        Vector3 delta = targetTransform.position - transform.position;
        delta.y = 0f;
        return delta.sqrMagnitude <= radius * radius;
    }

    /// <summary>목표까지 수평 거리가 도착 거리 안이면 true 입니다.</summary>
    bool HasArrived(Vector3 worldPoint)
    {
        Vector3 delta = worldPoint - transform.position;
        delta.y = 0f;
        return delta.sqrMagnitude <= arriveDistance * arriveDistance;
    }

    /// <summary>몸통과 시야 원 색을 바꿉니다.</summary>
    void ApplyBodyColor(Color color)
    {
        ApplyRendererColor(bodyRenderer, color);
        if (visionDiscTransform == null)
            return;

        var discColor = color;
        discColor.a = 0.22f;
        ApplyRendererColor(visionDiscTransform.GetComponent<Renderer>(), discColor);
    }

    /// <summary>공유 재질은 두고 프로퍼티 블록으로만 색을 넣습니다.</summary>
    void ApplyRendererColor(Renderer targetRenderer, Color color)
    {
        if (targetRenderer == null)
            return;

        var block = new MaterialPropertyBlock();
        targetRenderer.GetPropertyBlock(block);
        var shared = targetRenderer.sharedMaterial;
        if (shared != null && shared.HasProperty("_BaseColor"))
            block.SetColor("_BaseColor", color);
        if (shared != null && shared.HasProperty("_Color"))
            block.SetColor("_Color", color);
        targetRenderer.SetPropertyBlock(block);
    }

    /// <summary>시야 원 크기를 반경에 맞춥니다.</summary>
    void ApplyVisionRadius(float radius)
    {
        if (visionDiscTransform == null)
            return;

        visionDiscTransform.localScale = new Vector3(radius * 2f, 0.02f, radius * 2f);
    }

    //[오버라이드 함수]======================================================================
    //====================================================================================
    //====================================================================================
    //====================================================================================
    //====================================================================================
    //====================================================================================


    //[버튼 정의 함수]=======================================================================
    //====================================================================================
    //====================================================================================
    //====================================================================================
    //====================================================================================
    //====================================================================================
}

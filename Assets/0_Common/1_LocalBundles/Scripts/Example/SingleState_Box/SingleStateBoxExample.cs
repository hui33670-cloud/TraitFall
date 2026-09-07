using System.Collections.Generic;
using KGSHLib;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// KGSHLib.SingleState 사용 예제입니다. 상자가 대기 또는 이동 하나만 합니다.
/// </summary>
/// <remarks>
/// 역할:
/// 따로 둔 <c>IdleState</c> / <c>MoveState</c> 를 키 입력으로 전환합니다.
/// 히스토리 뒤/앞은 보여 주지 않습니다.
/// 본편 매니저·로컬라이즈는 쓰지 않습니다.
///
/// 동작:
/// 1. <c>Awake</c> 전에 각 상태 오브젝트를 <c>StateList</c> 에 넣습니다.
/// 2. 키가 없으면 대기, 있으면 이동입니다. 한 번에 하나만 켭니다.
/// 3. 이동 상태가 WASD / 방향키로 상자를 밉니다.
///
/// 이 씬에서 확인하는 것:
/// - 가만히 있으면 대기 색
/// - 키를 누르면 이동 색으로 바뀌며 움직이는지
///
/// 사용 위치:
/// 씬 <c>Assets/Scenes/Example/SingleState_Box.unity</c> 만 Play 합니다.
/// 본편 빌드에는 넣지 않습니다. HUD는 <see cref="SingleStateBoxExampleHud"/> 입니다.
/// </remarks>
public class SingleStateBoxExample : SingleState<SingleStateBoxExample>
{
    public const string IdleStateName = "IdleState";
    public const string MoveStateName = "MoveState";

    [Header("[상자]")]
    [Space(10f)]
    public Transform boxTransform;
    public Renderer boxRenderer;
    public float moveSpeed = 6f;
    public float moveBound = 8f;

    private Color _idleColor = new Color(0.55f, 0.55f, 0.58f, 1f);
    private Color _moveColor = new Color(0.25f, 0.55f, 1f, 1f);

    /// <summary>싱글톤 생성자. 외부에서 new 하지 않습니다.</summary>
    protected SingleStateBoxExample() { }

    /// <summary>상태 오브젝트를 StateList 에 넣은 뒤 부모 맵을 만듭니다.</summary>
    void Awake()
    {
        BindStateList();
        base.Awake();
    }

    /// <summary>시작 시 대기로 들어갑니다.</summary>
    void Start()
    {
        Initialized();
    }

    /// <summary>현재 상태 Execute 가 돌도록 부모 Update 를 호출합니다.</summary>
    public override void Update()
    {
        base.Update();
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

    /// <summary>대기 상태로 시작합니다.</summary>
    public void Initialized()
    {
        ChangeState(IdleStateName);
    }

    /// <summary>StateList 가 비면 따로 둔 두 상태를 찾아 넣습니다.</summary>
    void BindStateList()
    {
        if (StateList != null && StateList.Count > 0)
            return;

        StateList = new List<StateRoot>();
        var idleState = FindFirstObjectByType<IdleState>(FindObjectsInactive.Include);
        var moveState = FindFirstObjectByType<MoveState>(FindObjectsInactive.Include);
        if (idleState != null)
            StateList.Add(idleState);
        if (moveState != null)
            StateList.Add(moveState);
    }

    /// <summary>정리. 이 예제에서는 할 일이 없습니다.</summary>
    public void Destroy()
    {
    }

    /// <summary>WASD 또는 방향키가 눌려 있으면 true 입니다.</summary>
    public bool HasMoveInput()
    {
        return ReadMoveInput().sqrMagnitude > 0.0001f;
    }

    /// <summary>입력 방향으로 상자를 밀고, 바닥 범위 안에 가둡니다.</summary>
    public void MoveBox()
    {
        if (boxTransform == null)
            return;

        Vector2 input = ReadMoveInput();
        if (input.sqrMagnitude < 0.0001f)
            return;

        input.Normalize();
        Vector3 next = boxTransform.position;
        next.x += input.x * moveSpeed * Time.deltaTime;
        next.z += input.y * moveSpeed * Time.deltaTime;
        next.x = Mathf.Clamp(next.x, -moveBound, moveBound);
        next.z = Mathf.Clamp(next.z, -moveBound, moveBound);
        boxTransform.position = next;
    }

    /// <summary>대기 색으로 바꿉니다.</summary>
    public void ApplyIdleLook()
    {
        ApplyBoxColor(_idleColor);
    }

    /// <summary>이동 색으로 바꿉니다.</summary>
    public void ApplyMoveLook()
    {
        ApplyBoxColor(_moveColor);
    }

    /// <summary>지금 상태를 한글 이름으로 반환합니다.</summary>
    public string GetCurrentStateLabel()
    {
        var current = GetCurrentState();
        if (current is IdleState)
            return "대기";
        if (current is MoveState)
            return "이동";
        return "(없음)";
    }

    /// <summary>지금 상태에서 할 일을 한 줄로 반환합니다.</summary>
    public string GetCurrentStateHint()
    {
        var current = GetCurrentState();
        if (current is IdleState)
            return "키가 없습니다. WASD 또는 방향키를 누르면 이동합니다.";
        if (current is MoveState)
            return "키를 누르는 동안 상자가 움직입니다. 떼면 대기로 돌아갑니다.";
        return "";
    }

    /// <summary>키보드에서 수평 이동 입력을 읽습니다.</summary>
    Vector2 ReadMoveInput()
    {
        var keyboard = Keyboard.current;
        if (keyboard == null)
            return Vector2.zero;

        Vector2 input = Vector2.zero;
        if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed)
            input.y += 1f;
        if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed)
            input.y -= 1f;
        if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed)
            input.x -= 1f;
        if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed)
            input.x += 1f;
        return input;
    }

    /// <summary>상자 재질은 두고 색만 바꿉니다.</summary>
    void ApplyBoxColor(Color color)
    {
        if (boxRenderer == null)
            return;

        var block = new MaterialPropertyBlock();
        boxRenderer.GetPropertyBlock(block);
        var shared = boxRenderer.sharedMaterial;
        if (shared != null && shared.HasProperty("_Color"))
            block.SetColor("_Color", color);
        if (shared != null && shared.HasProperty("_BaseColor"))
            block.SetColor("_BaseColor", color);
        boxRenderer.SetPropertyBlock(block);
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

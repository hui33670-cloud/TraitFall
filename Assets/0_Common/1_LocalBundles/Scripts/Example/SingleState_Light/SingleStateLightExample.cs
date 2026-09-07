using System.Collections.Generic;
using KGSHLib;
using UnityEngine;

/// <summary>
/// KGSHLib.SingleState 사용 예제입니다. 신호등이 한 번에 불 하나만 켭니다.
/// </summary>
/// <remarks>
/// 역할:
/// 따로 둔 <c>RedState</c> / <c>YellowState</c> / <c>GreenState</c> 를
/// 타이머로 전환합니다. 히스토리 뒤/앞은 보여 주지 않습니다.
/// 본편 매니저·로컬라이즈는 쓰지 않습니다.
///
/// 동작:
/// 1. <c>Awake</c> 전에 각 상태 오브젝트를 <c>StateList</c> 에 넣습니다.
/// 2. 순서는 빨강 → 초록 → 노랑 → 빨강 입니다.
/// 3. 각 상태가 자기 불을 켜고, 시간이 끝나면 다음으로 바꿉니다.
///
/// 이 씬에서 확인하는 것:
/// - 빨간 불만 밝았다가 초록, 노랑으로 넘어가는지
///
/// 사용 위치:
/// 씬 <c>Assets/Scenes/Example/SingleState_Light.unity</c> 만 Play 합니다.
/// 본편 빌드에는 넣지 않습니다. HUD는 <see cref="SingleStateLightExampleHud"/> 입니다.
/// </remarks>
public class SingleStateLightExample : SingleState<SingleStateLightExample>
{
    public const string RedStateName = "RedState";
    public const string YellowStateName = "YellowState";
    public const string GreenStateName = "GreenState";

    /// <summary>싱글톤 생성자. 외부에서 new 하지 않습니다.</summary>
    protected SingleStateLightExample() { }

    /// <summary>상태 오브젝트를 StateList 에 넣은 뒤 부모 맵을 만듭니다.</summary>
    void Awake()
    {
        BindStateList();
        base.Awake();
    }

    /// <summary>시작 시 빨간 불로 들어갑니다.</summary>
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

    /// <summary>빨간 불부터 켭니다.</summary>
    public void Initialized()
    {
        ChangeState(RedStateName);
    }

    /// <summary>StateList 가 비면 따로 둔 세 상태를 찾아 넣습니다.</summary>
    void BindStateList()
    {
        if (StateList != null && StateList.Count > 0)
            return;

        StateList = new List<StateRoot>();
        var redState = FindFirstObjectByType<RedState>(FindObjectsInactive.Include);
        var yellowState = FindFirstObjectByType<YellowState>(FindObjectsInactive.Include);
        var greenState = FindFirstObjectByType<GreenState>(FindObjectsInactive.Include);
        if (redState != null)
            StateList.Add(redState);
        if (yellowState != null)
            StateList.Add(yellowState);
        if (greenState != null)
            StateList.Add(greenState);
    }

    /// <summary>정리. 이 예제에서는 할 일이 없습니다.</summary>
    public void Destroy()
    {
    }

    /// <summary>지금 불을 한글 이름으로 반환합니다.</summary>
    public string GetCurrentStateLabel()
    {
        var current = GetCurrentState();
        if (current is RedState)
            return "빨강";
        if (current is YellowState)
            return "노랑";
        if (current is GreenState)
            return "초록";
        return "(없음)";
    }

    /// <summary>지금 불에서 다음에 뭐가 오는지 한 줄로 반환합니다.</summary>
    public string GetCurrentStateHint()
    {
        var current = GetCurrentState();
        if (current is RedState)
            return "빨간 불. 시간이 끝나면 초록으로 바뀝니다.";
        if (current is YellowState)
            return "노란 불. 시간이 끝나면 빨강으로 바뀝니다.";
        if (current is GreenState)
            return "초록 불. 시간이 끝나면 노랑으로 바뀝니다.";
        return "";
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

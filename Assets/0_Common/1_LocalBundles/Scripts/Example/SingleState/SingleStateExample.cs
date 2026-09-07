using System.Collections.Generic;
using KGSHLib;
using UnityEngine;

/// <summary>
/// KGSHLib.SingleState 사용 예제입니다. 대기 / 플레이 / 결과 방을 하나씩 켭니다.
/// </summary>
/// <remarks>
/// 역할:
/// 같은 오브젝트의 <c>IdleRoom</c> / <c>PlayRoom</c> / <c>ResultRoom</c> 을
/// <c>ChangeState</c> 로 전환합니다. 히스토리는 <c>Back</c> / <c>Forward</c> 로 이동합니다.
/// 본편 매니저·로컬라이즈는 쓰지 않습니다.
///
/// 동작:
/// 1. <c>ChangeState</c> 는 히스토리에 쌓입니다. 중간에서 호출하면 현재 뒤를 지웁니다.
/// 2. <c>Back</c> / <c>Forward</c> 는 쌓지 않고 칸만 옮깁니다.
/// 3. 각 방은 자기 클래스입니다. 대기는 흔들림, 플레이는 회전+시간, 결과는 크기.
///
/// 이 씬에서 확인하는 것:
/// - 방 버튼으로 색이 바뀌는지
/// - 히스토리 라벨이 쌓이는지
/// - 뒤로 간 뒤 다른 방으로 가면 앞길이 사라지는지
///
/// 사용 위치:
/// 씬 <c>Assets/Scenes/Example/SingleState.unity</c> 만 Play 합니다.
/// 본편 빌드에는 넣지 않습니다. HUD는 <see cref="SingleStateExampleHud"/> 입니다.
/// </remarks>
public class SingleStateExample : SingleState<SingleStateExample>
{
    public const string IdleRoomName = "IdleRoom";
    public const string PlayRoomName = "PlayRoom";
    public const string ResultRoomName = "ResultRoom";

    /// <summary>싱글톤 생성자. 외부에서 new 하지 않습니다.</summary>
    protected SingleStateExample() { }

    /// <summary>방 목록을 채운 뒤 부모 맵을 만듭니다.</summary>
    void Awake()
    {
        BindStateList();
        base.Awake();
    }

    /// <summary>시작 시 대기 방으로 들어갑니다.</summary>
    void Start()
    {
        Initialized();
    }

    /// <summary>현재 방의 Execute 가 돌도록 부모 Update 를 호출합니다.</summary>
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

    /// <summary>대기 방으로 전환합니다.</summary>
    public void Initialized()
    {
        ChangeState(IdleRoomName);
    }

    /// <summary>StateList 가 비면 씬에서 세 방을 찾아 넣습니다.</summary>
    void BindStateList()
    {
        if (StateList != null && StateList.Count > 0)
            return;

        StateList = new List<StateRoot>();
        var idleRoom = FindFirstObjectByType<IdleRoom>(FindObjectsInactive.Include);
        var playRoom = FindFirstObjectByType<PlayRoom>(FindObjectsInactive.Include);
        var resultRoom = FindFirstObjectByType<ResultRoom>(FindObjectsInactive.Include);
        if (idleRoom != null)
            StateList.Add(idleRoom);
        if (playRoom != null)
            StateList.Add(playRoom);
        if (resultRoom != null)
            StateList.Add(resultRoom);
    }

    /// <summary>정리. 이 예제에서는 할 일이 없습니다.</summary>
    public void Destroy()
    {
    }

    /// <summary>대기 방으로 바꿉니다. 히스토리에 쌓입니다.</summary>
    public void GoIdle()
    {
        ChangeState(IdleRoomName);
    }

    /// <summary>플레이 방으로 바꿉니다. 히스토리에 쌓입니다.</summary>
    public void GoPlay()
    {
        ChangeState(PlayRoomName);
    }

    /// <summary>결과 방으로 바꿉니다. 히스토리에 쌓입니다.</summary>
    public void GoResult()
    {
        ChangeState(ResultRoomName);
    }

    /// <summary>지금 방 클래스 이름을 반환합니다.</summary>
    public string GetCurrentRoomLabel()
    {
        var current = GetCurrentState();
        return current != null ? current.GetType().Name : "(없음)";
    }

    /// <summary>히스토리 칸을 이어 붙입니다. 현재 칸은 대괄호입니다.</summary>
    public string GetHistoryLabel()
    {
        if (history == null || history.Count == 0)
            return "히스토리 = (비어 있음)";

        var parts = new string[history.Count];
        for (int i = 0; i < history.Count; i++)
        {
            string name = history[i] != null ? history[i].GetType().Name : "?";
            if (i == historyIndex)
                parts[i] = "[" + name + "]";
            else
                parts[i] = name;
        }

        return "히스토리 = " + string.Join(" > ", parts);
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

using System.Collections.Generic;
using KGSHLib;
using UnityEngine;

/// <summary>
/// KGSHLib.SingleState 사용 예제입니다. UGUI 화면을 한 번에 하나만 켭니다.
/// </summary>
/// <remarks>
/// 역할:
/// 따로 둔 <c>HomeState</c> / <c>BagState</c> / <c>ShopState</c> 를
/// 탭 버튼으로 전환합니다. 히스토리 뒤/앞은 보여 주지 않습니다.
/// 본편 매니저·로컬라이즈는 쓰지 않습니다.
///
/// 동작:
/// 1. <c>Awake</c> 전에 각 상태 오브젝트를 <c>StateList</c> 에 넣습니다.
/// 2. 각 상태가 자기 패널만 켜고, 나갈 때 끕니다.
/// 3. 같은 탭을 다시 눌러도 다시 들어가지 않습니다.
///
/// 이 씬에서 확인하는 것:
/// - 위쪽 탭을 누르면 가운데 화면만 바뀌는지
/// - 한 번에 패널 하나만 켜져 있는지
///
/// 사용 위치:
/// 씬 <c>Assets/Scenes/Example/SingleState_UI.unity</c> 만 Play 합니다.
/// 본편 빌드에는 넣지 않습니다. HUD는 <see cref="SingleStateUiExampleHud"/> 입니다.
/// </remarks>
public class SingleStateUiExample : SingleState<SingleStateUiExample>
{
    public const string HomeStateName = "HomeState";
    public const string BagStateName = "BagState";
    public const string ShopStateName = "ShopState";

    /// <summary>싱글톤 생성자. 외부에서 new 하지 않습니다.</summary>
    protected SingleStateUiExample() { }

    /// <summary>상태 오브젝트를 StateList 에 넣은 뒤 부모 맵을 만듭니다.</summary>
    protected override void Awake()
    {
        BindStateList();
        base.Awake();
    }

    /// <summary>시작 시 홈 화면으로 들어갑니다.</summary>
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

    /// <summary>홈 화면부터 켭니다.</summary>
    public void Initialized()
    {
        ChangeState(HomeStateName);
    }

    /// <summary>StateList 가 비면 따로 둔 세 상태를 찾아 넣습니다.</summary>
    void BindStateList()
    {
        if (StateList != null && StateList.Count > 0)
            return;

        StateList = new List<StateRoot>();
        var homeState = FindFirstObjectByType<HomeState>(FindObjectsInactive.Include);
        var bagState = FindFirstObjectByType<BagState>(FindObjectsInactive.Include);
        var shopState = FindFirstObjectByType<ShopState>(FindObjectsInactive.Include);
        if (homeState != null)
            StateList.Add(homeState);
        if (bagState != null)
            StateList.Add(bagState);
        if (shopState != null)
            StateList.Add(shopState);
    }

    /// <summary>정리. 이 예제에서는 할 일이 없습니다.</summary>
    public void Destroy()
    {
    }

    /// <summary>홈 화면으로 바꿉니다. 이미 홈이면 그대로 둡니다.</summary>
    public void GoHome()
    {
        if (GetCurrentState() is HomeState)
            return;

        ChangeState(HomeStateName);
    }

    /// <summary>가방 화면으로 바꿉니다. 이미 가방이면 그대로 둡니다.</summary>
    public void GoBag()
    {
        if (GetCurrentState() is BagState)
            return;

        ChangeState(BagStateName);
    }

    /// <summary>상점 화면으로 바꿉니다. 이미 상점이면 그대로 둡니다.</summary>
    public void GoShop()
    {
        if (GetCurrentState() is ShopState)
            return;

        ChangeState(ShopStateName);
    }

    /// <summary>지금 화면을 한글 이름으로 반환합니다.</summary>
    public string GetCurrentStateLabel()
    {
        var current = GetCurrentState();

        return current switch
        {
            HomeState _ => "홈",
            BagState _ => "가방",
            ShopState _ => "상점",
            _ => "(없음)",
        };
    }

    /// <summary>지금 화면에서 할 일을 한 줄로 반환합니다.</summary>
    public string GetCurrentStateHint()
    {
        var current = GetCurrentState();
        return current switch
        {
            HomeState _ => "홈 화면입니다. 위쪽 탭으로 가방이나 상점을 엽니다.",
            BagState _ => "가방 화면입니다. 가진 아이템만 보여 줍니다.",
            ShopState _ => "상점 화면입니다. 살 수 있는 물건만 보여 줍니다.",
            _ => "",
        };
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

using KGSHLib;
using UnityEngine;

/// <summary>
/// 상점 화면. 들어올 때 패널을 켜고, 나갈 때 끕니다.
/// </summary>
public class ShopState : StateRoot
{
    [Header("[화면]")]
    [Space(10f)]
    public GameObject screenPanel;

    /// <summary>상점 패널을 켭니다.</summary>
    public override void Enter(params object[] oParams)
    {
        if (screenPanel != null)
            screenPanel.SetActive(true);
    }

    /// <summary>상점은 들어 있는 동안 추가로 할 일이 없습니다.</summary>
    public override void Execute()
    {
    }

    /// <summary>상점 패널을 끕니다.</summary>
    public override void Exit()
    {
        if (screenPanel != null)
            screenPanel.SetActive(false);
    }
}

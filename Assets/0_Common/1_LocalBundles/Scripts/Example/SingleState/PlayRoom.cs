using KGSHLib;
using TMPro;
using UnityEngine;

/// <summary>
/// 플레이 방. 큐브를 돌리고 경과 초를 셉니다.
/// </summary>
public class PlayRoom : StateRoot
{
    [Header("[방]")]
    [Space(10f)]
    public GameObject roomObject;
    public GameObject roomPanel;
    public TMP_Text detailText;
    public float rotateSpeed = 90f;
    public float playSeconds;

    /// <summary>초를 0 으로 두고 큐브와 패널을 켭니다.</summary>
    public override void Enter(params object[] oParams)
    {
        playSeconds = 0f;
        if (roomObject != null)
        {
            roomObject.SetActive(true);
            roomObject.transform.rotation = Quaternion.identity;
        }

        if (roomPanel != null)
            roomPanel.SetActive(true);
        RefreshDetailText();
    }

    /// <summary>경과 초를 세고 큐브를 돌립니다.</summary>
    public override void Execute()
    {
        playSeconds += Time.unscaledDeltaTime;
        if (roomObject != null)
            roomObject.transform.Rotate(0f, rotateSpeed * Time.unscaledDeltaTime, 0f, Space.World);
        RefreshDetailText();
    }

    /// <summary>큐브와 패널을 끕니다. 센 초는 결과에 남깁니다.</summary>
    public override void Exit()
    {
        if (roomObject != null)
            roomObject.SetActive(false);
        if (roomPanel != null)
            roomPanel.SetActive(false);
    }

    /// <summary>플레이 경과 초를 패널에 씁니다.</summary>
    void RefreshDetailText()
    {
        if (detailText != null)
            detailText.text = $"플레이 중 {playSeconds:0.00}초";
    }
}

using KGSHLib;
using TMPro;
using UnityEngine;

/// <summary>
/// 결과 방. 플레이에서 센 초만큼 큐브 크기를 키웁니다.
/// </summary>
public class ResultRoom : StateRoot
{
    [Header("[방]")]
    [Space(10f)]
    public GameObject roomObject;
    public GameObject roomPanel;
    public TMP_Text detailText;
    public PlayRoom playRoom;
    public float lastPlaySeconds;
    public Vector3 baseScale = new Vector3(1.6f, 1.2f, 1.6f);

    /// <summary>플레이 초만큼 큐브를 키우고 결과 문구를 씁니다.</summary>
    public override void Enter(params object[] oParams)
    {
        if (playRoom == null)
            playRoom = FindFirstObjectByType<PlayRoom>(FindObjectsInactive.Include);

        lastPlaySeconds = playRoom != null ? playRoom.playSeconds : 0f;
        if (roomObject == null)
            return;

        roomObject.SetActive(true);
        float extra = Mathf.Clamp(lastPlaySeconds * 0.15f, 0f, 1.2f);
        roomObject.transform.localScale = baseScale + Vector3.one * extra;
        roomObject.transform.rotation = Quaternion.identity;
        if (roomPanel != null)
            roomPanel.SetActive(true);
        if (detailText != null)
            detailText.text = $"결과. 플레이 {lastPlaySeconds:0.00}초";
    }

    /// <summary>결과 방은 한 번 켜 두고 매 프레임 할 일이 없습니다.</summary>
    public override void Execute()
    {
    }

    /// <summary>크기를 되돌리고 큐브·패널을 끕니다.</summary>
    public override void Exit()
    {
        if (roomObject == null)
            return;

        roomObject.transform.localScale = baseScale;
        roomObject.SetActive(false);
        if (roomPanel != null)
            roomPanel.SetActive(false);
    }
}

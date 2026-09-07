using KGSHLib;
using TMPro;
using UnityEngine;

/// <summary>
/// 대기 방. 큐브를 켜 두고 천천히 위아래로 흔듭니다.
/// </summary>
public class IdleRoom : StateRoot
{
    [Header("[방]")]
    [Space(10f)]
    public GameObject roomObject;
    public GameObject roomPanel;
    public TMP_Text detailText;
    public float bobHeight = 0.15f;
    public float bobSpeed = 1.2f;

    private Vector3 _basePosition;

    /// <summary>대기 큐브와 안내 패널을 켭니다.</summary>
    public override void Enter(params object[] oParams)
    {
        if (roomObject != null)
        {
            roomObject.SetActive(true);
            _basePosition = roomObject.transform.position;
        }

        if (roomPanel != null)
            roomPanel.SetActive(true);
        if (detailText != null)
            detailText.text = "대기 중. 플레이를 누르면 시작합니다.";
    }

    /// <summary>큐브를 위아래로 천천히 흔듭니다.</summary>
    public override void Execute()
    {
        if (roomObject == null)
            return;

        float offset = Mathf.Sin(Time.unscaledTime * bobSpeed) * bobHeight;
        roomObject.transform.position = _basePosition + Vector3.up * offset;
    }

    /// <summary>위치를 되돌리고 큐브·패널을 끕니다.</summary>
    public override void Exit()
    {
        if (roomObject != null)
        {
            roomObject.transform.position = _basePosition;
            roomObject.SetActive(false);
        }

        if (roomPanel != null)
            roomPanel.SetActive(false);
    }
}

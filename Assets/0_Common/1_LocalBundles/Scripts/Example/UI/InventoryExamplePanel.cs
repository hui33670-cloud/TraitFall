using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// NormalField 0 예제용 인벤토리 프리팹에 붙는 뷰(빈 패널 데모). 닫기 버튼을 누르면
/// UIMng.CloseField(0)으로 스스로를 닫는다 — 필드 인덱스는 UIExample이 ShowField(0, ...)로
/// 띄운 자리와 같아야 한다.
/// </summary>
public class InventoryExamplePanel : MonoBehaviour
{
    [SerializeField] private Button _closeButton;

    void Awake()
    {
        if (_closeButton != null)
            _closeButton.onClick.AddListener(OnClickClose);
    }

    void OnClickClose()
    {
        UIMng.CloseField(0);
    }
}

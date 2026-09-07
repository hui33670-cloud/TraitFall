using UnityEngine;
using TMPro;

/// <summary>
/// GridScrollView 사용 예제 컨트롤러. 셀을 클릭하면 선택된 아이템 정보를 상태 텍스트에 표시한다.
/// 다른 Example 스크립트와 마찬가지로 로컬라이제이션/본편 매니저 의존 없이 하드코딩 문자열만 쓴다.
/// </summary>
public class UIGridScrollExample : MonoBehaviour
{
    [SerializeField] private GridScrollView _gridScrollView;
    [SerializeField] private TextMeshProUGUI _statusText;

    void Awake()
    {
        if (_gridScrollView != null)
            _gridScrollView.ItemSelected += OnItemSelected;
    }

    void OnItemSelected(int contentID, IGridScrollContent content)
    {
        var item = (InventoryItemContent)content;
        Debug.Log("[UIGridScrollExample] 아이템 선택: contentID=" + contentID + " name=" + item.Name + " count=" + item.Count);

        if (_statusText != null)
            _statusText.text = "선택된 아이템: " + item.Name + " (x" + item.Count + ")";
    }
}

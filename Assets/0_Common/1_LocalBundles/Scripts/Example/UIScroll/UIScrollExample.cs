using AirFishLab.ScrollingList;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// CircularScrollingList 사용 예제 컨트롤러. 버튼으로 스크립트에서 리스트를 한 칸씩 이동시키고,
/// 아이템을 클릭하거나 중앙에 오는 아이템이 바뀌면 상태 텍스트에 표시한다.
/// 다른 Example 스크립트와 마찬가지로 로컬라이제이션/본편 매니저 의존 없이 하드코딩 문자열만 쓴다.
/// </summary>
public class UIScrollExample : MonoBehaviour
{
    [SerializeField] private CircularScrollingList _scrollingList;
    [SerializeField] private Button _moveUpButton;
    [SerializeField] private Button _moveDownButton;
    [SerializeField] private TextMeshProUGUI _statusText;

    void Awake()
    {
        if (_moveUpButton != null)
            _moveUpButton.onClick.AddListener(() => _scrollingList.MoveOneUnitUp());

        if (_moveDownButton != null)
            _moveDownButton.onClick.AddListener(() => _scrollingList.MoveOneUnitDown());

        if (_scrollingList != null)
        {
            // OnBoxSelected: 아이템을 직접 클릭했을 때만 발생(이미 중앙에 있는 아이템을 다시 클릭해도 반응).
            _scrollingList.ListSetting.AddOnBoxSelectedCallback(OnItemSelected);
            // OnFocusingBoxChanged: 중앙(포커스) 아이템이 바뀔 때마다 발생 — 버튼 이동/드래그로 스크롤해도 반응한다.
            _scrollingList.ListSetting.AddOnFocusingBoxChangedCallback(OnFocusingBoxChanged);
        }
    }

    void OnItemSelected(ListBox box)
    {
        Debug.Log("[UIScrollExample] 아이템 선택: contentID=" + box.ContentID);
        UpdateStatusText(box.ContentID);
    }

    void OnFocusingBoxChanged(ListBox previousBox, ListBox currentBox)
    {
        if (currentBox == null)
            return;

        Debug.Log("[UIScrollExample] 포커스 아이템 변경: contentID=" + currentBox.ContentID);
        UpdateStatusText(currentBox.ContentID);
    }

    void UpdateStatusText(int contentID)
    {
        if (_statusText != null)
            _statusText.text = "선택된 아이템 ID: " + contentID;
    }
}

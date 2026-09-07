using AirFishLab.ScrollingList;
using AirFishLab.ScrollingList.ContentManagement;
using TMPro;
using UnityEngine;

/// <summary>
/// UIScroll 예제용 리스트 아이템(ListBox) 프리팹에 붙는 뷰. 라벨을 TMP 텍스트로 표시한다.
/// 루트에 Button이 있으면 ListBox.Initialize()가 자동으로 클릭 이벤트를 연결해서
/// OnBoxSelected(→ ListSetting.OnBoxSelected)로 전달한다.
/// </summary>
public class UIScrollListBox : ListBox
{
    [SerializeField] private TextMeshProUGUI _labelText;

    protected override void UpdateDisplayContent(IListContent content)
    {
        var itemContent = (UIScrollItemContent)content;
        if (_labelText != null)
            _labelText.text = itemContent.Label;
    }
}

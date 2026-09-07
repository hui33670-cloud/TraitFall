using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 인벤토리 그리드 한 칸(GridScrollCell)에 붙는 뷰. 아이콘 색상 스와치 + 이름 + 개수를 표시한다.
/// </summary>
public class InventoryGridCell : GridScrollCell
{
    [SerializeField] private Image _iconImage;
    [SerializeField] private TextMeshProUGUI _nameText;
    [SerializeField] private TextMeshProUGUI _countText;

    protected override void UpdateDisplayContent(IGridScrollContent content)
    {
        var item = (InventoryItemContent)content;

        if (_iconImage != null)
            _iconImage.color = item.IconColor;
        if (_nameText != null)
            _nameText.text = item.Name;
        if (_countText != null)
            _countText.text = "x" + item.Count;
    }
}

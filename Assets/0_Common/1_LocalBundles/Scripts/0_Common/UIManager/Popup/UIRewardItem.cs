using TMPro;
using UnityEngine;
using UnityEngine.UI;
using kgsh.localization;

/// <summary>보상 아이템 한 칸(아이콘 + 이름 + 개수). UI_RewardItem.prefab에 붙는다.</summary>
public class UIRewardItem : MonoBehaviour
{
    [SerializeField] private Image _iconImage;
    [SerializeField] private TextMeshProUGUI _nameText;
    [SerializeField] private TextLocalizer _nameLocalized;
    [SerializeField] private TextMeshProUGUI _countText;

    public void Setup(RewardItem item)
    {
        if (_iconImage != null)
        {
            _iconImage.sprite = item.icon;
            _iconImage.enabled = item.icon != null;
        }

        if (!string.IsNullOrEmpty(item.nameKey) && _nameLocalized != null)
        {
            _nameLocalized.SetKey(item.nameKey);
        }
        else if (_nameText != null)
        {
            _nameText.text = item.name ?? string.Empty;
        }

        if (_countText != null)
            _countText.text = "x" + item.count;
    }
}

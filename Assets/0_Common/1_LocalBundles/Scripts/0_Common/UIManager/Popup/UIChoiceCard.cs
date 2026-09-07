using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using kgsh.localization;

/// <summary>
/// PopupChoiceRequest의 선택지 카드 한 장. UI_ChoiceCard.prefab에 붙는다.
/// 카드 전체가 버튼이고, 클릭하면 부모(UIPopupChoice)에 알려 선택 상태를 토글한다.
/// </summary>
public class UIChoiceCard : MonoBehaviour
{
    [SerializeField] private Button _button;

    /// <summary>등급 색이 입혀지는 프레임/테두리 이미지.</summary>
    [SerializeField] private Image _frameImage;

    [SerializeField] private Image _iconImage;
    [SerializeField] private TextMeshProUGUI _titleText;
    [SerializeField] private TextLocalizer _titleLocalized;
    [SerializeField] private TextMeshProUGUI _descText;
    [SerializeField] private TextLocalizer _descLocalized;

    /// <summary>선택됐을 때 켜지는 하이라이트. 없으면 스케일만 사용.</summary>
    [SerializeField] private GameObject _selectedHighlight;

    /// <summary>ChoiceRarity 순서대로(Common, Rare, Epic, Legendary) 프레임 색.</summary>
    [SerializeField] private Color[] _rarityColors =
    {
        new Color(0.55f, 0.58f, 0.62f),
        new Color(0.30f, 0.65f, 1f),
        new Color(0.70f, 0.40f, 0.95f),
        new Color(1f, 0.72f, 0.20f),
    };

    public ChoiceOption Option { get; private set; }

    public void Setup(ChoiceOption option, Action<UIChoiceCard> onClicked)
    {
        Option = option;

        if (_frameImage != null && _rarityColors != null && _rarityColors.Length > 0)
        {
            int idx = Mathf.Clamp((int)option.rarity, 0, _rarityColors.Length - 1);
            _frameImage.color = _rarityColors[idx];
        }

        if (_iconImage != null)
        {
            _iconImage.sprite = option.icon;
            _iconImage.enabled = option.icon != null;
        }

        SetText(_titleText, _titleLocalized, option.titleKey, option.title);
        SetText(_descText, _descLocalized, option.descKey, option.desc);

        SetSelected(false);

        _button.onClick.RemoveAllListeners();
        _button.onClick.AddListener(() => onClicked?.Invoke(this));
    }

    public void SetSelected(bool selected)
    {
        if (_selectedHighlight != null)
            _selectedHighlight.SetActive(selected);

        transform.localScale = selected ? Vector3.one * 1.06f : Vector3.one;
    }

    static void SetText(TextMeshProUGUI text, TextLocalizer localized, string key, string plain)
    {
        if (!string.IsNullOrEmpty(key) && localized != null)
        {
            localized.SetKey(key);
        }
        else if (text != null)
        {
            text.text = plain ?? string.Empty;
        }
    }
}

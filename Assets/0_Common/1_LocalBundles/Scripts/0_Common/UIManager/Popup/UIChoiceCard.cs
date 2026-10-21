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

    [Header("[던전 카드 등급별 프레임 스프라이트 (Common, Rare, Epic, Legendary)]")]
    [SerializeField] private Sprite[] _rarityFrames;

    /// <summary>ChoiceRarity 순서대로(Common, Rare, Epic, Legendary) 프레임 색.</summary>
    [SerializeField] private Color[] _rarityColors =
    {
        new Color(0.70f, 0.74f, 0.80f),
        new Color(0.18f, 0.75f, 0.95f),
        new Color(0.72f, 0.35f, 0.95f),
        new Color(1f, 0.78f, 0.22f),
    };

    public ChoiceOption Option { get; private set; }

    public void Setup(ChoiceOption option, Action<UIChoiceCard> onClicked)
    {
        Option = option;

        EnsureCardAssets();

        // 아이콘이 누락된 경우 payload의 CardData 또는 이름으로부터 자동 할당
        if (option.icon == null)
        {
            if (option.payload is CardData cd)
            {
                if (cd.icon != null) option.icon = cd.icon;
                else option.icon = CardData.LoadCardIcon(cd.cardId);
            }
            if (option.icon == null && !string.IsNullOrEmpty(option.title))
            {
                option.icon = CardData.LoadCardIcon(option.title);
            }
        }

        int idx = Mathf.Clamp((int)option.rarity, 0, 3);
        if (_frameImage != null)
        {
            if (_rarityFrames != null && _rarityFrames.Length > idx && _rarityFrames[idx] != null)
            {
                _frameImage.sprite = _rarityFrames[idx];
                _frameImage.color = Color.white;
            }
            else if (_rarityColors != null && _rarityColors.Length > idx)
            {
                _frameImage.color = _rarityColors[idx];
            }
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

    private void EnsureCardAssets()
    {
        if (_rarityFrames == null || _rarityFrames.Length == 0)
        {
            var f0 = Resources.Load<Sprite>("UI/card_frame_common");
            var f1 = Resources.Load<Sprite>("UI/card_frame_rare");
            var f2 = Resources.Load<Sprite>("UI/card_frame_epic");
            var f3 = Resources.Load<Sprite>("UI/card_frame_legendary");
            if (f0 != null && f1 != null)
            {
                _rarityFrames = new Sprite[] { f0, f1, f2, f3 };
            }
        }

        if (_selectedHighlight != null)
        {
            var hImg = _selectedHighlight.GetComponent<Image>();
            if (hImg != null && hImg.sprite == null)
            {
                var glow = Resources.Load<Sprite>("UI/card_selected_glow");
                if (glow != null)
                {
                    hImg.sprite = glow;
                    hImg.color = Color.white;
                }
            }
        }

        var cleanFont = Resources.Load<TMP_FontAsset>("Fonts/Malgun_Clean_SDF");
        if (cleanFont != null)
        {
            if (_titleText != null && (_titleText.font == null || _titleText.font.name.Contains("Maplestory")))
            {
                _titleText.font = cleanFont;
            }
            if (_descText != null && (_descText.font == null || _descText.font.name.Contains("Maplestory")))
            {
                _descText.font = cleanFont;
            }
        }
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

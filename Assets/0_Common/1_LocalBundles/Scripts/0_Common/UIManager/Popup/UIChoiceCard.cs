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
        ApplyRenewVisuals(idx);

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

    private void ApplyRenewVisuals(int idx)
    {
        var theme = HRenewUIThemeAssets.Load();
        Color rarityCol = _rarityColors != null && _rarityColors.Length > idx ? _rarityColors[idx] : Color.white;

        if (_frameImage != null)
        {
            if (theme != null && theme.panelBase != null)
            {
                _frameImage.sprite = theme.panelBase;
                _frameImage.type = Image.Type.Sliced;
                _frameImage.color = Color.Lerp(Color.white, rarityCol, 0.18f);
            }
            else if (_rarityFrames != null && _rarityFrames.Length > idx && _rarityFrames[idx] != null)
            {
                _frameImage.sprite = _rarityFrames[idx];
                _frameImage.color = Color.white;
            }
            else
            {
                _frameImage.color = rarityCol;
            }
        }

        if (theme == null) return;

        Transform container = _iconImage != null && _iconImage.transform.parent != null
            ? _iconImage.transform.parent
            : transform;

        if (_iconImage != null && theme.cardMedallion != null)
        {
            var medImg = EnsureDecorImage(container, "R_Medallion", theme.cardMedallion, Image.Type.Simple, _iconImage.transform.GetSiblingIndex());
            var mRect = medImg.rectTransform;
            mRect.anchorMin = new Vector2(0.5f, 0.71f);
            mRect.anchorMax = new Vector2(0.5f, 0.71f);
            mRect.sizeDelta = new Vector2(124f, 124f);
            mRect.anchoredPosition = Vector2.zero;
            medImg.preserveAspect = true;
            medImg.color = Color.Lerp(Color.white, rarityCol, 0.25f);

            var iRect = _iconImage.rectTransform;
            iRect.anchorMin = new Vector2(0.5f, 0.71f);
            iRect.anchorMax = new Vector2(0.5f, 0.71f);
            iRect.sizeDelta = new Vector2(96f, 96f);
            iRect.anchoredPosition = Vector2.zero;
            _iconImage.preserveAspect = true;
        }

        if (_titleText != null && theme.questRibbon != null)
        {
            var ribImg = EnsureDecorImage(container, "R_NameRibbon", theme.questRibbon, Image.Type.Sliced, _titleText.transform.GetSiblingIndex());
            var rRect = ribImg.rectTransform;
            rRect.anchorMin = new Vector2(0.5f, 0.43f);
            rRect.anchorMax = new Vector2(0.5f, 0.43f);
            rRect.sizeDelta = new Vector2(198f, 40f);
            rRect.anchoredPosition = Vector2.zero;

            var tRect = _titleText.rectTransform;
            tRect.anchorMin = new Vector2(0.5f, 0.43f);
            tRect.anchorMax = new Vector2(0.5f, 0.43f);
            tRect.sizeDelta = new Vector2(162f, 32f);
            tRect.anchoredPosition = Vector2.zero;
            _titleText.alignment = TextAlignmentOptions.Center;
            _titleText.color = new Color(1f, 0.965f, 0.863f, 1f);
            _titleText.fontSize = 17f;
        }

        if (_descText != null && theme.questRowBar != null)
        {
            var plateImg = EnsureDecorImage(container, "R_DescPlate", theme.questRowBar, Image.Type.Sliced, _descText.transform.GetSiblingIndex());
            var pRect = plateImg.rectTransform;
            pRect.anchorMin = new Vector2(0.5f, 0.20f);
            pRect.anchorMax = new Vector2(0.5f, 0.20f);
            pRect.sizeDelta = new Vector2(178f, 76f);
            pRect.anchoredPosition = Vector2.zero;

            var dRect = _descText.rectTransform;
            dRect.anchorMin = new Vector2(0.5f, 0.20f);
            dRect.anchorMax = new Vector2(0.5f, 0.20f);
            dRect.sizeDelta = new Vector2(158f, 66f);
            dRect.anchoredPosition = Vector2.zero;
            _descText.alignment = TextAlignmentOptions.Center;
            _descText.color = new Color(0.941f, 0.894f, 0.804f, 1f);
            _descText.fontSize = 13f;
        }

        if (_selectedHighlight != null && theme.cardHoverGlow != null)
        {
            var hImg = _selectedHighlight.GetComponent<Image>();
            if (hImg != null)
            {
                hImg.sprite = theme.cardHoverGlow;
                hImg.color = new Color(rarityCol.r, rarityCol.g, rarityCol.b, 0.9f);
                var hRect = hImg.rectTransform;
                hRect.anchorMin = Vector2.zero;
                hRect.anchorMax = Vector2.one;
                hRect.offsetMin = new Vector2(-22f, -22f);
                hRect.offsetMax = new Vector2(22f, 22f);
            }
        }
    }

    private static Image EnsureDecorImage(Transform parent, string objName, Sprite sprite, Image.Type imgType, int targetSibling)
    {
        var existing = parent.Find(objName);
        GameObject go = existing != null ? existing.gameObject : new GameObject(objName, typeof(RectTransform), typeof(Image));
        if (existing == null) go.transform.SetParent(parent, false);
        go.transform.SetSiblingIndex(Mathf.Clamp(targetSibling, 0, Mathf.Max(0, parent.childCount - 1)));
        var img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.type = imgType;
        img.raycastTarget = false;
        return img;
    }

    private void EnsureCardAssets()
    {
        var renewTheme = HRenewUIThemeAssets.Load();
        if (renewTheme == null && (_rarityFrames == null || _rarityFrames.Length == 0))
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
                var glow = renewTheme != null && renewTheme.cardHoverGlow != null
                    ? renewTheme.cardHoverGlow
                    : Resources.Load<Sprite>("UI/card_selected_glow");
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

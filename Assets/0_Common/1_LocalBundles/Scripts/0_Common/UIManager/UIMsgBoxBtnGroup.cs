using System;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using kgsh.localization;

/// <summary>
/// MsgBox 버튼 하나(Ok/Cancel/Apply/Custom 공용). Figma 던전 테마에 맞춰
/// Primary(황금), Danger(루비/위험 동작 - 초기화, 나가기), Secondary(돌/취소) 버튼으로 자동 스타일링됩니다.
/// </summary>
public class UIMsgBoxBtnGroup : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
{
    [SerializeField] private Button _button;
    [SerializeField] private Image _buttonImage;
    [SerializeField] private TextMeshProUGUI _labelText;
    [SerializeField] private TextLocalizer _labelLocalized;

    private bool _isDanger;
    private bool _isCancel;

    void Awake()
    {
        EnsureComponents();
    }

    private void EnsureComponents()
    {
        if (_button == null) _button = GetComponent<Button>();
        if (_buttonImage == null && _button != null)
        {
            _buttonImage = _button.targetGraphic as Image ?? _button.GetComponent<Image>();
        }
        if (_labelText == null)
        {
            _labelText = GetComponentInChildren<TextMeshProUGUI>(true);
        }
    }

    public void Setup(MsgBoxButtonData data, Action<MsgBoxButtonData> onClick)
    {
        EnsureComponents();

        string label = data.label;
        if (!string.IsNullOrEmpty(data.labelKey) && _labelLocalized != null)
        {
            _labelLocalized.SetKey(data.labelKey);
        }
        else if (_labelText != null)
        {
            _labelText.text = label;
        }

        // 위험 동작(초기화/나가기/삭제/포기) vs 취소 vs 일반 확인 스타일 판별
        _isDanger = (label != null && (label.Contains("초기화") || label.Contains("나가기") || label.Contains("삭제") || label.Contains("포기")))
                    || (data.type == MsgBoxButtonType.Custom && label == "초기화");
        _isCancel = data.type == MsgBoxButtonType.Cancel || (label != null && (label.Contains("취소") || label.Contains("머무르기") || label.Contains("계속")));

        HDungeonUITheme.ButtonStyle style;
        if (_isDanger)
        {
            style = HDungeonUITheme.ButtonStyle.Danger;
        }
        else if (_isCancel)
        {
            style = HDungeonUITheme.ButtonStyle.Secondary;
        }
        else
        {
            style = HDungeonUITheme.ButtonStyle.Primary;
        }

        if (_buttonImage != null)
        {
            HDungeonUITheme.StyleButton(_buttonImage, style, 1.25f);
        }

        if (_labelText != null)
        {
            var font = Resources.Load<TMP_FontAsset>("Fonts/Malgun_Clean_SDF");
            if (font != null) _labelText.font = font;

            _labelText.fontStyle = FontStyles.Bold;
            _labelText.fontSize = 22f;
            _labelText.alignment = TextAlignmentOptions.Center;

            if (_isDanger)
            {
                _labelText.color = new Color(1.0f, 0.95f, 0.90f, 1f); // 선명한 밝은 크림 화이트
            }
            else if (_isCancel)
            {
                _labelText.color = HDungeonUITheme.Muted; // 차분한 브론즈/모래색
            }
            else
            {
                _labelText.color = HDungeonUITheme.Gold; // 밝은 금빛
            }
        }

        if (transform is RectTransform rt)
        {
            rt.sizeDelta = new Vector2(170f, 54f);
        }

        _button.onClick.RemoveAllListeners();
        _button.onClick.AddListener(() =>
        {
            HSoundMng.PlayButtonClick();
            transform.DOKill();
            transform.DOPunchScale(new Vector3(-0.06f, -0.06f, 0f), 0.15f, 10, 1)
                .SetUpdate(true)
                .OnComplete(() => onClick(data));
        });
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        transform.DOScale(1.04f, 0.12f).SetUpdate(true);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        transform.DOScale(1.0f, 0.12f).SetUpdate(true);
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        transform.DOScale(0.96f, 0.08f).SetUpdate(true);
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        transform.DOScale(1.0f, 0.08f).SetUpdate(true);
    }
}
